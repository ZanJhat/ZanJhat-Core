using System;
using System.Linq;
using System.Collections.Generic;
using Engine;
using TemplatesDatabase;
using GameEntitySystem;
using Engine.Graphics;
using Game;

namespace ZanJhat.Core
{
    public class TrailConfig
    {
        public Color Color = Color.White;
        public float WidthOnScreen = 3f;
        public int MaxPoints = 30;
        public double FadeDuration = 0.025;
        public float MinDistance = 0.14f;
    }

    // Bộ đệm vòng (Ring Buffer) tái sử dụng cho các điểm vệt đạn: thêm/xóa đầu đều O(1), không dịch mảng và không cấp phát GC mỗi frame.
    public class TrailPointBuffer
    {
        private Vector3[] m_items;
        private int m_head;
        private int m_count;

        public TrailPointBuffer(int initialCapacity = 32)
        {
            int capacity = initialCapacity < 2 ? 2 : initialCapacity;
            m_items = new Vector3[capacity];
        }

        public int Count => m_count;

        public int Capacity => m_items.Length;

        public Vector3 this[int index]
        {
            get
            {
                int idx = m_head + index;
                if (idx >= m_items.Length)
                {
                    idx -= m_items.Length;
                }

                return m_items[idx];
            }
        }

        public void EnsureCapacity(int capacity)
        {
            if (capacity <= m_items.Length)
            {
                return;
            }

            Vector3[] newItems = new Vector3[capacity];

            if (m_count > 0)
            {
                int firstPart = m_items.Length - m_head;
                if (firstPart >= m_count)
                {
                    Array.Copy(m_items, m_head, newItems, 0, m_count);
                }
                else
                {
                    Array.Copy(m_items, m_head, newItems, 0, firstPart);
                    Array.Copy(m_items, 0, newItems, firstPart, m_count - firstPart);
                }
            }

            m_items = newItems;
            m_head = 0;
        }

        public void Add(Vector3 point, int maxPoints)
        {
            int limit = maxPoints < 2 ? 2 : maxPoints;
            EnsureCapacity(limit);

            if (m_count > limit)
            {
                RemoveFirst(m_count - limit);
            }

            if (m_count == limit)
            {
                int tail = m_head + m_count;
                if (tail >= m_items.Length)
                {
                    tail -= m_items.Length;
                }

                m_items[tail] = point;
                m_head++;
                if (m_head >= m_items.Length)
                {
                    m_head = 0;
                }
            }
            else
            {
                int tail = m_head + m_count;
                if (tail >= m_items.Length)
                {
                    tail -= m_items.Length;
                }

                m_items[tail] = point;
                m_count++;
            }
        }

        public void RemoveFirst(int removeCount = 1)
        {
            if (removeCount <= 0 || m_count <= 0)
            {
                return;
            }

            if (removeCount >= m_count)
            {
                m_head = 0;
                m_count = 0;
                return;
            }

            m_head += removeCount;
            if (m_head >= m_items.Length)
            {
                m_head %= m_items.Length;
            }

            m_count -= removeCount;
        }

        public void Clear()
        {
            m_head = 0;
            m_count = 0;
        }
    }

    public class TrailStyle
    {
        public Projectile Projectile;
        public TrailConfig TrailConfig;
        public readonly TrailPointBuffer Points = new TrailPointBuffer();
        public Vector3? LastPoint;
        public bool IsFading;
        public double FadeAccumulator;
        public float VisibilityRange;
    }

    public class SubsystemProjectileTrail : Subsystem, IUpdateable, IDrawable
    {
        public static int[] m_drawOrders = [6];

        private static readonly TrailConfig m_arrowTrailConfig = new TrailConfig
        {
            Color = Color.White,
            WidthOnScreen = 3.5f,
            MaxPoints = 30
        };

        private static readonly TrailConfig m_spearTrailConfig = new TrailConfig
        {
            Color = Color.White,
            WidthOnScreen = 5f,
            MaxPoints = 20
        };

