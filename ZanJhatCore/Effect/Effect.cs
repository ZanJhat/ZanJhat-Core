using System;
using Engine;
using Engine.Graphics;
using Game;
using GameEntitySystem;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    public enum EffectType
    {
        Normal,
        Buff,
        Debuff
    }

    // Lớp cơ sở cho mọi Status Effect; vòng đời được điều phối bởi ComponentEffect và đăng ký qua EffectManager.
    public abstract class Effect
    {
        // Thời lượng vô hạn (ComponentEffect bỏ qua đếm ngược Duration)
        public const double InfiniteDuration = -1.0;

        public virtual string Id => Name;

        public abstract string Name { get; }

        public virtual string Description => string.Empty;

        public abstract string IconPath { get; }
        public abstract EffectType EffectType { get; }
        public abstract bool NeedSave { get; }

        // Nếu true, ComponentEffect chỉ gọi OnInstantApply() rồi bỏ qua không lưu vào danh sách Effect đang chạy
        public virtual bool IsInstantaneous => false;

        public virtual Color AccentColor => EffectType switch
        {
            EffectType.Buff => new Color(90, 215, 130),
            EffectType.Debuff => new Color(235, 95, 95),
            _ => new Color(160, 160, 160)
        };

        // Chu kỳ (giây) gọi OnEffectTick(); bằng 0 để tắt nhịp tick định kỳ
        public virtual double TickInterval => 0.0;

        public virtual int[] DrawOrders => Array.Empty<int>();

        public ComponentEffect Owner { get; protected set; }
        public Entity SourceEntity { get; set; }

        public double StartTime { get; protected set; }
        public double EndTime { get; protected set; }
        public bool IsInfinite { get; protected set; }

        public bool ShowIcon { get; set; } = true;

        public bool ShowParticles { get; set; } = true;

        public bool IsAmbient { get; set; }

        internal double m_tickAccumulator;

        public SubsystemTime SubsystemTime => Owner?.m_subsystemTime;
        public SubsystemGameInfo SubsystemGameInfo => Owner?.m_subsystemGameInfo;
        public SubsystemParticles SubsystemParticles => Owner?.m_subsystemParticles;
        public SubsystemModelsRenderer SubsystemModelsRenderer => Owner?.m_subsystemModelsRenderer;

        public ComponentPlayer ComponentPlayer => (Owner as ComponentPlayerEffect)?.m_componentPlayer ?? Owner?.Entity?.FindComponent<ComponentPlayer>();
        public ComponentGui ComponentGui => (Owner as ComponentPlayerEffect)?.m_componentGui ?? Owner?.Entity?.FindComponent<ComponentGui>();

        public ComponentSickness ComponentSickness => Owner?.m_componentSickness;
        public ComponentFlu ComponentFlu => Owner?.m_componentFlu;
        public ComponentOnFire ComponentOnFire => Owner?.m_componentOnFire;
        public ComponentLocomotion ComponentLocomotion => Owner?.m_componentLocomotion;
        public ComponentHealth ComponentHealth => Owner?.m_componentHealth;
        public ComponentBody ComponentBody => Owner?.m_componentBody;
        public ComponentCreatureModel ComponentCreatureModel => Owner?.m_componentCreatureModel;
        public ComponentModel ComponentModel => Owner?.m_componentModel;

        public PrimitivesRenderer3D PrimitivesRenderer => Owner?.PrimitivesRenderer;

        public Effect(ComponentEffect owner, double duration)
        {
            Owner = owner;
            double now = SubsystemGameInfo?.TotalElapsedGameTime ?? 0.0;
            StartTime = now;

            if (duration < 0.0 || double.IsPositiveInfinity(duration))
            {
                IsInfinite = true;
                EndTime = double.PositiveInfinity;
            }
            else
            {
                IsInfinite = false;
                EndTime = now + duration;
            }
        }

        public double Duration => IsInfinite ? double.PositiveInfinity : MathUtils.Max(0.0, EndTime - StartTime);

        public double RemainingTime
        {
            get
            {
                if (IsInfinite)
                    return double.PositiveInfinity;

                double now = SubsystemGameInfo?.TotalElapsedGameTime ?? StartTime;
                return MathUtils.Max(0.0, EndTime - now);
            }
        }

        public float Progress
        {
            get
            {
                if (IsInfinite || Duration <= 0.0)
                    return 0f;

                double currentTime = SubsystemGameInfo?.TotalElapsedGameTime ?? StartTime;
                double progress = (currentTime - StartTime) / Duration;
                return MathUtils.Saturate((float)progress);
            }
        }

        public float RemainingProgress
        {
            get
            {
                if (IsInfinite)
                    return 1f;

                if (Duration <= 0.0)
                    return 0f;

                double currentTime = SubsystemGameInfo?.TotalElapsedGameTime ?? StartTime;
                double remainingProgress = (EndTime - currentTime) / Duration;
                return MathUtils.Saturate((float)remainingProgress);
            }
        }

        public virtual void OnInstantApply(Entity source)
        {
        }

        public virtual void Update(float dt)
        {
        }

        public virtual void OnEffectTick(double currentTime)
        {
        }

        // IMPORTANT: Chỉ được gọi nếu DrawOrder tương ứng đã đăng ký trước qua EffectManager.RegisterDrawOrders
        public virtual void Draw(Camera camera, int drawOrder)
        {
        }

        public virtual void Save(ValuesDictionary valuesDictionary)
        {
            valuesDictionary.SetValue("StartTime", StartTime);
            valuesDictionary.SetValue("IsInfinite", IsInfinite);
            if (!IsInfinite)
            {
                valuesDictionary.SetValue("EndTime", EndTime);
                valuesDictionary.SetValue("RemainingTime", RemainingTime);
            }
            if (!ShowIcon) valuesDictionary.SetValue("ShowIcon", false);
            if (!ShowParticles) valuesDictionary.SetValue("ShowParticles", false);
            if (IsAmbient) valuesDictionary.SetValue("IsAmbient", true);
        }

        public virtual void Load(ValuesDictionary valuesDictionary)
        {
            double now = SubsystemGameInfo?.TotalElapsedGameTime ?? 0.0;
            StartTime = valuesDictionary.GetValue("StartTime", now);
            IsInfinite = valuesDictionary.GetValue("IsInfinite", false);
            if (IsInfinite)
            {
                EndTime = double.PositiveInfinity;
            }
            else
            {
                double savedEnd = valuesDictionary.GetValue("EndTime", -1.0);
                if (savedEnd >= 0.0)
                {
                    EndTime = savedEnd;
                }
                else
                {
                    double rem = valuesDictionary.GetValue("RemainingTime", 0.0);
                    EndTime = now + MathUtils.Max(0.0, rem);
                }
            }
            ShowIcon = valuesDictionary.GetValue("ShowIcon", true);
            ShowParticles = valuesDictionary.GetValue("ShowParticles", true);
            IsAmbient = valuesDictionary.GetValue("IsAmbient", false);
        }

        public virtual void OnEffectLoaded()
        {
        }

        public virtual void OnEntityRemoved()
        {
        }

        public virtual void OnEffectRemoved()
        {
        }

        public virtual bool OnEffectDispelled(double currentTime)
        {
            return true;
        }

        public virtual bool OnEffectExpired(double currentTime)
        {
            return true;
        }

        public virtual void OnEffectAdded(double currentTime)
        {
        }

        public virtual void Merge(Effect effect, double currentTime)
        {
            if (effect == null)
                return;

            if (effect.IsInfinite)
            {
                IsInfinite = true;
                EndTime = double.PositiveInfinity;
                StartTime = currentTime;
            }
            else if (!IsInfinite && effect.EndTime > EndTime)
            {
                EndTime = effect.EndTime;
                StartTime = currentTime;
            }

            MergeFlags(effect);
        }

        // Gộp các cờ hiển thị; dùng chung cho Merge() của các lớp con ghi đè hoàn toàn logic thời gian (Level/Stack)
        protected void MergeFlags(Effect effect)
        {
            if (effect == null)
                return;

            ShowIcon = effect.ShowIcon;
            ShowParticles = effect.ShowParticles;
            if (!effect.IsAmbient)
                IsAmbient = false;
        }
    }
}
