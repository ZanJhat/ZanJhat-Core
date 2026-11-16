using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    public enum MessageType
    {
        Chat = 0,
        Command = 1,
        Info = 2,
        Warning = 3,
        Error = 4
    }

    public struct MessageLogEntry
    {
        public MessageType Type;
        public string Sender;
        public string Content;
        public DateTime Time;
    }

    public delegate bool MessageAddingEventHandler(ComponentConsole sender, ref MessageLogEntry entry);

    public class SubsystemConsole : Subsystem
    {
        public SubsystemTime m_subsystemTime;
        public SubsystemGameInfo m_subsystemGameInfo;
        public SubsystemParticles m_subsystemParticles;
        public SubsystemBodies m_subsystemBodies;
        public SubsystemTerrain m_subsystemTerrain;
        public SubsystemMovingBlocks m_subsystemMovingBlocks;
        public SubsystemPlayers m_subsystemPlayers;

        public const int MaxLogs = 512;
        public const int MaxHistory = 128;

        public List<MessageLogEntry> m_logs = new List<MessageLogEntry>();

        /// <summary>
        /// History of executed command lines in the current session (used for Up/Down arrow navigation and /history).
        /// </summary>
        public List<string> CommandHistory { get; } = new List<string>();

        /// <summary>
        /// User-defined command aliases (e.g. "day" -> "time set day").
        /// </summary>
        public Dictionary<string, string> Aliases { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Session environment variables used for $var expansion and CommandOption.EnvironmentVariable fallback.
        /// </summary>
        public Dictionary<string, string> EnvironmentVariables { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public event MessageAddingEventHandler MessageAdding;
        public event Action<MessageLogEntry> MessageAdded;

        public event Func<ComponentConsole, string, string[], bool> CommandExecuting;
        public event Action<ComponentConsole, string, string[], bool> CommandExecuted;

        public Game.Random m_random = new Game.Random();

        public void ClearLogs()
        {
            m_logs.Clear();
        }

        internal void AddSystemLine(MessageType type, string content)
        {
            MessageLogEntry entry = new MessageLogEntry
            {
                Type = type,
                Sender = "System",
                Content = content ?? string.Empty,
                Time = DateTime.Now
            };

            if (MessageAdding != null)
            {
                foreach (MessageAddingEventHandler handler in MessageAdding.GetInvocationList())
                {
                    if (!handler(null, ref entry))
                        return;
                }
            }

            m_logs.Add(entry);
            MessageAdded?.Invoke(entry);

            if (m_logs.Count > MaxLogs)
                m_logs.RemoveAt(0);
        }

        public virtual void AddMessage(ComponentConsole sender, MessageType type, string senderName, string message)
        {
            string input = message?.Trim() ?? string.Empty;

            if (type == MessageType.Chat || type == MessageType.Command)
            {
                type = IsCommand(input) ? MessageType.Command : MessageType.Chat;
            }

            MessageLogEntry entry = new MessageLogEntry
            {
                Type = type,
                Sender = senderName,
                Content = input,
                Time = DateTime.Now
            };

            if (MessageAdding != null)
            {
                foreach (MessageAddingEventHandler handler in MessageAdding.GetInvocationList())
                {
                    if (!handler(sender, ref entry))
                        return;
                }
            }

            m_logs.Add(entry);
            MessageAdded?.Invoke(entry);

            if (m_logs.Count > MaxLogs)
                m_logs.RemoveAt(0);

            if (entry.Type == MessageType.Command)
            {
                RecordHistory(input);
                ExecuteCommand(sender, input);
            }
        }

        private void RecordHistory(string commandText)
        {
            if (string.IsNullOrWhiteSpace(commandText))
                return;

            if (CommandHistory.Count == 0 ||
                !string.Equals(CommandHistory[CommandHistory.Count - 1], commandText, StringComparison.Ordinal))
            {
                CommandHistory.Add(commandText);
                if (CommandHistory.Count > MaxHistory)
                    CommandHistory.RemoveAt(0);
            }
        }

        public bool IsCommand(string input)
        {
            return !string.IsNullOrWhiteSpace(input) && input.StartsWith("/");
        }

        /// <summary>
        /// Builds the dictionary of session + live gameplay variables ($x, $y, $z, $pos, $player, $seed, $time, $gamemode).
        /// </summary>
        public IReadOnlyDictionary<string, string> BuildEffectiveVariables(ComponentConsole executor)
        {
            var vars = new Dictionary<string, string>(EnvironmentVariables, StringComparer.OrdinalIgnoreCase);

            if (executor?.m_componentPlayer != null)
            {
                ComponentPlayer player = executor.m_componentPlayer;
                vars["player"] = player.PlayerData?.Name ?? "Player";

                ComponentBody body = player.ComponentBody;
                if (body != null)
                {
                    Vector3 pos = body.Position;
                    string sx = pos.X.ToString("0.##", CultureInfo.InvariantCulture);
                    string sy = pos.Y.ToString("0.##", CultureInfo.InvariantCulture);
                    string sz = pos.Z.ToString("0.##", CultureInfo.InvariantCulture);
                    vars["x"] = sx;
                    vars["y"] = sy;
                    vars["z"] = sz;
                    vars["pos"] = $"{sx} {sy} {sz}";
                }
            }

            if (m_subsystemGameInfo != null)
            {
                vars["seed"] = m_subsystemGameInfo.WorldSeed.ToString(CultureInfo.InvariantCulture);
                vars["time"] = m_subsystemGameInfo.TotalElapsedGameTime.ToString("0.0", CultureInfo.InvariantCulture);
                if (m_subsystemGameInfo.WorldSettings != null)
                {
                    vars["gamemode"] = m_subsystemGameInfo.WorldSettings.GameMode.ToString();
                }
            }

            return vars;
        }

        public bool ExecuteCommand(ComponentConsole executor, string commandText)
        {
            if (!IsCommand(commandText))
                return false;

            if (CommandManager.Application == null)
            {
                CommandManager.Initialize();
            }

            IReadOnlyDictionary<string, string> effectiveVars = BuildEffectiveVariables(executor);
            List<string> segments = CommandLineTokenizer.SplitChainedCommands(commandText);

            bool allSucceeded = true;

            foreach (string segment in segments)
            {
                List<string> tokens = CommandLineTokenizer.Tokenize(segment, effectiveVars);
                if (tokens.Count == 0)
                    continue;

                // Expand user-defined alias if the first token matches
                if (Aliases.TryGetValue(tokens[0], out string aliasExpansion))
                {
                    List<string> expandedTokens = CommandLineTokenizer.Tokenize(aliasExpansion, effectiveVars);
                    expandedTokens.AddRange(tokens.Skip(1));
                    tokens = expandedTokens;
                    if (tokens.Count == 0)
                        continue;
                }

                string cmdName = tokens[0].ToLowerInvariant();
                string[] rawArgs = tokens.Skip(1).ToArray();

                // Invoke pre-execution hook
                Func<ComponentConsole, string, string[], bool> handlers = CommandExecuting;
                if (handlers != null)
                {
                    bool cancelled = false;
                    foreach (Func<ComponentConsole, string, string[], bool> handler in handlers.GetInvocationList())
                    {
                        if (!handler(executor, cmdName, rawArgs))
                        {
                            cancelled = true;
                            break;
                        }
                    }
                    if (cancelled)
                        continue;
                }

                var console = new SurvivalcraftConsole(this, executor);
                int exitCode = CommandManager.Application
                    .RunAsync(console, tokens, effectiveVars)
                    .GetAwaiter()
                    .GetResult();

                bool success = exitCode == 0;
                allSucceeded &= success;
                CommandExecuted?.Invoke(executor, cmdName, rawArgs, success);
            }

            return allSucceeded;
        }

        public virtual Color GetColor(MessageType type)
        {
            switch (type)
            {
                case MessageType.Chat:
                    return Color.White;
                case MessageType.Command:
                    return ColorPalette.GameAccentColor;
                case MessageType.Info:
                    return Color.LightGray;
                case MessageType.Warning:
                    return Color.Yellow;
                case MessageType.Error:
                    return new Color(255, 90, 90);
                default:
                    return Color.White;
            }
        }

        public override void Load(ValuesDictionary valuesDictionary)
        {
            base.Load(valuesDictionary);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemBodies = Project.FindSubsystem<SubsystemBodies>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemMovingBlocks = Project.FindSubsystem<SubsystemMovingBlocks>(true);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);

            if (CommandManager.Application == null)
            {
                CommandManager.Initialize();
            }
        }

        public override void Save(ValuesDictionary valuesDictionary)
        {
            base.Save(valuesDictionary);
        }
    }
}