        private static readonly TrailConfig m_musketBallTrailConfig = new TrailConfig
        {
            Color = Color.White,
            WidthOnScreen = 3.5f,
            MaxPoints = 50
        };

        private static readonly TrailConfig m_bulletTrailConfig = new TrailConfig
        {
            Color = Color.White,
            WidthOnScreen = 2.5f,
            MaxPoints = 50
        };

        public SubsystemProjectiles m_subsystemProjectiles;

        private readonly PrimitivesRenderer3D m_primitivesRenderer = new PrimitivesRenderer3D();
        private readonly Queue<TrailStyle> m_trailPool = new Queue<TrailStyle>();
        private readonly List<TrailStyle> m_activeTrails = new List<TrailStyle>();
        private readonly Dictionary<Projectile, TrailStyle> m_projectileTrailMap = new Dictionary<Projectile, TrailStyle>();
        private readonly Dictionary<Type, TrailConfig> m_trailRegistry = new Dictionary<Type, TrailConfig>();

        public int[] DrawOrders => m_drawOrders;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public void Update(float dt)
        {
            if (!CoreSettingsManager.GraphicsSettings.ProjectileTrail)
            {
                if (m_activeTrails.Count > 0)
                {
                    ReleaseAllTrails();
                }

                return;
            }

            for (int i = m_activeTrails.Count - 1; i >= 0; i--)
            {
                TrailStyle trail = m_activeTrails[i];
                TrailConfig config = trail.TrailConfig;

                if (config == null)
                {
                    m_activeTrails.RemoveAt(i);
                    ResetAndReturnToPool(trail);
                    continue;
                }

                Projectile projectile = trail.Projectile;

                if (projectile != null)
                {
                    if (projectile.CalcVisibilityRange != null)
                    {
                        trail.VisibilityRange = projectile.CalcVisibilityRange();
                    }

                    if (projectile.IsInFluid || projectile.Velocity.LengthSquared() <= 0.05f || projectile.NoChunk || projectile.ToRemove)
                    {
                        DetachAndFade(trail);
                    }
                    else if (!trail.IsFading)
                    {
                        float minDistSqr = config.MinDistance * config.MinDistance;

                        if (!trail.LastPoint.HasValue || Vector3.DistanceSquared(trail.LastPoint.Value, projectile.Position) > minDistSqr)
                        {
                            trail.Points.Add(projectile.Position, config.MaxPoints);
                            trail.LastPoint = projectile.Position;
                        }
                    }
                }

                if (trail.IsFading)
                {
                    trail.FadeAccumulator += dt;
                    double fadeStep = config.FadeDuration > 0.0 ? config.FadeDuration : 0.025;

                    if (trail.FadeAccumulator >= fadeStep && trail.Points.Count > 0)
                    {
                        int removeSteps = (int)(trail.FadeAccumulator / fadeStep);
                        trail.FadeAccumulator -= removeSteps * fadeStep;
                        trail.Points.RemoveFirst(removeSteps);
                    }

                    if (trail.Points.Count <= 1)
                    {
                        m_activeTrails.RemoveAt(i);
                        ResetAndReturnToPool(trail);
                        continue;
                    }
                }
                else if (trail.Projectile == null)
                {
                    m_activeTrails.RemoveAt(i);
                    ResetAndReturnToPool(trail);
                }
            }
        }

