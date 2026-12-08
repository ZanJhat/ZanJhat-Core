using System;
using Engine;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    public enum CommandSourceType
    {
        System = 0,
        Player = 1,
        CommandBlock = 2,
        Entity = 3
    }

    public sealed class CommandExecutionResult
    {
        public bool Success { get; }
        public int SuccessCount { get; }
        public int ExitCode { get; }
        public string LastOutput { get; }
        public string ErrorOutput { get; }

        public CommandExecutionResult(bool success, int successCount, int exitCode, string lastOutput = null, string errorOutput = null)
        {
            Success = success;
            SuccessCount = successCount;
            ExitCode = exitCode;
            LastOutput = lastOutput ?? string.Empty;
            ErrorOutput = errorOutput ?? string.Empty;
        }

        public static CommandExecutionResult Ok(int successCount = 1, string lastOutput = null) =>
            new CommandExecutionResult(true, Math.Max(0, successCount), 0, lastOutput, string.Empty);

        public static CommandExecutionResult Fail(string errorOutput, int exitCode = 1, string lastOutput = null) =>
            new CommandExecutionResult(false, 0, exitCode == 0 ? 1 : exitCode, lastOutput, errorOutput);
    }

    public sealed class CommandSource
    {
        public CommandSourceType SourceType { get; }
        public string Name { get; }
        public Vector3 Position { get; }
        public Vector2 Rotation { get; }
        public Entity Entity { get; }
        public ComponentPlayer Player { get; }
        public ComponentConsole Executor { get; }
        public SubsystemConsole SubsystemConsole { get; }
        public Project Project => SubsystemConsole?.Project ?? Executor?.Project ?? Entity?.Project;
        public int PermissionLevel { get; }
        public bool Silent { get; }
        public Action<CommandExecutionResult> ResultCallback { get; }
        public IConsole Console { get; }

        public CommandSource(
            CommandSourceType sourceType,
            string name,
            Vector3 position,
            Vector2 rotation,
            Entity entity,
            ComponentPlayer player,
            ComponentConsole executor,
            SubsystemConsole subsystemConsole,
            int permissionLevel = 2,
            bool silent = false,
            Action<CommandExecutionResult> resultCallback = null,
            IConsole console = null)
        {
            SourceType = sourceType;
            Name = string.IsNullOrWhiteSpace(name) ? sourceType.ToString() : name;
            Position = position;
            Rotation = rotation;
            Entity = entity;
            Player = player;
            Executor = executor;
            SubsystemConsole = subsystemConsole;
            PermissionLevel = permissionLevel;
            Silent = silent;
            ResultCallback = resultCallback;
            Console = console;
        }

        public static CommandSource FromPlayer(SubsystemConsole subsystemConsole, ComponentConsole executor, int permissionLevel = 4)
        {
            ComponentPlayer player = executor?.m_componentPlayer;
            Entity entity = player?.Entity ?? executor?.Entity;
            ComponentBody body = player?.ComponentBody ?? executor?.m_componentBody ?? entity?.FindComponent<ComponentBody>();
            ComponentLocomotion loco = player?.ComponentLocomotion ?? entity?.FindComponent<ComponentLocomotion>();
            return new CommandSource(
                CommandSourceType.Player,
                player?.PlayerData?.Name ?? "Player",
                body?.Position ?? Vector3.Zero,
                loco?.LookAngles ?? Vector2.Zero,
                entity,
                player,
                executor,
                subsystemConsole,
                permissionLevel);
        }

        public static CommandSource FromCommandBlock(
            SubsystemConsole subsystemConsole,
            Vector3 blockPosition,
            string blockName = "CommandBlock",
            bool silent = false,
            int permissionLevel = 2,
            Action<CommandExecutionResult> resultCallback = null)
        {
            return new CommandSource(
                CommandSourceType.CommandBlock,
                string.IsNullOrWhiteSpace(blockName) ? "CommandBlock" : blockName,
                blockPosition,
                Vector2.Zero,
                null, null, null,
                subsystemConsole,
                permissionLevel,
                silent,
                resultCallback);
        }

        public static CommandSource FromSystem(SubsystemConsole subsystemConsole, int permissionLevel = 4)
        {
            return new CommandSource(
                CommandSourceType.System,
                "System",
                Vector3.Zero,
                Vector2.Zero,
                null, null, null,
                subsystemConsole,
                permissionLevel);
        }

        public bool HasPermission(int requiredLevel) => PermissionLevel >= requiredLevel;

        public ComponentPlayer RequirePlayer()
        {
            if (Player == null)
                throw new CommandException("This command must be executed by or targeting an in-game player.");
            return Player;
        }

        public CommandSource WithPosition(Vector3 position) =>
            new CommandSource(SourceType, Name, position, Rotation, Entity, Player, Executor, SubsystemConsole, PermissionLevel, Silent, ResultCallback, Console);

        public CommandSource WithRotation(Vector2 rotation) =>
            new CommandSource(SourceType, Name, Position, rotation, Entity, Player, Executor, SubsystemConsole, PermissionLevel, Silent, ResultCallback, Console);

        public CommandSource WithEntity(Entity entity)
        {
            ComponentPlayer player = entity?.FindComponent<ComponentPlayer>();
            ComponentConsole compConsole = entity?.FindComponent<ComponentConsole>() ?? Executor;
            ComponentCreature creature = entity?.FindComponent<ComponentCreature>();
            string name = player?.PlayerData?.Name ?? creature?.DisplayName ?? entity?.ValuesDictionary?.DatabaseObject?.Name ?? Name;
            CommandSourceType type = player != null ? CommandSourceType.Player : (entity != null ? CommandSourceType.Entity : SourceType);
            return new CommandSource(type, name, Position, Rotation, entity, player, compConsole, SubsystemConsole, PermissionLevel, Silent, ResultCallback, Console);
        }

        public CommandSource WithPositionAndRotationFromEntity(Entity entity)
        {
            if (entity == null) return this;
            ComponentBody body = entity.FindComponent<ComponentBody>();
            ComponentLocomotion loco = entity.FindComponent<ComponentLocomotion>();
            return new CommandSource(SourceType, Name, body?.Position ?? Position, loco?.LookAngles ?? Rotation, Entity, Player, Executor, SubsystemConsole, PermissionLevel, Silent, ResultCallback, Console);
        }

        public CommandSource WithPermissionLevel(int level) =>
            new CommandSource(SourceType, Name, Position, Rotation, Entity, Player, Executor, SubsystemConsole, level, Silent, ResultCallback, Console);

        public CommandSource WithSilent(bool silent = true) =>
            new CommandSource(SourceType, Name, Position, Rotation, Entity, Player, Executor, SubsystemConsole, PermissionLevel, silent, ResultCallback, Console);

        public CommandSource WithResultCallback(Action<CommandExecutionResult> callback) =>
            new CommandSource(SourceType, Name, Position, Rotation, Entity, Player, Executor, SubsystemConsole, PermissionLevel, Silent, callback, Console);

        public CommandSource WithConsole(IConsole console) =>
            new CommandSource(SourceType, Name, Position, Rotation, Entity, Player, Executor, SubsystemConsole, PermissionLevel, Silent, ResultCallback, console);

        public void NotifyResult(CommandExecutionResult result) => ResultCallback?.Invoke(result);
    }

    // Mod phụ thuộc triển khai interface này để tự động đăng ký lệnh khi CommandManager quét ModsManager.Dlls.
    public interface ICommandRegistrar
    {
        void Register(CommandDispatcher<CommandSource> dispatcher);
    }

    public static class Commands
    {
        public static LiteralArgumentBuilder<CommandSource> Literal(string name, string description = null)
        {
            LiteralArgumentBuilder<CommandSource> builder = LiteralArgumentBuilder<CommandSource>.Create(name);
            if (!string.IsNullOrEmpty(description))
                builder.WithDescription(description);
            return builder;
        }

        public static RequiredArgumentBuilder<CommandSource, T> Argument<T>(string name, IArgumentType<T> type, string description = null)
        {
            RequiredArgumentBuilder<CommandSource, T> builder = RequiredArgumentBuilder<CommandSource, T>.Create(name, type);
            if (!string.IsNullOrEmpty(description))
                builder.WithDescription(description);
            return builder;
        }

        public static LiteralCommandNode<CommandSource> RegisterAlias(
            CommandDispatcher<CommandSource> dispatcher,
            string aliasName,
            LiteralCommandNode<CommandSource> target)
        {
            return dispatcher.Register(
                Literal(aliasName, $"Alias của /{target.Name}")
                    .Requires(target.Requirement) // Redirect bỏ qua Requirement của nút đích, nên alias phải tự mang theo quyền
                    .Redirect(target));
        }
    }
}
