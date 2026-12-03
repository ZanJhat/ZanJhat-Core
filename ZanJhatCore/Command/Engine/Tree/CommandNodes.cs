// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ZanJhat.Core
{
    /// <summary>
    /// Nút cơ sở trong đồ thị lệnh Mojang Brigadier 1.3.11 (<c>CommandNode&lt;S&gt;</c>).
    /// </summary>
    public abstract class CommandNode<TSource> : IComparable<CommandNode<TSource>>
    {
        private readonly Dictionary<string, CommandNode<TSource>> m_children =
            new Dictionary<string, CommandNode<TSource>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, LiteralCommandNode<TSource>> m_literals =
            new Dictionary<string, LiteralCommandNode<TSource>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CommandNode<TSource>> m_arguments =
            new Dictionary<string, CommandNode<TSource>>(StringComparer.OrdinalIgnoreCase);

        public Predicate<TSource> Requirement { get; }
        public CommandNode<TSource> Redirect { get; }
        public RedirectModifier<TSource> RedirectModifier { get; }
        public bool IsFork { get; }
        public CommandDelegate<TSource> Command { get; private set; }

        /// <summary>
        /// Mô tả ngắn tùy chọn của nút lệnh để hiển thị trong <c>/help</c> và tooltip gợi ý.
        /// </summary>
        public string Description { get; set; }

        public abstract string Name { get; }
        public abstract string UsageText { get; }
        public abstract IEnumerable<string> Examples { get; }
        protected abstract string SortedKey { get; }

        public ICollection<CommandNode<TSource>> Children => m_children.Values;

        protected CommandNode(
            CommandDelegate<TSource> command,
            Predicate<TSource> requirement,
            CommandNode<TSource> redirect,
            RedirectModifier<TSource> modifier,
            bool forks,
            string description = null)
        {
            Command = command;
            Requirement = requirement ?? (_ => true);
            Redirect = redirect;
            RedirectModifier = modifier;
            IsFork = forks;
            Description = description;
        }

        public CommandNode<TSource> GetChild(string name) =>
            m_children.TryGetValue(name, out CommandNode<TSource> node) ? node : null;

        public bool CanUse(TSource source) => Requirement(source);

        public void AddChild(CommandNode<TSource> node)
        {
            if (node is RootCommandNode<TSource>)
                throw new InvalidOperationException("Cannot add a RootCommandNode as a child to any other CommandNode.");

            if (m_children.TryGetValue(node.Name, out CommandNode<TSource> child))
            {
                if (node.Command != null)
                    child.Command = node.Command;
                if (!string.IsNullOrEmpty(node.Description))
                    child.Description = node.Description;

                foreach (CommandNode<TSource> grandChild in node.Children)
                {
                    child.AddChild(grandChild);
                }
            }
            else
            {
                m_children[node.Name] = node;
                if (node is LiteralCommandNode<TSource> lit)
                    m_literals[lit.Name] = lit;
                else
                    m_arguments[node.Name] = node;
            }
        }

        public void FindAmbiguities(AmbiguityConsumer<TSource> consumer)
        {
            HashSet<string> matches = new HashSet<string>();
            foreach (CommandNode<TSource> child in m_children.Values)
            {
                foreach (CommandNode<TSource> sibling in m_children.Values)
                {
                    if (ReferenceEquals(child, sibling))
                        continue;

                    foreach (string input in child.Examples)
                    {
                        if (sibling.IsValidInput(input))
                            matches.Add(input);
                    }

                    if (matches.Count > 0)
                    {
                        consumer(this, child, sibling, matches.ToArray());
                        matches.Clear();
                    }
                }

                child.FindAmbiguities(consumer);
            }
        }

        public IEnumerable<CommandNode<TSource>> GetRelevantNodes(BrigadierStringReader input) =>
            GetRelevantNodes(input, default, checkRequirement: false);

        public IEnumerable<CommandNode<TSource>> GetRelevantNodes(BrigadierStringReader input, TSource source) =>
            GetRelevantNodes(input, source, checkRequirement: true);

        private IEnumerable<CommandNode<TSource>> GetRelevantNodes(BrigadierStringReader input, TSource source, bool checkRequirement)
        {
            if (m_literals.Count > 0)
            {
                int cursor = input.Cursor;
                while (input.CanRead() && input.Peek() != ' ')
                    input.Skip();

                string text = input.Source.Substring(cursor, input.Cursor - cursor);
                input.Cursor = cursor;

                if (m_literals.TryGetValue(text, out LiteralCommandNode<TSource> literal))
                {
                    // Chỉ fallback sang nhánh Argument khi literal khớp nhưng không đủ quyền Requirement (fix Issue #87 an toàn)
                    if (!checkRequirement || literal.CanUse(source))
                        return new CommandNode<TSource>[] { literal };

                    return m_arguments.Values;
                }

                return m_arguments.Values;
            }

            return m_arguments.Values;
        }

        public int CompareTo(CommandNode<TSource> other)
        {
            if (other == null) return 1;
            bool thisLit = this is LiteralCommandNode<TSource>;
            bool otherLit = other is LiteralCommandNode<TSource>;
            if (thisLit == otherLit)
                return string.Compare(SortedKey, other.SortedKey, StringComparison.OrdinalIgnoreCase);
            return otherLit ? 1 : -1;
        }

        public abstract bool IsValidInput(string input);
        public abstract void Parse(BrigadierStringReader reader, CommandContextBuilder<TSource> contextBuilder);
        public abstract Task<Suggestions> ListSuggestions(CommandContext<TSource> context, SuggestionsBuilder builder);
    }

    public sealed class RootCommandNode<TSource> : CommandNode<TSource>
    {
        public override string Name => string.Empty;
        public override string UsageText => string.Empty;
        public override IEnumerable<string> Examples => Array.Empty<string>();
        protected override string SortedKey => string.Empty;

        public RootCommandNode()
            : base(null, _ => true, null, null, false) { }

        public override bool IsValidInput(string input) => false;
        public override void Parse(BrigadierStringReader reader, CommandContextBuilder<TSource> contextBuilder) { }
        public override Task<Suggestions> ListSuggestions(CommandContext<TSource> context, SuggestionsBuilder builder) => Suggestions.EmptyTask();
    }

    public sealed class LiteralCommandNode<TSource> : CommandNode<TSource>
    {
        public string Literal { get; }
        public string LiteralLowerCase { get; }

        public override string Name => Literal;
        public override string UsageText => Literal;
        public override IEnumerable<string> Examples => new[] { Literal };
        protected override string SortedKey => Literal;

        public LiteralCommandNode(
            string literal,
            CommandDelegate<TSource> command,
            Predicate<TSource> requirement,
            CommandNode<TSource> redirect,
            RedirectModifier<TSource> modifier,
            bool forks,
            string description = null)
            : base(command, requirement, redirect, modifier, forks, description)
        {
            Literal = literal;
            LiteralLowerCase = literal.ToLowerInvariant();
        }

        public override void Parse(BrigadierStringReader reader, CommandContextBuilder<TSource> contextBuilder)
        {
            int start = reader.Cursor;
            int end = ParseLiteral(reader);
            if (end > -1)
            {
                contextBuilder.WithNode(this, StringRange.Between(start, end));
                return;
            }

            throw CommandSyntaxException.BuiltInExceptions.LiteralIncorrect().CreateWithContext(reader, Literal);
        }

        private int ParseLiteral(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            if (reader.CanRead(Literal.Length))
            {
                int end = start + Literal.Length;
                if (string.Equals(reader.Source.Substring(start, Literal.Length), Literal, StringComparison.OrdinalIgnoreCase))
                {
                    reader.Cursor = end;
                    if (!reader.CanRead() || char.IsWhiteSpace(reader.Peek()))
                        return end;

                    reader.Cursor = start;
                }
            }
            return -1;
        }

        public override Task<Suggestions> ListSuggestions(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            if (LiteralLowerCase.StartsWith(builder.RemainingLowerCase, StringComparison.Ordinal))
            {
                return builder.Suggest(Literal, Description).BuildFuture();
            }
            return Suggestions.EmptyTask();
        }

        public override bool IsValidInput(string input) => ParseLiteral(new BrigadierStringReader(input)) > -1;
    }

    public sealed class ArgumentCommandNode<TSource, T> : CommandNode<TSource>
    {
        public string ArgumentName { get; }
        public IArgumentType<T> Type { get; }
        public SuggestionProvider<TSource> CustomSuggestions { get; }

        public override string Name => ArgumentName;
        public override string UsageText => $"<{ArgumentName}>";
        public override IEnumerable<string> Examples => Type.Examples;
        protected override string SortedKey => ArgumentName;

        public ArgumentCommandNode(
            string name,
            IArgumentType<T> type,
            CommandDelegate<TSource> command,
            Predicate<TSource> requirement,
            CommandNode<TSource> redirect,
            RedirectModifier<TSource> modifier,
            bool forks,
            SuggestionProvider<TSource> customSuggestions,
            string description = null)
            : base(command, requirement, redirect, modifier, forks, description)
        {
            ArgumentName = name;
            Type = type;
            CustomSuggestions = customSuggestions;
        }

        public override void Parse(BrigadierStringReader reader, CommandContextBuilder<TSource> contextBuilder)
        {
            int start = reader.Cursor;
            T result = Type.Parse(reader, contextBuilder.Source);
            ParsedArgument<TSource, T> parsed = new ParsedArgument<TSource, T>(start, reader.Cursor, result);
            contextBuilder.WithArgument(ArgumentName, result);
            contextBuilder.WithNode(this, parsed.Range);
        }

        public override Task<Suggestions> ListSuggestions(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            if (CustomSuggestions == null)
            {
                return Type.ListSuggestions(context, builder);
            }
            return CustomSuggestions(context, builder);
        }

        public override bool IsValidInput(string input)
        {
            try
            {
                BrigadierStringReader reader = new BrigadierStringReader(input);
                Type.Parse(reader);
                return !reader.CanRead() || char.IsWhiteSpace(reader.Peek());
            }
            catch (CommandSyntaxException)
            {
                return false;
            }
        }
    }
}
