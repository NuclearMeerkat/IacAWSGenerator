using System.Text.Json;

using IacAgent.Core;

using Microsoft.Extensions.AI;

namespace IacAgent.Host.Doctor;

/// <summary>
/// Asks the strong model, once, to call a declared tool, and reports whether it did. A model that
/// ignores its tools makes a tools arm read as a worse architecture instead of a missing capability;
/// only a real call can tell, so this costs one short request. Advisory: it never fails the report.
/// </summary>
internal static class FunctionCallingProbe
{
    public const string CheckName = "function-calling";

    private const string ToolName = "report_status";
    private const string Fix = "For a tools comparison use a model that calls tools, or run that model with tools off.";

    /// <summary>Enough for a reasoning model to think briefly and emit one call; the reply is never long.</summary>
    private const int MaxOutputTokens = 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// A declaration has no implementation, so nothing can be executed: the probe only looks at
    /// whether the model asked for the call.
    /// </summary>
    private static readonly AIFunctionDeclaration Tool = AIFunctionFactory.CreateDeclaration(
        ToolName,
        "Reports the status of this check.",
        JsonDocument.Parse("""{"type":"object","properties":{"status":{"type":"string"}},"required":["status"]}""").RootElement);

    public static async Task<DoctorCheck> CheckAsync(IModelRouter router, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            var model = router.GetModelId(ModelTier.Strong);
            var response = await router.GetClient(ModelTier.Strong).GetResponseAsync(Messages(), Options(router), timeout.Token).ConfigureAwait(false);
            return CalledTheTool(response)
                ? new DoctorCheck(CheckName, true, false, $"{model} called a tool when asked.", null)
                : new DoctorCheck(CheckName, false, false, $"{model} answered without calling the tool. Tool runs on it will record functionCalling 'unused'.", Fix);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DoctorCheck(CheckName, false, false, "The probe call did not finish in time.", Fix);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Some providers reject a request that carries tools; that is the answer this check is after.
            return new DoctorCheck(CheckName, false, false, "The probe call failed: " + Reason(exception.Message), Fix);
        }
    }

    /// <summary>
    /// The OpenAI client puts the status on the first line and the provider's reason after a blank
    /// line ("HTTP 404 (: )", then "No endpoints found that support tool use."). The status alone
    /// says nothing, so the reason line is kept too.
    /// </summary>
    private static string Reason(string message)
    {
        var lines = message.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(" ", lines.Take(2));
    }

    private static List<ChatMessage> Messages()
    {
        return
        [
            new ChatMessage(ChatRole.System, $"You are checking tool support. Call the {ToolName} tool with status \"ok\". Do not answer in text."),
            new ChatMessage(ChatRole.User, "Run the check."),
        ];
    }

    private static ChatOptions Options(IModelRouter router)
    {
        var options = router.CreateChatOptions();
        options.MaxOutputTokens = MaxOutputTokens;
        options.Tools = [Tool];
        options.ToolMode = ChatToolMode.Auto;
        return options;
    }

    private static bool CalledTheTool(ChatResponse response)
    {
        return response.Messages
            .SelectMany(message => message.Contents)
            .OfType<FunctionCallContent>()
            .Any(call => string.Equals(call.Name, ToolName, StringComparison.Ordinal));
    }
}
