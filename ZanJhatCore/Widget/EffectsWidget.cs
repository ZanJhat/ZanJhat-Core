using System.Collections.Generic;
using System.Xml.Linq;
using Engine;
using Game;

namespace ZanJhat.Core
{
    public class EffectsWidget : CanvasWidget
    {
        public ComponentEffect m_componentEffect;
        public StackPanelWidget m_effectsPanel;

        private int m_lastGuiVersion = -1;
        private readonly List<(Effect Effect, LabelWidget NameLabel, LabelWidget TimeLabel)> m_rows = new();

        public EffectsWidget(ComponentEffect componentEffect)
        {
            m_componentEffect = componentEffect;
            XElement node = ContentManager.Get<XElement>("Widgets/EffectsWidget");
            LoadContents(this, node);

            m_effectsPanel = Children.Find<StackPanelWidget>("EffectsPanel");

            UpdateEffectsPanel();
            m_lastGuiVersion = m_componentEffect?.GuiVersion ?? 0;
        }

        public void UpdateEffectsPanel()
        {
            if (m_effectsPanel == null || m_componentEffect == null)
                return;

            m_effectsPanel.Children.Clear();
            m_rows.Clear();

            for (int i = m_componentEffect.Effects.Count - 1; i >= 0; i--)
            {
                Effect effect = m_componentEffect.Effects[i];
                if (!effect.ShowIcon)
                    continue;

                CanvasWidget effectWidget = new CanvasWidget
                {
                    Size = new Vector2(float.PositiveInfinity, 96f),
                    Margin = new Vector2(20f, 10f)
                };
                m_effectsPanel.Children.Add(effectWidget);

                RectangleWidget background = new RectangleWidget
                {
                    OutlineThickness = 2f,
                    FillColor = new Color(33, 33, 33),
                    OutlineColor = effect.AccentColor
                };
                effectWidget.Children.Add(background);

                StackPanelWidget row = new StackPanelWidget
                {
                    Direction = LayoutDirection.Horizontal,
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center,
                    Margin = new Vector2(10f)
                };
                effectWidget.Children.Add(row);

                Subtexture icon = ContentManager.Get<Subtexture>(effect.IconPath, null, false);
                if (icon == null)
                {
                    Log.Warning($"[Effect] {effect.IconPath} is missing. Use fallback");
                    icon = ContentManager.Get<Subtexture>("Textures/Gui/Unavailable");
                }

                RectangleWidget iconWidget = new RectangleWidget
                {
                    Size = new Vector2(76f),
                    OutlineColor = Color.Transparent,
                    FillColor = Color.White,
                    TextureLinearFilter = false,
                    Subtexture = icon,
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center
                };
                row.Children.Add(iconWidget);

                StackPanelWidget col = new StackPanelWidget
                {
                    Direction = LayoutDirection.Vertical,
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center,
                    Margin = new Vector2(10f, 0f)
                };
                row.Children.Add(col);

                LabelWidget nameLabel = new LabelWidget
                {
                    Color = Color.White,
                    FontScale = 1f,
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center,
                    Text = FormatEffectTitle(effect)
                };
                col.Children.Add(nameLabel);

                LabelWidget timeLabel = new LabelWidget
                {
                    Color = Color.LightGray,
                    FontScale = 0.75f,
                    HorizontalAlignment = WidgetAlignment.Near,
                    VerticalAlignment = WidgetAlignment.Center,
                    Text = FormatRemainingTime(effect)
                };
                col.Children.Add(timeLabel);

                m_rows.Add((effect, nameLabel, timeLabel));
            }
        }

        public override void Update()
        {
            if (m_componentEffect == null || !m_componentEffect.IsAddedToProject)
            {
                ParentWidget?.Children.Remove(this);
                return;
            }

            if (m_lastGuiVersion != m_componentEffect.GuiVersion)
            {
                UpdateEffectsPanel();
                m_lastGuiVersion = m_componentEffect.GuiVersion;
            }

            UpdateLabels();
        }

        public void UpdateLabels()
        {
            for (int i = 0; i < m_rows.Count; i++)
            {
                (Effect effect, LabelWidget nameLabel, LabelWidget timeLabel) = m_rows[i];
                nameLabel.Text = FormatEffectTitle(effect);
                timeLabel.Text = FormatRemainingTime(effect);
            }
        }

        private static string FormatEffectTitle(Effect effect)
        {
            if (effect is StackEffect stack)
                return $"{effect.Name} x{stack.CurrentStack}";
            if (effect is LevelEffect level)
                return $"{effect.Name} Lv {level.CurrentLevel}";
            return effect.Name;
        }

        private static string FormatRemainingTime(Effect effect)
        {
            if (effect.IsInfinite)
                return "∞";

            double remaining = effect.RemainingTime;
            return TimeUtils.FormatTime((float)MathUtils.Max(0.0, remaining), TimeUtils.TimeFormat.Short);
        }
    }
}
