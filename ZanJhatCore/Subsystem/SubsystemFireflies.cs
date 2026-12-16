using Engine;
using Engine.Graphics;
using GameEntitySystem;
using System;
using System.Collections.Generic;
using System.Linq;
using TemplatesDatabase;
using Game;

namespace ZanJhat.Core
{
    public class SubsystemFireflies : Subsystem, IDrawable, IUpdateable
    {
        public class Firefly
        {
            public Firefly(Vector3 position, double time, float hue, float saturation, ComponentPlayer owner)
            {
                Position = position;
                NextPosition = position;
                SpawnTime = time;
                LastVisibleTime = time;
                Hue = hue;
                Saturation = saturation;
                Owner = owner;
            }

            public Vector3 Position;
            public Vector3 NextPosition;
            public double TimeToStopMoving;
            public double SpawnTime;
            public float Hue;
            public float Saturation;
            public ComponentPlayer Owner;
            public bool IsVisible;
            public double LastVisibleTime;
        }

        public class PlayerFireflyManager
        {
            public ComponentPlayer Owner { get; set; }
            public List<Firefly> Fireflies { get; set; } = new List<Firefly>();
            public Vector3 LastUpdatePosition { get; set; }
            public double LastSpawnTime { get; set; }
            public int MaxFireflies { get; set; } = 96;
        }

        public static int[] m_drawOrders = [10];

        public SubsystemPlayers m_subsystemPlayers;
        public SubsystemTime m_subsystemTime;
        public SubsystemSky m_subsystemSky;
        public SubsystemWeather m_subsystemWeather;
        public SubsystemTerrain m_subsystemTerrain;
        public SubsystemGameInfo m_subsystemGameInfo;
        public SubsystemModelsRenderer m_subsystemModelsRenderer;

        public Game.Random m_random = new Game.Random();
        public Texture2D m_texture;
        public PrimitivesRenderer3D m_primitivesRenderer;

        public Dictionary<ComponentPlayer, PlayerFireflyManager> m_playerFireflyManagers = new Dictionary<ComponentPlayer, PlayerFireflyManager>();
        public List<Firefly> m_allFireflies = new List<Firefly>();

        private readonly HashSet<ComponentPlayer> m_activePlayersCache = new HashSet<ComponentPlayer>();
        private readonly List<ComponentPlayer> m_managersToRemove = new List<ComponentPlayer>();
        private readonly List<Firefly> m_firefliesToRemove = new List<Firefly>();

        public Func<ComponentPlayer, bool> AllowSpawnFirefly;
        public event Action<Firefly> FireflySpawned;
        public event Action<Firefly, float> FireflyUpdated;
        public event Action<Firefly> FireflyRemoved;

        public int[] DrawOrders => m_drawOrders;
        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public override void Load(ValuesDictionary valuesDictionary)
        {
            base.Load(valuesDictionary);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemWeather = Project.FindSubsystem<SubsystemWeather>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemModelsRenderer = Project.FindSubsystem<SubsystemModelsRenderer>(true);

            m_texture = ContentManager.Get<Texture2D>("Textures/RoundGlow");
            m_primitivesRenderer = m_subsystemModelsRenderer.PrimitivesRenderer;
        }

        public void Update(float dt)
        {
            if (m_subsystemGameInfo.WorldSettings.EnvironmentBehaviorMode != EnvironmentBehaviorMode.Living || !CoreSettingsManager.GraphicsSettings.Firefly)
            {
                if (m_allFireflies.Count > 0 || m_playerFireflyManagers.Count > 0)
                {
                    ClearAllFireflies();
                }

                return;
            }

            double nowTime = m_subsystemTime.GameTime;

            UpdatePlayerManagers();

            for (int i = 0; i < m_subsystemPlayers.ComponentPlayers.Count; i++)
            {
                ComponentPlayer componentPlayer = m_subsystemPlayers.ComponentPlayers[i];
                if (componentPlayer == null)
                    continue;

                Vector3 playerPosition = componentPlayer.ComponentBody.Position;

                if (m_playerFireflyManagers.TryGetValue(componentPlayer, out PlayerFireflyManager manager))
                {
                    manager.LastUpdatePosition = playerPosition;
                    SpawnFirefliesForPlayer(manager, playerPosition, nowTime);
                    LimitFirefliesForPlayer(manager, playerPosition);
                }
            }

            CleanupOldFireflies();

            for (int i = 0; i < m_allFireflies.Count; i++)
            {
                Firefly firefly = m_allFireflies[i];
                bool nearAnyPlayer = IsNearAnyPlayer(firefly.Position, 32f);

                firefly.IsVisible = nearAnyPlayer;
                if (nearAnyPlayer)
                {
                    firefly.LastVisibleTime = nowTime;
                    UpdateFireflyMovement(firefly, nowTime, dt);
                    FireflyUpdated?.Invoke(firefly, dt);
                }
            }

            RemoveInvisibleFireflies();
        }

