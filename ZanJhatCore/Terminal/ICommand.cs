using System.Threading.Tasks;
using Engine;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    /// <summary>
    /// Entry point through which the user interacts with a terminal command.
    /// Decorate implementing classes with <see cref="CommandAttribute" /> to register them.
    /// </summary>
    public interface ICommand
    {
        /// <summary>
        /// Executes the command using the specified <see cref="IConsole" /> instance.
        /// If the command is synchronous, finish with <c>return default;</c> or inherit from <see cref="SyncCommand" />.
        /// </summary>
        ValueTask ExecuteAsync(IConsole console);
    }

    /// <summary>
    /// Base convenience class for synchronous terminal commands in Survivalcraft 2.
    /// Provides quick helpers to access the executing player, entity components, and project subsystems.
    /// </summary>
    public abstract class SyncCommand : ICommand
    {
        public ValueTask ExecuteAsync(IConsole console)
        {
            Execute(console);
            return default;
        }

        public abstract void Execute(IConsole console);

        protected ComponentPlayer RequirePlayer(IConsole console)
        {
            ComponentPlayer player = console.Player;
            if (player == null)
            {
                throw new CommandException("This command must be executed by an in-game player.");
            }
            return player;
        }

        protected ComponentBody RequireBody(IConsole console)
        {
            ComponentPlayer player = RequirePlayer(console);
            ComponentBody body = player.ComponentBody ?? player.Entity?.FindComponent<ComponentBody>();
            if (body == null)
            {
                throw new CommandException("Player entity does not have a ComponentBody.");
            }
            return body;
        }

        protected ComponentMiner RequireMiner(IConsole console)
        {
            ComponentPlayer player = RequirePlayer(console);
            ComponentMiner miner = player.ComponentMiner ?? player.Entity?.FindComponent<ComponentMiner>();
            if (miner == null)
            {
                throw new CommandException("Player entity does not have a ComponentMiner.");
            }
            return miner;
        }
    }
}
