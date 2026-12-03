using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Engine;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    public interface IConsole
    {
        ConsoleWriter Output { get; }
        ConsoleWriter Error { get; }
        ConsoleColor ForegroundColor { get; set; }
        ConsoleColor BackgroundColor { get; set; }
        CommandSource Source { get; }
        int SuccessCount { get; set; }
        SubsystemConsole SubsystemConsole { get; }
        ComponentConsole Executor { get; }
        ComponentPlayer Player { get; }
        Project Project { get; }
        void ResetColor();
        void Clear();
        CancellationToken RegisterCancellationHandler();
    }

    public static class ConsoleColorMapper
    {
        public static Color ToEngineColor(ConsoleColor color)
        {
            switch (color)
            {
                case ConsoleColor.Black: return new Color(30, 30, 30);
                case ConsoleColor.DarkBlue: return new Color(70, 130, 210);
                case ConsoleColor.DarkGreen: return new Color(60, 179, 113);
                case ConsoleColor.DarkCyan: return new Color(72, 209, 204);
                case ConsoleColor.DarkRed: return new Color(205, 92, 92);
                case ConsoleColor.DarkMagenta: return new Color(186, 85, 211);
                case ConsoleColor.DarkYellow: return new Color(218, 165, 32);
                case ConsoleColor.Gray: return new Color(210, 210, 210);
                case ConsoleColor.DarkGray: return new Color(135, 135, 135);
                case ConsoleColor.Blue: return new Color(100, 180, 255);
                case ConsoleColor.Green: return new Color(105, 235, 135);
                case ConsoleColor.Cyan: return new Color(90, 235, 255);
                case ConsoleColor.Red: return new Color(255, 95, 95);
                case ConsoleColor.Magenta: return new Color(235, 120, 255);
                case ConsoleColor.Yellow: return new Color(255, 230, 100);
                case ConsoleColor.White: return Color.White;
                default: return Color.LightGray;
            }
        }

        public static string ToRichTextOpenTag(ConsoleColor color)
        {
            Color c = ToEngineColor(color);
            return $"<color={c.R},{c.G},{c.B}>";
        }
    }

    public class ConsoleWriter : TextWriter
    {
        private readonly IConsole m_console;
        private readonly MessageType m_defaultMessageType;
        private readonly ConsoleColor m_defaultColor;
        private readonly Action<string, MessageType> m_emitLine;
        private readonly StringBuilder m_lineBuffer = new StringBuilder();
        private bool m_hasPendingContent;

        public override Encoding Encoding => Encoding.UTF8;

        public ConsoleWriter(IConsole console, MessageType defaultMessageType, ConsoleColor defaultColor, Action<string, MessageType> emitLine)
        {
            m_console = console;
            m_defaultMessageType = defaultMessageType;
            m_defaultColor = defaultColor;
            m_emitLine = emitLine;
        }

        public override void Write(char value)
        {
            if (value == '\r') return;
            if (value == '\n') { FlushLine(true); return; }
            AppendColoredText(value.ToString());
        }

        public override void Write(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            string normalized = value.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] parts = normalized.Split('\n');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0) AppendColoredText(parts[i]);
                if (i < parts.Length - 1) FlushLine(true);
            }
        }

        public override void WriteLine() => FlushLine(true);

        public override void WriteLine(string value)
        {
            if (!string.IsNullOrEmpty(value)) Write(value);
            FlushLine(true);
        }

        public void WriteRawRichLine(string richText, MessageType? overrideType = null)
        {
            Flush();
            m_emitLine(richText ?? string.Empty, overrideType ?? m_defaultMessageType);
        }

        public override void Flush()
        {
            if (m_hasPendingContent) FlushLine(false);
        }

        private void AppendColoredText(string text)
        {
            m_hasPendingContent = true;
            ConsoleColor current = m_console.ForegroundColor;
            if (current != m_defaultColor)
            {
                m_lineBuffer.Append(ConsoleColorMapper.ToRichTextOpenTag(current));
                m_lineBuffer.Append(text);
                m_lineBuffer.Append("</color>");
            }
            else
            {
                m_lineBuffer.Append(text);
            }
        }

        private void FlushLine(bool emitWhenEmpty)
        {
            if (!m_hasPendingContent && !emitWhenEmpty) return;
            string line = m_lineBuffer.ToString();
            m_lineBuffer.Clear();
            m_hasPendingContent = false;
            m_emitLine(line, m_defaultMessageType);
        }
    }

    public static class ConsoleExtensions
    {
        public static IDisposable WithForegroundColor(this IConsole console, ConsoleColor color)
        {
            ConsoleColor prev = console.ForegroundColor;
            console.ForegroundColor = color;
            return new ColorScope(() => console.ForegroundColor = prev);
        }

        public static void WriteLine(this IConsole console, string value = "") => console?.Output.WriteLine(value ?? string.Empty);
        public static void WriteRichLine(this IConsole console, string richText) => console?.Output.WriteRawRichLine(richText);

        public static void WriteSuccess(this IConsole console, string message)
        {
            if (console == null) return;
            using (console.WithForegroundColor(ConsoleColor.Green))
                console.Output.WriteLine(message);
        }

        public static void WriteInfo(this IConsole console, string message)
        {
            if (console == null) return;
            using (console.WithForegroundColor(ConsoleColor.Cyan))
                console.Output.WriteLine(message);
        }

        public static void WriteWarning(this IConsole console, string message)
        {
            if (console == null) return;
            using (console.WithForegroundColor(ConsoleColor.Yellow))
                console.Output.WriteLine(message);
        }

        public static void WriteError(this IConsole console, string message)
        {
            if (console == null) return;
            using (console.WithForegroundColor(ConsoleColor.Red))
                console.Error.WriteLine(message);
        }

        private sealed class ColorScope : IDisposable
        {
            private readonly Action m_restore;
            public ColorScope(Action restore) => m_restore = restore;
            public void Dispose() => m_restore();
        }
    }

    public class SurvivalcraftConsole : IConsole
    {
        private readonly CancellationTokenSource m_cts = new CancellationTokenSource();

        public ConsoleWriter Output { get; }
        public ConsoleWriter Error { get; }
        public ConsoleColor ForegroundColor { get; set; } = ConsoleColor.Gray;
        public ConsoleColor BackgroundColor { get; set; } = ConsoleColor.Black;
        public CommandSource Source { get; }
        public int SuccessCount { get; set; }

        public SubsystemConsole SubsystemConsole => Source?.SubsystemConsole;
        public ComponentConsole Executor => Source?.Executor;
        public ComponentPlayer Player => Source?.Player;
        public Project Project => Source?.Project;

        public SurvivalcraftConsole(CommandSource source)
        {
            Source = (source ?? CommandSource.FromSystem(null)).WithConsole(this);
            Output = new ConsoleWriter(this, MessageType.Info, ConsoleColor.Gray, (line, type) =>
            {
                if (SubsystemConsole != null && !Source.Silent)
                    SubsystemConsole.AddSystemLine(type, line ?? string.Empty);
            });
            Error = new ConsoleWriter(this, MessageType.Error, ConsoleColor.Red, (line, type) =>
            {
                if (SubsystemConsole != null && !Source.Silent)
                    SubsystemConsole.AddSystemLine(MessageType.Error, line ?? string.Empty);
            });
        }

        public void ResetColor() { ForegroundColor = ConsoleColor.Gray; BackgroundColor = ConsoleColor.Black; }
        public void Clear() => SubsystemConsole?.ClearLogs();
        public CancellationToken RegisterCancellationHandler() => m_cts.Token;
        public void FlushAll() { Output.Flush(); Error.Flush(); }
    }

    public class CommandBlockConsole : IConsole
    {
        private readonly CancellationTokenSource m_cts = new CancellationTokenSource();
        private readonly StringBuilder m_outputBuffer = new StringBuilder();
        private readonly StringBuilder m_errorBuffer = new StringBuilder();
        private readonly bool m_mirrorToSubsystem;

        public ConsoleWriter Output { get; }
        public ConsoleWriter Error { get; }
        public ConsoleColor ForegroundColor { get; set; } = ConsoleColor.Gray;
        public ConsoleColor BackgroundColor { get; set; } = ConsoleColor.Black;
        public CommandSource Source { get; }
        public int SuccessCount { get; set; }

        public SubsystemConsole SubsystemConsole => Source?.SubsystemConsole;
        public ComponentConsole Executor => Source?.Executor;
        public ComponentPlayer Player => Source?.Player;
        public Project Project => Source?.Project;

        public string LastOutput => m_outputBuffer.ToString().TrimEnd('\r', '\n');
        public string ErrorOutput => m_errorBuffer.ToString().TrimEnd('\r', '\n');
        public bool HasError => m_errorBuffer.Length > 0;

        public CommandBlockConsole(CommandSource source, bool mirrorToSubsystem = false)
        {
            Source = (source ?? CommandSource.FromSystem(null)).WithConsole(this);
            m_mirrorToSubsystem = mirrorToSubsystem && !Source.Silent;

            Output = new ConsoleWriter(this, MessageType.Info, ConsoleColor.Gray, (line, type) =>
            {
                string clean = StripRichTags(line ?? string.Empty);
                if (m_outputBuffer.Length > 0) m_outputBuffer.AppendLine();
                m_outputBuffer.Append(clean);
                if (m_mirrorToSubsystem && SubsystemConsole != null)
                    SubsystemConsole.AddSystemLine(type, $"[{Source.Name}] {line}");
            });
            Error = new ConsoleWriter(this, MessageType.Error, ConsoleColor.Red, (line, type) =>
            {
                string clean = StripRichTags(line ?? string.Empty);
                if (m_errorBuffer.Length > 0) m_errorBuffer.AppendLine();
                m_errorBuffer.Append(clean);
                if (m_mirrorToSubsystem && SubsystemConsole != null)
                    SubsystemConsole.AddSystemLine(MessageType.Error, $"[{Source.Name}] {line}");
            });
        }

        public void ResetColor() { ForegroundColor = ConsoleColor.Gray; BackgroundColor = ConsoleColor.Black; }
        public void Clear() { m_outputBuffer.Clear(); m_errorBuffer.Clear(); }
        public CancellationToken RegisterCancellationHandler() => m_cts.Token;
        public void FlushAll() { Output.Flush(); Error.Flush(); }

        public CommandExecutionResult ToResult(int exitCode)
        {
            FlushAll();
            bool ok = exitCode == 0 && !HasError;
            int count = ok ? (SuccessCount > 0 ? SuccessCount : 1) : 0;
            return new CommandExecutionResult(ok, count, exitCode, LastOutput, ErrorOutput);
        }

        private static string StripRichTags(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return text;
            StringBuilder sb = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == '<')
                {
                    int end = text.IndexOf('>', i + 1);
                    if (end > i)
                    {
                        string tag = text.Substring(i + 1, end - i - 1);
                        if (tag.StartsWith("color=", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(tag, "/color", StringComparison.OrdinalIgnoreCase) ||
                            tag.StartsWith("icon=", StringComparison.OrdinalIgnoreCase))
                        {
                            i = end + 1;
                            continue;
                        }
                    }
                }
                sb.Append(text[i++]);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Tiện ích tách chuỗi lệnh nối tiếp (<c>;</c> / <c>&amp;&amp;</c>) và nội suy biến <c>$var</c> / <c>${var}</c>
    /// trước khi chuyển từng đoạn lệnh vào <see cref="CommandDispatcher{TSource}" />.
    /// </summary>
    public readonly struct ChainedCommandSegment
    {
        public string Command { get; }
        public bool RequirePreviousSuccess { get; }

        public ChainedCommandSegment(string command, bool requirePreviousSuccess)
        {
            Command = command;
            RequirePreviousSuccess = requirePreviousSuccess;
        }
    }

    public static class CommandTokenizer
    {
        public static List<string> SplitChainedCommands(string rawInput)
        {
            List<ChainedCommandSegment> detailed = SplitChainedCommandSegments(rawInput);
            List<string> list = new List<string>(detailed.Count);
            foreach (ChainedCommandSegment seg in detailed)
                list.Add(seg.Command);
            return list;
        }

        public static List<ChainedCommandSegment> SplitChainedCommandSegments(string rawInput)
        {
            List<ChainedCommandSegment> segments = new List<ChainedCommandSegment>();
            if (string.IsNullOrWhiteSpace(rawInput)) return segments;

            StringBuilder current = new StringBuilder();
            bool inSingle = false, inDouble = false, escaped = false;
            bool nextRequiresSuccess = false;

            for (int i = 0; i < rawInput.Length; i++)
            {
                char c = rawInput[i];
                if (escaped) { current.Append(c); escaped = false; continue; }
                if (c == '\\' && inDouble) { current.Append(c); escaped = true; continue; }
                if (c == '"' && !inSingle) { inDouble = !inDouble; current.Append(c); continue; }
                if (c == '\'' && !inDouble) { inSingle = !inSingle; current.Append(c); continue; }

                if (!inSingle && !inDouble)
                {
                    if (c == ';')
                    {
                        AddSegment(segments, current, nextRequiresSuccess);
                        nextRequiresSuccess = false;
                        continue;
                    }
                    if (c == '&' && i + 1 < rawInput.Length && rawInput[i + 1] == '&')
                    {
                        AddSegment(segments, current, nextRequiresSuccess);
                        nextRequiresSuccess = true;
                        i++;
                        continue;
                    }
                }
                current.Append(c);
            }

            AddSegment(segments, current, nextRequiresSuccess);
            return segments;
        }

        public static string ExpandVariables(string input, IReadOnlyDictionary<string, string> vars)
        {
            if (string.IsNullOrEmpty(input) || vars == null || vars.Count == 0 || input.IndexOf('$') < 0)
                return input;

            StringBuilder sb = new StringBuilder(input.Length);
            bool inSingle = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '\'') { inSingle = !inSingle; sb.Append(c); continue; }
                if (!inSingle && c == '$' && i + 1 < input.Length)
                {
                    if (input[i + 1] == '{')
                    {
                        int end = input.IndexOf('}', i + 2);
                        if (end > i + 2)
                        {
                            string key = input.Substring(i + 2, end - (i + 2));
                            if (vars.TryGetValue(key, out string val)) { sb.Append(val); i = end; continue; }
                        }
                    }
                    else if (char.IsLetter(input[i + 1]) || input[i + 1] == '_')
                    {
                        int j = i + 1;
                        while (j < input.Length && (char.IsLetterOrDigit(input[j]) || input[j] == '_')) j++;
                        string key = input.Substring(i + 1, j - (i + 1));
                        if (vars.TryGetValue(key, out string val)) { sb.Append(val); i = j - 1; continue; }
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static void AddSegment(List<ChainedCommandSegment> segments, StringBuilder current, bool requirePreviousSuccess)
        {
            string s = current.ToString().Trim();
            current.Clear();
            if (!string.IsNullOrEmpty(s))
                segments.Add(new ChainedCommandSegment(s, requirePreviousSuccess));
        }
    }
}
