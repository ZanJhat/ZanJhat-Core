using Engine;
using Engine.Graphics;
using Engine.Media;
using Engine.Serialization;
using GameEntitySystem;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using TemplatesDatabase;
using System.IO;
using System.Text;
using XmlUtilities;
using Engine.Input;
using System.Globalization;
using Game;

namespace ZanJhat.Core
{
    public class CoreModLoader : ModLoader
    {
        public SubsystemGameInfo m_subsystemGameInfo;
        public SubsystemTime m_subsystemTime;
        public SubsystemAudio m_subsystemAudio;

        public static event Action<ItemBreakContext> OnItemBreak;

        public override void __ModInitialize()
        {
            ModsManager.RegisterHook("OnProjectLoaded", this);
            ModsManager.RegisterHook("SaveSettings", this);
            ModsManager.RegisterHook("LoadSettings", this);
            ModsManager.RegisterHook("OnCameraListInit", this);
            ModsManager.RegisterHook("ManageCameras", this);
            ModsManager.RegisterHook("DamageItem", this);
            ModsManager.RegisterHook("RecalculateCameraProjection", this);
            ModsManager.RegisterHook("OnLevelUpdate", this);
            ModsManager.RegisterHook("OnVitalStatsUpdateTemperature", this);
            ModsManager.RegisterHook("AfterWidgetUpdate", this);
            ModsManager.RegisterHook("OnLoadingFinished", this);
        }

        public override void OnProjectLoaded(Project project)
        {
            m_subsystemGameInfo = project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemTime = project.FindSubsystem<SubsystemTime>(true);
            m_subsystemAudio = project.FindSubsystem<SubsystemAudio>(true);
        }

        public override void SaveSettings(XElement xElement)
        {
            if (xElement == null)
                return;

            XmlUtils.SetAttributeValue(xElement, "DevMode", CoreSettingsManager.DevMode);
        }

        public override void LoadSettings(XElement xElement)
        {
            if (xElement == null)
                return;

            CoreSettingsManager.DevMode = XmlUtils.GetAttributeValue(xElement, "DevMode", false);
        }

        public override IEnumerable<KeyValuePair<string, int>> GetCameraList()
        {
            yield return new KeyValuePair<string, int>("ZanJhat.Core.ShoulderCamera", 5);
        }

        public override void ManageCameras(GameWidget gameWidget)
        {
            gameWidget.AddCamera(new ShoulderCamera(gameWidget));
        }

        public override int DamageItem(Block block, int value, int damageCount, Entity owner, out bool skipVanilla)
        {
            skipVanilla = false;

            int durability = block.GetDurability(value);

            if (durability >= 0)
            {
                int currentDamage = block.GetDamage(value);
                int newDamage = currentDamage + damageCount;
                if (newDamage > durability)
                {
                    ComponentMiner componentMiner = owner?.FindComponent<ComponentMiner>();
                    Vector3? position = componentMiner?.ComponentCreature?.ComponentBody?.Position;

                    ItemBreakContext ctx = new ItemBreakContext
                    {
                        Block = block,
                        Value = value,
                        DamageCount = damageCount,
                        Owner = owner,
                        Position = position,
                        PlaySound = CoreSettingsManager.AudioSettings.BreakSound,
                        SoundPath = "Audio/Break"
                    };

                    OnItemBreak?.Invoke(ctx);

                    if (ctx.PlaySound)
                    {
                        string sound = ctx.SoundPath ?? "Audio/Break";

                        if (position.HasValue)
                            m_subsystemAudio.PlaySound(sound, 1f, 0f, position.Value, 8f, true);
                        else
                            AudioManager.PlaySound(sound, 1f, 0.0f, 0.0f);
                    }
                }
            }

            return value;
        }

        // Áp dụng hệ số FOV từ ComponentDash (Component/ComponentDash.cs) trực tiếp vào ma trận chiếu
        public override void RecalculateCameraProjection(Camera camera, ref Matrix projectionMatrix)
        {
            ComponentPlayer componentPlayer = camera?.GameWidget?.PlayerData?.ComponentPlayer;

            if (componentPlayer == null)
                return;

            ComponentDash componentDash = componentPlayer.Entity.FindComponent<ComponentDash>();

            if (componentDash != null)
            {
                float dashFov = componentDash.DashFov;

                projectionMatrix.M11 /= dashFov;
                projectionMatrix.M22 /= dashFov;
            }
        }

        // Áp dụng factor tốc độ ZanJhat.Dash đúng chu kỳ sau khi ComponentLevel đã rebuild m_speedFactors.
#pragma warning disable CS0618
        public override void OnLevelUpdate(ComponentLevel level)
        {
            ComponentDash componentDash = level?.Entity?.FindComponent<ComponentDash>();

            if (componentDash != null && componentDash.IsDashing)
            {
                componentDash.ApplySpeedFactor(level);
            }
        }
#pragma warning restore CS0618

        // Cộng nhiệt sinh ra khi dash qua hook chính thức thay vì sửa trực tiếp field nội bộ m_targetTemperature.
        public override void OnVitalStatsUpdateTemperature(ComponentVitalStats vitalStats, ref float temperature, ref float gameTimeDelta, ref bool skipVanilla)
        {
            ComponentDash componentDash = vitalStats?.Entity?.FindComponent<ComponentDash>();

            if (componentDash != null)
            {
                float heat = componentDash.ConsumePendingHeat();
                if (heat > 0f)
                {
                    temperature = MathUtils.Min(temperature + heat, 24f);
                }
            }
        }

        public override void AfterWidgetUpdate(Widget widget)
        {
            if (widget == null)
                return;
        }

        // NOTE: Giữ đúng thứ tự khởi tạo — CoreManager/CoreSettingsManager phải sẵn sàng trước khi
        // EffectManager và CommandManager quét reflection qua ModsManager.Dlls.
        public override void OnLoadingFinished(List<Action> actions)
        {
            actions.Add(() =>
            {
                CoreManager.Initialize();
                CoreSettingsManager.Initialize();
                EffectManager.Initialize();
                CommandManager.Initialize();
            });
        }
    }
}
