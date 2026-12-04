using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Engine;
using Game;

namespace ZanJhat.Core
{
    // Mod phụ thuộc triển khai interface này để tự động đăng ký Effect khi EffectManager.Initialize() quét ModsManager.Dlls.
    public interface IEffectRegistrar
    {
        void Register();
    }

    public sealed class EffectDescriptor
    {
        public string Id { get; }
        public Func<ComponentEffect, double, int, Effect> Factory { get; }
        public int[] DrawOrders { get; }

        public EffectDescriptor(string id, Func<ComponentEffect, double, int, Effect> factory, int[] drawOrders = null)
        {
            Id = id;
            Factory = factory;
            DrawOrders = drawOrders ?? Array.Empty<int>();
        }
    }

    // Registry trung tâm cho Effect của ZanJhatCore và các mod phụ thuộc.
    // IMPORTANT: Effect có vẽ 3D phải khai báo trước DrawOrders tại đây (trước khi Entity spawn)
    // vì SubsystemDrawing chỉ đọc ComponentEffect.DrawOrders một lần lúc khởi tạo Entity.
    public static class EffectManager
    {
        private static readonly Dictionary<string, EffectDescriptor> m_descriptors =
            new Dictionary<string, EffectDescriptor>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<int> m_registeredDrawOrders = new HashSet<int>();
        private static int[] m_cachedDrawOrders = Array.Empty<int>();
        private static bool m_initialized;

        public static int[] RegisteredDrawOrders => m_cachedDrawOrders;

        public static void Initialize()
        {
            if (m_initialized)
                return;

            m_initialized = true;

            Register("Sickness", (owner, duration, _) => new SicknessEffect(owner, duration));
            Register("Flu", (owner, duration, _) => new FluEffect(owner, duration));
            Register("On Fire", (owner, duration, _) => new OnFireEffect(owner, duration));
            Register("Stun", (owner, duration, _) => new StunEffect(owner, duration));
            Register("Glowing", (owner, duration, _) => new GlowingEffect(owner, duration), drawOrders: new[] { OutlineRenderer.QueueDrawOrder, OutlineRenderer.FlushDrawOrder });

            RegisterAssembly(typeof(EffectManager).Assembly);
            if (ModsManager.Dlls != null)
            {
                foreach (Assembly modAssembly in ModsManager.Dlls.Values)
                {
                    if (modAssembly != null && modAssembly != typeof(EffectManager).Assembly)
                    {
                        RegisterAssembly(modAssembly);
                    }
                }
            }
        }

        public static void RegisterAssembly(Assembly assembly)
        {
            if (assembly == null)
                return;

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray();
            }
            catch (Exception ex)
            {
                Log.Warning($"[EffectManager] Could not scan assembly '{assembly.FullName}': {ex.Message}");
                return;
            }

            foreach (Type type in types)
            {
                if (type == null || type.IsAbstract || type.IsInterface)
                    continue;

                if (typeof(IEffectRegistrar).IsAssignableFrom(type))
                {
                    try
                    {
                        IEffectRegistrar registrar = (IEffectRegistrar)Activator.CreateInstance(type, nonPublic: true);
                        registrar?.Register();
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"[EffectManager] Failed to register effects from '{type.FullName}': {ex.Message}");
                    }
                }
            }
        }

        public static void Register(
            string effectId,
            Func<ComponentEffect, double, int, Effect> factory,
            int[] drawOrders = null,
            bool overwrite = false)
        {
            if (string.IsNullOrWhiteSpace(effectId) || factory == null)
                return;

            if (!overwrite && m_descriptors.ContainsKey(effectId))
            {
                Log.Warning($"[EffectManager] Duplicate registration for effect '{effectId}'. Ignored.");
                return;
            }

            m_descriptors[effectId] = new EffectDescriptor(effectId, factory, drawOrders);

            if (drawOrders != null && drawOrders.Length > 0)
            {
                RegisterDrawOrders(drawOrders);
            }
        }

        public static void RegisterDrawOrders(params int[] drawOrders)
        {
            if (drawOrders == null || drawOrders.Length == 0)
                return;

            bool changed = false;
            for (int i = 0; i < drawOrders.Length; i++)
            {
                if (m_registeredDrawOrders.Add(drawOrders[i]))
                    changed = true;
            }

            if (changed)
            {
                m_cachedDrawOrders = m_registeredDrawOrders.ToArray();
            }
        }

        public static bool IsRegistered(string effectId) =>
            !string.IsNullOrWhiteSpace(effectId) && m_descriptors.ContainsKey(effectId);

        public static bool TryGetDescriptor(string effectId, out EffectDescriptor descriptor)
        {
            if (string.IsNullOrWhiteSpace(effectId))
            {
                descriptor = null;
                return false;
            }
            return m_descriptors.TryGetValue(effectId, out descriptor);
        }

        public static bool Unregister(string effectId) =>
            !string.IsNullOrWhiteSpace(effectId) && m_descriptors.Remove(effectId);

        public static IEnumerable<string> GetRegisteredEffectNames() => m_descriptors.Keys;

        public static Effect CreateEffect(string effectName, ComponentEffect owner, double duration = 0.0, int levelOrStack = 1)
        {
            if (!string.IsNullOrWhiteSpace(effectName) && m_descriptors.TryGetValue(effectName, out EffectDescriptor descriptor))
            {
                return descriptor.Factory(owner, duration, MathUtils.Max(1, levelOrStack));
            }

            Log.Warning($"[EffectManager] Effect '{effectName}' not found. Returning null.");
            return null;
        }
    }
}
