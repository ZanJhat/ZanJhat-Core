using System;
using System.Collections.Generic;
using Engine;
using Engine.Graphics;
using Game;
using GameEntitySystem;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    /// <summary>
    /// Component xử lý hệ thống Effect lõi cho mọi Entity (sinh vật, người chơi, mob tùy chỉnh).
    /// Quản lý vòng đời hiệu ứng, tra cứu O(1), nhịp tick định kỳ, vẽ 3D dùng chung shader
    /// và lưu/tải dữ liệu. Các tính năng HUD/UI riêng của người chơi nằm ở lớp con <see cref="ComponentPlayerEffect" />.
    /// </summary>
    public class ComponentEffect : Component, IUpdateable, IDrawable
    {
        private static OutlineShader s_sharedOutlineShader;

        /// <summary>Shader viền phát sáng dùng chung toàn cục (khởi tạo lười, tránh tốn bộ nhớ GPU cho từng sinh vật).</summary>
        public static OutlineShader SharedOutlineShader => s_sharedOutlineShader ??= new OutlineShader();

        public SubsystemTime m_subsystemTime;
        public SubsystemGameInfo m_subsystemGameInfo;
        public SubsystemParticles m_subsystemParticles;
        public SubsystemModelsRenderer m_subsystemModelsRenderer;

        public ComponentSickness m_componentSickness;
        public ComponentFlu m_componentFlu;
        public ComponentOnFire m_componentOnFire;
        public ComponentLocomotion m_componentLocomotion;
        public ComponentHealth m_componentHealth;
        public ComponentBody m_componentBody;
        public ComponentCreatureModel m_componentCreatureModel;
        public ComponentModel m_componentModel;

        /// <summary>Giữ thuộc tính tương thích ngược, trỏ tới <see cref="SharedOutlineShader" /> dùng chung.</summary>
        public OutlineShader m_outlineShader => SharedOutlineShader;

        private readonly List<Effect> m_effects = new();
        private readonly Dictionary<string, Effect> m_effectsById = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<Effect> Effects => m_effects;

        /// <summary>Bộ đếm tăng dần mỗi khi danh sách hoặc trạng thái hiệu ứng thay đổi (dùng để đồng bộ UI hiệu quả).</summary>
        public int GuiVersion { get; protected set; }

        public bool m_isGuiDirty;

        private PrimitivesRenderer3D m_primitivesRenderer;
        public PrimitivesRenderer3D PrimitivesRenderer => m_primitivesRenderer ??= new PrimitivesRenderer3D();

        /// <summary>Hook tiền áp dụng: trả về <c>false</c> để chặn/kháng hiệu ứng.</summary>
        public event Func<Effect, bool> EffectAdding;

        /// <summary>Hook sau khi thêm mới hiệu ứng thành công.</summary>
        public event Action<Effect> EffectAdded;

        /// <summary>Hook sau khi hợp nhất hiệu ứng trùng loại.</summary>
        public event Action<Effect> EffectMerged;

        /// <summary>Hook khi hiệu ứng bị gỡ bỏ (do Remove, Expire hoặc Dispel).</summary>
        public event Action<Effect> EffectRemoved;

        /// <summary>Hook riêng khi hiệu ứng hết thời gian.</summary>
        public event Action<Effect> EffectExpired;

        /// <summary>Hook riêng khi hiệu ứng bị hóa giải.</summary>
        public event Action<Effect> EffectDispelled;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        /// <summary>
        /// Trả về mảng DrawOrders ổn định đã đăng ký tại <see cref="EffectManager" /> để <c>SubsystemDrawing</c>
        /// đăng ký chính xác ngay khi Entity sinh ra và không tạo rác GC mỗi frame.
        /// </summary>
        public int[] DrawOrders => EffectManager.RegisteredDrawOrders;

        protected void MarkGuiDirty()
        {
            GuiVersion++;
            m_isGuiDirty = true;
        }

        public bool HasEffect(string effectId) =>
            !string.IsNullOrWhiteSpace(effectId) && m_effectsById.ContainsKey(effectId);

        public bool HasEffect<T>() where T : Effect
        {
            for (int i = 0; i < m_effects.Count; i++)
            {
                if (m_effects[i] is T)
                    return true;
            }
            return false;
        }

        public Effect GetEffect(string effectId) =>
            !string.IsNullOrWhiteSpace(effectId) && m_effectsById.TryGetValue(effectId, out Effect effect)
                ? effect
                : null;

        public T GetEffect<T>() where T : Effect
        {
            for (int i = 0; i < m_effects.Count; i++)
            {
                if (m_effects[i] is T typed)
                    return typed;
            }
            return null;
        }

        public virtual bool AddEffect(string effectId, double duration, int levelOrStack = 1, Entity source = null)
        {
            Effect effect = EffectManager.CreateEffect(effectId, this, duration, levelOrStack);
            if (effect == null)
                return false;

            effect.SourceEntity = source;
            return AddEffectInternal(effect);
        }

        public virtual void AddEffect(Effect effect)
        {
            AddEffectInternal(effect);
        }

        protected virtual bool AddEffectInternal(Effect effect)
        {
            if (effect == null)
                return false;

            // --- HOOK: PRE-ADD (HỆ THỐNG KHÁNG TÍNH) ---
            if (EffectAdding != null)
            {
                foreach (Func<Effect, bool> handler in EffectAdding.GetInvocationList())
                {
                    if (!handler.Invoke(effect))
                        return false;
                }
            }

            // Hiệu ứng tức thời (Instant Health / Instant Damage...)
            if (effect.IsInstantaneous)
            {
                effect.OnInstantApply(effect.SourceEntity);
                EffectAdded?.Invoke(effect);
                return true;
            }

            double currentTime = m_subsystemGameInfo?.TotalElapsedGameTime ?? 0.0;
            string key = effect.Id;

            if (!m_effectsById.TryGetValue(key, out Effect existingEffect))
            {
                m_effects.Add(effect);
                m_effectsById[key] = effect;
                effect.OnEffectAdded(currentTime);
                EffectAdded?.Invoke(effect);
            }
            else
            {
                existingEffect.Merge(effect, currentTime);
                EffectMerged?.Invoke(existingEffect);
            }

            MarkGuiDirty();
            return true;
        }

        public virtual bool RemoveEffect(string effectId)
        {
            Effect effect = GetEffect(effectId);
            if (effect == null)
                return false;

            RemoveEffect(effect);
            return true;
        }

        public virtual bool RemoveEffect<T>() where T : Effect
        {
            T effect = GetEffect<T>();
            if (effect == null)
                return false;

            RemoveEffect(effect);
            return true;
        }

        public virtual void RemoveEffect(Effect effect)
        {
            if (effect == null || !m_effects.Remove(effect))
                return;

            m_effectsById.Remove(effect.Id);
            effect.OnEffectRemoved();
            EffectRemoved?.Invoke(effect);
            MarkGuiDirty();
        }

        public virtual void ExpireEffect(Effect effect)
        {
            if (effect == null)
                return;

            double currentTime = m_subsystemGameInfo?.TotalElapsedGameTime ?? 0.0;

            if (effect.OnEffectExpired(currentTime))
            {
                if (m_effects.Remove(effect))
                {
                    m_effectsById.Remove(effect.Id);
                    effect.OnEffectRemoved();
                    EffectExpired?.Invoke(effect);
                    EffectRemoved?.Invoke(effect);
                    MarkGuiDirty();
                }
            }
            else
            {
                // Ví dụ StackEffect giảm 1 stack và gia hạn tiếp -> cần làm mới HUD
                MarkGuiDirty();
            }
        }

        /// <summary>Hóa giải một hiệu ứng cụ thể.</summary>
        public virtual bool DispelEffect(Effect effect)
        {
            if (effect == null)
                return false;

            double currentTime = m_subsystemGameInfo?.TotalElapsedGameTime ?? 0.0;

            if (effect.OnEffectDispelled(currentTime))
            {
                if (m_effects.Remove(effect))
                {
                    m_effectsById.Remove(effect.Id);
                    effect.OnEffectRemoved();
                    EffectDispelled?.Invoke(effect);
                    EffectRemoved?.Invoke(effect);
                    MarkGuiDirty();
                    return true;
                }
            }
            return false;
        }

        public virtual bool DispelEffect(string effectId)
        {
            Effect effect = GetEffect(effectId);
            return effect != null && DispelEffect(effect);
        }

        /// <summary>Hóa giải toàn bộ hiệu ứng (có thể lọc theo <see cref="EffectType" />, ví dụ chỉ xóa Debuff).</summary>
        public virtual int DispelAll(EffectType? filter = null)
        {
            int count = 0;
            for (int i = m_effects.Count - 1; i >= 0; i--)
            {
                Effect effect = m_effects[i];
                if (filter.HasValue && effect.EffectType != filter.Value)
                    continue;

                if (DispelEffect(effect))
                    count++;
            }
            return count;
        }

        /// <summary>Xóa cưỡng bức toàn bộ hiệu ứng (có thể lọc theo <see cref="EffectType" />).</summary>
        public virtual int ClearEffects(EffectType? filter = null)
        {
            int count = 0;
            for (int i = m_effects.Count - 1; i >= 0; i--)
            {
                Effect effect = m_effects[i];
                if (filter.HasValue && effect.EffectType != filter.Value)
                    continue;

                RemoveEffect(effect);
                count++;
            }
            return count;
        }

        public virtual void Update(float dt)
        {
            double currentTime = m_subsystemGameInfo.TotalElapsedGameTime;

            for (int i = m_effects.Count - 1; i >= 0; i--)
            {
                if (i >= m_effects.Count)
                    continue;

                Effect effect = m_effects[i];
                effect.Update(dt);

                // Xử lý nhịp tick định kỳ (tương đương applyEffectTick của Minecraft)
                double interval = effect.TickInterval;
                if (interval > 0.0)
                {
                    effect.m_tickAccumulator += dt;
                    while (effect.m_tickAccumulator >= interval)
                    {
                        effect.m_tickAccumulator -= interval;
                        effect.OnEffectTick(currentTime);
                        if (!m_effectsById.ContainsKey(effect.Id))
                            break;
                    }
                }

                if (!effect.IsInfinite && currentTime >= effect.EndTime && m_effectsById.ContainsKey(effect.Id))
                {
                    ExpireEffect(effect);
                }
            }

            if (m_subsystemTime.PeriodicGameTimeEvent(0.1, 0.0))
            {
                UpdateBaseEffect();
            }
        }

        /// <summary>Đồng bộ các trạng thái gốc của Survivalcraft (Sickness, Flu, OnFire, Stun) vào hệ thống Effect.</summary>
        public virtual void UpdateBaseEffect()
        {
            if (m_componentSickness != null && m_componentSickness.IsSick)
                AddEffect(new SicknessEffect(this, m_componentSickness.m_sicknessDuration));

            if (m_componentFlu != null && m_componentFlu.HasFlu)
                AddEffect(new FluEffect(this, m_componentFlu.m_fluDuration));

            if (m_componentOnFire != null && m_componentOnFire.IsOnFire)
                AddEffect(new OnFireEffect(this, m_componentOnFire.m_fireDuration));

            if (m_componentLocomotion != null && m_componentLocomotion.StunTime > 0f)
                AddEffect(new StunEffect(this, m_componentLocomotion.StunTime));
        }

        public override void OnEntityRemoved()
        {
            for (int i = m_effects.Count - 1; i >= 0; i--)
            {
                m_effects[i].OnEntityRemoved();
            }
        }

        public virtual void Draw(Camera camera, int drawOrder)
        {
            if (m_effects.Count == 0)
                return;

            bool hasDrawnAnything = false;

            for (int i = 0; i < m_effects.Count; i++)
            {
                Effect effect = m_effects[i];
                int[] orders = effect.DrawOrders;
                if (orders == null || orders.Length == 0)
                    continue;

                for (int j = 0; j < orders.Length; j++)
                {
                    if (orders[j] == drawOrder)
                    {
                        effect.Draw(camera, drawOrder);
                        hasDrawnAnything = true;
                        break;
                    }
                }
            }

            if (hasDrawnAnything && m_primitivesRenderer != null)
                m_primitivesRenderer.Flush(camera.ViewProjectionMatrix);
        }

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap)
        {
            base.Load(valuesDictionary, idToEntityMap);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemModelsRenderer = Project.FindSubsystem<SubsystemModelsRenderer>(true);

            m_componentSickness = Entity.FindComponent<ComponentSickness>();
            m_componentFlu = Entity.FindComponent<ComponentFlu>();
            m_componentOnFire = Entity.FindComponent<ComponentOnFire>();
            m_componentLocomotion = Entity.FindComponent<ComponentLocomotion>();
            m_componentHealth = Entity.FindComponent<ComponentHealth>();
            m_componentBody = Entity.FindComponent<ComponentBody>();
            m_componentCreatureModel = Entity.FindComponent<ComponentCreatureModel>();
            m_componentModel = Entity.FindComponent<ComponentModel>();

            LoadEffect(valuesDictionary);
        }

        public override void Save(ValuesDictionary valuesDictionary, EntityToIdMap entityToIdMap)
        {
            base.Save(valuesDictionary, entityToIdMap);
            SaveEffect(valuesDictionary);
        }

        public virtual void LoadEffect(ValuesDictionary valuesDictionary)
        {
            ValuesDictionary effectsDataDict = valuesDictionary.GetValue<ValuesDictionary>("EffectsData", null);

            if (effectsDataDict != null)
            {
                int index = 0;
                while (true)
                {
                    ValuesDictionary singleEffectDict = effectsDataDict.GetValue<ValuesDictionary>($"Effect_{index}", null);
                    if (singleEffectDict == null)
                        break;

                    string effectKey = singleEffectDict.GetValue<string>("Id", null)
                        ?? singleEffectDict.GetValue<string>("Name", null);

                    if (!string.IsNullOrEmpty(effectKey))
                    {
                        Effect effect = EffectManager.CreateEffect(effectKey, this);
                        if (effect != null)
                        {
                            effect.Load(singleEffectDict);
                            if (!m_effectsById.ContainsKey(effect.Id))
                            {
                                m_effects.Add(effect);
                                m_effectsById[effect.Id] = effect;
                                effect.OnEffectLoaded();
                            }
                        }
                        else
                        {
                            Log.Warning($"[ComponentEffect] Failed to create effect: {effectKey}");
                        }
                    }

                    index++;
                }
            }

            MarkGuiDirty();
        }

        public virtual void SaveEffect(ValuesDictionary valuesDictionary)
        {
            ValuesDictionary effectsDataDict = new ValuesDictionary();
            int index = 0;

            for (int i = 0; i < m_effects.Count; i++)
            {
                Effect effect = m_effects[i];
                if (effect.NeedSave)
                {
                    ValuesDictionary singleEffectDict = new ValuesDictionary();
                    singleEffectDict.SetValue("Id", effect.Id);
                    singleEffectDict.SetValue("Name", effect.Name);
                    effect.Save(singleEffectDict);
                    effectsDataDict.SetValue($"Effect_{index}", singleEffectDict);
                    index++;
                }
            }

            valuesDictionary.SetValue("EffectsData", effectsDataDict);
        }
    }
}
