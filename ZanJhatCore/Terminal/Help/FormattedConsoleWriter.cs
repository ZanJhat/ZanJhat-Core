using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Helper writer that tracks column/row offsets and emits syntax-highlighted console text.
    /// </summary>
    internal class FormattedConsoleWriter
    {
        protected readonly ConsoleWriter m_consoleWriter;
        private int m_column;
        private int m_row;

        public bool IsEmpty => m_column == 0 && m_row == 0;

        public FormattedConsoleWriter(ConsoleWriter consoleWriter)
        {
            m_consoleWriter = consoleWriter;
        }

        public void Write(string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            m_consoleWriter.Write(value);
            m_column += value.Length;
        }

        public void Write(char value)
        {
            m_consoleWriter.Write(value);
            m_column++;
        }

        public void Write(ConsoleColor foregroundColor, string value)
        {
            using (m_consoleWriter.Console.WithForegroundColor(foregroundColor))
            {
                Write(value);
            }
        }

        public void Write(ConsoleColor foregroundColor, char value)
        {
            using (m_consoleWriter.Console.WithForegroundColor(foregroundColor))
            {
                Write(value);
            }
        }

        public void Write(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value)
        {
            using (m_consoleWriter.Console.WithColors(foregroundColor, backgroundColor))
            {
                Write(value);
            }
        }

        public void WriteLine()
        {
            m_consoleWriter.WriteLine();
            m_column = 0;
            m_row++;
        }

        public void WriteVerticalMargin(int size = 1)
        {
            for (int i = 0; i < size; i++)
                WriteLine();
        }

        public void WriteHorizontalMargin(int size = 2)
        {
            for (int i = 0; i < size; i++)
                Write(' ');
        }

        public void WriteColumnMargin(int columnSize = 20, int offsetSize = 2)
        {
            if (m_column + offsetSize < columnSize)
                WriteHorizontalMargin(columnSize - m_column);
            else
                WriteHorizontalMargin(offsetSize);
        }
    }
}
