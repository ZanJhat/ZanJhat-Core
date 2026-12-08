// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    public enum ContextChainStage
    {
        Modify = 0,
        Execute = 1
    }

    // Trải phẳng chuỗi Redirect/Fork thành Modifiers + Executable cuối cùng (dùng bởi CommandDispatcher.Execute và /execute).
    public sealed class ContextChain<TSource>
    {
        // Giới hạn số nguồn sinh ra bởi Fork (/execute as @e run execute as @e ...) để tránh bùng nổ tổ hợp làm treo game
        public const int MaxForkCount = 65536;

        private ContextChain<TSource> m_nextStageCache;

        public IReadOnlyList<CommandContext<TSource>> Modifiers { get; }
        public CommandContext<TSource> Executable { get; }

        public ContextChainStage Stage => Modifiers.Count == 0 ? ContextChainStage.Execute : ContextChainStage.Modify;
        public CommandContext<TSource> TopContext => Modifiers.Count == 0 ? Executable : Modifiers[0];

        public ContextChain(IReadOnlyList<CommandContext<TSource>> modifiers, CommandContext<TSource> executable)
        {
            if (executable == null || executable.Command == null)
                throw new ArgumentException("Last command in chain must be executable.");

            Modifiers = modifiers ?? Array.Empty<CommandContext<TSource>>();
            Executable = executable;
        }

        public static ContextChain<TSource> TryFlatten(CommandContext<TSource> rootContext)
        {
            List<CommandContext<TSource>> modifiers = new List<CommandContext<TSource>>();
            CommandContext<TSource> current = rootContext;

            while (true)
            {
                CommandContext<TSource> child = current.Child;
                if (child == null)
                {
                    if (current.Command == null)
                        return null;
                    return new ContextChain<TSource>(modifiers, current);
                }

                modifiers.Add(current);
                current = child;
            }
        }

        public static IReadOnlyList<TSource> RunModifier(
            CommandContext<TSource> modifier,
            TSource source,
            ResultConsumer<TSource> resultConsumer,
            bool forkedMode)
        {
            RedirectModifier<TSource> sourceModifier = modifier.RedirectModifier;
            if (sourceModifier == null)
            {
                return new[] { source };
            }

            CommandContext<TSource> contextToUse = modifier.CopyFor(source);
            try
            {
                IEnumerable<TSource> results = sourceModifier(contextToUse);
                return results != null ? results.ToList() : (IReadOnlyList<TSource>)Array.Empty<TSource>();
            }
            catch (CommandSyntaxException)
            {
                resultConsumer?.Invoke(contextToUse, false, 0);
                if (forkedMode)
                    return Array.Empty<TSource>();
                throw;
            }
        }

        public static int RunExecutable(
            CommandContext<TSource> executable,
            TSource source,
            ResultConsumer<TSource> resultConsumer,
            bool forkedMode)
        {
            CommandContext<TSource> contextToUse = executable.CopyFor(source);
            try
            {
                int result = executable.Command(contextToUse);
                resultConsumer?.Invoke(contextToUse, true, result);
                return forkedMode ? 1 : result;
            }
            catch (CommandSyntaxException)
            {
                resultConsumer?.Invoke(contextToUse, false, 0);
                if (forkedMode)
                    return 0;
                throw;
            }
        }

        public int ExecuteAll(TSource source, ResultConsumer<TSource> resultConsumer)
        {
            if (Modifiers.Count == 0)
            {
                return RunExecutable(Executable, source, resultConsumer, false);
            }

            bool forkedMode = false;
            List<TSource> currentSources = new List<TSource> { source };

            foreach (CommandContext<TSource> modifier in Modifiers)
            {
                forkedMode |= modifier.IsForked;
                List<TSource> nextSources = new List<TSource>();
                foreach (TSource sourceToRun in currentSources)
                {
                    nextSources.AddRange(RunModifier(modifier, sourceToRun, resultConsumer, forkedMode));
                    if (nextSources.Count >= MaxForkCount)
                    {
                        nextSources.RemoveRange(MaxForkCount, nextSources.Count - MaxForkCount);
                        break;
                    }
                }

                if (nextSources.Count == 0)
                    return 0;

                currentSources = nextSources;
            }

            int result = 0;
            foreach (TSource executionSource in currentSources)
            {
                result += RunExecutable(Executable, executionSource, resultConsumer, forkedMode);
            }

            return result;
        }

        public ContextChain<TSource> NextStage()
        {
            int modifierCount = Modifiers.Count;
            if (modifierCount == 0)
                return null;

            if (m_nextStageCache == null)
            {
                List<CommandContext<TSource>> remaining = new List<CommandContext<TSource>>(modifierCount - 1);
                for (int i = 1; i < modifierCount; i++)
                    remaining.Add(Modifiers[i]);
                m_nextStageCache = new ContextChain<TSource>(remaining, Executable);
            }

            return m_nextStageCache;
        }
    }
}
