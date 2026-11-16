using System;
using System.Globalization;
using Engine;
using Game;

namespace ZanJhat.Core
{
    [Command("time", Description = "Queries or modifies the world time of day.", Category = "World")]
    public class TimeCommand : SyncCommand
    {
        public override void Execute(IConsole console)
        {
            SubsystemTimeOfDay tod = console.Project?.FindSubsystem<SubsystemTimeOfDay>(true);
            SubsystemGameInfo info = console.SubsystemConsole?.m_subsystemGameInfo;
            if (tod == null || info == null)
                throw new CommandException("SubsystemTimeOfDay is unavailable.");

            console.WriteRichText(
                $"World Day: <color=95,235,255>{tod.Day:0.00}</color> | " +
                $"TimeOfDay: <color=255,230,85>{tod.TimeOfDay:0.000}</color> | " +
                $"Elapsed: <color=90,235,105>{info.TotalElapsedGameTime:0.0}s</color> " +
                $"(Subcommands: <color=95,235,255>/time set</color>, <color=95,235,255>/time add</color>)");
        }
    }

    [Command("time set", Description = "Sets the time of day using a preset (dawn, day, dusk, night) or normalized value (0.0 - 1.0).", Category = "World")]
    public class TimeSetCommand : SyncCommand
    {
        [CommandParameter(0, Name = "value", Description = "Preset ('dawn', 'day', 'noon', 'dusk', 'night', 'midnight') or float (0.0..1.0).")]
        public string Value { get; set; }

        public override void Execute(IConsole console)
        {
            SubsystemTimeOfDay tod = console.Project?.FindSubsystem<SubsystemTimeOfDay>(true);
            SubsystemGameInfo info = console.SubsystemConsole?.m_subsystemGameInfo;
            if (tod == null || info == null)
                throw new CommandException("SubsystemTimeOfDay is unavailable.");

            float targetTimeOfDay;
            switch (Value?.Trim().ToLowerInvariant())
            {
                case "dawn":
                case "sunrise":
                    targetTimeOfDay = tod.Middawn;
                    break;
                case "day":
                case "noon":
                case "midday":
                    targetTimeOfDay = tod.Midday;
                    break;
                case "dusk":
                case "sunset":
                    targetTimeOfDay = tod.Middusk;
                    break;
                case "night":
                case "midnight":
                    targetTimeOfDay = tod.Midnight;
                    break;
                default:
                    if (!float.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out targetTimeOfDay))
                    {
                        throw new CommandException(
                            $"Invalid time '{Value}'. Use 'dawn', 'day', 'dusk', 'night', or a value between 0.0 and 1.0.");
                    }
                    targetTimeOfDay = IntervalUtils.Normalize(targetTimeOfDay);
                    break;
            }

            float current = tod.TimeOfDay;
            float delta = IntervalUtils.Interval(current, targetTimeOfDay);
            tod.TimeOfDayOffset += delta;

            console.WriteSuccess($"Time of day set to {targetTimeOfDay:0.000}.");
        }
    }

    [Command("time add", Description = "Advances the world time by the specified number of seconds.", Category = "World")]
    public class TimeAddCommand : SyncCommand
    {
        [CommandParameter(0, Name = "seconds", Description = "Seconds to add to TotalElapsedGameTime.")]
        public double Seconds { get; set; }

        public override void Execute(IConsole console)
        {
            SubsystemGameInfo info = console.SubsystemConsole?.m_subsystemGameInfo;
            if (info == null)
                throw new CommandException("SubsystemGameInfo is unavailable.");

            info.TotalElapsedGameTime += Seconds;
            console.WriteSuccess($"Advanced world time by {Seconds:0.#}s (Total: {info.TotalElapsedGameTime:0.0}s).");
        }
    }
}
