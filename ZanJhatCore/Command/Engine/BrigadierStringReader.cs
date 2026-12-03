// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
// Đã khắc phục Issue #103: hỗ trợ ký tự Unicode (tiếng Việt, v.v.) trong chuỗi không ngoặc.
using System.Globalization;
using System.Text;

namespace ZanJhat.Core
{
    /// <summary>
    /// Giao diện đọc chuỗi chỉ đọc theo con trỏ. Tương đương <c>com.mojang.brigadier.ImmutableStringReader</c>.
    /// </summary>
    public interface IImmutableStringReader
    {
        string Source { get; }
        int RemainingLength { get; }
        int TotalLength { get; }
        int Cursor { get; }
        string ReadPart { get; }
        string Remaining { get; }
        bool CanRead(int length);
        bool CanRead();
        char Peek();
        char Peek(int offset);
    }

    /// <summary>
    /// Bộ đọc chuỗi theo con trỏ tương đương <c>com.mojang.brigadier.StringReader</c>.
    /// Đặt tên <c>BrigadierStringReader</c> để tránh trùng với <c>System.IO.StringReader</c> của .NET.
    /// </summary>
    public sealed class BrigadierStringReader : IImmutableStringReader
    {
        private const char SyntaxEscape = '\\';
        private const char SyntaxDoubleQuote = '"';
        private const char SyntaxSingleQuote = '\'';

        public string Source { get; }
        public int Cursor { get; set; }

        public int RemainingLength => Source.Length - Cursor;
        public int TotalLength => Source.Length;
        public string ReadPart => Source.Substring(0, Cursor);
        public string Remaining => Source.Substring(Cursor);

        public BrigadierStringReader(BrigadierStringReader other)
        {
            Source = other?.Source ?? string.Empty;
            Cursor = other?.Cursor ?? 0;
        }

        public BrigadierStringReader(string source)
        {
            Source = source ?? string.Empty;
            Cursor = 0;
        }

        public bool CanRead(int length) => Cursor + length <= Source.Length;

        public bool CanRead() => CanRead(1);

        public char Peek() => Source[Cursor];

        public char Peek(int offset) => Source[Cursor + offset];

        public char Read() => Source[Cursor++];

        public void Skip() => Cursor++;

        public static bool IsAllowedNumber(char c) =>
            (c >= '0' && c <= '9') || c == '.' || c == '-';

        public static bool IsQuotedStringStart(char c) =>
            c == SyntaxDoubleQuote || c == SyntaxSingleQuote;

        /// <summary>
        /// Cho phép chữ/số Unicode (hỗ trợ tiếng Việt không cần ngoặc kép - fix Brigadier #103)
        /// cùng các ký tự phổ biến '_', '-', '.', '+', ':' trong định danh,
        /// đồng thời vẫn chặn các dấu phân cách cú pháp như ngoặc vuông, dấu phẩy, dấu bằng và khoảng trắng.
        /// </summary>
        public static bool IsAllowedInUnquotedString(char c) =>
            char.IsLetterOrDigit(c) ||
            c == '_' || c == '-' || c == '.' || c == '+' || c == ':';

        public void SkipWhitespace()
        {
            while (CanRead() && char.IsWhiteSpace(Peek()))
            {
                Skip();
            }
        }

        public int ReadInt()
        {
            int start = Cursor;
            while (CanRead() && IsAllowedNumber(Peek()))
            {
                Skip();
            }

            string number = Source.Substring(start, Cursor - start);
            if (string.IsNullOrEmpty(number))
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedInt().CreateWithContext(this);

            if (int.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
                return result;

            Cursor = start;
            throw CommandSyntaxException.BuiltInExceptions.ReaderInvalidInt().CreateWithContext(this, number);
        }

        public long ReadLong()
        {
            int start = Cursor;
            while (CanRead() && IsAllowedNumber(Peek()))
            {
                Skip();
            }

            string number = Source.Substring(start, Cursor - start);
            if (string.IsNullOrEmpty(number))
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedLong().CreateWithContext(this);

            if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result))
                return result;

            Cursor = start;
            throw CommandSyntaxException.BuiltInExceptions.ReaderInvalidLong().CreateWithContext(this, number);
        }

        public double ReadDouble()
        {
            int start = Cursor;
            while (CanRead() && IsAllowedNumber(Peek()))
            {
                Skip();
            }

            string number = Source.Substring(start, Cursor - start);
            if (string.IsNullOrEmpty(number))
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedDouble().CreateWithContext(this);

            if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
                return result;

            Cursor = start;
            throw CommandSyntaxException.BuiltInExceptions.ReaderInvalidDouble().CreateWithContext(this, number);
        }

        public float ReadFloat()
        {
            int start = Cursor;
            while (CanRead() && IsAllowedNumber(Peek()))
            {
                Skip();
            }

            string number = Source.Substring(start, Cursor - start);
            if (string.IsNullOrEmpty(number))
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedFloat().CreateWithContext(this);

            if (float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out float result))
                return result;

            Cursor = start;
            throw CommandSyntaxException.BuiltInExceptions.ReaderInvalidFloat().CreateWithContext(this, number);
        }

        public string ReadUnquotedString()
        {
            int start = Cursor;
            while (CanRead() && IsAllowedInUnquotedString(Peek()))
            {
                Skip();
            }
            return Source.Substring(start, Cursor - start);
        }

        public string ReadQuotedString()
        {
            if (!CanRead())
                return string.Empty;

            char next = Peek();
            if (!IsQuotedStringStart(next))
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedStartOfQuote().CreateWithContext(this);

            Skip();
            return ReadStringUntil(next);
        }

        public string ReadStringUntil(char terminator)
        {
            StringBuilder result = new StringBuilder();
            bool escaped = false;

            while (CanRead())
            {
                char c = Read();
                if (escaped)
                {
                    if (c == terminator || c == SyntaxEscape)
                    {
                        result.Append(c);
                        escaped = false;
                    }
                    else
                    {
                        Cursor--;
                        throw CommandSyntaxException.BuiltInExceptions.ReaderInvalidEscape().CreateWithContext(this, c.ToString());
                    }
                }
                else if (c == SyntaxEscape)
                {
                    escaped = true;
                }
                else if (c == terminator)
                {
                    return result.ToString();
                }
                else
                {
                    result.Append(c);
                }
            }

            throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedEndOfQuote().CreateWithContext(this);
        }

        public string ReadString()
        {
            if (!CanRead())
                return string.Empty;

            char next = Peek();
            if (IsQuotedStringStart(next))
            {
                Skip();
                return ReadStringUntil(next);
            }

            return ReadUnquotedString();
        }

        public string ReadToken()
        {
            int start = Cursor;
            while (CanRead() && !char.IsWhiteSpace(Peek()))
            {
                Skip();
            }
            return Source.Substring(start, Cursor - start);
        }

        public bool ReadBoolean()
        {
            int start = Cursor;
            string value = ReadString();
            if (string.IsNullOrEmpty(value))
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedBool().CreateWithContext(this);

            if (value == "true")
                return true;
            if (value == "false")
                return false;

            Cursor = start;
            throw CommandSyntaxException.BuiltInExceptions.ReaderInvalidBool().CreateWithContext(this, value);
        }

        public void Expect(char c)
        {
            if (!CanRead() || Peek() != c)
                throw CommandSyntaxException.BuiltInExceptions.ReaderExpectedSymbol().CreateWithContext(this, c.ToString());

            Skip();
        }
    }
}
