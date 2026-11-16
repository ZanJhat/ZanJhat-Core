using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Exception thrown inside <see cref="ICommand.ExecuteAsync" /> when a command cannot proceed
    /// due to a domain or gameplay error, printing a clean message and optionally showing command help.
    /// </summary>
    public class CommandException : CliFxException
    {
        public CommandException(
            string message,
            int exitCode = DefaultExitCode,
            bool showHelp = false,
            Exception innerException = null)
            : base(message, exitCode, showHelp, innerException)
        {
        }
    }
}
