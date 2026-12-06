using System.Text;

namespace IacAgent.Host.Recording;

internal sealed partial class HclCursor
{
    public string ReadQuoted()
    {
        if (Peek != '"')
        {
            return string.Empty;
        }

        Advance();
        var value = new StringBuilder();
        while (!End)
        {
            if (Peek == '\\')
            {
                AppendEscape(value);
            }
            else if (Peek == '$' && Next == '{')
            {
                value.Append(ReadInterpolation());
            }
            else if (Peek == '"')
            {
                Advance();
                break;
            }
            else
            {
                value.Append(Peek);
                Advance();
            }
        }

        return value.ToString();
    }

    public bool AtHeredoc()
    {
        if (End || Peek != '<' || Next != '<')
        {
            return false;
        }

        var cursor = _index + 2;
        if (cursor < text.Length && text[cursor] == '-')
        {
            cursor++;
        }

        return cursor < text.Length && IsIdentStart(text[cursor]);
    }

    public void SkipHeredoc()
    {
        Advance();
        Advance();
        var indented = !End && Peek == '-';
        if (indented)
        {
            Advance();
        }

        var marker = ReadIdentifier();
        SkipLine();
        while (!End)
        {
            var line = _index;
            if (indented)
            {
                while (!End && Peek is ' ' or '\t')
                {
                    Advance();
                }
            }

            if (Matches(marker) && RestOfLineBlank(_index + marker.Length))
            {
                _index += marker.Length;
                SkipLine();
                return;
            }

            _index = line;
            SkipLine();
        }
    }

    private string ReadInterpolation()
    {
        var value = new StringBuilder().Append("${");
        Advance();
        Advance();
        var depth = 1;
        while (!End && depth > 0)
        {
            if (Peek == '"')
            {
                CopyRawString(value);
                continue;
            }

            if (Peek == '{')
            {
                depth++;
            }
            else if (Peek == '}')
            {
                depth--;
            }

            value.Append(Peek);
            Advance();
        }

        return value.ToString();
    }

    private void CopyRawString(StringBuilder value)
    {
        value.Append('"');
        Advance();
        while (!End)
        {
            if (Peek == '\\')
            {
                value.Append('\\');
                Advance();
                if (End)
                {
                    return;
                }

                value.Append(Peek);
                Advance();
                continue;
            }

            value.Append(Peek);
            var done = Peek == '"';
            Advance();
            if (done)
            {
                return;
            }
        }
    }

    private void AppendEscape(StringBuilder value)
    {
        Advance();
        if (End)
        {
            return;
        }

        value.Append(Peek switch
        {
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            _ => Peek,
        });
        Advance();
    }

    private bool RestOfLineBlank(int cursor)
    {
        while (cursor < text.Length && text[cursor] != '\n')
        {
            if (!char.IsWhiteSpace(text[cursor]))
            {
                return false;
            }

            cursor++;
        }

        return true;
    }
}
