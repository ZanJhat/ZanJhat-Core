using System;
using System.Collections.Generic;
using System.Text;
using Engine;

namespace ZanJhat.Core
{
    /// <summary>
    /// Ergonomic extension methods for <see cref="IConsole" /> following CliFx conventions
    /// plus Survivalcraft 2 RichText and table utilities.
    /// </summary>
    public static class ConsoleExtensions
    {
        private sealed class DelegateDisposable : IDisposable
        {
            private readonly Action m_onDispose;
            private bool m_disposed;

            public DelegateDisposable(Action onDispose) => m_onDispose = onDispose;

            public void Dispose()
            {
                if (!m_disposed)
                {
                    m_disposed = true;
                    m_onDispose?.Invoke();
                }
            }
        }

        public static void Write(this IConsole console, string value) => console.Output.Write(value);

        public static void Write(this IConsole console, object value) => console.Output.Write(value);

        public static void WriteLine(this IConsole console) => console.Output.WriteLine();

        public static void WriteLine(this IConsole console, string value) => console.Output.WriteLine(value);

        public static void WriteLine(this IConsole console, object value) => console.Output.WriteLine(value);

        public static void WriteInfo(this IConsole console, string message)
        {
            using (console.WithForegroundColor(ConsoleColor.Gray))
            {
                console.Output.WriteLine(message);
            }
        }

        public static void WriteSuccess(this IConsole console, string message)
        {
            using (console.WithForegroundColor(ConsoleColor.Green))
            {
                console.Output.WriteLine(message);
            }
        }

        public static void WriteWarning(this IConsole console, string message)
        {
            using (console.WithForegroundColor(ConsoleColor.Yellow))
            {
                console.Output.WriteLine(message);
            }
        }

        public static void WriteError(this IConsole console, string message)
        {
            using (console.WithForegroundColor(ConsoleColor.Red))
            {
                console.Error.WriteLine(message);
            }
        }

        /// <summary>
        /// Writes a line containing ZanJhat Core RichText markup (e.g. <c>&lt;color=255,215,0&gt;Gold&lt;/color&gt; &lt;icon=Textures/Gui/To&gt;</c>).
        /// </summary>
        public static void WriteRichText(this IConsole console, string richText)
        {
            console.ResetColor();
            console.Output.WriteLine(richText);
        }

        public static IDisposable WithForegroundColor(this IConsole console, ConsoleColor foregroundColor)
        {
            ConsoleColor previous = console.ForegroundColor;
            console.ForegroundColor = foregroundColor;
            return new DelegateDisposable(() => console.ForegroundColor = previous);
        }

        public static IDisposable WithBackgroundColor(this IConsole console, ConsoleColor backgroundColor)
        {
            ConsoleColor previous = console.BackgroundColor;
            console.BackgroundColor = backgroundColor;
            return new DelegateDisposable(() => console.BackgroundColor = previous);
        }

        public static IDisposable WithColors(
            this IConsole console,
            ConsoleColor foregroundColor,
            ConsoleColor backgroundColor)
        {
            ConsoleColor prevFg = console.ForegroundColor;
            ConsoleColor prevBg = console.BackgroundColor;
            console.ForegroundColor = foregroundColor;
            console.BackgroundColor = backgroundColor;
            return new DelegateDisposable(() =>
            {
                console.ForegroundColor = prevFg;
                console.BackgroundColor = prevBg;
            });
        }

        internal static void WriteException(this ConsoleWriter writer, Exception exception) =>
            new ExceptionWriter(writer).WriteException(exception);

        internal static void WriteHelp(this ConsoleWriter writer, HelpContext context) =>
            new HelpWriter(context, writer).WriteHelpText();

        internal static void WriteException(this IConsole console, Exception exception) =>
            console.Error.WriteException(exception);

        internal static void WriteHelp(this IConsole console, HelpContext context) =>
            console.Output.WriteHelp(context);
    }
}
