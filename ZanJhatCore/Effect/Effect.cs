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

    /// <summary>
    /// Lớp cơ sở cho mọi hiệu ứng trạng thái (Status Effect) trong ZanJhat Core.
    /// Hỗ trợ thời lượng hữu hạn hoặc vô hạn (<see cref="InfiniteDuration" />), hiệu ứng tức thời
    /// (<see cref="IsInstantaneous" />), nhịp tick định kỳ (<see cref="TickInterval" /> / <see cref="OnEffectTick" />),
    /// cờ hiển thị HUD/Particle giống Minecraft <c>MobEffect</c>/<c>MobEffectInstance</c>, và lưu/tải tự động.
    /// </summary>
    public abstract class Effect
    {
        /// <summary>Hằng số biểu thị hiệu ứng kéo dài vô hạn (tương đương <c>MobEffectInstance.INFINITE_DURATION</c>).</summary>
        public const double InfiniteDuration = -1.0;

        /// <summary>Định danh duy nhất của hiệu ứng (dùng cho tra cứu, lệnh /effect, và lưu/tải). Mặc định trùng <see cref="Name" />.</summary>
        public virtual string Id => Name;

        /// <summary>Tên hiển thị của hiệu ứng trên HUD và log.</summary>
        public abstract string Name { get; }

        /// <summary>Mô tả ngắn của hiệu ứng (tùy chọn cho tooltip / UI mở rộng).</summary>
        public virtual string Description => string.Empty;

        public abstract string IconPath { get; }
        public abstract EffectType EffectType { get; }
        public abstract bool NeedSave { get; }

        /// <summary>Hiệu ứng tức thời (như Instant Health / Instant Damage): chạy <see cref="OnInstantApply" /> rồi kết thúc ngay.</summary>
        public virtual bool IsInstantaneous => false;

        /// <summary>Màu nhấn của hiệu ứng (dùng cho viền HUD, particle hoặc UI mở rộng).</summary>
        public virtual Color AccentColor => EffectType switch
        {
            EffectType.Buff => new Color(90, 215, 130),
            EffectType.Debuff => new Color(235, 95, 95),
            _ => new Color(160, 160, 160)
        };

        /// <summary>Chu kỳ (giây) gọi <see cref="OnEffectTick" />. Bằng 0 nếu không dùng nhịp tick định kỳ.</summary>
        public virtual double TickInterval => 0.0;

        public virtual int[] DrawOrders => Array.Empty<int>();

        public ComponentEffect Owner { get; protected set; }
        public Entity SourceEntity { get; set; }

        public double StartTime { get; protected set; }
        public double EndTime { get; protected set; }
        public bool IsInfinite { get; protected set; }

        /// <summary>Có hiển thị biểu tượng trên HUD / bảng EffectsWidget hay không (giống <c>showIcon</c> của Minecraft).</summary>
        public bool ShowIcon { get; set; } = true;

        /// <summary>Có phát hiệu ứng hạt hay không (giống <c>visible</c> của Minecraft).</summary>
        public bool ShowParticles { get; set; } = true;

        /// <summary>Hiệu ứng môi trường (ví dụ từ Beacon/khu vực) — giống <c>ambient</c> của Minecraft.</summary>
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

        /// <summary>Gọi khi hiệu ứng tức thời (<see cref="IsInstantaneous" /> = true) được áp dụng.</summary>
        public virtual void OnInstantApply(Entity source)
        {
        }

        /// <summary>Cập nhật mỗi frame.</summary>
        public virtual void Update(float dt)
        {
        }

        /// <summary>Gọi định kỳ theo <see cref="TickInterval" /> (nếu &gt; 0) — tương đương <c>applyEffectTick</c> của Minecraft.</summary>
        public virtual void OnEffectTick(double currentTime)
        {
        }

        /// <summary>Vẽ hiệu ứng 3D (chỉ chạy nếu <see cref="DrawOrders" /> được đăng ký với <see cref="EffectManager" />).</summary>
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

        /// <summary>Gọi ngay sau khi hiệu ứng được khôi phục từ dữ liệu lưu thế giới.</summary>
        public virtual void OnEffectLoaded()
        {
        }

        /// <summary>Gọi khi Entity sở hữu hiệu ứng bị xóa khỏi thế giới.</summary>
        public virtual void OnEntityRemoved()
        {
        }

        /// <summary>Gọi khi hiệu ứng bị gỡ khỏi Entity (bất kể do Remove, Expire hay Dispel).</summary>
        public virtual void OnEffectRemoved()
        {
        }

        /// <summary>Gọi khi hiệu ứng được hóa giải (trả về true để cho phép xóa).</summary>
        public virtual bool OnEffectDispelled(double currentTime)
        {
            return true;
        }

        /// <summary>Gọi khi hiệu ứng hết thời gian (trả về true để cho phép xóa).</summary>
        public virtual bool OnEffectExpired(double currentTime)
        {
            return true;
        }

        /// <summary>Gọi khi hiệu ứng vừa được áp dụng lần đầu lên Entity.</summary>
        public virtual void OnEffectAdded(double currentTime)
        {
        }

        /// <summary>Gọi khi dính hiệu ứng trùng loại.</summary>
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

            ShowIcon = effect.ShowIcon;
            ShowParticles = effect.ShowParticles;
            if (!effect.IsAmbient)
                IsAmbient = false;
        }
    }
}