        public void UpdatePlayerManagers()
        {
            double nowTime = m_subsystemTime.GameTime;

            m_activePlayersCache.Clear();
            for (int i = 0; i < m_subsystemPlayers.ComponentPlayers.Count; i++)
            {
                ComponentPlayer componentPlayer = m_subsystemPlayers.ComponentPlayers[i];
                if (componentPlayer == null)
                    continue;

                m_activePlayersCache.Add(componentPlayer);

                if (!m_playerFireflyManagers.ContainsKey(componentPlayer))
                {
                    m_playerFireflyManagers[componentPlayer] = new PlayerFireflyManager
                    {
                        Owner = componentPlayer,
                        LastUpdatePosition = componentPlayer.ComponentBody.Position,
                        LastSpawnTime = nowTime
                    };
                }
            }

            m_managersToRemove.Clear();
            foreach (ComponentPlayer componentPlayer in m_playerFireflyManagers.Keys)
            {
                if (!m_activePlayersCache.Contains(componentPlayer))
                {
                    m_managersToRemove.Add(componentPlayer);
                }
            }

            for (int i = 0; i < m_managersToRemove.Count; i++)
            {
                ComponentPlayer componentPlayer = m_managersToRemove[i];
                PlayerFireflyManager manager = m_playerFireflyManagers[componentPlayer];

                for (int j = 0; j < manager.Fireflies.Count; j++)
                {
                    Firefly firefly = manager.Fireflies[j];
                    m_allFireflies.Remove(firefly);
                    FireflyRemoved?.Invoke(firefly);
                }

                manager.Fireflies.Clear();
                m_playerFireflyManagers.Remove(componentPlayer);
            }

            m_managersToRemove.Clear();
            m_activePlayersCache.Clear();
        }

        public void CleanupOldFireflies()
        {
            double nowTime = m_subsystemTime.GameTime;

            foreach (PlayerFireflyManager manager in m_playerFireflyManagers.Values)
            {
                Vector3 ownerPosition = manager.Owner.ComponentBody.Position;

                for (int i = manager.Fireflies.Count - 1; i >= 0; i--)
                {
                    Firefly firefly = manager.Fireflies[i];
                    float distanceSq = Vector3.DistanceSquared(firefly.Position, ownerPosition);
                    bool remove = firefly.Owner == null || distanceSq > 32f * 32f || nowTime - firefly.SpawnTime > 60.0;

                    if (remove)
                    {
                        manager.Fireflies.RemoveAt(i);
                        m_allFireflies.Remove(firefly);
                        FireflyRemoved?.Invoke(firefly);
                    }
                }
            }

            // Dọn các đom đóm không có Owner (tạo qua API public SpawnFirefly(pos, null)) khi quá thời gian tồn tại.
            for (int i = m_allFireflies.Count - 1; i >= 0; i--)
            {
                Firefly firefly = m_allFireflies[i];
                if (firefly.Owner == null && nowTime - firefly.SpawnTime > 60.0)
                {
                    m_allFireflies.RemoveAt(i);
                    FireflyRemoved?.Invoke(firefly);
                }
            }
        }

