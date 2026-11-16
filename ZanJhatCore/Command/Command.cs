using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Engine;
using Game;

namespace ZanJhat.Core
{
    public enum CmdArgType
    {
        Int,
        Float,
        String,
        Bool,
        Player,
        Custom
    }

    public class CmdArgument
    {
        public string Name;
        public CmdArgType Type;
        public bool Optional;

        public Func<SubsystemConsole, ComponentConsole, string, (bool success, object value, string error)> CustomParser;

        public CmdArgument(
            string name,
            CmdArgType type,
            bool optional = false,
            Func<SubsystemConsole, ComponentConsole, string, (bool success, object value, string error)> customParser = null)
        {
            Name = name;
            Type = type;
            Optional = optional;
            CustomParser = customParser;
        }
    }

    /// <summary>
    /// Legacy command base class retained for 100% backward compatibility with older mods.
    /// New commands should implement <see cref="ICommand" /> or inherit from <see cref="SyncCommand" />
    /// and decorate with <see cref="CommandAttribute" />.
    /// </summary>
    public abstract class Command
    {
        public abstract string Name { get; }
        public abstract string Usage { get; }

        protected virtual CmdArgument[] Arguments => Array.Empty<CmdArgument>();
        private Dictionary<string, Command> m_children = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);

        protected Game.Random m_random = new Game.Random();

        public IReadOnlyDictionary<string, Command> Children => m_children;

        protected virtual void Register(Command cmd)
        {
            m_children[cmd.Name] = cmd;
        }

        protected bool TryGetChild(string name, out Command cmd)
        {
            return m_children.TryGetValue(name, out cmd);
        }

        public virtual bool Execute(SubsystemConsole subsystemConsole, ComponentConsole executor, string[] rawArgs)
        {
            if (m_children.Count > 0)
            {
                if (rawArgs.Length > 0 && TryGetChild(rawArgs[0], out Command child))
                {
                    return child.Execute(subsystemConsole, executor, rawArgs.Skip(1).ToArray());
                }

                if (rawArgs.Length == 0 && Arguments.Length == 0)
                {
                    subsystemConsole.AddMessage(null, MessageType.Info, "System", $"Usage: {Usage}");

                    foreach (Command childCommand in m_children.Values)
                    {
                        subsystemConsole.AddMessage(null, MessageType.Info, "System", childCommand.Usage);
                    }

                    return false;
                }
            }

            if (!TryParseArguments(subsystemConsole, executor, Arguments, rawArgs, out object[] args, out string error))
            {
                subsystemConsole.AddMessage(null, MessageType.Error, "System", error);
                subsystemConsole.AddMessage(null, MessageType.Info, "System", $"Usage: {Usage}");
                return false;
            }

            return ExecuteCore(subsystemConsole, executor, args);
        }

        protected virtual bool ExecuteCore(SubsystemConsole subsystemConsole, ComponentConsole executor, object[] args)
        {
            return true;
        }

        protected bool TryParseArguments(
            SubsystemConsole subsystemConsole,
            ComponentConsole executor,
            CmdArgument[] expected,
            string[] rawArgs,
            out object[] args,
            out string error)
        {
            args = null;
            error = null;

            if (expected.Length == 0 && rawArgs.Length > 0)
            {
                error = "Too many arguments";
                return false;
            }

            if (rawArgs.Length < expected.Count(a => !a.Optional) || rawArgs.Length > expected.Length)
            {
                error = "Invalid argument count";
                return false;
            }

            args = new object[expected.Length];

            for (int i = 0; i < expected.Length; i++)
            {
                if (i >= rawArgs.Length)
                    break;

                string token = rawArgs[i];
                CmdArgument arg = expected[i];

                if (!TryParseArg(subsystemConsole, executor, token, arg, out object value, out string error2))
                {
                    error = string.IsNullOrEmpty(error2) ? $"Invalid <{arg.Type}> for {arg.Name}" : error2;
                    return false;
                }

                args[i] = value;
            }

            return true;
        }

        protected bool TryParseArg(
            SubsystemConsole subsystemConsole,
            ComponentConsole executor,
            string token,
            CmdArgument arg,
            out object value,
            out string error)
        {
            value = null;
            error = null;

            switch (arg.Type)
            {
                case CmdArgType.Int:
                    if (int.TryParse(token, out int i))
                    {
                        value = i;
                        return true;
                    }
                    return false;

                case CmdArgType.Float:
                    if (float.TryParse(token, out float f))
                    {
                        value = f;
                        return true;
                    }
                    return false;

                case CmdArgType.String:
                    value = token;
                    return true;

                case CmdArgType.Bool:
                    if (bool.TryParse(token, out bool b))
                    {
                        value = b;
                        return true;
                    }
                    return false;

                case CmdArgType.Player:
                    if (TryParsePlayer(subsystemConsole, executor, token, out List<ComponentPlayer> players))
                    {
                        value = players;
                        return true;
                    }
                    return false;

                case CmdArgType.Custom:
                    if (arg.CustomParser != null)
                    {
                        var result = arg.CustomParser(subsystemConsole, executor, token);
                        if (result.success)
                        {
                            value = result.value;
                            return true;
                        }
                        error = result.error;
                        return false;
                    }
                    return false;
            }

            return false;
        }

        protected bool TryParsePlayer(
            SubsystemConsole subsystemConsole,
            ComponentConsole executor,
            string token,
            out List<ComponentPlayer> value)
        {
            var target = new PlayerTarget(token);
            List<ComponentPlayer> resolved = target.Resolve(subsystemConsole, executor);
            if (resolved.Count > 0)
            {
                value = resolved;
                return true;
            }
            value = null;
            return false;
        }
    }

    /// <summary>
    /// Wraps a legacy <see cref="Command" /> so it can be executed and listed inside <see cref="TerminalApplication" />.
    /// </summary>
    internal class LegacyCommandAdapter : ICommand
    {
        private readonly Command m_legacyCommand;

        public string[] RawArguments { get; set; } = Array.Empty<string>();

        public LegacyCommandAdapter(Command legacyCommand)
        {
            m_legacyCommand = legacyCommand;
        }

        public ValueTask ExecuteAsync(IConsole console)
        {
            m_legacyCommand.Execute(console.SubsystemConsole, console.Executor, RawArguments ?? Array.Empty<string>());
            return default;
        }

        public static CommandDescriptor CreateDescriptor(Command legacyCommand)
        {
            var propInfo = typeof(LegacyCommandAdapter).GetProperty(nameof(RawArguments));
            var propDesc = PropertyDescriptor.FromPropertyInfo(propInfo);
            var paramDesc = new CommandParameterDescriptor(
                propDesc,
                0,
                "args",
                false,
                $"Legacy arguments ({legacyCommand.Usage})",
                DefaultInputConverters.GetConverter(typeof(string[])),
                Array.Empty<IInputValidator>());

            return new CommandDescriptor(
                typeof(LegacyCommandAdapter),
                legacyCommand.Name,
                $"Usage: {legacyCommand.Usage}",
                new CommandInputDescriptor[] { paramDesc },
                null,
                "Legacy",
                () => new LegacyCommandAdapter(legacyCommand));
        }
    }

    public static class CommandParsers
    {
        public static (bool success, object value, string error) ParseCoordinate(
            SubsystemConsole console,
            ComponentConsole executor,
            string input,
            float current)
        {
            try
            {
                RelativeCoord coord = RelativeCoord.Parse(input);
                return (true, coord.Resolve(current), null);
            }
            catch (Exception ex)
            {
                return (false, null, ex.Message);
            }
        }
    }
}
