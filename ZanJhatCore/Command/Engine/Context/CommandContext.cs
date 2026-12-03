// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
// Đã bổ sung HasArgument và GetArgumentOrDefault (Issue #110).
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Khoảng chỉ số [Start, End] trên chuỗi dòng lệnh (<c>StringRange</c>).
    /// </summary>
    public readonly struct StringRange : IEquatable<StringRange>
    {
        public int Start { get; }
        public int End { get; }
        public int Length => End - Start;
        public bool IsEmpty => Start == End;

        public StringRange(int start, int end)
        {
            Start = start;
            End = end;
        }

        public static StringRange At(int pos) => new StringRange(pos, pos);
        public static StringRange Between(int start, int end) => new StringRange(start, end);
        public static StringRange Encompassing(StringRange a, StringRange b) =>
            new StringRange(Math.Min(a.Start, b.Start), Math.Max(a.End, b.End));

        public string Get(IImmutableStringReader reader) => reader.Source.Substring(Start, End - Start);
        public string Get(string input) => input.Substring(Start, End - Start);

        public bool Equals(StringRange other) => Start == other.Start && End == other.End;
        public override bool Equals(object obj) => obj is StringRange other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Start, End);
        public override string ToString() => $"StringRange(start={Start}, end={End})";
    }

    public sealed class ParsedArgument<TSource, T>
    {
        public StringRange Range { get; }
        public T Result { get; }

        public ParsedArgument(int start, int end, T result)
        {
            Range = StringRange.Between(start, end);
            Result = result;
        }
    }

    public sealed class ParsedCommandNode<TSource>
    {
        public CommandNode<TSource> Node { get; }
        public StringRange Range { get; }

        public ParsedCommandNode(CommandNode<TSource> node, StringRange range)
        {
            Node = node;
            Range = range;
        }
    }

    public sealed class SuggestionContext<TSource>
    {
        public CommandContextBuilder<TSource> Context { get; }
        public CommandNode<TSource> Parent { get; }
        public int StartPos { get; }

        public SuggestionContext(CommandNode<TSource> parent, int startPos)
            : this(null, parent, startPos)
        {
        }

        public SuggestionContext(CommandContextBuilder<TSource> context, CommandNode<TSource> parent, int startPos)
        {
            Context = context;
            Parent = parent;
            StartPos = startPos;
        }
    }

    /// <summary>
    /// Ngữ cảnh thực thi của một nhánh lệnh trong Mojang Brigadier 1.3.11 (<c>CommandContext&lt;S&gt;</c>).
    /// </summary>
    public sealed class CommandContext<TSource>
    {
        public TSource Source { get; }
        public string Input { get; }
        public CommandDelegate<TSource> Command { get; }
        public IReadOnlyDictionary<string, object> Arguments { get; }
        public CommandNode<TSource> RootNode { get; }
        public IReadOnlyList<ParsedCommandNode<TSource>> Nodes { get; }
        public StringRange Range { get; }
        public CommandContext<TSource> Child { get; }
        public RedirectModifier<TSource> RedirectModifier { get; }
        public bool IsForked { get; }

        public bool HasNodes => Nodes.Count > 0;

        public CommandContext(
            TSource source,
            string input,
            IReadOnlyDictionary<string, object> arguments,
            CommandDelegate<TSource> command,
            CommandNode<TSource> rootNode,
            IReadOnlyList<ParsedCommandNode<TSource>> nodes,
            StringRange range,
            CommandContext<TSource> child,
            RedirectModifier<TSource> redirectModifier,
            bool isForked)
        {
            Source = source;
            Input = input;
            Arguments = arguments;
            Command = command;
            RootNode = rootNode;
            Nodes = nodes;
            Range = range;
            Child = child;
            RedirectModifier = redirectModifier;
            IsForked = isForked;
        }

        public CommandContext<TSource> CopyFor(TSource source)
        {
            if (EqualityComparer<TSource>.Default.Equals(Source, source))
                return this;

            return new CommandContext<TSource>(
                source, Input, Arguments, Command, RootNode, Nodes, Range, Child, RedirectModifier, IsForked);
        }

        public CommandContext<TSource> GetLastChild()
        {
            CommandContext<TSource> result = this;
            while (result.Child != null)
                result = result.Child;
            return result;
        }

        public bool HasArgument(string name) => Arguments.ContainsKey(name);

        public T GetArgument<T>(string name)
        {
            if (!Arguments.TryGetValue(name, out object val))
                throw new ArgumentException($"No such argument '{name}' exists on this command.");

            if (val is T typed)
                return typed;

            throw new ArgumentException($"Argument '{name}' is defined as {val?.GetType().Name ?? "null"}, not {typeof(T).Name}.");
        }

        public T GetArgumentOrDefault<T>(string name, T defaultValue = default)
        {
            if (Arguments.TryGetValue(name, out object val) && val is T typed)
                return typed;
            return defaultValue;
        }
    }

    /// <summary>
    /// Bộ dựng ngữ cảnh trong quá trình phân tích cú pháp (<c>CommandContextBuilder&lt;S&gt;</c>).
    /// </summary>
    public sealed class CommandContextBuilder<TSource>
    {
        private readonly Dictionary<string, object> m_arguments = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ParsedCommandNode<TSource>> m_nodes = new List<ParsedCommandNode<TSource>>();

        public CommandDispatcher<TSource> Dispatcher { get; }
        public TSource Source { get; private set; }
        public CommandNode<TSource> RootNode { get; }
        public CommandDelegate<TSource> Command { get; private set; }
        public CommandContextBuilder<TSource> Child { get; private set; }
        public StringRange Range { get; private set; }
        public RedirectModifier<TSource> RedirectModifier { get; private set; }
        public bool IsForked { get; private set; }

        public IReadOnlyList<ParsedCommandNode<TSource>> Nodes => m_nodes;
        public IReadOnlyDictionary<string, object> Arguments => m_arguments;

        public CommandContextBuilder(CommandDispatcher<TSource> dispatcher, TSource source, CommandNode<TSource> rootNode, int start)
        {
            Dispatcher = dispatcher;
            Source = source;
            RootNode = rootNode;
            Range = StringRange.At(start);
        }

        public CommandContextBuilder<TSource> WithSource(TSource source)
        {
            Source = source;
            return this;
        }

        public CommandContextBuilder<TSource> WithArgument(string name, object value)
        {
            m_arguments[name] = value;
            return this;
        }

        public CommandContextBuilder<TSource> WithCommand(CommandDelegate<TSource> command)
        {
            Command = command;
            return this;
        }

        public CommandContextBuilder<TSource> WithNode(CommandNode<TSource> node, StringRange range)
        {
            m_nodes.Add(new ParsedCommandNode<TSource>(node, range));
            Range = StringRange.Encompassing(Range, range);
            RedirectModifier = node.RedirectModifier;
            IsForked = node.IsFork;
            return this;
        }

        public CommandContextBuilder<TSource> WithChild(CommandContextBuilder<TSource> child)
        {
            Child = child;
            return this;
        }

        public CommandContextBuilder<TSource> Copy()
        {
            CommandContextBuilder<TSource> copy = new CommandContextBuilder<TSource>(Dispatcher, Source, RootNode, Range.Start)
            {
                Command = Command,
                Child = Child,
                Range = Range,
                RedirectModifier = RedirectModifier,
                IsForked = IsForked
            };
            foreach (KeyValuePair<string, object> kv in m_arguments) copy.m_arguments[kv.Key] = kv.Value;
            copy.m_nodes.AddRange(m_nodes);
            return copy;
        }

        public CommandContextBuilder<TSource> GetLastChild()
        {
            CommandContextBuilder<TSource> result = this;
            while (result.Child != null)
                result = result.Child;
            return result;
        }

        public CommandContext<TSource> Build(string input)
        {
            return new CommandContext<TSource>(
                Source,
                input,
                new Dictionary<string, object>(m_arguments, StringComparer.OrdinalIgnoreCase),
                Command,
                RootNode,
                m_nodes.ToArray(),
                Range,
                Child?.Build(input),
                RedirectModifier,
                IsForked);
        }

        public SuggestionContext<TSource> FindSuggestionContext(int cursor)
        {
            if (Range.Start <= cursor)
            {
                if (Range.End < cursor)
                {
                    if (Child != null)
                        return Child.FindSuggestionContext(cursor);

                    if (m_nodes.Count > 0)
                    {
                        ParsedCommandNode<TSource> last = m_nodes[m_nodes.Count - 1];
                        return new SuggestionContext<TSource>(this, last.Node, last.Range.End + 1);
                    }
                    return new SuggestionContext<TSource>(this, RootNode, Range.Start);
                }

                CommandNode<TSource> prev = RootNode;
                foreach (ParsedCommandNode<TSource> node in m_nodes)
                {
                    StringRange nodeRange = node.Range;
                    if (nodeRange.Start <= cursor && cursor <= nodeRange.End)
                    {
                        return new SuggestionContext<TSource>(this, prev, nodeRange.Start);
                    }
                    prev = node.Node;
                }

                if (prev == null)
                    throw new InvalidOperationException("Can't find node before cursor.");

                return new SuggestionContext<TSource>(this, prev, Range.Start);
            }

            throw new InvalidOperationException("Can't find node before cursor.");
        }
    }

    /// <summary>
    /// Kết quả phân tích cú pháp từ <see cref="CommandDispatcher{TSource}.Parse(string, TSource)" />.
    /// </summary>
    public sealed class ParseResults<TSource>
    {
        public CommandContextBuilder<TSource> Context { get; }
        public IImmutableStringReader Reader { get; }
        public IReadOnlyDictionary<CommandNode<TSource>, CommandSyntaxException> Exceptions { get; }

        public ParseResults(
            CommandContextBuilder<TSource> context,
            IImmutableStringReader reader,
            IReadOnlyDictionary<CommandNode<TSource>, CommandSyntaxException> exceptions)
        {
            Context = context;
            Reader = reader;
            Exceptions = exceptions;
        }
    }
}
