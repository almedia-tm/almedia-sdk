using System.Collections.Generic;

namespace AlmediaSDK.Editor
{
    internal enum CodeTokenKind { Identifier, Punctuation, Literal }

    internal readonly struct CodeToken
    {
        public readonly CodeTokenKind Kind;
        public readonly int Start;
        public readonly int Length;
        public readonly int Line;
        public readonly string Text;
        public readonly int Branch; // 0 outside #if, otherwise a number per #if, #elif and #else branch

        public CodeToken(CodeTokenKind kind, int start, int length, int line, string text, int branch)
        {
            Kind = kind;
            Start = start;
            Length = length;
            Line = line;
            Text = text;
            Branch = branch;
        }

        public int End => Start + Length;
    }

    /// <summary>
    /// Splits C# source into identifiers, punctuation and literals. Comments, whitespace and
    /// preprocessor lines produce no token, and every <c>#if</c> branch is read as code.
    /// Code inside the holes of an interpolated string is tokenized; the text around the holes
    /// becomes literal tokens.
    /// </summary>
    internal sealed class CodeLexer
    {
        private static readonly string[] TwoCharOperators =
        {
            "==", "!=", "=>", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=",
            "&=", "|=", "^=", "??", "?.", "::", "->", "<<",
        };

        private readonly string _s;
        private readonly List<CodeToken> _tokens = new List<CodeToken>();
        private readonly Stack<int> _conditions = new Stack<int>();
        private readonly Stack<int> _outerBranches = new Stack<int>();
        private int _branch;
        private int _branchCount;
        private int _i;
        private int _line = 1;
        private int _nesting;
        private bool _unbalanced;
        private int _suspectLine;

        private CodeLexer(string source) => _s = source;

        public static List<CodeToken> Lex(string source) => Lex(source, out _, out _);

        /// <param name="unbalanced">
        /// True when an <c>#if</c> branch opens a bracket another branch closes. Bracket matching
        /// cannot be trusted in such a file.
        /// </param>
        /// <param name="suspectLine">
        /// The line where a string or a comment that starts inside <c>#if</c> runs past its
        /// <c>#else</c> or <c>#endif</c>, or 0. The compiler does not read a disabled branch as C#,
        /// so a quote in it may open nothing, and the tokens after that line cannot be trusted.
        /// </param>
        public static List<CodeToken> Lex(string source, out bool unbalanced, out int suspectLine)
        {
            var lexer = new CodeLexer(source);
            lexer.LexCode(false);
            unbalanced = lexer._unbalanced;
            suspectLine = lexer._suspectLine;
            return lexer._tokens;
        }

        // In a hole, stops in front of the '}' that closes it.
        private void LexCode(bool inHole)
        {
            int braces = 0;
            while (_i < _s.Length)
            {
                char c = _s[_i];
                char next = _i + 1 < _s.Length ? _s[_i + 1] : '\0';

                if (IsLineEnd(_i)) { _line++; _i++; }
                else if (char.IsWhiteSpace(c)) _i++;
                else if (c == '/' && next == '/') SkipToLineEnd();
                else if (c == '/' && next == '*') SkipBlockComment();
                else if (c == '#' && !inHole && IsFirstOnLine(_i)) ReadDirective();
                else if (c == '"') ReadString(_i, _i, false, false);
                else if (c == '@' && next == '"') ReadString(_i, _i + 1, true, false);
                else if (c == '$' && next == '"') ReadString(_i, _i + 1, false, true);
                else if ((c == '$' && next == '@' || c == '@' && next == '$') && At(_i + 2) == '"')
                    ReadString(_i, _i + 2, true, true);
                else if (c == '\'') ReadChar();
                else if (c == '@' && IsIdentifierStart(next)) ReadIdentifier(1);
                else if (IsIdentifierStart(c)) ReadIdentifier(0);
                else if (char.IsDigit(c)) ReadNumber();
                else
                {
                    if (inHole && c == '}' && braces == 0) return;
                    if (c == '{') braces++;
                    else if (c == '}') braces--;
                    ReadPunctuation();
                }
            }
        }

        private char At(int index) => index < _s.Length ? _s[index] : '\0';

        // C# also ends a line at a '\r' with no '\n' after it, which is all that old Mac files have.
        private bool IsLineEnd(int index) => At(index) == '\n' || At(index) == '\r' && At(index + 1) != '\n';

        private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';

        private bool IsFirstOnLine(int index)
        {
            for (int k = index - 1; k >= 0 && _s[k] != '\n' && _s[k] != '\r'; k--)
                if (!char.IsWhiteSpace(_s[k])) return false;
            return true;
        }

        private void SkipToLineEnd()
        {
            while (_i < _s.Length && _s[_i] != '\n' && _s[_i] != '\r') _i++;
        }