        // Chỉ đảm nhiệm render vệt dạng billboard ribbon cho từng camera (an toàn với Split-Screen).
        public void Draw(Camera camera, int drawOrder)
        {
            if (!CoreSettingsManager.GraphicsSettings.ProjectileTrail || m_activeTrails.Count == 0)
            {
                return;
            }

            FlatBatch3D batch = m_primitivesRenderer.FlatBatch(
                layer: 0,
                depthStencilState: DepthStencilState.Default,
                rasterizerState: null,
                blendState: BlendState.Additive);

            for (int tIndex = 0; tIndex < m_activeTrails.Count; tIndex++)
            {
                TrailStyle trail = m_activeTrails[tIndex];
                TrailConfig config = trail.TrailConfig;
                TrailPointBuffer pts = trail.Points;
                int count = pts.Count;

                if (config == null || count < 2)
                {
                    continue;
                }

                Vector3 refPos = trail.Projectile != null ? trail.Projectile.Position : pts[count - 1];
                float visRange = trail.VisibilityRange > 0f ? trail.VisibilityRange : 64f;
                if (Vector3.DistanceSquared(camera.ViewPosition, refPos) >= visRange * visRange)
                {
                    continue;
                }

                int maxPoints = MathUtils.Max(1, config.MaxPoints);
                float alpha = MathUtils.Saturate(count / (float)maxPoints);
                Color color = config.Color * alpha;

                for (int i = 0; i < count - 1; i++)
                {
                    Vector3 p0 = pts[i];
                    Vector3 p1 = pts[i + 1];

                    Vector3 segment = p1 - p0;
                    float segLen = segment.Length();
                    if (segLen < 0.0001f)
                    {
                        continue;
                    }

                    Vector3 segmentDir = segment / segLen;

                    Vector3 mid = (p0 + p1) * 0.5f;
                    Vector3 toCam = camera.ViewPosition - mid;
                    float toCamLenSqr = toCam.LengthSquared();
                    if (toCamLenSqr < 1e-6f)
                    {
                        continue;
                    }

                    float dist = MathF.Sqrt(toCamLenSqr);
                    Vector3 viewDir = toCam / dist;

                    Vector3 right = Vector3.Cross(segmentDir, viewDir);
                    float rightLen = right.Length();
                    if (rightLen < 0.0001f)
                    {
                        continue;
                    }

                    right /= rightLen;

                    float t = i / (float)(count - 1);
                    float widthPixels = MathUtils.Lerp(0f, config.WidthOnScreen, t);
                    float widthWorld = widthPixels * dist * 0.0012f;

                    Vector3 offset = right * widthWorld;

                    Vector3 v0 = p0 - offset;
                    Vector3 v1 = p0 + offset;
                    Vector3 v2 = p1 + offset;
                    Vector3 v3 = p1 - offset;

                    batch.QueueQuad(v0, v1, v2, v3, color, color, color, color);
                }
            }

            m_primitivesRenderer.Flush(camera.ViewProjectionMatrix);
        }

        public void AddTrail(Projectile projectile, Color color, float widthOnScreen, int maxPoints, double fadeDuration = 0.025, float minDistance = 0.14f)
        {
            TrailConfig config = new TrailConfig
            {
                Color = color,
                WidthOnScreen = widthOnScreen,
                MaxPoints = maxPoints,
                FadeDuration = fadeDuration,
                MinDistance = minDistance
            };

            AddTrail(projectile, config);
        }

        public void AddTrail(Projectile projectile, TrailConfig config)
        {
            if (projectile == null || config == null)
            {
                return;
            }

            if (m_projectileTrailMap.ContainsKey(projectile))
            {
                return;
            }

            TrailStyle trail = m_trailPool.Count > 0 ? m_trailPool.Dequeue() : new TrailStyle();

            trail.Projectile = projectile;
            trail.TrailConfig = config;
            trail.Points.Clear();
            trail.Points.EnsureCapacity(MathUtils.Max(2, config.MaxPoints));
            trail.LastPoint = null;
            trail.IsFading = false;
            trail.FadeAccumulator = 0.0;
            trail.VisibilityRange = projectile.CalcVisibilityRange != null ? projectile.CalcVisibilityRange() : 64f;

            m_activeTrails.Add(trail);
            m_projectileTrailMap[projectile] = trail;
        }

