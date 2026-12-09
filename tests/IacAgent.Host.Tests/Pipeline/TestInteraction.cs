using IacAgent.Core;

namespace IacAgent.Host.Tests.Pipeline;

/// <summary>
/// Answers questions in a test. Returning null means "nobody is here to ask", which is how a run
/// behaves in a script: the ownership rules still hold, so it continues.
/// </summary>
internal sealed class TestInteraction(params string?[] answers) : IUserInteraction
{
    private readonly Queue<string?> _answers = new(answers);

    public List<string> Questions { get; } = [];

    public Task<string?> AskAsync(string question, CancellationToken cancellationToken)
    {
        Questions.Add(question);
        return Task.FromResult(_answers.Count == 0 ? null : _answers.Dequeue());
    }
}
