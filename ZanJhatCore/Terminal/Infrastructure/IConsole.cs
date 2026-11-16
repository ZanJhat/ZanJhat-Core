using System;
using System.Threading;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    /// <summary>
    /// Abstraction for interacting with the ZanJhat Core Terminal layer in Survivalcraft 2.
    /// Combines CliFx's <c>IConsole</c> design with direct access to the active SC2 world and player context.
    /// </summary>
    public interface IConsole
    {
        /// <summary>
        /// Standard output writer (renders as Info/RichText in the Survivalcraft 2 console).
        /// </summary>
        ConsoleWriter Output { get; }

        /// <summary>
        /// Standard error writer (renders as Error in the Survivalcraft 2 console).
        /// </summary>
        ConsoleWriter Error { get; }

        /// <summary>
        /// Current foreground color for subsequent writes.
        /// </summary>
        ConsoleColor ForegroundColor { get; set; }

        /// <summary>
        /// Current background color for subsequent writes.
        /// </summary>
        ConsoleColor BackgroundColor { get; set; }

        /// <summary>
        /// The active <see cref="SubsystemConsole" /> managing the world's terminal session.
        /// </summary>
        SubsystemConsole SubsystemConsole { get; }

        /// <summary>
        /// The <see cref="ComponentConsole" /> of the player who invoked the command (may be null for system commands).
        /// </summary>
        ComponentConsole Executor { get; }

        /// <summary>
        /// Shorthand for <c>Executor?.m_componentPlayer</c>.
        /// </summary>
        ComponentPlayer Player { get; }

        /// <summary>
        /// Shorthand for the active Survivalcraft <see cref="GameEntitySystem.Project" />.
        /// </summary>
        Project Project { get; }

        /// <summary>
        /// Resets foreground and background colors to their defaults.
        /// </summary>
        void ResetColor();

        /// <summary>
        /// Clears all log entries from the terminal display.
        /// </summary>
        void Clear();

        /// <summary>
        /// Returns a cancellation token for long-running asynchronous commands.
        /// </summary>
        CancellationToken RegisterCancellationHandler();
    }
}