        public void RemoveTrail(Projectile projectile)
        {
            if (projectile == null)
            {
                return;
            }

            if (m_projectileTrailMap.TryGetValue(projectile, out TrailStyle trail))
            {
                DetachAndFade(trail);
            }
        }

        public override void Load(ValuesDictionary valuesDictionary)
        {
            base.Load(valuesDictionary);
            m_subsystemProjectiles = Project.FindSubsystem<SubsystemProjectiles>(true);
            m_subsystemProjectiles.ProjectileAdded += OnProjectileAdded;
            m_subsystemProjectiles.ProjectileRemoved += OnProjectileRemoved;

            if (CoreSettingsManager.GraphicsSettings.ProjectileTrail)
            {
                foreach (Projectile projectile in m_subsystemProjectiles.Projectiles)
                {
                    OnProjectileAdded(projectile);
                }
            }
        }

        public override void Dispose()
        {
            if (m_subsystemProjectiles != null)
            {
                m_subsystemProjectiles.ProjectileAdded -= OnProjectileAdded;
                m_subsystemProjectiles.ProjectileRemoved -= OnProjectileRemoved;
            }

            ReleaseAllTrails();
            base.Dispose();
        }

        public void RegisterTrail(Type projectileBlock, TrailConfig config)
        {
            if (projectileBlock == null || config == null)
            {
                return;
            }

            m_trailRegistry[projectileBlock] = config;
        }

        public void RegisterTrail<T>(TrailConfig config) where T : Block
        {
            if (config == null)
            {
                return;
            }

            m_trailRegistry[typeof(T)] = config;
        }

        private void OnProjectileAdded(Projectile projectile)
        {
            if (projectile == null || !CoreSettingsManager.GraphicsSettings.ProjectileTrail)
            {
                return;
            }

            int value = projectile.Value;
            int contents = Terrain.ExtractContents(value);
            int data = Terrain.ExtractData(value);
            Block block = BlocksManager.Blocks[contents];

            if (block == null)
            {
                return;
            }

            if (m_trailRegistry.TryGetValue(block.GetType(), out TrailConfig config))
            {
                AddTrail(projectile, config);
            }
            else if (block is ArrowBlock)
            {
                AddTrail(projectile, m_arrowTrailConfig);
            }
            else if (block is SpearBlock)
            {
                AddTrail(projectile, m_spearTrailConfig);
            }
            else if (block is BulletBlock)
            {
                BulletBlock.BulletType bulletType = BulletBlock.GetBulletType(data);
                if (bulletType == BulletBlock.BulletType.MusketBall)
                {
                    AddTrail(projectile, m_musketBallTrailConfig);
                }
                else
                {
                    AddTrail(projectile, m_bulletTrailConfig);
                }
            }
        }

        private void OnProjectileRemoved(Projectile projectile)
        {
            RemoveTrail(projectile);
        }

        private void DetachAndFade(TrailStyle trail)
        {
            if (trail.Projectile != null)
            {
                m_projectileTrailMap.Remove(trail.Projectile);
                trail.Projectile = null;
            }

            trail.IsFading = true;
            trail.FadeAccumulator = 0.0;
        }

        private void ReleaseAllTrails()
        {
            for (int i = 0; i < m_activeTrails.Count; i++)
            {
                ResetAndReturnToPool(m_activeTrails[i]);
            }

            m_activeTrails.Clear();
            m_projectileTrailMap.Clear();
        }

        private void ResetAndReturnToPool(TrailStyle trail)
        {
            if (trail.Projectile != null)
            {
                m_projectileTrailMap.Remove(trail.Projectile);
                trail.Projectile = null;
            }

            trail.TrailConfig = null;
            trail.Points.Clear();
            trail.LastPoint = null;
            trail.IsFading = false;
            trail.FadeAccumulator = 0.0;
            trail.VisibilityRange = 0f;
            m_trailPool.Enqueue(trail);
        }
    }
}
