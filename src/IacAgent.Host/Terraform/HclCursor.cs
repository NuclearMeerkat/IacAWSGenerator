namespace IacAgent.Host.Terraform;

/// <summary>Walks HCL outside of strings and heredocs. The text helpers live beside it.</summary>
internal sealed partial class HclCursor(string text)
{
    private int _index;

    public int Position => _index;

    public bool End => _index >= text.Length;

    public char Peek => text[_index];

    public void SkipTrivia()
    {
        while (!End)
        {
            if (char.IsWhiteSpace(Peek))
            {
                Advance();
            }
            else if (Peek == '#')
            {
                SkipLine();
            }
            else if (Peek == '/' && Next == '/')
            {
                SkipLine();
            }
            else if (Peek == '/' && Next == '*')
            {
                SkipBlockComment();
            }
            else
            {
                break;
            }
        }
    }

    public bool IsWord(string word)
    {
        return Matches(word) && (_index == 0 || !IsIdent(text[_index - 1]));
    }

    public void ConsumeWord(string word)
    {
        _index += word.Length;
    }

    public bool AtIdent => !End && IsIdentStart(Peek);

    public string ReadIdentifier()
    {
        var start = _index;
        if (!AtIdent)
        {
            return string.Empty;
        }

        Advance();
        while (!End && IsIdent(Peek))
        {
            Advance();
        }

        return text[start.._index];
    }

    public void SkipToken()
    {
        if (Peek == '"')
        {
            ReadQuoted();
        }
        else if (Peek == '{')
        {
            SkipGroup('{', '}');
        }
        else if (Peek == '(')
        {
            SkipGroup('(', ')');
        }
        else if (Peek == '[')
        {
            SkipGroup('[', ']');
        }
        else if (AtHeredoc())
        {
            SkipHeredoc();
        }
        else if (AtIdent)
        {
            ReadIdentifier();
        }
        else
        {
            Advance();
        }
    }

    public void SkipGroup(char open, char close)
    {
        if (Peek != open)
        {
            return;
        }

        Advance();
        var depth = 1;
        while (!End && depth > 0)
        {
            if (AtHeredoc())
            {
                SkipHeredoc();
            }
            else if (Peek == '"')
            {
                ReadQuoted();
            }
            else if (Peek == '#' || (Peek == '/' && Next == '/'))
            {
                SkipLine();
            }
            else if (Peek == '/' && Next == '*')
            {
                SkipBlockComment();
            }
            else
            {
                depth += Peek == open ? 1 : Peek == close ? -1 : 0;
                Advance();
            }
        }
    }

    public string? ReadValue()
    {
        SkipTrivia();
        if (End)
        {
            return null;
        }

        if (Peek == '"')
        {
            return ReadQuoted();
        }

        if (Peek == '{' || Peek == '[')
        {
            var groupStart = _index;
            SkipGroup(Peek, Peek == '{' ? '}' : ']');
            return text[groupStart.._index];
        }

        if (AtHeredoc())
        {
            SkipHeredoc();
            return null;
        }

        if (IsWord("true") || IsWord("false"))
        {
            var word = IsWord("true") ? "true" : "false";
            ConsumeWord(word);
            return word;
        }

        if (Peek == '-' || char.IsDigit(Peek))
        {
            return ReadNumber();
        }

        if (!AtIdent)
        {
            Advance();
            return null;
        }

        var start = _index;
        ReadIdentifier();
        var end = SkipCallOrReference();
        return text[start..end];
    }

    public string Slice(int start)
    {
        return text[start.._index];
    }

    public void Advance()
    {
        _index++;
    }

    private int SkipCallOrReference()
    {
        var end = _index;
        SkipTrivia();
        if (Peek == '(')
        {
            SkipGroup('(', ')');
            return _index;
        }

        while (!End)
        {
            SkipTrivia();
            if (Peek == '.')
            {
                Advance();
                if (Peek == '*')
                {
                    Advance();
                }
                else
                {
                    ReadIdentifier();
                }

                end = _index;
            }
            else if (Peek == '[' || Peek == '(')
            {
                SkipGroup(Peek, Peek == '[' ? ']' : ')');
                end = _index;
            }
            else
            {
                break;
            }
        }

        return end;
    }

    private string ReadNumber()
    {
        var start = _index;
        if (Peek == '-')
        {
            Advance();
        }

        while (!End && (char.IsDigit(Peek) || Peek == '.'))
        {
            Advance();
        }

        return text[start.._index];
    }

    private void SkipBlockComment()
    {
        Advance();
        Advance();
        while (!End && !(Peek == '*' && Next == '/'))
        {
            Advance();
        }

        if (!End)
        {
            Advance();
            Advance();
        }
    }

    private bool Matches(string marker)
    {
        return _index + marker.Length <= text.Length
            && string.CompareOrdinal(text, _index, marker, 0, marker.Length) == 0
            && (_index + marker.Length == text.Length || !IsIdent(text[_index + marker.Length]));
    }

    private void SkipLine()
    {
        while (!End && Peek != '\n')
        {
            Advance();
        }

        if (!End)
        {
            Advance();
        }
    }

    private char Next => _index + 1 < text.Length ? text[_index + 1] : '\0';

    private static bool IsIdentStart(char character)
    {
        return character is '_' or (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');
    }

    private static bool IsIdent(char character)
    {
        return IsIdentStart(character) || char.IsDigit(character);
    }
}
