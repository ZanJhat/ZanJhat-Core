// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
// Đã khắc phục: Issue #166 (Register trả về nút thực tế trong cây), Issue #99 (kiểm tra CanUse khi gợi ý),
// và Issue #46 (alias Redirect tới lệnh không tham số vẫn thực thi được).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ZanJhat.Core
{
    /// <summary>
    /// Bộ phân tích cú pháp, thực thi và gợi ý lệnh trung tâm tương đương <c>com.mojang.brigadier.CommandDispatcher&lt;S&gt;</c> 1.3.11.
    /// </summary>
    public sealed class CommandDispatcher<TSource>
    {
        public const string ArgumentSeparator = " ";
        public const char ArgumentSeparatorChar = ' ';
        private const string UsageOptionalOpen = "[";
        private const string UsageOptionalClose = "]";
        private const string UsageRequiredOpen = "(";
        private const string UsageRequiredClose = ")";
        private const string UsageOr = "|";

        public RootCommandNode<TSource> Root { get; }
        private ResultConsumer<TSource> m_consumer = (c, s, r) => { };

        public CommandDispatcher(RootCommandNode<TSource> root)
        {
            Root = root ?? new RootCommandNode<TSource>();
        }

        public CommandDispatcher()
            : this(new RootCommandNode<TSource>())
        {
        }

        /// <summary>
        /// Đăng ký một lệnh gốc và trả về đúng nút đang nằm trong cây (fix Issue #166 khi merge vào literal đã tồn tại).
        /// </summary>
        public LiteralCommandNode<TSource> Register(LiteralArgumentBuilder<TSource> command)
        {
            LiteralCommandNode<TSource> build = (LiteralCommandNode<TSource>)command.Build();
            Root.AddChild(build);
            return Root.GetChild(build.Name) as LiteralCommandNode<TSource> ?? build;
        }

        public void SetConsumer(ResultConsumer<TSource> consumer)
        {
            m_consumer = consumer ?? ((c, s, r) => { });
        }

        public int Execute(string input, TSource source) => Execute(new BrigadierStringReader(input), source);

        public int Execute(BrigadierStringReader input, TSource source) => Execute(Parse(input, source));

        public int Execute(ParseResults<TSource> parse)
        {
            if (parse.Reader.CanRead())
            {
                if (parse.Exceptions.Count == 1)
                    throw parse.Exceptions.Values.First();

                if (parse.Context.Range.IsEmpty)
                    throw CommandSyntaxException.BuiltInExceptions.DispatcherUnknownCommand().CreateWithContext(parse.Reader);

                throw CommandSyntaxException.BuiltInExceptions.DispatcherUnknownArgument().CreateWithContext(parse.Reader);
            }

            string command = parse.Reader.Source;
            CommandContext<TSource> original = parse.Context.Build(command);

            ContextChain<TSource> chain = ContextChain<TSource>.TryFlatten(original);
            if (chain == null)
            {
                m_consumer(original, false, 0);
                throw CommandSyntaxException.BuiltInExceptions.DispatcherUnknownCommand().CreateWithContext(parse.Reader);
            }

            return chain.ExecuteAll(original.Source, m_consumer);
        }

        public ParseResults<TSource> Parse(string command, TSource source) => Parse(new BrigadierStringReader(command), source);

        public ParseResults<TSource> Parse(BrigadierStringReader command, TSource source)
        {
            CommandContextBuilder<TSource> context = new CommandContextBuilder<TSource>(this, source, Root, command.Cursor);
            return ParseNodes(Root, command, context);
        }

        private ParseResults<TSource> ParseNodes(
            CommandNode<TSource> node,
            BrigadierStringReader originalReader,
            CommandContextBuilder<TSource> contextSoFar)
        {
            TSource source = contextSoFar.Source;
            Dictionary<CommandNode<TSource>, CommandSyntaxException> errors = null;
            List<ParseResults<TSource>> potentials = null;
            int cursor = originalReader.Cursor;

            foreach (CommandNode<TSource> child in node.GetRelevantNodes(originalReader, source))
            {
                if (!child.CanUse(source))
                    continue;

                CommandContextBuilder<TSource> context = contextSoFar.Copy();
                BrigadierStringReader reader = new BrigadierStringReader(originalReader);

                try
                {
                    child.Parse(reader, context);
                    if (reader.CanRead() && reader.Peek() != ArgumentSeparatorChar)
                    {
                        throw CommandSyntaxException.BuiltInExceptions.DispatcherExpectedArgumentSeparator().CreateWithContext(reader);
                    }
                }
                catch (CommandSyntaxException ex)
                {
                    if (errors == null)
                        errors = new Dictionary<CommandNode<TSource>, CommandSyntaxException>();
                    errors[child] = ex;
                    reader.Cursor = cursor;
                    continue;
                }

                context.WithCommand(child.Command);

                // Hỗ trợ alias Redirect tới lệnh không tham số mà không ghi đè child.Command hay lỗi khoảng trắng thừa (fix Issue #46)
                if (child.Command == null && child.Redirect != null && child.Redirect.Command != null)
                {
                    int savedCursor = reader.Cursor;
                    reader.SkipWhitespace();
                    bool atEnd = !reader.CanRead();
                    reader.Cursor = savedCursor;
                    if (atEnd)
                    {
                        reader.SkipWhitespace();
                        CommandContextBuilder<TSource> redirectLeaf = new CommandContextBuilder<TSource>(this, source, child.Redirect, reader.Cursor);
                        redirectLeaf.WithCommand(child.Redirect.Command);
                        context.WithChild(redirectLeaf);
                        if (potentials == null) potentials = new List<ParseResults<TSource>>(1);
                        potentials.Add(new ParseResults<TSource>(context, reader, new Dictionary<CommandNode<TSource>, CommandSyntaxException>()));
                        continue;
                    }
                }

                if (reader.CanRead(child.Redirect == null ? 2 : 1))
                {
                    reader.Skip();
                    if (child.Redirect != null)
                    {
                        CommandContextBuilder<TSource> childContext = new CommandContextBuilder<TSource>(this, source, child.Redirect, reader.Cursor);
                        ParseResults<TSource> parse = ParseNodes(child.Redirect, reader, childContext);
                        context.WithChild(parse.Context);
                        return new ParseResults<TSource>(context, parse.Reader, parse.Exceptions);
                    }
                    else
                    {
                        ParseResults<TSource> parse = ParseNodes(child, reader, context);
                        if (potentials == null) potentials = new List<ParseResults<TSource>>(1);
                        potentials.Add(parse);
                    }
                }
                else
                {
                    if (potentials == null) potentials = new List<ParseResults<TSource>>(1);
                    potentials.Add(new ParseResults<TSource>(context, reader, new Dictionary<CommandNode<TSource>, CommandSyntaxException>()));
                }
            }

            if (potentials != null)
            {
                if (potentials.Count > 1)
                {
                    potentials.Sort((a, b) =>
                    {
                        if (!a.Reader.CanRead() && b.Reader.CanRead()) return -1;
                        if (a.Reader.CanRead() && !b.Reader.CanRead()) return 1;
                        if (a.Exceptions.Count == 0 && b.Exceptions.Count > 0) return -1;
                        if (a.Exceptions.Count > 0 && b.Exceptions.Count == 0) return 1;
                        return 0;
                    });
                }
                return potentials[0];
            }

            return new ParseResults<TSource>(
                contextSoFar,
                originalReader,
                errors ?? new Dictionary<CommandNode<TSource>, CommandSyntaxException>());
        }

        public string[] GetAllUsage(CommandNode<TSource> node, TSource source, bool restricted)
        {
            List<string> result = new List<string>();
            GetAllUsage(node, source, result, string.Empty, restricted);
            return result.ToArray();
        }

        private void GetAllUsage(CommandNode<TSource> node, TSource source, List<string> result, string prefix, bool restricted)
        {
            if (restricted && !node.CanUse(source))
                return;

            if (node.Command != null)
                result.Add(prefix);

            if (node.Redirect != null)
            {
                string redirect = ReferenceEquals(node.Redirect, Root) ? "..." : "-> " + node.Redirect.UsageText;
                result.Add(string.IsNullOrEmpty(prefix) ? node.UsageText + ArgumentSeparator + redirect : prefix + ArgumentSeparator + redirect);
            }
            else if (node.Children.Count > 0)
            {
                foreach (CommandNode<TSource> child in node.Children)
                {
                    GetAllUsage(child, source, result, string.IsNullOrEmpty(prefix) ? child.UsageText : prefix + ArgumentSeparator + child.UsageText, restricted);
                }
            }
        }

        public Dictionary<CommandNode<TSource>, string> GetSmartUsage(CommandNode<TSource> node, TSource source)
        {
            Dictionary<CommandNode<TSource>, string> result = new Dictionary<CommandNode<TSource>, string>();
            bool optional = node.Command != null;
            foreach (CommandNode<TSource> child in node.Children)
            {
                string usage = GetSmartUsage(child, source, optional, false);
                if (usage != null)
                    result[child] = usage;
            }
            return result;
        }

        private string GetSmartUsage(CommandNode<TSource> node, TSource source, bool optional, bool deep)
        {
            if (!node.CanUse(source))
                return null;

            string self = optional ? UsageOptionalOpen + node.UsageText + UsageOptionalClose : node.UsageText;
            bool childOptional = node.Command != null;
            string open = childOptional ? UsageOptionalOpen : UsageRequiredOpen;
            string close = childOptional ? UsageOptionalClose : UsageRequiredClose;

            if (!deep)
            {
                if (node.Redirect != null)
                {
                    string redirect = ReferenceEquals(node.Redirect, Root) ? "..." : "-> " + node.Redirect.UsageText;
                    return self + ArgumentSeparator + redirect;
                }

                List<CommandNode<TSource>> children = node.Children.Where(c => c.CanUse(source)).ToList();
                if (children.Count == 1)
                {
                    string usage = GetSmartUsage(children[0], source, childOptional, childOptional);
                    if (usage != null)
                        return self + ArgumentSeparator + usage;
                }
                else if (children.Count > 1)
                {
                    HashSet<string> childUsage = new HashSet<string>();
                    foreach (CommandNode<TSource> child in children)
                    {
                        string usage = GetSmartUsage(child, source, false, true);
                        if (usage != null)
                            childUsage.Add(usage);
                    }

                    if (childUsage.Count == 1)
                    {
                        string usage = childUsage.First();
                        return self + ArgumentSeparator + (childOptional ? UsageOptionalOpen + usage + UsageOptionalClose : usage);
                    }
                    if (childUsage.Count > 1)
                    {
                        return self + ArgumentSeparator + open + string.Join(UsageOr, children.Select(c => c.UsageText)) + close;
                    }
                }
            }

            return self;
        }

        public Task<Suggestions> GetCompletionSuggestions(ParseResults<TSource> parse) =>
            GetCompletionSuggestions(parse, parse.Reader.TotalLength);

        public async Task<Suggestions> GetCompletionSuggestions(ParseResults<TSource> parse, int cursor)
        {
            CommandContextBuilder<TSource> context = parse.Context;
            string fullInput = parse.Reader.Source;
            int safeCursor = Math.Clamp(cursor, 0, fullInput.Length);
            SuggestionContext<TSource> nodeBeforeCursor = context.FindSuggestionContext(safeCursor);
            CommandNode<TSource> parent = nodeBeforeCursor.Parent;
            int start = Math.Min(nodeBeforeCursor.StartPos, safeCursor);

            string truncatedInput = fullInput.Substring(0, safeCursor);
            List<Suggestions> list = new List<Suggestions>();
            CommandContext<TSource> built = (nodeBeforeCursor.Context ?? context).Build(truncatedInput);

            foreach (CommandNode<TSource> node in parent.Children)
            {
                // Kiểm tra quyền CanUse trước khi gợi ý (fix Issue #99)
                if (!node.CanUse(built.Source))
                    continue;

                try
                {
                    Suggestions s = await node.ListSuggestions(built, new SuggestionsBuilder(truncatedInput, start));
                    if (s != null && !s.IsEmpty)
                        list.Add(s);
                }
                catch (CommandSyntaxException)
                {
                    // Bỏ qua gợi ý lỗi cú pháp
                }
            }

            return Suggestions.Merge(fullInput, list);
        }

        public IReadOnlyList<string> GetPath(CommandNode<TSource> target)
        {
            List<List<CommandNode<TSource>>> nodes = new List<List<CommandNode<TSource>>>();
            AddPaths(Root, nodes, new List<CommandNode<TSource>>());

            foreach (List<CommandNode<TSource>> list in nodes)
            {
                if (ReferenceEquals(list[list.Count - 1], target))
                {
                    List<string> result = new List<string>(list.Count);
                    foreach (CommandNode<TSource> n in list)
                    {
                        if (!ReferenceEquals(n, Root))
                            result.Add(n.Name);
                    }
                    return result;
                }
            }

            return Array.Empty<string>();
        }

        public CommandNode<TSource> FindNode(IEnumerable<string> path)
        {
            CommandNode<TSource> node = Root;
            foreach (string name in path)
            {
                node = node.GetChild(name);
                if (node == null)
                    return null;
            }
            return node;
        }

        public void FindAmbiguities(AmbiguityConsumer<TSource> consumer) => Root.FindAmbiguities(consumer);

        private void AddPaths(CommandNode<TSource> node, List<List<CommandNode<TSource>>> result, List<CommandNode<TSource>> parents)
        {
            List<CommandNode<TSource>> current = new List<CommandNode<TSource>>(parents) { node };
            result.Add(current);

            foreach (CommandNode<TSource> child in node.Children)
                AddPaths(child, result, current);
        }
    }
}
