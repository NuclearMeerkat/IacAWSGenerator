using IacAgent.Host.Recording;
using IacAgent.Host.Terraform;


namespace IacAgent.Host.Benchmark;

/// <summary>Relationship, route, and handler checks that a resource attribute cannot express.</summary>
internal static class IntentRules
{
    private const string RootDataSource = "data.aws_api_gateway_resource.";

    public static readonly string[] Links =
    [
        "two-python-roles",
        "api-to-lambda",
        "post-to-queue",
        "queue-to-consumer",
        "orders-table",
        "receipt",
    ];

    public static bool HasRoutes(IReadOnlyList<string> required, IntentSource source)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resource in source.Resources)
        {
            if (resource.Attributes.TryGetValue("route_key", out var key))
            {
                found.Add(Normalize(key));
            }
        }

        foreach (var route in RestRoutes(source.Resources))
        {
            found.Add(route);
        }

        return required.All(route => found.Contains(Normalize(route)));
    }

    public static bool HasText(IReadOnlyList<string> required, IntentSource source)
    {
        return required.All(piece => source.HandlerText.Contains(piece, StringComparison.Ordinal));
    }

    public static bool HasLink(string link, IntentSource source)
    {
        return link switch
        {
            "two-python-roles" => TwoPythonRoles(source),
            "api-to-lambda" => ApiLambda(source.Resources) is not null,
            "post-to-queue" => PostPublishes(source),
            "queue-to-consumer" => QueueConsumer(source.Resources) is not null,
            "orders-table" => OrdersTable(source),
            "receipt" => Receipt(source),
            _ => false,
        };
    }

    private static bool TwoPythonRoles(IntentSource source)
    {
        var api = ApiLambda(source.Resources);
        var consumer = QueueConsumer(source.Resources);
        return api is not null
            && consumer is not null
            && !string.Equals(api, consumer, StringComparison.Ordinal)
            && IsPython(source.Resources, api)
            && IsPython(source.Resources, consumer);
    }

    private static bool PostPublishes(IntentSource source)
    {
        var queue = Named(source.Resources, "aws_sqs_queue", "name", "orders");
        if (queue is null)
        {
            return false;
        }

        var api = ApiLambda(source.Resources);
        var referenced = api is not null && References(source.Resources, "aws_lambda_function", api, "aws_sqs_queue." + queue);
        var code = source.HandlerText.Contains("orders", StringComparison.Ordinal)
            && (source.HandlerText.Contains("send_message", StringComparison.Ordinal)
                || source.HandlerText.Contains("SendMessage", StringComparison.Ordinal));
        return referenced || code;
    }

    private static bool OrdersTable(IntentSource source)
    {
        var table = source.Resources.FirstOrDefault(resource => resource.Type == "aws_dynamodb_table" && Attribute(resource, "name") == "orders");
        if (table is null)
        {
            return false;
        }

        var values = string.Join('\n', table.Attributes.Values);
        var hasId = Attribute(table, "hash_key") == "id" || values.Split('\n').Contains("id", StringComparer.Ordinal);
        var text = values + "\n" + source.HandlerText;
        return hasId
            && text.Contains("productId", StringComparison.Ordinal)
            && text.Contains("quantity", StringComparison.Ordinal)
            && text.Contains("status", StringComparison.Ordinal);
    }

    private static bool Receipt(IntentSource source)
    {
        var named = source.Resources.Any(resource => resource.Type == "aws_s3_bucket"
            && Attribute(resource, "bucket") == "order-receipts");
        var text = source.HandlerText;
        var writes = text.Contains("put_object", StringComparison.Ordinal)
            || text.Contains("upload_file", StringComparison.Ordinal)
            || text.Contains("PutObject", StringComparison.Ordinal);
        var json = text.Contains("json", StringComparison.Ordinal) || text.Contains("receipt", StringComparison.Ordinal);
        return named && writes && json;
    }

    private static string? ApiLambda(IReadOnlyList<TerraformResource> resources)
    {
        foreach (var resource in resources)
        {
            if (resource.Type is not ("aws_api_gateway_integration" or "aws_apigatewayv2_integration"))
            {
                continue;
            }

            var name = Referenced(Attribute(resource, "uri") ?? Attribute(resource, "integration_uri"), "aws_lambda_function");
            if (name is not null && Exists(resources, "aws_lambda_function", name))
            {
                return name;
            }
        }

        return null;
    }

    private static string? QueueConsumer(IReadOnlyList<TerraformResource> resources)
    {
        var queue = Named(resources, "aws_sqs_queue", "name", "orders");
        if (queue is null)
        {
            return null;
        }

        foreach (var resource in resources)
        {
            if (resource.Type != "aws_lambda_event_source_mapping")
            {
                continue;
            }

            var source = Referenced(Attribute(resource, "event_source_arn"), "aws_sqs_queue");
            var function = Referenced(Attribute(resource, "function_name"), "aws_lambda_function");
            if (source == queue && function is not null && Exists(resources, "aws_lambda_function", function))
            {
                return function;
            }
        }

        return null;
    }

    private static IEnumerable<string> RestRoutes(IReadOnlyList<TerraformResource> resources)
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        var pending = resources.Where(resource => resource.Type == "aws_api_gateway_resource").ToList();
        var progressed = true;
        while (progressed && pending.Count > 0)
        {
            progressed = false;
            foreach (var resource in pending.ToList())
            {
                var part = Attribute(resource, "path_part");
                var parent = Attribute(resource, "parent_id");
                if (part is null || parent is null)
                {
                    continue;
                }

                string? path = null;
                if (IsApiRoot(parent))
                {
                    path = "/" + part;
                }
                else
                {
                    var parentAddress = Referenced(parent, "aws_api_gateway_resource");
                    if (parentAddress is not null && paths.TryGetValue(parentAddress, out var parentPath))
                    {
                        path = parentPath + "/" + part;
                    }
                }

                if (path is null)
                {
                    continue;
                }

                paths[resource.Name] = path;
                pending.Remove(resource);
                progressed = true;
            }
        }

        foreach (var method in resources.Where(resource => resource.Type == "aws_api_gateway_method"))
        {
            var http = Attribute(method, "http_method");
            var address = Referenced(Attribute(method, "resource_id"), "aws_api_gateway_resource");
            if (http is null || address is null || !paths.TryGetValue(address, out var path))
            {
                continue;
            }

            yield return Normalize(http + " " + path);
        }
    }

    /// <summary>
    /// The API root is written either as <c>rest_api.x.root_resource_id</c> or as a
    /// <c>data "aws_api_gateway_resource"</c> lookup of <c>/</c>. Both put the child at the top of the path.
    /// A data lookup of a deeper path would also read as the root; the data block's own
    /// <c>path</c> is not available here because the inventory keeps resources, not data sources.
    /// </summary>
    private static bool IsApiRoot(string parentId)
    {
        return parentId.Contains("root_resource_id", StringComparison.Ordinal)
            || parentId.Contains(RootDataSource, StringComparison.Ordinal);
    }

    private static bool IsPython(IReadOnlyList<TerraformResource> resources, string name)
    {
        var function = resources.FirstOrDefault(resource => resource.Type == "aws_lambda_function" && resource.Name == name);
        return function is not null
            && function.Attributes.TryGetValue("runtime", out var runtime)
            && AttributeGlob.IsMatch("python3.*", runtime);
    }

    private static bool References(IReadOnlyList<TerraformResource> resources, string type, string name, string target)
    {
        var resource = resources.FirstOrDefault(item => item.Type == type && item.Name == name);
        return resource is not null && resource.Attributes.Values.Any(value => value.Contains(target, StringComparison.Ordinal));
    }

    private static string? Named(IReadOnlyList<TerraformResource> resources, string type, string attribute, string value)
    {
        var resource = resources.FirstOrDefault(item => item.Type == type && Attribute(item, attribute) == value);
        return resource?.Name;
    }

    private static bool Exists(IReadOnlyList<TerraformResource> resources, string type, string name)
    {
        return resources.Any(resource => resource.Type == type && resource.Name == name);
    }

    private static string? Attribute(TerraformResource resource, string name)
    {
        return resource.Attributes.TryGetValue(name, out var value) ? value : null;
    }

    private static string? Referenced(string? value, string type)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var marker = type + ".";
        var index = value.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        var start = index + marker.Length;
        var end = start;
        while (end < value.Length && (char.IsLetterOrDigit(value[end]) || value[end] is '_' or '-'))
        {
            end++;
        }

        return end == start ? null : value[start..end];
    }

    private static string Normalize(string route)
    {
        return string.Join(' ', route.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
