using Engine;
using Game;

namespace ZanJhat.Core
{
    public class FluEffect : VanillaSyncEffect
    {
        public override string Name => "Flu";
        public override string IconPath => "Textures/Effects/Flu";
        public override EffectType EffectType => EffectType.Debuff;
        public override bool NeedSave => false;

        public FluEffect(ComponentEffect owner, double duration)
          : base(owner, duration)
        {
        }

        protected override bool HasVanillaComponent => ComponentFlu != null;

        protected override float VanillaRemaining
        {
            get => ComponentFlu.m_fluDuration;
            set => ComponentFlu.m_fluDuration = value;
        }
    }
}
