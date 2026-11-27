// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
// Đã khắc phục Issue #48 (DynamicNCommandExceptionType truyền đầy đủ tham số).
using System;

namespace ZanJhat.Core
{
    public interface ICommandExceptionType { }

    public sealed class SimpleCommandExceptionType : ICommandExceptionType
    {
        private readonly IMessage m_message;

        public SimpleCommandExceptionType(IMessage message) => m_message = message;
        public SimpleCommandExceptionType(string message) => m_message = new LiteralMessage(message);

        public CommandSyntaxException Create() => new CommandSyntaxException(this, m_message);

        public CommandSyntaxException CreateWithContext(IImmutableStringReader reader) =>
            new CommandSyntaxException(this, m_message, reader?.Source, reader?.Cursor ?? -1);
    }

    public sealed class DynamicCommandExceptionType : ICommandExceptionType
    {
        private readonly Func<object, IMessage> m_function;

        public DynamicCommandExceptionType(Func<object, IMessage> function) => m_function = function;

        public CommandSyntaxException Create(object arg) =>
            new CommandSyntaxException(this, m_function(arg));

        public CommandSyntaxException CreateWithContext(IImmutableStringReader reader, object arg) =>
            new CommandSyntaxException(this, m_function(arg), reader?.Source, reader?.Cursor ?? -1);
    }

    public sealed class Dynamic2CommandExceptionType : ICommandExceptionType
    {
        private readonly Func<object, object, IMessage> m_function;

        public Dynamic2CommandExceptionType(Func<object, object, IMessage> function) => m_function = function;

        public CommandSyntaxException Create(object a, object b) =>
            new CommandSyntaxException(this, m_function(a, b));

        public CommandSyntaxException CreateWithContext(IImmutableStringReader reader, object a, object b) =>
            new CommandSyntaxException(this, m_function(a, b), reader?.Source, reader?.Cursor ?? -1);
    }

    public sealed class Dynamic3CommandExceptionType : ICommandExceptionType
    {
        private readonly Func<object, object, object, IMessage> m_function;

        public Dynamic3CommandExceptionType(Func<object, object, object, IMessage> function) => m_function = function;

        public CommandSyntaxException Create(object a, object b, object c) =>
            new CommandSyntaxException(this, m_function(a, b, c));

        public CommandSyntaxException CreateWithContext(IImmutableStringReader reader, object a, object b, object c) =>
            new CommandSyntaxException(this, m_function(a, b, c), reader?.Source, reader?.Cursor ?? -1);
    }

    public sealed class Dynamic4CommandExceptionType : ICommandExceptionType
    {
        private readonly Func<object, object, object, object, IMessage> m_function;

        public Dynamic4CommandExceptionType(Func<object, object, object, object, IMessage> function) => m_function = function;

        public CommandSyntaxException Create(object a, object b, object c, object d) =>
            new CommandSyntaxException(this, m_function(a, b, c, d));

        public CommandSyntaxException CreateWithContext(IImmutableStringReader reader, object a, object b, object c, object d) =>
            new CommandSyntaxException(this, m_function(a, b, c, d), reader?.Source, reader?.Cursor ?? -1);
    }

    public sealed class DynamicNCommandExceptionType : ICommandExceptionType
    {
        private readonly Func<object[], IMessage> m_function;

        public DynamicNCommandExceptionType(Func<object[], IMessage> function) => m_function = function;

        public CommandSyntaxException Create(params object[] args) =>
            new CommandSyntaxException(this, m_function(args));

        public CommandSyntaxException CreateWithContext(IImmutableStringReader reader, params object[] args) =>
            new CommandSyntaxException(this, m_function(args), reader?.Source, reader?.Cursor ?? -1);
    }

    public interface IBuiltInExceptionProvider
    {
        Dynamic2CommandExceptionType DoubleTooLow();
        Dynamic2CommandExceptionType DoubleTooHigh();
        Dynamic2CommandExceptionType FloatTooLow();
        Dynamic2CommandExceptionType FloatTooHigh();
        Dynamic2CommandExceptionType IntegerTooLow();
        Dynamic2CommandExceptionType IntegerTooHigh();
        Dynamic2CommandExceptionType LongTooLow();
        Dynamic2CommandExceptionType LongTooHigh();
        DynamicCommandExceptionType LiteralIncorrect();
        SimpleCommandExceptionType ReaderExpectedStartOfQuote();
        SimpleCommandExceptionType ReaderExpectedEndOfQuote();
        DynamicCommandExceptionType ReaderInvalidEscape();
        DynamicCommandExceptionType ReaderInvalidBool();
        DynamicCommandExceptionType ReaderInvalidInt();
        SimpleCommandExceptionType ReaderExpectedInt();
        DynamicCommandExceptionType ReaderInvalidLong();
        SimpleCommandExceptionType ReaderExpectedLong();
        DynamicCommandExceptionType ReaderInvalidDouble();
        SimpleCommandExceptionType ReaderExpectedDouble();
        DynamicCommandExceptionType ReaderInvalidFloat();
        SimpleCommandExceptionType ReaderExpectedFloat();
        SimpleCommandExceptionType ReaderExpectedBool();
        DynamicCommandExceptionType ReaderExpectedSymbol();
        SimpleCommandExceptionType DispatcherUnknownCommand();
        SimpleCommandExceptionType DispatcherUnknownArgument();
        SimpleCommandExceptionType DispatcherExpectedArgumentSeparator();
        DynamicCommandExceptionType DispatcherParseException();
    }

