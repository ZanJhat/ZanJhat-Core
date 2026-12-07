using Engine;
using Game;

namespace ZanJhat.Core
{
    public class StunEffect : VanillaSyncEffect
    {
        public override string Name => "Stun";
        public override string IconPath => "Textures/Effects/Stun";
        public override EffectType EffectType => EffectType.Debuff;
        public override bool NeedSave => false;

        public StunEffect(ComponentEffect owner, double duration)
          : base(owner, duration)
        {
        }

        protected override bool HasVanillaComponent => ComponentLocomotion != null;

        protected override float VanillaRemaining
        {
            get => ComponentLocomotion.StunTime;
            set => ComponentLocomotion.StunTime = value;
        }
    }
}