        public void UpdateFireflyMovement(Firefly firefly, double nowTime, float dt)
        {
            if (nowTime >= firefly.TimeToStopMoving)
            {
                firefly.NextPosition += m_random.Vector3(0.3f);
                firefly.TimeToStopMoving = nowTime + Vector3.Distance(firefly.Position, firefly.NextPosition) * m_random.Float(2f, 10f);
            }
            else
            {
                float timeLeft = (float)(firefly.TimeToStopMoving - nowTime);
                if (timeLeft > 0f)
                {
                    Vector3 speed = (firefly.NextPosition - firefly.Position) / timeLeft * dt;

                    Vector3 delta = firefly.NextPosition - firefly.Position;

                    if (delta.LengthSquared() < speed.LengthSquared())
                        firefly.Position = firefly.NextPosition;
                    else
                        firefly.Position += speed;
                }
            }
        }

        // Chỉ đảm nhiệm render đom đóm quanh camera hiện tại (không sửa trạng thái dùng chung khi Split-Screen).
        public void Draw(Camera camera, int drawOrder)
        {
            if (m_subsystemGameInfo.WorldSettings.EnvironmentBehaviorMode != EnvironmentBehaviorMode.Living || !CoreSettingsManager.GraphicsSettings.Firefly)
                return;

            if (m_allFireflies.Count == 0 || camera?.GameWidget?.PlayerData?.ComponentPlayer == null)
                return;

            double nowTime = m_subsystemTime.GameTime;
            TexturedBatch3D batch = m_primitivesRenderer.TexturedBatch(m_texture, true, 0, null, RasterizerState.CullCounterClockwiseScissor, null, SamplerState.AnisotropicWrap);

            for (int i = 0; i < m_allFireflies.Count; i++)
            {
                Firefly firefly = m_allFireflies[i];
                float distance = Vector3.Distance(firefly.Position, camera.ViewPosition);

                if (distance < 32f)
                {
                    DrawFirefly(camera, firefly, distance, nowTime, batch);
                }
            }
        }

        public void SpawnFirefliesForPlayer(PlayerFireflyManager manager, Vector3 playerPosition, double nowTime)
        {
            int x = Terrain.ToCell(playerPosition.X);
            int y = MathUtils.Clamp((int)playerPosition.Y, 0, TerrainChunk.Height - 1);
            int z = Terrain.ToCell(playerPosition.Z);

            if (m_subsystemSky.SkyLightIntensity < 0.4f && m_subsystemWeather.PrecipitationIntensity == 0f && !SubsystemWeather.IsPlaceFrozen(m_subsystemTerrain.Terrain.GetTemperature(x, z), y))
            {
                if (AllowSpawnFirefly != null && !AllowSpawnFirefly(manager.Owner))
                    return;

                float fillRatio = manager.Fireflies.Count / (float)manager.MaxFireflies;
                double spawnInterval = MathUtils.Lerp(0.2, 1.0, fillRatio);

                if (nowTime > manager.LastSpawnTime + spawnInterval)
                {
                    manager.LastSpawnTime = nowTime;

                    int humidity = m_subsystemTerrain.Terrain.GetHumidity(x, z);
                    float spawnChance = CalculateSpawnChance(humidity);

                    if (m_random.Float(0f, 1f) < spawnChance)
                    {
                        if (FindValidSpawnPosition(playerPosition, out Vector3 spawnPosition))
                        {
                            Firefly firefly = new Firefly(
                                spawnPosition,
                                nowTime,
                                m_random.Float(60f, 150f),
                                m_random.Float(0.5f, 1f),
                                manager.Owner);

                            manager.Fireflies.Add(firefly);
                            m_allFireflies.Add(firefly);

                            FireflySpawned?.Invoke(firefly);
                        }
                    }
                }
            }
        }

        public float CalculateSpawnChance(int humidity)
        {
            if (humidity > 12)
                return 0.9f;
            if (humidity > 10)
                return 0.75f;
            if (humidity > 8)
                return 0.6f;
            if (humidity > 6)
                return 0.45f;

            return 0.3f;
        }

