// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ZanJhat.Core
{
    /// <summary>
    /// Hợp đồng kiểu tham số của Mojang Brigadier 1.3.11 (<c>ArgumentType&lt;T&gt;</c>),
    /// hỗ trợ cả <see cref="Parse(BrigadierStringReader)" /> và <see cref="Parse(BrigadierStringReader, object)" /> theo ngữ cảnh.
    /// </summary>
    public interface IArgumentType<out T>
    {
        T Parse(BrigadierStringReader reader);
        T Parse(BrigadierStringReader reader, object source);
        Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder);
        IEnumerable<string> Examples { get; }
    }

    public abstract class ArgumentTypeBase<T> : IArgumentType<T>
    {
        public abstract T Parse(BrigadierStringReader reader);
        public virtual T Parse(BrigadierStringReader reader, object source) => Parse(reader);
        public virtual Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder) => Suggestions.EmptyTask();
        public virtual IEnumerable<string> Examples => Array.Empty<string>();
    }

    public sealed class BoolArgumentType : ArgumentTypeBase<bool>
    {
        private static readonly string[] s_examples = { "true", "false" };
        public static BoolArgumentType Bool() => new BoolArgumentType();
        public static bool GetBool<TSource>(CommandContext<TSource> context, string name) => context.GetArgument<bool>(name);
        public override IEnumerable<string> Examples => s_examples;

        public override bool Parse(BrigadierStringReader reader) => reader.ReadBoolean();

        public override Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            if ("true".StartsWith(builder.RemainingLowerCase, StringComparison.Ordinal))
                builder.Suggest("true");
            if ("false".StartsWith(builder.RemainingLowerCase, StringComparison.Ordinal))
                builder.Suggest("false");
            return builder.BuildFuture();
        }
    }

    public sealed class IntegerArgumentType : ArgumentTypeBase<int>
    {
        private static readonly string[] s_examples = { "0", "123", "-123" };
        public int Minimum { get; }
        public int Maximum { get; }
        public override IEnumerable<string> Examples => s_examples;

        private IntegerArgumentType(int min, int max) { Minimum = min; Maximum = max; }

        public static IntegerArgumentType Integer(int min = int.MinValue, int max = int.MaxValue) => new IntegerArgumentType(min, max);
        public static int GetInteger<TSource>(CommandContext<TSource> context, string name) => context.GetArgument<int>(name);

        public override int Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            int result = reader.ReadInt();
            if (result < Minimum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.IntegerTooLow().CreateWithContext(reader, result, Minimum);
            }
            if (result > Maximum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.IntegerTooHigh().CreateWithContext(reader, result, Maximum);
            }
            return result;
        }
    }

    public sealed class LongArgumentType : ArgumentTypeBase<long>
    {
        private static readonly string[] s_examples = { "0", "123", "-123" };
        public long Minimum { get; }
        public long Maximum { get; }
        public override IEnumerable<string> Examples => s_examples;

        private LongArgumentType(long min, long max) { Minimum = min; Maximum = max; }

        public static LongArgumentType LongArg(long min = long.MinValue, long max = long.MaxValue) => new LongArgumentType(min, max);
        public static long GetLong<TSource>(CommandContext<TSource> context, string name) => context.GetArgument<long>(name);

        public override long Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            long result = reader.ReadLong();
            if (result < Minimum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.LongTooLow().CreateWithContext(reader, result, Minimum);
            }
            if (result > Maximum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.LongTooHigh().CreateWithContext(reader, result, Maximum);
            }
            return result;
        }
    }

    public sealed class FloatArgumentType : ArgumentTypeBase<float>
    {
        private static readonly string[] s_examples = { "0", "1.2", "-0.5" };
        public float Minimum { get; }
        public float Maximum { get; }
        public override IEnumerable<string> Examples => s_examples;

        private FloatArgumentType(float min, float max) { Minimum = min; Maximum = max; }

        public static FloatArgumentType FloatArg(float min = float.MinValue, float max = float.MaxValue) => new FloatArgumentType(min, max);
        public static float GetFloat<TSource>(CommandContext<TSource> context, string name) => context.GetArgument<float>(name);

        public override float Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            float result = reader.ReadFloat();
            if (result < Minimum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.FloatTooLow().CreateWithContext(reader, result, Minimum);
            }
            if (result > Maximum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.FloatTooHigh().CreateWithContext(reader, result, Maximum);
            }
            return result;
        }
    }

    public sealed class DoubleArgumentType : ArgumentTypeBase<double>
    {
        private static readonly string[] s_examples = { "0", "1.2", "-0.5" };
        public double Minimum { get; }
        public double Maximum { get; }
        public override IEnumerable<string> Examples => s_examples;

        private DoubleArgumentType(double min, double max) { Minimum = min; Maximum = max; }

        public static DoubleArgumentType DoubleArg(double min = double.MinValue, double max = double.MaxValue) => new DoubleArgumentType(min, max);
        public static double GetDouble<TSource>(CommandContext<TSource> context, string name) => context.GetArgument<double>(name);

        public override double Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            double result = reader.ReadDouble();
            if (result < Minimum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.DoubleTooLow().CreateWithContext(reader, result, Minimum);
            }
            if (result > Maximum)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.BuiltInExceptions.DoubleTooHigh().CreateWithContext(reader, result, Maximum);
            }
            return result;
        }
    }

    public enum StringType
    {
        SingleWord = 0,
        QuotablePhrase = 1,
        GreedyPhrase = 2
    }

    public sealed class StringArgumentType : ArgumentTypeBase<string>
    {
        public StringType Type { get; }
        public override IEnumerable<string> Examples =>
            Type == StringType.SingleWord ? new[] { "word", "words_with_underscores" } :
            Type == StringType.QuotablePhrase ? new[] { "\"quoted phrase\"", "word" } :
            new[] { "word", "words with spaces" };

        private StringArgumentType(StringType type) => Type = type;

        public static StringArgumentType Word() => new StringArgumentType(StringType.SingleWord);
        public static StringArgumentType String() => new StringArgumentType(StringType.QuotablePhrase);
        public static StringArgumentType GreedyString() => new StringArgumentType(StringType.GreedyPhrase);
        public static string GetString<TSource>(CommandContext<TSource> context, string name) => context.GetArgument<string>(name);

        public override string Parse(BrigadierStringReader reader)
        {
            if (Type == StringType.GreedyPhrase)
            {
                string text = reader.Remaining;
                reader.Cursor = reader.TotalLength;
                return text;
            }
            if (Type == StringType.SingleWord)
                return reader.ReadUnquotedString();

            return reader.ReadString();
        }

        public static string EscapeIfRequired(string input)
        {
            if (string.IsNullOrEmpty(input))
                return "\"\"";

            foreach (char c in input)
            {
                if (!BrigadierStringReader.IsAllowedInUnquotedString(c))
                    return Escape(input);
            }
            return input;
        }

        private static string Escape(string input)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(input.Length + 2);
            sb.Append('"');
            foreach (char c in input)
            {
                if (c == '\\' || c == '"')
                    sb.Append('\\');
                sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }
    }

    /// <summary>
    /// Kiểu tham số Enum tổng quát kèm tự động gợi ý toàn bộ tên giá trị Enum.
    /// </summary>
    public sealed class EnumArgumentType<TEnum> : ArgumentTypeBase<TEnum>
        where TEnum : struct, Enum
    {
        private readonly string[] m_names = Enum.GetNames(typeof(TEnum));
        public override IEnumerable<string> Examples => m_names;

        public static EnumArgumentType<TEnum> Create() => new EnumArgumentType<TEnum>();

        public override TEnum Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            string token = reader.ReadUnquotedString();
            bool isNumeric = token.Length > 0 && (char.IsDigit(token[0]) || token[0] == '-' || token[0] == '+');
            if (!isNumeric && Enum.TryParse<TEnum>(token, ignoreCase: true, out TEnum value) && Enum.IsDefined(typeof(TEnum), value))
                return value;

            reader.Cursor = start;
            throw CommandSyntaxException.Create(reader, $"Invalid {typeof(TEnum).Name} '{token}'. Expected: {string.Join(", ", m_names)}.");
        }

        public override Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            foreach (string name in m_names)
            {
                if (name.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                    builder.Suggest(name, typeof(TEnum).Name);
            }
            return builder.BuildFuture();
        }
    }
}
