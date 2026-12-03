using System;
using System.Collections.Generic;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    /// <summary>
    /// Component chuyên biệt cho người chơi (<c>Player</c>), kế thừa toàn bộ logic hiệu ứng từ <see cref="ComponentEffect" />
    /// và đảm nhiệm riêng phần giao diện HUD (thanh icon hiệu ứng, thanh tiến trình, neo vị trí, tỷ lệ Scale,
    /// mở hộp thoại chi tiết <see cref="EffectsWidget" /> và hook <see cref="EffectUiBuilt" />).
    /// </summary>
    public class ComponentPlayerEffect : ComponentEffect
    {
        public ComponentPlayer m_componentPlayer;
        public ComponentGui m_componentGui;

        public EffectSettings m_effectSettings;
        public float Scale => m_effectSettings?.Scale ?? 1f;

        public float m_lastScale;
        public LayoutDirection m_lastLayoutDirection;

        public AutoSizeCanvasWidget m_effectsWidget;
        public StackPanelWidget m_effectsPanel;

        private readonly List<(Effect Effect, ValueFillWidget Fill)> m_hudProgressItems = new();

        /// <summary>
        /// Hook cho UI HUD: cho phép mod khác tùy chỉnh <see cref="BitmapButtonWidget" /> của từng hiệu ứng
        /// (ví dụ: đổi màu viền, thêm nhãn phụ, gắn tooltip).
        /// </summary>
        public event Action<Effect, BitmapButtonWidget> EffectUiBuilt;

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap)
        {
            base.Load(valuesDictionary, idToEntityMap);

            m_componentPlayer = Entity.FindComponent<ComponentPlayer>();
            m_componentGui = Entity.FindComponent<ComponentGui>();

            m_effectSettings = CoreSettingsManager.EffectSettings;
            m_lastScale = Scale;
            m_lastLayoutDirection = m_effectSettings?.LayoutDirection ?? LayoutDirection.Horizontal;

            if (m_componentGui != null)
            {
                m_effectsWidget = m_componentGui.ControlsContainerWidget.Children.Find<AutoSizeCanvasWidget>("EffectsWidget", false);
                m_effectsPanel = m_componentGui.ControlsContainerWidget.Children.Find<StackPanelWidget>("EffectsPanel", false);

                if (m_effectsWidget == null || m_effectsPanel == null)
                    CreateEffectsWidget();
            }
        }

        public void CreateEffectsWidget()
        {
            if (m_componentGui == null)
                return;

            m_effectsWidget = new AutoSizeCanvasWidget
            {
                Name = "EffectsWidget"
            };

            m_effectsPanel = new StackPanelWidget
            {
                Name = "EffectsPanel",
                Direction = m_lastLayoutDirection,
                Margin = new Vector2(-4f * Scale)
            };
            m_effectsWidget.Children.Add(m_effectsPanel);

            m_componentGui.ControlsContainerWidget.Children.Insert(0, m_effectsWidget);
        }

        public override void Update(float dt)
        {
            base.Update(dt);

            if (m_effectSettings == null)
                return;

            // Kiểm tra Settings thay đổi
            if (m_effectSettings.Scale != m_lastScale || m_effectSettings.LayoutDirection != m_lastLayoutDirection)
            {
                m_lastScale = m_effectSettings.Scale;
                m_lastLayoutDirection = m_effectSettings.LayoutDirection;

                if (m_effectsPanel != null)
                {
                    m_effectsPanel.Direction = m_lastLayoutDirection;
                    m_effectsPanel.Margin = new Vector2(-4f * m_lastScale);
                }

                MarkGuiDirty();
            }

            if (m_componentGui != null && m_effectsWidget != null && m_effectsPanel != null)
            {
                WidgetUtils.SetAnchor(
                    m_effectsWidget,
                    m_componentGui.ControlsContainerWidget,
                    m_effectSettings.Anchor,
                    m_effectSettings.MarginX,
                    m_effectSettings.MarginY);

                for (int i = 0; i < m_effectsPanel.Children.Count; i++)
                {
                    if (m_effectsPanel.Children[i] is BitmapButtonWidget childButton && childButton.IsClicked)
                    {
                        ToggleEffectsModalPanel();
                        break;
                    }
                }
            }

            if (m_isGuiDirty)
            {
                UpdateGui();
                m_isGuiDirty = false;
            }

            UpdateProgress();

            if (m_effectsWidget != null)
                m_effectsWidget.IsVisible = m_effectSettings.ShowHUD;
        }

        public void ToggleEffectsModalPanel()
        {
            if (m_componentPlayer?.ComponentGui == null)
                return;

            if (m_componentPlayer.ComponentGui.ModalPanelWidget is EffectsWidget)
                m_componentPlayer.ComponentGui.ModalPanelWidget = null;
            else
                m_componentPlayer.ComponentGui.ModalPanelWidget = new EffectsWidget(this);
        }

        public virtual void UpdateGui()
        {
            if (m_componentGui == null || m_effectsWidget == null || m_effectsPanel == null)
                return;

            m_effectsPanel.Children.Clear();
            m_hudProgressItems.Clear();

            // Đếm trước số hiệu ứng có ShowIcon = true
            int visibleCount = 0;
            for (int i = 0; i < Effects.Count; i++)
            {
                if (Effects[i].ShowIcon)
                    visibleCount++;
            }

            if (visibleCount == 0)
                return;

            for (int i = Effects.Count - 1; i >= 0; i--)
            {
                if (m_effectsPanel.Children.Count >= 4)
                    break;

                Effect effect = Effects[i];
                if (!effect.ShowIcon)
                    continue;

                Vector2 margin = m_lastLayoutDirection == LayoutDirection.Vertical
                    ? new Vector2(0f, 2f * Scale)
                    : new Vector2(2f * Scale, 0f);

                BitmapButtonWidget bitmapButton = new BitmapButtonWidget
                {
                    Size = new Vector2(64f * Scale),
                    Margin = margin,
                    FontScale = 1f * Scale
                };
                bitmapButton.m_rectangleWidget.FillColor = new Color(33, 33, 33);
                bitmapButton.m_rectangleWidget.OutlineColor = effect.AccentColor;
                bitmapButton.m_rectangleWidget.OutlineThickness = 2f * Scale;

                // Nếu đã hiển thị 3 ô và tổng hiệu ứng hiển thị > 4 -> ô thứ 4 hiện "+N"
                if (m_effectsPanel.Children.Count == 3 && visibleCount > 4)
                {
                    bitmapButton.m_rectangleWidget.OutlineColor = new Color(85, 85, 85);
                    bitmapButton.Text = $"+{visibleCount - 3}";
                    m_effectsPanel.Children.Add(bitmapButton);
                    break;
                }

                Subtexture icon = ContentManager.Get<Subtexture>(effect.IconPath, null, false);
                if (icon == null)
                {
                    Log.Warning($"[Effect] {effect.IconPath} is missing. Use fallback");
                    icon = ContentManager.Get<Subtexture>("Textures/Gui/Unavailable");
                }

                bitmapButton.m_imageWidget.Subtexture = icon;
                bitmapButton.m_imageWidget.Margin = new Vector2(5f * Scale);
                bitmapButton.m_imageWidget.IsVisible = true;
                bitmapButton.m_imageWidget.OutlineColor = Color.Transparent;
                bitmapButton.m_imageWidget.TextureLinearFilter = false;

                string badgeText = string.Empty;
                if (effect is StackEffect stackEffect)
                    badgeText = $"x{stackEffect.CurrentStack}";
                else if (effect is LevelEffect levelEffect)
                    badgeText = $"Lv {levelEffect.CurrentLevel}";

                if (!string.IsNullOrEmpty(badgeText))
                {
                    WidgetUtils.AddLabel(
                        bitmapButton,
                        badgeText,
                        Color.White,
                        0.5f * Scale,
                        false,
                        new Vector2(2f * Scale),
                        WidgetAlignment.Far,
                        WidgetAlignment.Near);
                }

                ValueFillWidget valueFill = new ValueFillWidget
                {
                    Value = effect.RemainingProgress,
                    BarSize = new Vector2(2f * Scale, 0f),
                    LayoutDirection = LayoutDirection.Vertical,
                    VerticalAlignment = WidgetAlignment.Stretch,
                    HorizontalAlignment = WidgetAlignment.Far,
                    FlipDirection = true,
                    Margin = new Vector2(2f * Scale)
                };
                bitmapButton.Children.Add(valueFill);
                m_hudProgressItems.Add((effect, valueFill));

                // --- HOOK: UI BUILT ---
                EffectUiBuilt?.Invoke(effect, bitmapButton);

                m_effectsPanel.Children.Add(bitmapButton);
            }
        }

        public void UpdateProgress()
        {
            for (int i = 0; i < m_hudProgressItems.Count; i++)
            {
                (Effect effect, ValueFillWidget fill) = m_hudProgressItems[i];
                fill.Value = effect.RemainingProgress;
            }
        }
    }
}
