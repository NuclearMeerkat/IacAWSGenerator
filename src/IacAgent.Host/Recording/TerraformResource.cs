namespace IacAgent.Host.Recording;

/// <summary>One top-level resource or module block, with the literal attributes the intent checks can see.</summary>
internal sealed record TerraformResource(string Type, string Name, IReadOnlyDictionary<string, string> Attributes);
