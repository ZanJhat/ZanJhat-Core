using Game;

namespace ZanJhat.Core
{
    [Command("heal", Description = "Restores health, stamina, food, and cures sickness/flu for target player(s).", Category = "Player")]
    public class HealCommand : SyncCommand
    {
        [CommandParameter(0, Name = "amount", IsRequired = false, Description = "Health fraction to restore (0.0 - 1.0). Defaults to 1.0 (full heal).")]
        [RangeValidator(0.01, 100.0)]
        public float Amount { get; set; } = 1f;

        [CommandOption("vitals", 'v', Description = "Also restore food, stamina, sleep, and cure sickness/flu.")]
        public bool RestoreVitals { get; set; } = true;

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
                ComponentHealth health = player.ComponentHealth;
                if (health != null)
                {
                    health.Heal(Amount);
                }

                if (RestoreVitals)
                {
                    ComponentVitalStats vitals = player.ComponentVitalStats;
                    if (vitals != null)
                    {
                        vitals.Food = 1f;
                        vitals.Stamina = 1f;
                        vitals.Sleep = 1f;
                        vitals.Wetness = 0f;
                    }

                    if (player.ComponentSickness != null)
                        player.ComponentSickness.m_sicknessDuration = 0f;

                    if (player.ComponentFlu != null)
                        player.ComponentFlu.m_fluDuration = 0f;
                        
                    ComponentOnFire onFire = player.Entity.FindComponent<ComponentOnFire>(false);

                    if (onFire != null)
                        onFire.m_fireDuration = 0f;
                }

                console.WriteSuccess($"Healed {player.PlayerData?.Name ?? "Player"} (Health: {(health?.Health ?? 1f) * 100f:0}%).");
            }
        }
    }
}