        public bool FindValidSpawnPosition(Vector3 center, out Vector3 result)
        {
            for (int i = 0; i < 10; i++)
            {
                float angle = m_random.Float(0f, MathUtilsEx.TwoPi);
                float radius = MathUtils.Lerp(6f, 16f, MathUtils.Sqrt(m_random.Float(0f, 1f)));

                Vector3 randomPosition = new Vector3(
                    center.X + MathUtils.Cos(angle) * radius,
                    0f,
                    center.Z + MathUtils.Sin(angle) * radius);

                int rx = Terrain.ToCell(randomPosition.X);
                int rz = Terrain.ToCell(randomPosition.Z);

                int topHeight = m_subsystemTerrain.Terrain.GetTopHeight(rx, rz);
                randomPosition.Y = MathUtils.Clamp(topHeight + m_random.Float(0.4f, 6f), 0f, TerrainChunk.Height - 1);

                int ry = MathUtils.Clamp((int)randomPosition.Y, 0, TerrainChunk.Height - 1);
                int lightAtPosition = m_subsystemTerrain.Terrain.GetCellLight(rx, ry, rz);

                if (lightAtPosition < 9)
                {
                    result = randomPosition;
                    return true;
                }
            }

            result = Vector3.Zero;
            return false;
        }

        public void LimitFirefliesForPlayer(PlayerFireflyManager manager, Vector3 playerPosition)
        {
            int nearbyFirefliesCount = CountNearbyFireflies(playerPosition, 40f);

            int nearbyPlayersCount = CountNearbyPlayers(playerPosition, 40f);

            int adjustedMaxFireflies = CalculateAdjustedMaxFireflies(manager.MaxFireflies, nearbyPlayersCount);

            if (nearbyFirefliesCount > adjustedMaxFireflies)
            {
                RemoveExcessFireflies(manager, nearbyFirefliesCount - adjustedMaxFireflies);
            }
        }

        public int CountNearbyFireflies(Vector3 position, float radius)
        {
            int count = 0;
            float radiusSq = radius * radius;
            for (int i = 0; i < m_allFireflies.Count; i++)
            {
                if (Vector3.DistanceSquared(m_allFireflies[i].Position, position) < radiusSq)
                {
                    count++;
                }
            }
            return count;
        }

        public int CountNearbyPlayers(Vector3 position, float radius)
        {
            int count = 0;
            float radiusSq = radius * radius;
            for (int i = 0; i < m_subsystemPlayers.ComponentPlayers.Count; i++)
            {
                ComponentPlayer componentPlayer = m_subsystemPlayers.ComponentPlayers[i];
                if (componentPlayer != null && Vector3.DistanceSquared(componentPlayer.ComponentBody.Position, position) < radiusSq)
                {
                    count++;
                }
            }
            return count;
        }

        public int CalculateAdjustedMaxFireflies(int baseMax, int nearbyPlayersCount)
        {
            // Giảm hạn mức đom đóm mỗi người khi nhiều player đứng gần nhau để tránh dồn mật độ cục bộ
            if (nearbyPlayersCount <= 1)
                return baseMax;
            if (nearbyPlayersCount == 2)
                return (int)(baseMax * 0.8f);
            if (nearbyPlayersCount == 3)
                return (int)(baseMax * 0.6f);

            return (int)(baseMax * 0.4f);
        }

        public void RemoveExcessFireflies(PlayerFireflyManager manager, int excessCount)
        {
            Vector3 center = manager.LastUpdatePosition;

            for (int i = 0; i < excessCount && manager.Fireflies.Count > 0; i++)
            {
                int farthestIndex = -1;
                float farthestDistance = -1f;

                for (int j = 0; j < manager.Fireflies.Count; j++)
                {
                    float d = Vector3.DistanceSquared(manager.Fireflies[j].Position, center);

                    if (d > farthestDistance)
                    {
                        farthestDistance = d;
                        farthestIndex = j;
                    }
                }

                if (farthestIndex >= 0)
                {
                    Firefly f = manager.Fireflies[farthestIndex];

                    manager.Fireflies.RemoveAt(farthestIndex);
                    m_allFireflies.Remove(f);

                    FireflyRemoved?.Invoke(f);
                }
            }
        }

