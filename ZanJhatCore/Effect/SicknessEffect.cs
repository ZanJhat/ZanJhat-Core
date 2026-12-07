using Engine;
using Game;

namespace ZanJhat.Core
{
    public class SicknessEffect : VanillaSyncEffect
    {
        public override string Name => "Sickness";
        public override string IconPath => "Textures/Effects/Sickness";
        public override EffectType EffectType => EffectType.Debuff;
        public override bool NeedSave => false;

        public SicknessEffect(ComponentEffect owner, double duration)
          : base(owner, duration)
        {
        }

        protected override bool HasVanillaComponent => ComponentSickness != null;

        protected override float VanillaRemaining
        {
            get => ComponentSickness.m_sicknessDuration;
            set => ComponentSickness.m_sicknessDuration = value;
        }
    }
}
