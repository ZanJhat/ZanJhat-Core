using GameEntitySystem;
using Engine;
using Game;

namespace ZanJhat.Core
{
    public class OnFireEffect : VanillaSyncEffect
    {
        public override string Name => "On Fire";
        public override string IconPath => "Textures/Effects/OnFire";
        public override EffectType EffectType => EffectType.Debuff;
        public override bool NeedSave => false;

        public OnFireEffect(ComponentEffect owner, double duration)
          : base(owner, duration)
        {
        }

        protected override bool HasVanillaComponent => ComponentOnFire != null;

        protected override float VanillaRemaining
        {
            get => ComponentOnFire.m_fireDuration;
            set => ComponentOnFire.m_fireDuration = value;
        }

        protected override void ApplyToVanilla(float remaining)
        {
            // SetOnFire tự lấy max thời lượng; chỉ gán attacker khi nguồn là creature khác chủ thể
            Entity source = SourceEntity;
            ComponentCreature attacker = source != null && source != Owner.Entity ? source.FindComponent<ComponentCreature>() : null;
            ComponentOnFire.SetOnFire(attacker, remaining);
        }
    }
}
