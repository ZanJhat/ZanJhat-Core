using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ZanJhat.Core
{
    /// <summary>
    /// A <see cref="TextWriter" /> stream bound to an <see cref="IConsole" /> that buffers inline colored segments
    /// and flushes completed lines to the Survivalcraft 2 terminal log.
    /// </summary>
    public class ConsoleWriter : TextWriter
    {
        private readonly Action<string, MessageType> m_flushLineCallback;
        private readonly MessageType m_defaultMessageType;
        private readonly StringBuilder m_lineBuffer = new StringBuilder();
        private readonly ConsoleColor m_defaultColor;

        public IConsole Console { get; }

        public override Encoding Encoding => Encoding.UTF8;

        public ConsoleWriter(
            IConsole console,
            MessageType defaultMessageType,
            ConsoleColor defaultColor,
            Action<string, MessageType> flushLineCallback)
            : base(CultureInfo.InvariantCulture)
        {
            Console = console;
            m_defaultMessageType = defaultMessageType;
            m_defaultColor = defaultColor;
            m_flushLineCallback = flushLineCallback;
        }

        public override void Write(char value)
        {
            if (value == '\r')
                return;

            if (value == '\n')
            {
                FlushLine();
                return;
            }

            AppendColoredText(value.ToString());
        }

        public override void Write(string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            string normalized = value.Replace("\r\n", "\n").Replace('\r', '\n');
            int start = 0;

            for (int i = 0; i < normalized.Length; i++)
            {
                if (normalized[i] == '\n')
                {
                    if (i > start)
                    {
                        AppendColoredText(normalized.Substring(start, i - start));
                    }
                    FlushLine();
                    start = i + 1;
                }
            }

            if (start < normalized.Length)
            {
                AppendColoredText(normalized.Substring(start));
            }
        }

        public override void WriteLine()
        {
            FlushLine();
        }

        public override void WriteLine(string value)
        {
            Write(value);
            FlushLine();
        }

        private void AppendColoredText(string segment)
        {
            if (string.IsNullOrEmpty(segment))
                return;

            ConsoleColor activeColor = Console.ForegroundColor;
            if (activeColor != m_defaultColor)
            {
                m_lineBuffer
                    .Append(ConsoleColorMapper.ToRichTextColorTag(activeColor))
                    .Append(segment)
                    .Append("</color>");
            }
            else
            {
                m_lineBuffer.Append(segment);
            }
        }

        public void FlushLine()
        {
            string line = m_lineBuffer.ToString();
            m_lineBuffer.Clear();
            m_flushLineCallback?.Invoke(line, m_defaultMessageType);
        }

        public override void Flush()
        {
            if (m_lineBuffer.Length > 0)
            {
                FlushLine();
            }
        }
    }
}
