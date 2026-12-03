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
        /// Lịch sử các dòng lệnh đã thực thi trong phiên hiện tại (dùng cho phím Lên/Xuống và lệnh /history).
        /// </summary>
        public List<string> CommandHistory { get; } = new List<string>();

        /// <summary>
        /// Các bí danh (alias) lệnh do người dùng định nghĩa (ví dụ: "day" -> "time set day").
        /// </summary>
        public Dictionary<string, string> Aliases { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Các biến môi trường của phiên dùng để mở rộng <c>$var</c> / <c>${var}</c>.
        /// </summary>
        public Dictionary<string, string> EnvironmentVariables { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public event MessageAddingEventHandler MessageAdding;
        public event Action<MessageLogEntry> MessageAdded;

        public event Func<ComponentConsole, string, string[], bool> CommandExecuting;
        public event Action<ComponentConsole, string, string[], bool> CommandExecuted;

        public Game.Random m_random = new Game.Random();

        public void ClearLogs() => m_logs.Clear();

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

        public bool IsCommand(string input) => !string.IsNullOrWhiteSpace(input) && input.StartsWith("/");

        public IReadOnlyDictionary<string, string> BuildEffectiveVariables(ComponentConsole executor)
        {
            CommandSource source = executor != null
                ? CommandSource.FromPlayer(this, executor)
                : CommandSource.FromSystem(this);
            return BuildEffectiveVariables(source);
        }

        public IReadOnlyDictionary<string, string> BuildEffectiveVariables(CommandSource source)
        {
            Dictionary<string, string> vars = new Dictionary<string, string>(EnvironmentVariables, StringComparer.OrdinalIgnoreCase);

            if (source != null)
            {
                vars["source"] = source.Name;

                Vector3 pos = source.Position;
                string sx = pos.X.ToString("0.##", CultureInfo.InvariantCulture);
                string sy = pos.Y.ToString("0.##", CultureInfo.InvariantCulture);
                string sz = pos.Z.ToString("0.##", CultureInfo.InvariantCulture);
                vars["x"] = sx;
                vars["y"] = sy;
                vars["z"] = sz;
                vars["pos"] = $"{sx} {sy} {sz}";

                if (source.Player != null)
                    vars["player"] = source.Player.PlayerData?.Name ?? "Player";
            }

            if (m_subsystemGameInfo != null)
            {
                vars["seed"] = m_subsystemGameInfo.WorldSeed.ToString(CultureInfo.InvariantCulture);
                vars["time"] = m_subsystemGameInfo.TotalElapsedGameTime.ToString("0.0", CultureInfo.InvariantCulture);
                if (m_subsystemGameInfo.WorldSettings != null)
                    vars["gamemode"] = m_subsystemGameInfo.WorldSettings.GameMode.ToString();
            }

            return vars;
        }

        /// <summary>
        /// Điểm vào chuẩn cho Command Block (Impulse / Chain / Repeat): thực thi lệnh tại tọa độ khối
        /// thông qua Mojang Brigadier 1.3.11 và trả về <see cref="CommandExecutionResult" />.
        /// </summary>
        public CommandExecutionResult ExecuteCommandBlock(
            Vector3 blockPosition,
            string commandText,
            string blockName = "CommandBlock",
            bool silent = false,
            bool mirrorToConsole = false,
            int permissionLevel = 2)
        {
            CommandSource source = CommandSource.FromCommandBlock(
                this, blockPosition, blockName, silent, permissionLevel);
            return ExecuteCommandFromSource(source, commandText, mirrorToConsole);
        }

        /// <summary>
        /// Thực thi một lệnh hoặc chuỗi lệnh nối tiếp (<c>;</c> / <c>&amp;&amp;</c>) từ bất kỳ <see cref="CommandSource" /> nào
        /// bằng <see cref="CommandDispatcher{TSource}" /> của Mojang Brigadier 1.3.11.
        /// </summary>
        public CommandExecutionResult ExecuteCommandFromSource(
            CommandSource source,
            string commandText,
            bool mirrorToConsole = false)
        {
            if (string.IsNullOrWhiteSpace(commandText))
                return CommandExecutionResult.Fail("Empty command.");

            if (CommandManager.Dispatcher == null)
                CommandManager.Initialize();

            CommandSource effectiveSource = source ?? CommandSource.FromSystem(this);
            IReadOnlyDictionary<string, string> effectiveVars = BuildEffectiveVariables(effectiveSource);
            List<ChainedCommandSegment> segments = CommandTokenizer.SplitChainedCommandSegments(commandText);

            bool allSucceeded = true;
            bool previousSucceeded = true;
            int totalSuccessCount = 0;
            int lastExitCode = 0;
            List<string> outputs = new List<string>();
            List<string> errors = new List<string>();

            bool useBlockConsole = effectiveSource.SourceType == CommandSourceType.CommandBlock || effectiveSource.Silent;

            foreach (ChainedCommandSegment chained in segments)
            {
                if (chained.RequirePreviousSuccess && !previousSucceeded)
                    break;

                string segment = chained.Command.Trim();
                if (segment.StartsWith("/"))
                    segment = segment.Substring(1).TrimStart();

                if (string.IsNullOrWhiteSpace(segment))
                    continue;

                segment = CommandTokenizer.ExpandVariables(segment, effectiveVars);

                // Mở rộng alias do người dùng định nghĩa nếu từ đầu tiên khớp
                string[] headSplit = segment.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                if (headSplit.Length > 0 && Aliases.TryGetValue(headSplit[0], out string aliasExpansion))
                {
                    string expanded = CommandTokenizer.ExpandVariables(aliasExpansion, effectiveVars);
                    segment = headSplit.Length > 1 ? $"{expanded} {headSplit[1]}" : expanded;
                    headSplit = segment.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                }

                string cmdName = headSplit.Length > 0 ? headSplit[0].ToLowerInvariant() : string.Empty;
                string[] rawArgs = headSplit.Length > 1
                    ? headSplit[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    : Array.Empty<string>();

                // Gọi hook tiền thực thi
                Func<ComponentConsole, string, string[], bool> handlers = CommandExecuting;
                if (handlers != null)
                {
                    bool cancelled = false;
                    foreach (Func<ComponentConsole, string, string[], bool> handler in handlers.GetInvocationList())
                    {
                        if (!handler(effectiveSource.Executor, cmdName, rawArgs))
                        {
                            cancelled = true;
                            break;
                        }
                    }
                    if (cancelled)
                        continue;
                }

                IConsole console = effectiveSource.Console ?? (useBlockConsole
                    ? (IConsole)new CommandBlockConsole(effectiveSource, mirrorToConsole)
                    : new SurvivalcraftConsole(effectiveSource));

                CommandSource runSource = effectiveSource.WithConsole(console);
                console.ResetColor();
                console.SuccessCount = 0;

                int exitCode = 0;
                try
                {
                    int brigadierResult = CommandManager.Dispatcher.Execute(segment, runSource);
                    console.SuccessCount = brigadierResult;
                    exitCode = brigadierResult > 0 ? 0 : 1;
                }
                catch (CommandSyntaxException ex)
                {
                    console.WriteError(ex.Message);
                    exitCode = 1;
                }
                catch (Exception ex)
                {
                    console.WriteError($"Command error: {ex.Message}");
                    exitCode = 1;
                }

                CommandExecutionResult segResult;
                if (console is CommandBlockConsole cbConsole)
                {
                    segResult = cbConsole.ToResult(exitCode);
                }
                else
                {
                    if (console is SurvivalcraftConsole scConsole)
                        scConsole.FlushAll();
                    bool ok = exitCode == 0;
                    segResult = new CommandExecutionResult(ok, ok ? Math.Max(1, console.SuccessCount) : 0, exitCode);
                }

                runSource.NotifyResult(segResult);

                previousSucceeded = segResult.Success;
                allSucceeded &= segResult.Success;
                totalSuccessCount += segResult.SuccessCount;
                lastExitCode = segResult.ExitCode;

                if (!string.IsNullOrWhiteSpace(segResult.LastOutput))
                    outputs.Add(segResult.LastOutput);
                if (!string.IsNullOrWhiteSpace(segResult.ErrorOutput))
                    errors.Add(segResult.ErrorOutput);

                CommandExecuted?.Invoke(effectiveSource.Executor, cmdName, rawArgs, segResult.Success);
            }

            return new CommandExecutionResult(
                allSucceeded,
                allSucceeded ? totalSuccessCount : 0,
                allSucceeded ? 0 : (lastExitCode == 0 ? 1 : lastExitCode),
                string.Join("\n", outputs),
                string.Join("\n", errors));
        }

        public bool ExecuteCommand(ComponentConsole executor, string commandText)
        {
            if (!IsCommand(commandText))
                return false;

            CommandSource source = executor != null
                ? CommandSource.FromPlayer(this, executor)
                : CommandSource.FromSystem(this);

            return ExecuteCommandFromSource(source, commandText, mirrorToConsole: true).Success;
        }

        public virtual Color GetColor(MessageType type)
        {
            switch (type)
            {
                case MessageType.Chat: return Color.White;
                case MessageType.Command: return ColorPalette.GameAccentColor;
                case MessageType.Info: return Color.LightGray;
                case MessageType.Warning: return Color.Yellow;
                case MessageType.Error: return new Color(255, 90, 90);
                default: return Color.White;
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

            if (CommandManager.Dispatcher == null)
                CommandManager.Initialize();
        }

        public override void Save(ValuesDictionary valuesDictionary)
        {
            base.Save(valuesDictionary);
        }
    }
}
