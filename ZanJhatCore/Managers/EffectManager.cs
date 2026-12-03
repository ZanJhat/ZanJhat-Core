using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Interface tự động đăng ký hiệu ứng cho các mod phụ thuộc.
    /// Khi <see cref="EffectManager.Initialize" /> quét <c>ModsManager.Dlls</c>,
    /// mọi lớp triển khai <see cref="IEffectRegistrar" /> sẽ tự động được gọi <see cref="Register" />.
    /// </summary>
    public interface IEffectRegistrar
    {
        void Register();
    }

    /// <summary>
    /// Mô tả đăng ký một loại hiệu ứng trong <see cref="EffectManager" />.
    /// </summary>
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

    /// <summary>
    /// Bộ đăng ký trung tâm cho toàn bộ hệ thống Effect của ZanJhat Core và các mod phụ thuộc.
    /// Hỗ trợ tự động quét <see cref="IEffectRegistrar" />, truyền tham số cấp độ/stack,
    /// alias tra cứu không phân biệt hoa thường, và gom nhóm <c>DrawOrders</c> ổn định cho <c>SubsystemDrawing</c>.
    /// </summary>
    public static class EffectManager
    {
        private static readonly Dictionary<string, EffectDescriptor> m_descriptors =
            new Dictionary<string, EffectDescriptor>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<int> m_registeredDrawOrders = new HashSet<int>();
        private static int[] m_cachedDrawOrders = Array.Empty<int>();
        private static bool m_initialized;

        /// <summary>
        /// Danh sách DrawOrders đã đăng ký từ mọi loại Effect (ổn định, không cấp phát bộ nhớ mỗi frame).
        /// </summary>
        public static int[] RegisteredDrawOrders => m_cachedDrawOrders;

        public static void Initialize()
        {
            if (m_initialized)
                return;

            m_initialized = true;

            // 1. Đăng ký các hiệu ứng tích hợp sẵn (bao gồm cả StunEffect)
            Register("Sickness", (owner, duration, _) => new SicknessEffect(owner, duration));
            Register("Flu", (owner, duration, _) => new FluEffect(owner, duration));
            Register("On Fire", (owner, duration, _) => new OnFireEffect(owner, duration));
            Register("Stun", (owner, duration, _) => new StunEffect(owner, duration));
            Register("Glowing", (owner, duration, _) => new GlowingEffect(owner, duration), drawOrders: new[] { OutlineRenderer.QueueDrawOrder, OutlineRenderer.FlushDrawOrder });

            // 2. Tự động quét IEffectRegistrar trong ZanJhatCore và mọi mod phụ thuộc trong ModsManager.Dlls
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

        /// <summary>
        /// Đăng ký hiệu ứng mở rộng hỗ trợ cấp độ/stack (<c>levelOrStack</c>) và khai báo trước <c>drawOrders</c>
        /// để <c>SubsystemDrawing</c> luôn gọi <c>Draw</c> chính xác ngay cả khi hiệu ứng được thêm sau khi sinh thực thể.
        /// </summary>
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

        /// <summary>Đăng ký bổ sung DrawOrder cho hiệu ứng có vẽ 3D.</summary>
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
