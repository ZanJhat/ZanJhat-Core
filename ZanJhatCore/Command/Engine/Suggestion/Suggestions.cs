// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
// Đã khắc phục Issue #154 (đảm bảo tính bắc cầu khi sắp xếp trộn lẫn Suggestion và IntegerSuggestion).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ZanJhat.Core
{
    public delegate Task<Suggestions> SuggestionProvider<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder);

    /// <summary>
    /// Một mục gợi ý tự động hoàn thành của Brigadier (<c>Suggestion</c>).
    /// </summary>
    public class Suggestion : IComparable<Suggestion>
    {
        public StringRange Range { get; }
        public string Text { get; }
        public IMessage Tooltip { get; }

        public Suggestion(StringRange range, string text, IMessage tooltip = null)
        {
            Range = range;
            Text = text ?? string.Empty;
            Tooltip = tooltip;
        }

        public string Apply(string input)
        {
            if (Range.Start == 0 && Range.End == input.Length)
                return Text;

            string prefix = Range.Start > 0 ? input.Substring(0, Math.Min(Range.Start, input.Length)) : string.Empty;
            string suffix = Range.End < input.Length ? input.Substring(Range.End) : string.Empty;
            return prefix + Text + suffix;
        }

        public virtual int CompareTo(Suggestion other)
        {
            if (other == null) return 1;
            if (other is IntegerSuggestion) return 1;
            return string.Compare(Text, other.Text, StringComparison.Ordinal);
        }

        public virtual int CompareToIgnoreCase(Suggestion other)
        {
            if (other == null) return 1;
            if (other is IntegerSuggestion) return 1;
            return string.Compare(Text, other.Text, StringComparison.OrdinalIgnoreCase);
        }

        public Suggestion Expand(string command, StringRange range)
        {
            if (range.Equals(Range))
                return this;

            string prefix = range.Start < Range.Start ? command.Substring(range.Start, Range.Start - range.Start) : string.Empty;
            string suffix = range.End > Range.End ? command.Substring(Range.End, range.End - Range.End) : string.Empty;
            return new Suggestion(range, prefix + Text + suffix, Tooltip);
        }

        public override bool Equals(object obj) =>
            obj is Suggestion other && Range.Equals(other.Range) && Text == other.Text && Equals(Tooltip?.GetString(), other.Tooltip?.GetString());

        public override int GetHashCode() => HashCode.Combine(Range, Text, Tooltip?.GetString());
        public override string ToString() => $"Suggestion(range={Range}, text='{Text}')";
    }

    /// <summary>
    /// Gợi ý số nguyên (<c>IntegerSuggestion</c>), đảm bảo thứ tự bắc cầu ổn định (fix Issue #154).
    /// </summary>
    public sealed class IntegerSuggestion : Suggestion
    {
        public int Value { get; }

        public IntegerSuggestion(StringRange range, int value, IMessage tooltip = null)
            : base(range, value.ToString(), tooltip)
        {
            Value = value;
        }

        public override int CompareTo(Suggestion other)
        {
            if (other is IntegerSuggestion otherInt)
                return Value.CompareTo(otherInt.Value);
            return -1; // Luôn xếp số nguyên trước chuỗi để giữ tính bắc cầu tuyệt đối
        }

        public override int CompareToIgnoreCase(Suggestion other) => CompareTo(other);
    }

    /// <summary>
    /// Tập hợp kết quả gợi ý (<c>Suggestions</c>).
    /// </summary>
    public sealed class Suggestions
    {
        public static readonly Suggestions Empty = new Suggestions(StringRange.At(0), Array.Empty<Suggestion>());

        public StringRange Range { get; }
        public IReadOnlyList<Suggestion> List { get; }
        public bool IsEmpty => List.Count == 0;

        public Suggestions(StringRange range, IReadOnlyList<Suggestion> suggestions)
        {
            Range = range;
            List = suggestions ?? Array.Empty<Suggestion>();
        }

        public static Task<Suggestions> EmptyTask() => Task.FromResult(Empty);

        public static Suggestions Merge(string command, IEnumerable<Suggestions> input)
        {
            List<Suggestions> list = input?.Where(s => s != null && !s.IsEmpty).ToList();
            if (list == null || list.Count == 0)
                return Empty;
            if (list.Count == 1)
                return list[0];

            HashSet<Suggestion> texts = new HashSet<Suggestion>();
            foreach (Suggestions s in list)
            {
                foreach (Suggestion item in s.List)
                    texts.Add(item);
            }
            return Create(command, texts);
        }

        public static Suggestions Create(string command, IEnumerable<Suggestion> suggestions)
        {
            List<Suggestion> raw = suggestions?.ToList();
            if (raw == null || raw.Count == 0)
                return Empty;

            int start = int.MaxValue;
            int end = int.MinValue;
            foreach (Suggestion s in raw)
            {
                start = Math.Min(s.Range.Start, start);
                end = Math.Max(s.Range.End, end);
            }

            StringRange range = new StringRange(start, end);
            HashSet<Suggestion> expanded = new HashSet<Suggestion>();
            foreach (Suggestion s in raw)
                expanded.Add(s.Expand(command, range));

            List<Suggestion> sorted = expanded.ToList();
            sorted.Sort((a, b) =>
            {
                bool aInt = a is IntegerSuggestion;
                bool bInt = b is IntegerSuggestion;
                if (aInt && bInt) return ((IntegerSuggestion)a).Value.CompareTo(((IntegerSuggestion)b).Value);
                if (aInt != bInt) return aInt ? -1 : 1;
                return string.Compare(a.Text, b.Text, StringComparison.OrdinalIgnoreCase);
            });
            return new Suggestions(range, sorted);
        }
    }

    /// <summary>
    /// Bộ dựng danh sách gợi ý (<c>SuggestionsBuilder</c>).
    /// </summary>
    public sealed class SuggestionsBuilder
    {
        private readonly List<Suggestion> m_result = new List<Suggestion>();

        public string Input { get; }
        public int Start { get; }
        public string Remaining { get; }
        public string RemainingLowerCase { get; }

        public SuggestionsBuilder(string input, int start)
        {
            Input = input ?? string.Empty;
            Start = Math.Max(0, Math.Min(start, Input.Length));
            Remaining = Input.Substring(Start);
            RemainingLowerCase = Remaining.ToLowerInvariant();
        }

        public Suggestions Build() => Suggestions.Create(Input, m_result);

        public Task<Suggestions> BuildFuture() => Task.FromResult(Build());

        public SuggestionsBuilder Suggest(string text, IMessage tooltip = null)
        {
            if (text == null || text == Remaining)
                return this;
            m_result.Add(new Suggestion(StringRange.Between(Start, Input.Length), text, tooltip));
            return this;
        }

        public SuggestionsBuilder Suggest(string text, string tooltip) =>
            Suggest(text, string.IsNullOrEmpty(tooltip) ? null : new LiteralMessage(tooltip));

        public SuggestionsBuilder Suggest(int value, IMessage tooltip = null)
        {
            m_result.Add(new IntegerSuggestion(StringRange.Between(Start, Input.Length), value, tooltip));
            return this;
        }

        public SuggestionsBuilder Add(SuggestionsBuilder other)
        {
            if (other != null)
                m_result.AddRange(other.m_result);
            return this;
        }

        public SuggestionsBuilder CreateOffset(int start) => new SuggestionsBuilder(Input, start);
        public SuggestionsBuilder Restart() => CreateOffset(Start);
    }
}
