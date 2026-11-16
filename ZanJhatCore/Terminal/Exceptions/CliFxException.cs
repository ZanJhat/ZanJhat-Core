using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Base exception for terminal parsing, binding, validation, and execution errors.
    /// </summary>
    public class CliFxException : Exception
    {
        public const int DefaultExitCode = 1;

        public int ExitCode { get; }
        public bool ShowHelp { get; }
        public bool HasCustomMessage { get; }

        public CliFxException(
            string message,
            int exitCode = DefaultExitCode,
            bool showHelp = false,
            Exception innerException = null)
            : base(message, innerException)
        {
            ExitCode = exitCode;
            ShowHelp = showHelp;
            HasCustomMessage = !string.IsNullOrWhiteSpace(message);
        }

        internal static CliFxException UserError(
            string message,
            Exception innerException = null,
            bool showHelp = true)
        {
            return new CliFxException(message, DefaultExitCode, showHelp, innerException);
        }

        internal static CliFxException InternalError(
            string message,
            Exception innerException = null)
        {
            return new CliFxException(message, DefaultExitCode, false, innerException);
        }
    }
}
