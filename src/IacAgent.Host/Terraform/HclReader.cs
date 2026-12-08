namespace IacAgent.Host.Terraform;

/// <summary>
/// Lists top-level resource and module blocks. Heredoc bodies are skipped, and <c>/*</c> inside a
/// string is not a comment, so an ARN glob cannot hide the resources that follow it.
/// </summary>
internal static class HclReader
{
    /// <summary>Type prefix for a data source, so <c>data.aws_region</c> cannot collide with a resource type.</summary>
    public const string DataPrefix = "data.";

    /// <summary>Type prefix for a provider block.</summary>
    public const string ProviderPrefix = "provider.";

    /// <summary>Type of an output block.</summary>
    public const string OutputType = "output";

    /// <summary>Type of a variable block.</summary>
    public const string VariableType = "variable";

    /// <summary>Type of the <c>terraform</c> settings block. Its name is empty; a file may hold one.</summary>
    public const string SettingsType = "terraform";

    /// <summary>Type of a module block.</summary>
    public const string ModuleType = "module";

    /// <summary>
    /// Reports whether a block counts towards the size of a configuration. Providers, data sources,
    /// outputs and the settings block declare nothing that AWS charges for or that a parsimony
    /// measure should punish; modules do, because they stand in for the resources they create.
    /// </summary>
    public static bool IsDeclaredResource(string type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return !type.StartsWith(ProviderPrefix, StringComparison.Ordinal)
            && !type.StartsWith(DataPrefix, StringComparison.Ordinal)
            && type is not (OutputType or VariableType or SettingsType);
    }

    public static IReadOnlyList<TerraformResource> Read(string text)
    {
        return ReadFile(text).Resources;
    }

    /// <summary>Resources, including provider blocks, plus literal locals and variable defaults.</summary>
    public static HclFile ReadFile(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new Walker(new HclCursor(text)).ReadAll();
    }

    private sealed class Walker(HclCursor source)
    {
        public HclFile ReadAll()
        {
            var found = new List<TerraformResource>();
            var locals = new Dictionary<string, string>(StringComparer.Ordinal);
            var variables = new Dictionary<string, string>(StringComparer.Ordinal);
            while (!source.End)
            {
                source.SkipTrivia();
                if (source.End)
                {
                    break;
                }

                if (source.AtHeredoc())
                {
                    source.SkipHeredoc();
                }
                else if (source.IsWord("resource"))
                {
                    found.Add(ReadResource());
                }
                else if (source.IsWord("module"))
                {
                    found.Add(ReadModule());
                }
                else if (source.IsWord("provider"))
                {
                    found.Add(ReadProvider());
                }
                else if (source.IsWord("locals"))
                {
                    ReadLocals(locals);
                }
                else if (source.IsWord("variable"))
                {
                    found.Add(ReadVariable(variables));
                }
                else if (source.IsWord("data"))
                {
                    found.Add(ReadData());
                }
                else if (source.IsWord("output"))
                {
                    found.Add(ReadOutput());
                }
                else if (source.IsWord("terraform"))
                {
                    found.Add(ReadSettings());
                }
                else
                {
                    source.SkipToken();
                }
            }

            return new HclFile(found, locals, variables);
        }

        private TerraformResource ReadProvider()
        {
            source.ConsumeWord("provider");
            source.SkipTrivia();
            var name = source.ReadQuoted();
            return new TerraformResource("provider." + name, name, ReadBody());
        }

        private void ReadLocals(Dictionary<string, string> locals)
        {
            source.ConsumeWord("locals");
            foreach (var pair in ReadBody())
            {
                locals[pair.Key] = pair.Value;
            }
        }

        /// <summary>
        /// A variable, and its default when that default is a literal. Both matter and for different
        /// reasons: the literal lets an intent check resolve <c>var.x</c>, while the name alone is
        /// what new code has to reuse rather than redeclare — and a variable with no default is
        /// exactly the kind that must be reused, so it cannot be recorded by its default only.
        /// </summary>
        private TerraformResource ReadVariable(Dictionary<string, string> variables)
        {
            source.ConsumeWord("variable");
            source.SkipTrivia();
            var name = source.ReadQuoted();
            var body = ReadBody();
            if (body.TryGetValue("default", out var value))
            {
                variables[name] = value;
            }

            return new TerraformResource(VariableType, name, body);
        }

        private TerraformResource ReadResource()
        {
            source.ConsumeWord("resource");
            source.SkipTrivia();
            var type = source.ReadQuoted();
            source.SkipTrivia();
            var name = source.ReadQuoted();
            return new TerraformResource(type, name, ReadBody());
        }