        public void RemoveInvisibleFireflies()
        {
            double nowTime = m_subsystemTime.GameTime;
            m_firefliesToRemove.Clear();

            for (int i = 0; i < m_allFireflies.Count; i++)
            {
                Firefly firefly = m_allFireflies[i];
                // Thu hồi đom đóm nằm ngoài vùng hoạt động của mọi người chơi quá 2 giây
                if (!firefly.IsVisible && nowTime - firefly.LastVisibleTime > 2.0)
                {
                    m_firefliesToRemove.Add(firefly);
                }
            }

            for (int i = 0; i < m_firefliesToRemove.Count; i++)
            {
                Firefly firefly = m_firefliesToRemove[i];
                if (firefly.Owner != null && m_playerFireflyManagers.TryGetValue(firefly.Owner, out PlayerFireflyManager manager))
                {
                    manager.Fireflies.Remove(firefly);
                }
                m_allFireflies.Remove(firefly);
                FireflyRemoved?.Invoke(firefly);
            }

            m_firefliesToRemove.Clear();
        }

        public void DrawFirefly(Camera camera, Firefly firefly, float distance, double nowTime, TexturedBatch3D batch)
        {
            double timePassed = (nowTime - firefly.SpawnTime) * 0.5;

            float pulse = 0.5f + 0.5f * MathUtils.Sin((float)(timePassed * 3f + firefly.SpawnTime));
            pulse = pulse * pulse * pulse;

            float size = MathUtils.Lerp(0.006f, 0.035f, pulse);

            size *= MathUtils.Clamp(1.5f - distance / 32f, 0.5f, 1.5f);

            Vector3 v1 = Vector3.Cross(camera.ViewDirection, Vector3.UnitY);
            if (v1.LengthSquared() < 0.0001f)
                v1 = Vector3.UnitX;
            else
                v1 = Vector3.Normalize(v1);

            Vector3 v2 = -Vector3.Normalize(Vector3.Cross(camera.ViewDirection, v1));

            Vector3 p1 = Vector3.Transform(firefly.Position + size * (-v1 - v2), camera.ViewMatrix);
            Vector3 p2 = Vector3.Transform(firefly.Position + size * (v1 - v2), camera.ViewMatrix);
            Vector3 p3 = Vector3.Transform(firefly.Position + size * (-v1 + v2), camera.ViewMatrix);
            Vector3 p4 = Vector3.Transform(firefly.Position + size * (v1 + v2), camera.ViewMatrix);

            float brightness = MathUtils.Clamp(0.85f + size * 10 - distance * 0.015f, 0.2f, 1f);

            Vector3 hsv = new Vector3(firefly.Hue, firefly.Saturation, brightness);

            batch.QueueQuad(
                p1, p3, p4, p2,
                new Vector2(0, 1), new Vector2(0, 0),
                new Vector2(1, 0), new Vector2(1, 1),
                new Color(Color.HsvToRgb(hsv)));
        }

        public Firefly SpawnFirefly(Vector3 position, ComponentPlayer owner)
        {
            Firefly firefly = new Firefly(
                position,
                m_subsystemTime.GameTime,
                m_random.Float(60f, 150f),
                m_random.Float(0.5f, 1f),
                owner);

            m_allFireflies.Add(firefly);
            FireflySpawned?.Invoke(firefly);

            if (owner != null && m_playerFireflyManagers.TryGetValue(owner, out PlayerFireflyManager manager))
                manager.Fireflies.Add(firefly);

            return firefly;
        }

        public void RemoveFirefly(Firefly firefly)
        {
            if (firefly == null)
                return;

            if (firefly.Owner != null && m_playerFireflyManagers.TryGetValue(firefly.Owner, out PlayerFireflyManager manager))
                manager.Fireflies.Remove(firefly);

            m_allFireflies.Remove(firefly);

            FireflyRemoved?.Invoke(firefly);
        }

        private bool IsNearAnyPlayer(Vector3 position, float radius)
        {
            float radiusSq = radius * radius;
            for (int i = 0; i < m_subsystemPlayers.ComponentPlayers.Count; i++)
            {
                ComponentPlayer componentPlayer = m_subsystemPlayers.ComponentPlayers[i];
                if (componentPlayer != null && Vector3.DistanceSquared(position, componentPlayer.ComponentBody.Position) < radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private void ClearAllFireflies()
        {
            for (int i = m_allFireflies.Count - 1; i >= 0; i--)
            {
                FireflyRemoved?.Invoke(m_allFireflies[i]);
            }

            m_allFireflies.Clear();
            m_playerFireflyManagers.Clear();
            m_managersToRemove.Clear();
            m_firefliesToRemove.Clear();
        }
    }
}
