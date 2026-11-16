using System.Linq;
using Game;

namespace ZanJhat.Core
{
    [Command("effect", Description = "Manages ZanJhat Core status effects on players.", Category = "Effect")]
    public class EffectCommand : ContainerCommandStub
    {
    }

    [Command("effect add", Description = "Applies a status effect registered in EffectManager to target player(s).", Category = "Effect")]
    public class EffectAddCommand : SyncCommand
    {
        [CommandParameter(0, Name = "effectName", Description = "Effect name (e.g. 'Glowing', 'On Fire', 'Flu', 'Sickness').")]
        public string EffectName { get; set; }

        [CommandParameter(1, Name = "duration", IsRequired = false, Description = "Duration in seconds.")]
        [RangeValidator(0.5, 86400)]
        public double Duration { get; set; } = 15.0;

        [CommandOption("target", 't', Description = "Target player selector (@s, @a, @p, @r, or player name).")]
        public PlayerTarget Target { get; set; } = PlayerTarget.Self;

        public override void Execute(IConsole console)
        {
            var players = Target.Resolve(console);
            if (players.Count == 0)
            {
                throw new CommandException($"No target player found for '{Target}'.");
            }

            foreach (ComponentPlayer player in players)
            {
                ComponentEffect compEffect = player.Entity?.FindComponent<ComponentEffect>();
                if (compEffect == null)
                {
                    throw new CommandException($"Player '{player.PlayerData?.Name}' does not have a ComponentEffect.");
                }

                Effect effect = EffectManager.CreateEffect(EffectName, compEffect, Duration);
                if (effect == null)
                {
                    throw new CommandException(
                        $"Effect '{EffectName}' is not registered. Built-in effects: 'Glowing', 'On Fire', 'Flu', 'Sickness'.");
                }

                compEffect.AddEffect(effect);
                console.WriteSuccess($"Applied effect '{effect.Name}' ({Duration:0.#}s) to {player.PlayerData?.Name ?? "Player"}.");
            }
        }
    }

    [Command("effect clear", Description = "Removes active status effects from target player(s).", Category = "Effect")]
    public class EffectClearCommand : SyncCommand
    {
        [CommandOption("target", 't', Description = "Target player selector (@s, @a, @p, @r, or player name).")]
        public PlayerTarget Target { get; set; } = PlayerTarget.Self;

        public override void Execute(IConsole console)
        {
            var players = Target.Resolve(console);
            if (players.Count == 0)
            {
                throw new CommandException($"No target player found for '{Target}'.");
            }

            foreach (ComponentPlayer player in players)
            {
                ComponentEffect compEffect = player.Entity?.FindComponent<ComponentEffect>();
                if (compEffect == null)
                    continue;

                Effect[] current = compEffect.Effects.ToArray();
                foreach (Effect eff in current)
                {
                    compEffect.RemoveEffect(eff);
                }

                console.WriteSuccess($"Cleared {current.Length} effect(s) from {player.PlayerData?.Name ?? "Player"}.");
            }
        }
    }

    [Command("effect list", Description = "Lists active status effects on the executing player.", Category = "Effect")]
    public class EffectListCommand : SyncCommand
    {
        public override void Execute(IConsole console)
        {
            ComponentPlayer player = RequirePlayer(console);
            ComponentEffect compEffect = player.Entity?.FindComponent<ComponentEffect>();
            if (compEffect == null || compEffect.Effects.Count == 0)
            {
                console.WriteInfo("No active status effects.");
                return;
            }

            double now = console.SubsystemConsole.m_subsystemGameInfo.TotalElapsedGameTime;
            foreach (Effect eff in compEffect.Effects)
            {
                double rem = System.Math.Max(0.0, eff.EndTime - now);
                console.WriteRichText(
                    $"  <color=95,235,255>{eff.Name}</color> [{eff.EffectType}] - Remaining: <color=255,230,85>{rem:0.0}s</color>");
            }
        }
    }
}