        private TerraformResource ReadModule()
        {
            source.ConsumeWord("module");
            source.SkipTrivia();
            var name = source.ReadQuoted();
            return new TerraformResource("module", name, ReadBody());
        }

        /// <summary>A data source, as <c>data.aws_region.current</c>.</summary>
        private TerraformResource ReadData()
        {
            source.ConsumeWord("data");
            source.SkipTrivia();
            var type = source.ReadQuoted();
            source.SkipTrivia();
            var name = source.ReadQuoted();
            return new TerraformResource(DataPrefix + type, name, ReadBody());
        }

        /// <summary>
        /// An output. Worth reading because declaring one that already exists is a validate error, so
        /// a run extending somebody else's configuration has to know the names that are taken.
        /// </summary>
        private TerraformResource ReadOutput()
        {
            source.ConsumeWord("output");
            source.SkipTrivia();
            var name = source.ReadQuoted();
            return new TerraformResource(OutputType, name, ReadBody());
        }

        /// <summary>
        /// The settings block: <c>required_version</c>, the provider constraints under
        /// <c>required_providers.*</c>, and the backend under <c>backend.&lt;type&gt;.*</c>. These are
        /// constraints on everything a run adds, not decoration.
        /// </summary>
        private TerraformResource ReadSettings()
        {
            source.ConsumeWord("terraform");
            return new TerraformResource(SettingsType, string.Empty, ReadBody());
        }

        private Dictionary<string, string> ReadBody()
        {
            source.SkipTrivia();
            return source.End || source.Peek != '{'
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : ReadAttributes();
        }

        private Dictionary<string, string> ReadAttributes()
        {
            source.Advance();
            var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
            var blocks = new Dictionary<string, int>(StringComparer.Ordinal);
            while (!source.End)
            {
                source.SkipTrivia();
                if (source.End || source.Peek == '}')
                {
                    if (!source.End)
                    {
                        source.Advance();
                    }

                    break;
                }

                if (!TryReadEntry(attributes, blocks))
                {
                    source.SkipToken();
                }
            }

            return attributes;
        }

        private bool TryReadEntry(Dictionary<string, string> attributes, Dictionary<string, int> blocks)
        {
            if (source.AtHeredoc() || !source.AtIdent)
            {
                return false;
            }

            var key = source.ReadIdentifier();
            source.SkipTrivia();
            if (source.End)
            {
                return true;
            }

            if (source.Peek == '=')
            {
                source.Advance();
                source.SkipTrivia();
                if (!source.End && source.Peek == '{')
                {
                    StoreObject(attributes, key);
                    return true;
                }

                var value = source.ReadValue();
                if (value is not null)
                {
                    attributes[key] = value;
                }

                return true;
            }

            if (source.Peek == '"')
            {
                return TryReadLabelledBlock(attributes, key);
            }

            if (source.Peek != '{')
            {
                return true;
            }

            var prefix = BlockPrefix(key, blocks);
            foreach (var pair in ReadAttributes())
            {
                attributes[prefix + "." + pair.Key] = pair.Value;
            }

            return true;
        }

        /// <summary>
        /// A nested block carrying a label, as <c>backend "s3" { ... }</c>, stored under
        /// <c>backend.s3.*</c>. Without this the label is dropped and the backend type is unknowable.
        /// </summary>
        private bool TryReadLabelledBlock(Dictionary<string, string> attributes, string key)
        {
            var label = source.ReadQuoted();
            source.SkipTrivia();
            if (source.End || source.Peek != '{')
            {
                return true;
            }

            attributes[key] = label;
            foreach (var pair in ReadAttributes())
            {
                attributes[key + "." + label + "." + pair.Key] = pair.Value;
            }

            return true;
        }

        private void StoreObject(Dictionary<string, string> attributes, string key)
        {
            var start = source.Position;
            foreach (var pair in ReadAttributes())
            {
                attributes[key + "." + pair.Key] = pair.Value;
            }

            attributes[key] = source.Slice(start);
        }

        private static string BlockPrefix(string key, Dictionary<string, int> blocks)
        {
            blocks.TryGetValue(key, out var occurrence);
            blocks[key] = occurrence + 1;
            return occurrence == 0
                ? key
                : key + "[" + occurrence.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]";
        }
    }
}

/// <summary>One file's resources and the literals its locals and variable defaults hold.</summary>
internal sealed record HclFile(
    IReadOnlyList<TerraformResource> Resources,
    IReadOnlyDictionary<string, string> Locals,
    IReadOnlyDictionary<string, string> Variables);