        private void ReadDirective()
        {
            int start = _i + 1;
            while (start < _s.Length && (_s[start] == ' ' || _s[start] == '\t')) start++;
            int end = start;
            while (end < _s.Length && char.IsLetter(_s[end])) end++;

            switch (_s.Substring(start, end - start))
            {
                case "if":
                    _conditions.Push(_nesting);
                    _outerBranches.Push(_branch);
                    _branch = ++_branchCount;
                    break;
                case "else":
                case "elif":
                    if (_conditions.Count == 0) break;
                    if (_nesting != _conditions.Peek()) _unbalanced = true;
                    _nesting = _conditions.Peek();
                    _branch = ++_branchCount;
                    break;
                case "endif":
                    if (_conditions.Count == 0) break;
                    if (_nesting != _conditions.Pop()) _unbalanced = true;
                    _branch = _outerBranches.Pop();
                    break;
            }
            SkipToLineEnd();
        }

        private void SkipBlockComment()
        {
            _i += 2;
            while (_i < _s.Length && !(_s[_i] == '*' && At(_i + 1) == '/'))
            {
                if (IsLineEnd(_i++)) NewLineInside();
            }
            _i += 2;
        }

        // A new line inside a string or a comment. _i is at its first character.
        private void NewLineInside()
        {
            _line++;
            if (_conditions.Count == 0 || _suspectLine > 0) return;

            int k = _i;
            while (At(k) == ' ' || At(k) == '\t') k++;
            if (At(k) != '#') return;
            k++;
            while (At(k) == ' ' || At(k) == '\t') k++;
            if (string.CompareOrdinal(_s, k, "el", 0, 2) == 0 || string.CompareOrdinal(_s, k, "endif", 0, 5) == 0)
                _suspectLine = _line;
        }

        private void Add(CodeTokenKind kind, int start, int line, string text = null)
            => _tokens.Add(new CodeToken(kind, start, _i - start, line, text ?? _s.Substring(start, _i - start),
                _branch));

        private void ReadIdentifier(int prefix)
        {
            int start = _i;
            _i += prefix;
            int nameStart = _i;
            while (_i < _s.Length && (char.IsLetterOrDigit(_s[_i]) || _s[_i] == '_')) _i++;
            Add(CodeTokenKind.Identifier, start, _line, _s.Substring(nameStart, _i - nameStart));
        }

        private void ReadNumber()
        {
            int start = _i;
            while (_i < _s.Length && (char.IsLetterOrDigit(_s[_i]) || _s[_i] == '_'
                                      || _s[_i] == '.' && char.IsDigit(At(_i + 1))))
                _i++;
            Add(CodeTokenKind.Literal, start, _line);
        }

        private void ReadChar()
        {
            int start = _i++;
            while (_i < _s.Length && _s[_i] != '\'' && _s[_i] != '\n' && _s[_i] != '\r')
                _i += _s[_i] == '\\' ? 2 : 1;
            if (_i < _s.Length && _s[_i] == '\'') _i++;
            if (_i > _s.Length) _i = _s.Length;
            Add(CodeTokenKind.Literal, start, _line);
        }

        private void ReadPunctuation()
        {
            int start = _i;
            foreach (var op in TwoCharOperators)
            {
                if (string.CompareOrdinal(_s, _i, op, 0, 2) != 0) continue;
                _i += 2;
                Add(CodeTokenKind.Punctuation, start, _line, op);
                return;
            }
            char c = _s[_i++];
            if (c == '{' || c == '(' || c == '[') _nesting++;
            else if (c == '}' || c == ')' || c == ']') _nesting--;
            Add(CodeTokenKind.Punctuation, start, _line);
        }

        // start: first character of the literal, quote: its opening quote.
        private void ReadString(int start, int quote, bool verbatim, bool interpolated)
        {
            int line = _line;
            _i = quote + 1;

            // Raw string literal: as many closing quotes as opening ones.
            if (!verbatim && At(_i) == '"' && At(_i + 1) == '"')
            {
                int run = 1;
                while (At(_i) == '"') { run++; _i++; }
                int seen = 0;
                while (_i < _s.Length && seen < run)
                {
                    char c = _s[_i++];
                    seen = c == '"' ? seen + 1 : 0;
                    if (IsLineEnd(_i - 1)) NewLineInside();
                }
                Add(CodeTokenKind.Literal, start, line);
                return;
            }

            int pieceStart = start;
            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (IsLineEnd(_i))
                {
                    if (!verbatim) break; // unterminated
                    _i++;
                    NewLineInside();
                }
                else if (!verbatim && c == '\\') _i += 2;
                else if (c == '"')
                {
                    if (verbatim && At(_i + 1) == '"') { _i += 2; continue; }
                    _i++;
                    break;
                }
                else if (interpolated && c == '{')
                {
                    if (At(_i + 1) == '{') { _i += 2; continue; }
                    _i++;
                    Add(CodeTokenKind.Literal, pieceStart, line);
                    LexCode(true);
                    pieceStart = _i;
                    line = _line;
                    if (_i < _s.Length) _i++; // the closing '}'
                }
                else _i++;
            }
            if (_i > _s.Length) _i = _s.Length;
            Add(CodeTokenKind.Literal, pieceStart, line);
        }
    }
}
