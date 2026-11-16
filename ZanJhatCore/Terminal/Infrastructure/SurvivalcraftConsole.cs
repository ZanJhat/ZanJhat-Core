using System;
using System.Threading;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    /// <summary>
    /// Concrete <see cref="IConsole" /> implementation bridged directly to <see cref="SubsystemConsole" />
    /// and <see cref="ComponentConsole" /> inside Survivalcraft 2.
    /// </summary>
    public class SurvivalcraftConsole : IConsole
    {
        private readonly CancellationTokenSource m_cts = new CancellationTokenSource();

        public ConsoleWriter Output { get; }
        public ConsoleWriter Error { get; }

        public ConsoleColor ForegroundColor { get; set; } = ConsoleColor.Gray;
        public ConsoleColor BackgroundColor { get; set; } = ConsoleColor.Black;

        public SubsystemConsole SubsystemConsole { get; }
        public ComponentConsole Executor { get; }

        public ComponentPlayer Player => Executor?.m_componentPlayer;
        public Project Project => SubsystemConsole?.Project ?? Executor?.Project;

        public SurvivalcraftConsole(SubsystemConsole subsystemConsole, ComponentConsole executor)
        {
            SubsystemConsole = subsystemConsole;
            Executor = executor;

            Output = new ConsoleWriter(
                this,
                MessageType.Info,
                ConsoleColor.Gray,
                (line, type) => WriteLineToSubsystem(line, type));

            Error = new ConsoleWriter(
                this,
                MessageType.Error,
                ConsoleColor.Red,
                (line, type) => WriteLineToSubsystem(line, MessageType.Error));
        }

        private void WriteLineToSubsystem(string line, MessageType type)
        {
            if (SubsystemConsole == null)
                return;

            SubsystemConsole.AddSystemLine(type, line ?? string.Empty);
        }

        public void ResetColor()
        {
            ForegroundColor = ConsoleColor.Gray;
            BackgroundColor = ConsoleColor.Black;
        }

        public void Clear()
        {
            SubsystemConsole?.ClearLogs();
        }

        public CancellationToken RegisterCancellationHandler() => m_cts.Token;

        public void FlushAll()
        {
            Output.Flush();
            Error.Flush();
        }
    }
}