    public sealed class BuiltInExceptions : IBuiltInExceptionProvider
    {
        private static readonly Dynamic2CommandExceptionType s_doubleTooSmall =
            new Dynamic2CommandExceptionType((found, min) => new LiteralMessage($"Double must not be less than {min}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_doubleTooBig =
            new Dynamic2CommandExceptionType((found, max) => new LiteralMessage($"Double must not be more than {max}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_floatTooSmall =
            new Dynamic2CommandExceptionType((found, min) => new LiteralMessage($"Float must not be less than {min}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_floatTooBig =
            new Dynamic2CommandExceptionType((found, max) => new LiteralMessage($"Float must not be more than {max}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_integerTooSmall =
            new Dynamic2CommandExceptionType((found, min) => new LiteralMessage($"Integer must not be less than {min}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_integerTooBig =
            new Dynamic2CommandExceptionType((found, max) => new LiteralMessage($"Integer must not be more than {max}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_longTooSmall =
            new Dynamic2CommandExceptionType((found, min) => new LiteralMessage($"Long must not be less than {min}, found {found}"));
        private static readonly Dynamic2CommandExceptionType s_longTooBig =
            new Dynamic2CommandExceptionType((found, max) => new LiteralMessage($"Long must not be more than {max}, found {found}"));
        private static readonly DynamicCommandExceptionType s_literalIncorrect =
            new DynamicCommandExceptionType(expected => new LiteralMessage($"Expected literal {expected}"));
        private static readonly SimpleCommandExceptionType s_readerExpectedStartOfQuote =
            new SimpleCommandExceptionType("Expected quote to start a string");
        private static readonly SimpleCommandExceptionType s_readerExpectedEndOfQuote =
            new SimpleCommandExceptionType("Unclosed quoted string");
        private static readonly DynamicCommandExceptionType s_readerInvalidEscape =
            new DynamicCommandExceptionType(c => new LiteralMessage($"Invalid escape sequence '{c}' in quoted string"));
        private static readonly DynamicCommandExceptionType s_readerInvalidBool =
            new DynamicCommandExceptionType(v => new LiteralMessage($"Invalid bool, expected true or false but found '{v}'"));
        private static readonly DynamicCommandExceptionType s_readerInvalidInt =
            new DynamicCommandExceptionType(v => new LiteralMessage($"Invalid integer '{v}'"));
        private static readonly SimpleCommandExceptionType s_readerExpectedInt =
            new SimpleCommandExceptionType("Expected integer");
        private static readonly DynamicCommandExceptionType s_readerInvalidLong =
            new DynamicCommandExceptionType(v => new LiteralMessage($"Invalid long '{v}'"));
        private static readonly SimpleCommandExceptionType s_readerExpectedLong =
            new SimpleCommandExceptionType("Expected long");
        private static readonly DynamicCommandExceptionType s_readerInvalidDouble =
            new DynamicCommandExceptionType(v => new LiteralMessage($"Invalid double '{v}'"));
        private static readonly SimpleCommandExceptionType s_readerExpectedDouble =
            new SimpleCommandExceptionType("Expected double");
        private static readonly DynamicCommandExceptionType s_readerInvalidFloat =
            new DynamicCommandExceptionType(v => new LiteralMessage($"Invalid float '{v}'"));
        private static readonly SimpleCommandExceptionType s_readerExpectedFloat =
            new SimpleCommandExceptionType("Expected float");
        private static readonly SimpleCommandExceptionType s_readerExpectedBool =
            new SimpleCommandExceptionType("Expected bool");
        private static readonly DynamicCommandExceptionType s_readerExpectedSymbol =
            new DynamicCommandExceptionType(symbol => new LiteralMessage($"Expected '{symbol}'"));
        private static readonly SimpleCommandExceptionType s_dispatcherUnknownCommand =
            new SimpleCommandExceptionType("Unknown or incomplete command, see below for error");
        private static readonly SimpleCommandExceptionType s_dispatcherUnknownArgument =
            new SimpleCommandExceptionType("Incorrect argument for command");
        private static readonly SimpleCommandExceptionType s_dispatcherExpectedArgumentSeparator =
            new SimpleCommandExceptionType("Expected whitespace to end one argument, but found trailing data");
        private static readonly DynamicCommandExceptionType s_dispatcherParseException =
            new DynamicCommandExceptionType(msg => new LiteralMessage($"Could not parse command: {msg}"));

        public Dynamic2CommandExceptionType DoubleTooLow() => s_doubleTooSmall;
        public Dynamic2CommandExceptionType DoubleTooHigh() => s_doubleTooBig;
        public Dynamic2CommandExceptionType FloatTooLow() => s_floatTooSmall;
        public Dynamic2CommandExceptionType FloatTooHigh() => s_floatTooBig;
        public Dynamic2CommandExceptionType IntegerTooLow() => s_integerTooSmall;
        public Dynamic2CommandExceptionType IntegerTooHigh() => s_integerTooBig;
        public Dynamic2CommandExceptionType LongTooLow() => s_longTooSmall;
        public Dynamic2CommandExceptionType LongTooHigh() => s_longTooBig;
        public DynamicCommandExceptionType LiteralIncorrect() => s_literalIncorrect;
        public SimpleCommandExceptionType ReaderExpectedStartOfQuote() => s_readerExpectedStartOfQuote;
        public SimpleCommandExceptionType ReaderExpectedEndOfQuote() => s_readerExpectedEndOfQuote;
        public DynamicCommandExceptionType ReaderInvalidEscape() => s_readerInvalidEscape;
        public DynamicCommandExceptionType ReaderInvalidBool() => s_readerInvalidBool;
        public DynamicCommandExceptionType ReaderInvalidInt() => s_readerInvalidInt;
        public SimpleCommandExceptionType ReaderExpectedInt() => s_readerExpectedInt;
        public DynamicCommandExceptionType ReaderInvalidLong() => s_readerInvalidLong;
        public SimpleCommandExceptionType ReaderExpectedLong() => s_readerExpectedLong;
        public DynamicCommandExceptionType ReaderInvalidDouble() => s_readerInvalidDouble;
        public SimpleCommandExceptionType ReaderExpectedDouble() => s_readerExpectedDouble;
        public DynamicCommandExceptionType ReaderInvalidFloat() => s_readerInvalidFloat;
        public SimpleCommandExceptionType ReaderExpectedFloat() => s_readerExpectedFloat;
        public SimpleCommandExceptionType ReaderExpectedBool() => s_readerExpectedBool;
        public DynamicCommandExceptionType ReaderExpectedSymbol() => s_readerExpectedSymbol;
        public SimpleCommandExceptionType DispatcherUnknownCommand() => s_dispatcherUnknownCommand;
        public SimpleCommandExceptionType DispatcherUnknownArgument() => s_dispatcherUnknownArgument;
        public SimpleCommandExceptionType DispatcherExpectedArgumentSeparator() => s_dispatcherExpectedArgumentSeparator;
        public DynamicCommandExceptionType DispatcherParseException() => s_dispatcherParseException;
    }

    /// <summary>
    /// Ngoại lệ cú pháp chuẩn Mojang Brigadier 1.3.11 (<c>CommandSyntaxException</c>).
    /// </summary>
    public class CommandSyntaxException : Exception
    {
        public const int ContextAmount = 10;
        public static IBuiltInExceptionProvider BuiltInExceptions { get; set; } = new BuiltInExceptions();

        public ICommandExceptionType Type { get; }
        public IMessage RawMessage { get; }
        public string Input { get; }
        public int Cursor { get; }

        public CommandSyntaxException(ICommandExceptionType type, IMessage message)
            : base(message?.GetString())
        {
            Type = type;
            RawMessage = message;
            Input = null;
            Cursor = -1;
        }

        public CommandSyntaxException(ICommandExceptionType type, IMessage message, string input, int cursor)
            : base(FormatMessage(message?.GetString(), input, cursor))
        {
            Type = type;
            RawMessage = message;
            Input = input;
            Cursor = cursor;
        }

        public static CommandSyntaxException Create(IImmutableStringReader reader, string message) =>
            new SimpleCommandExceptionType(message).CreateWithContext(reader);

        public string GetContext()
        {
            if (Input == null || Cursor < 0)
                return null;

            int cursor = Math.Min(Input.Length, Cursor);
            int start = Math.Max(0, cursor - ContextAmount);
            string prefix = start > 0 ? "..." : string.Empty;
            return prefix + Input.Substring(start, cursor - start) + "<--[HERE]";
        }

        private static string FormatMessage(string message, string input, int cursor)
        {
            if (input == null || cursor < 0)
                return message;

            int safe = Math.Min(input.Length, cursor);
            int start = Math.Max(0, safe - ContextAmount);
            string prefix = start > 0 ? "..." : string.Empty;
            return $"{message} at position {safe}: {prefix}{input.Substring(start, safe - start)}<--[HERE]";
        }
    }

    /// <summary>
    /// Ngoại lệ nghiệp vụ/gameplay khi thực thi lệnh (ví dụ không tìm thấy thực thể hoặc ngoài phạm vi).
    /// </summary>
    public class CommandException : CommandSyntaxException
    {
        public CommandException(string message)
            : base(new SimpleCommandExceptionType(message), new LiteralMessage(message))
        {
        }
    }
}
