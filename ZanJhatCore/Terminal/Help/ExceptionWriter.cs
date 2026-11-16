using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Formats domain/CLI exceptions cleanly for end users and formats unexpected exceptions with diagnostic details.
    /// </summary>
    internal class ExceptionWriter : FormattedConsoleWriter
    {
        public ExceptionWriter(ConsoleWriter consoleWriter)
            : base(consoleWriter)
        {
        }

        public void WriteException(Exception exception)
        {
            if (exception == null)
                return;

            if (exception is CliFxException cliFxEx && cliFxEx.HasCustomMessage)
            {
                Write(ConsoleColor.Red, cliFxEx.Message);
                WriteLine();
                return;
            }

            Write(ConsoleColor.Red, $"[ERROR] {exception.GetType().Name}: {exception.Message}");
            WriteLine();

            if (exception.InnerException != null)
            {
                Write(ConsoleColor.DarkRed, $"  Caused by {exception.InnerException.GetType().Name}: {exception.InnerException.Message}");
                WriteLine();
            }
        }
    }
}
