using System.Collections.Generic;
using Engine;
using Game;

namespace ZanJhat.Core
{
    [Command("tp", Description = "Teleports player(s) to target coordinates (supports '~' relative offsets and look angles).", Aliases = new[] { "teleport" }, Category = "Player")]
    public class TeleportCommand : SyncCommand
    {
        [CommandParameter(0, Name = "x", Description = "Target X coordinate or relative offset (e.g. 120 or ~10).")]
        public RelativeCoord X { get; set; }

        [CommandParameter(1, Name = "y", Description = "Target Y coordinate or relative offset (e.g. 68 or ~5).")]
        public RelativeCoord Y { get; set; }

        [CommandParameter(2, Name = "z", Description = "Target Z coordinate or relative offset (e.g. -45 or ~).")]
        public RelativeCoord Z { get; set; }

        [CommandParameter(3, Name = "yaw", IsRequired = false, Description = "Optional camera yaw angle in degrees.")]
        public float? PositionalYaw { get; set; }

        [CommandParameter(4, Name = "pitch", IsRequired = false, Description = "Optional camera pitch angle in degrees.")]
        public float? PositionalPitch { get; set; }

        [CommandOption("yaw", 'y', Description = "Set camera yaw angle in degrees.")]
        public float? YawOption { get; set; }

        [CommandOption("pitch", 'p', Description = "Set camera pitch angle in degrees.")]
        public float? PitchOption { get; set; }

        [CommandOption("target", 't', Description = "Target player selector (@s, @a, @p, @r, or player name).")]
        public PlayerTarget Target { get; set; } = PlayerTarget.Self;

        public override void Execute(IConsole console)
        {
            List<ComponentPlayer> targets = Target.Resolve(console);
            if (targets.Count == 0)
            {
                throw new CommandException($"No matching player found for selector '{Target}'.");
            }

            float? finalYaw = YawOption ?? PositionalYaw;
            float? finalPitch = PitchOption ?? PositionalPitch;

            foreach (ComponentPlayer targetPlayer in targets)
            {
                ComponentBody body = targetPlayer.ComponentBody ?? targetPlayer.Entity?.FindComponent<ComponentBody>();
                if (body == null)
                    continue;

                Vector3 currentPos = body.Position;
                float destX = X.Resolve(currentPos.X);
                float destY = Y.Resolve(currentPos.Y);
                float destZ = Z.Resolve(currentPos.Z);

                body.Position = new Vector3(destX, destY, destZ);
                body.Velocity = Vector3.Zero;

                ComponentLocomotion locomotion = targetPlayer.ComponentLocomotion ?? targetPlayer.Entity?.FindComponent<ComponentLocomotion>();
                if (locomotion != null && (finalYaw.HasValue || finalPitch.HasValue))
                {
                    float yawRad = finalYaw.HasValue
                        ? MathUtils.DegToRad(finalYaw.Value)
                        : locomotion.LookAngles.X;

                    float pitchRad = finalPitch.HasValue
                        ? MathUtils.DegToRad(finalPitch.Value)
                        : locomotion.LookAngles.Y;

                    locomotion.LookAngles = new Vector2(yawRad, pitchRad);
                    body.Rotation = Quaternion.CreateFromYawPitchRoll(yawRad, pitchRad, 0f);
                }

                string playerName = targetPlayer.PlayerData?.Name ?? "Player";
                console.WriteSuccess($"Teleported {playerName} to ({destX:0.##}, {destY:0.##}, {destZ:0.##}).");
            }
        }
    }
}
