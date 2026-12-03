using System.Collections.Generic;
using Engine;
using Game;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    public class GlowingEffect : Effect
    {
        public override string Name => "Glowing";
        public override string IconPath => "Textures/Effects/Glowing";
        public override EffectType EffectType => EffectType.Normal;
        public override bool NeedSave => true;
        public override Color AccentColor => GlowColor;

        private static readonly int[] s_drawOrders = { OutlineRenderer.QueueDrawOrder, OutlineRenderer.FlushDrawOrder };
        public override int[] DrawOrders => s_drawOrders;

        /// <summary>Màu viền phát sáng (mặc định trắng thuần, có thể tùy chỉnh theo đội hoặc mod).</summary>
        public Color GlowColor { get; set; } = Color.White;

        private List<ComponentModel> m_targetModels;

        public List<ComponentModel> TargetModels
        {
            get
            {
                if (m_targetModels == null && Owner != null)
                {
                    m_targetModels = new List<ComponentModel>();

                    ComponentModel bodyModel = ComponentCreatureModel ?? ComponentModel;
                    if (bodyModel != null)
                        m_targetModels.Add(bodyModel);

                    ComponentModel outerClothing = Owner.Entity.FindComponent<ComponentOuterClothingModel>();
                    if (outerClothing != null)
                        m_targetModels.Add(outerClothing);
                }

                return m_targetModels;
            }
        }

        public GlowingEffect(ComponentEffect owner, double duration)
            : base(owner, duration)
        {
        }

        public override void Save(ValuesDictionary valuesDictionary)
        {
            base.Save(valuesDictionary);
            valuesDictionary.SetValue("GlowColor", GlowColor);
        }

        public override void Load(ValuesDictionary valuesDictionary)
        {
            base.Load(valuesDictionary);
            GlowColor = valuesDictionary.GetValue("GlowColor", Color.White);
        }

        public override void Draw(Camera camera, int drawOrder)
        {
            if (drawOrder == OutlineRenderer.QueueDrawOrder)
            {
                OutlineRenderer.QueueModels(TargetModels, GlowColor);
            }
            else if (drawOrder == OutlineRenderer.FlushDrawOrder)
            {
                OutlineRenderer.Flush(camera);
            }
        }
    }
}
