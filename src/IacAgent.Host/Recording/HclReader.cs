namespace IacAgent.Host.Recording;

/// <summary>
/// Lists top-level resource and module blocks. Heredoc bodies are skipped, and <c>/*</c> inside a
/// string is not a comment, so an ARN glob cannot hide the resources that follow it.
/// </summary>
internal static class HclReader
{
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
                    ReadVariable(variables);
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

        private void ReadVariable(Dictionary<string, string> variables)
        {
            source.ConsumeWord("variable");
            source.SkipTrivia();
            var name = source.ReadQuoted();
            if (ReadBody().TryGetValue("default", out var value))
            {
                variables[name] = value;
            }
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
