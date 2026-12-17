using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    public readonly struct RelativeCoord : IFormattable
    {
        public float Value { get; }
        public bool IsRelative { get; }

        public RelativeCoord(float value, bool isRelative)
        {
            Value = value;
            IsRelative = isRelative;
        }

        public float Resolve(float origin) => IsRelative ? origin + Value : Value;

        // Giới hạn tọa độ ô để (int)Math.Floor không tràn số / trả về giá trị không xác định với giá trị cực lớn
        public const float MaxCellCoordinate = 1_000_000_000f;

        public static int ToCell(float value) =>
            (int)Math.Floor(Math.Clamp(value, -MaxCellCoordinate, MaxCellCoordinate));

        public int ResolveCell(float origin) => ToCell(Resolve(origin));

        public static RelativeCoord Parse(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                throw new FormatException("Coordinate cannot be empty.");

            string trimmed = input.Trim();
            if (trimmed == "~")
                return new RelativeCoord(0f, true);

            if (trimmed.StartsWith("~", StringComparison.Ordinal))
            {
                string offsetPart = trimmed.Substring(1);
                if (string.IsNullOrEmpty(offsetPart))
                    return new RelativeCoord(0f, true);

                if (float.TryParse(offsetPart, NumberStyles.Float, CultureInfo.InvariantCulture, out float offset) && float.IsFinite(offset))
                    return new RelativeCoord(offset, true);

                throw new FormatException($"Invalid relative coordinate '{input}'. Expected '~' or '~<number>'.");
            }

            if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float absolute) && float.IsFinite(absolute))
                return new RelativeCoord(absolute, false);

            throw new FormatException($"Invalid coordinate '{input}'. Expected a number or '~<offset>'.");
        }

        public override string ToString() => ToString(null, CultureInfo.InvariantCulture);

        public string ToString(string format, IFormatProvider formatProvider)
        {
            if (IsRelative)
                return Math.Abs(Value) < 0.0001f ? "~" : $"~{Value.ToString(format ?? "0.##", formatProvider)}";
            return Value.ToString(format ?? "0.##", formatProvider);
        }
    }

    public sealed class RelativeCoordArgumentType : ArgumentTypeBase<RelativeCoord>
    {
        public static readonly RelativeCoordArgumentType Instance = new RelativeCoordArgumentType();
        public static RelativeCoordArgumentType Coord() => Instance;
        public static RelativeCoord GetCoord<TSource>(CommandContext<TSource> ctx, string name) => ctx.GetArgument<RelativeCoord>(name);
        public override IEnumerable<string> Examples => new[] { "~", "~5", "100" };

        public override RelativeCoord Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            string token = reader.ReadToken();
            try
            {
                return RelativeCoord.Parse(token);
            }
            catch (Exception ex)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.Create(reader, ex.Message);
            }
        }

        public override Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            foreach (string c in new[] { "~", "~5", "~-5" })
            {
                if (c.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                    builder.Suggest(c, "Tọa độ");
            }
            return builder.BuildFuture();
        }
    }

    public enum EntitySortMode
    {
        Arbitrary = 0,
        Nearest = 1,
        Furthest = 2,
        Random = 3
    }

    // Bộ chọn thực thể (@s/@p/@r/@a/@e[...]) truy vấn Project.Entities/ComponentBody/ModEntityHelper theo ngữ cảnh CommandSource.
    public sealed class EntitySelector
    {
        public string Raw { get; }
        public string TargetToken { get; }
        public bool IsSelectorVariable { get; }

        public string TypeFilter { get; private set; }
        public bool NegateType { get; private set; }
        public string NameFilter { get; private set; }
        public bool NegateName { get; private set; }
        public float? MinDistance { get; private set; }
        public float? MaxDistance { get; private set; }
        public int? Limit { get; private set; }
        public EntitySortMode Sort { get; private set; } = EntitySortMode.Arbitrary;
        public float? OriginX { get; private set; }
        public float? OriginY { get; private set; }
        public float? OriginZ { get; private set; }

        public static EntitySelector Self => Parse("@s");
        public static EntitySelector NearestPlayer => Parse("@p");
        public static EntitySelector AllPlayers => Parse("@a");
        public static EntitySelector AllEntities => Parse("@e");

        private EntitySelector(string raw, string targetToken, bool isVariable)
        {
            Raw = raw;
            TargetToken = targetToken;
            IsSelectorVariable = isVariable;
        }

        public static EntitySelector Parse(string input)
        {
            BrigadierStringReader reader = new BrigadierStringReader(input?.Trim() ?? string.Empty);
            EntitySelector selector = Parse(reader);
            reader.SkipWhitespace();
            if (reader.CanRead())
                throw CommandSyntaxException.Create(reader, $"Unexpected trailing characters in selector '{input}'.");
            return selector;
        }

        public static EntitySelector Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            if (!reader.CanRead())
                throw CommandSyntaxException.Create(reader, "Expected entity selector (@s, @p, @a, @r, @e, or player name).");

            if (reader.Peek() == '@')
            {
                reader.Skip();
                if (!reader.CanRead())
                    throw CommandSyntaxException.Create(reader, "Expected selector variable after '@' (s, p, a, r, e).");

                char varChar = char.ToLowerInvariant(reader.Read());
                if (varChar != 's' && varChar != 'p' && varChar != 'a' && varChar != 'r' && varChar != 'e')
                {
                    reader.Cursor--;
                    throw CommandSyntaxException.Create(reader, $"Unknown selector '@{varChar}'. Supported: @s, @p, @a, @r, @e.");
                }

                EntitySelector selector = new EntitySelector(string.Empty, "@" + varChar, true);
                if (varChar == 'p') { selector.Sort = EntitySortMode.Nearest; selector.Limit = 1; }
                else if (varChar == 'r') { selector.Sort = EntitySortMode.Random; selector.Limit = 1; }

                if (reader.CanRead() && reader.Peek() == '[')
                    ParseArguments(reader, selector);

                string raw = reader.Source.Substring(start, reader.Cursor - start);
                return new EntitySelector(raw, selector.TargetToken, true)
                {
                    TypeFilter = selector.TypeFilter,
                    NegateType = selector.NegateType,
                    NameFilter = selector.NameFilter,
                    NegateName = selector.NegateName,
                    MinDistance = selector.MinDistance,
                    MaxDistance = selector.MaxDistance,
                    Limit = selector.Limit,
                    Sort = selector.Sort,
                    OriginX = selector.OriginX,
                    OriginY = selector.OriginY,
                    OriginZ = selector.OriginZ
                };
            }

            string name = reader.ReadString();
            if (string.IsNullOrWhiteSpace(name))
                throw CommandSyntaxException.Create(reader, "Expected player name or selector.");
            return new EntitySelector(name, name, false);
        }

        private static void ParseArguments(BrigadierStringReader reader, EntitySelector selector)
        {
            reader.Expect('[');
            reader.SkipWhitespace();
            while (reader.CanRead() && reader.Peek() != ']')
            {
                string key = ReadKey(reader).ToLowerInvariant();
                reader.SkipWhitespace();
                reader.Expect('=');
                reader.SkipWhitespace();
                string value = ReadValue(reader);
                ApplyArgument(reader, selector, key, value);
                reader.SkipWhitespace();
                if (reader.CanRead() && reader.Peek() == ',')
                {
                    reader.Skip();
                    reader.SkipWhitespace();
                }
                else break;
            }
            reader.Expect(']');
        }

        private static string ReadKey(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            while (reader.CanRead())
            {
                char c = reader.Peek();
                if (c == '=' || c == ']' || c == ',' || char.IsWhiteSpace(c)) break;
                reader.Skip();
            }
            string key = reader.Source.Substring(start, reader.Cursor - start);
            if (string.IsNullOrEmpty(key))
                throw CommandSyntaxException.Create(reader, "Expected selector filter key.");
            return key;
        }

        private static string ReadValue(BrigadierStringReader reader)
        {
            if (reader.CanRead() && BrigadierStringReader.IsQuotedStringStart(reader.Peek()))
                return reader.ReadQuotedString();

            int start = reader.Cursor;
            while (reader.CanRead())
            {
                char c = reader.Peek();
                if (c == ',' || c == ']') break;
                reader.Skip();
            }
            return reader.Source.Substring(start, reader.Cursor - start).Trim();
        }

        private static void ApplyArgument(BrigadierStringReader reader, EntitySelector selector, string key, string value)
        {
            switch (key)
            {
                case "type":
                    selector.NegateType = value.StartsWith("!");
                    selector.TypeFilter = selector.NegateType ? value.Substring(1) : value;
                    break;
                case "name":
                    selector.NegateName = value.StartsWith("!");
                    selector.NameFilter = selector.NegateName ? value.Substring(1) : value;
                    break;
                case "distance":
                    int dots = value.IndexOf("..", StringComparison.Ordinal);
                    if (dots < 0)
                    {
                        float exact = ParseFloatValue(reader, value, "distance");
                        if (exact < 0f)
                            throw CommandSyntaxException.Create(reader, $"Distance cannot be negative: '{value}'.");
                        selector.MinDistance = exact;
                        selector.MaxDistance = exact;
                    }
                    else
                    {
                        string minPart = value.Substring(0, dots);
                        string maxPart = value.Substring(dots + 2);
                        if (string.IsNullOrEmpty(minPart) && string.IsNullOrEmpty(maxPart))
                            throw CommandSyntaxException.Create(reader, "Invalid empty distance range '..'.");
                        if (!string.IsNullOrEmpty(minPart))
                        {
                            float minVal = ParseFloatValue(reader, minPart, "distance min");
                            if (minVal < 0f)
                                throw CommandSyntaxException.Create(reader, $"Distance cannot be negative: '{minPart}'.");
                            selector.MinDistance = minVal;
                        }
                        if (!string.IsNullOrEmpty(maxPart))
                        {
                            float maxVal = ParseFloatValue(reader, maxPart, "distance max");
                            if (maxVal < 0f)
                                throw CommandSyntaxException.Create(reader, $"Distance cannot be negative: '{maxPart}'.");
                            selector.MaxDistance = maxVal;
                        }
                        if (selector.MinDistance.HasValue && selector.MaxDistance.HasValue && selector.MinDistance.Value > selector.MaxDistance.Value)
                            throw CommandSyntaxException.Create(reader, $"Distance min ({selector.MinDistance}) cannot exceed max ({selector.MaxDistance}).");
                    }
                    break;
                case "r":
                    float rVal = ParseFloatValue(reader, value, "r");
                    if (rVal < 0f)
                        throw CommandSyntaxException.Create(reader, $"Radius 'r' cannot be negative: '{value}'.");
                    selector.MaxDistance = rVal;
                    break;
                case "rm":
                    float rmVal = ParseFloatValue(reader, value, "rm");
                    if (rmVal < 0f)
                        throw CommandSyntaxException.Create(reader, $"Radius 'rm' cannot be negative: '{value}'.");
                    selector.MinDistance = rmVal;
                    break;
                case "limit":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lim) || lim < 1)
                        throw CommandSyntaxException.Create(reader, $"Invalid selector limit '{value}'.");
                    selector.Limit = lim;
                    break;
                case "c":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cVal) || cVal == 0)
                        throw CommandSyntaxException.Create(reader, $"Invalid selector count '{value}'.");
                    if (cVal < 0)
                    {
                        selector.Sort = EntitySortMode.Furthest;
                        selector.Limit = -cVal;
                    }
                    else
                    {
                        selector.Limit = cVal;
                    }
                    break;
                case "sort":
                    switch (value.ToLowerInvariant())
                    {
                        case "nearest": selector.Sort = EntitySortMode.Nearest; break;
                        case "furthest": selector.Sort = EntitySortMode.Furthest; break;
                        case "random": selector.Sort = EntitySortMode.Random; break;
                        case "arbitrary": selector.Sort = EntitySortMode.Arbitrary; break;
                        default: throw CommandSyntaxException.Create(reader, $"Invalid sort mode '{value}'.");
                    }
                    break;
                case "x": selector.OriginX = ParseFloatValue(reader, value, "x"); break;
                case "y": selector.OriginY = ParseFloatValue(reader, value, "y"); break;
                case "z": selector.OriginZ = ParseFloatValue(reader, value, "z"); break;
                default: throw CommandSyntaxException.Create(reader, $"Unknown selector argument '{key}'.");
            }
        }

        private static float ParseFloatValue(BrigadierStringReader reader, string value, string name)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v))
                return v;
            throw CommandSyntaxException.Create(reader, $"Invalid number '{value}' for selector argument '{name}'.");
        }

        public List<Entity> ResolveEntities(CommandSource source)
        {
            List<Entity> results = new List<Entity>();
            if (source == null || source.Project == null)
                return results;

            Vector3 origin = new Vector3(
                OriginX ?? source.Position.X,
                OriginY ?? source.Position.Y,
                OriginZ ?? source.Position.Z);

            SubsystemPlayers subsystemPlayers = source.SubsystemConsole?.m_subsystemPlayers
                ?? source.Project.FindSubsystem<SubsystemPlayers>(false);

            if (!IsSelectorVariable)
            {
                if (subsystemPlayers != null)
                {
                    foreach (ComponentPlayer p in subsystemPlayers.ComponentPlayers)
                    {
                        if (string.Equals(p.PlayerData?.Name, TargetToken, StringComparison.OrdinalIgnoreCase))
                            results.Add(p.Entity);
                    }
                    if (results.Count == 0)
                    {
                        foreach (ComponentPlayer p in subsystemPlayers.ComponentPlayers)
                        {
                            if (p.PlayerData?.Name != null &&
                                p.PlayerData.Name.Contains(TargetToken, StringComparison.OrdinalIgnoreCase))
                                results.Add(p.Entity);
                        }
                    }
                }
                return results;
            }

            IEnumerable<Entity> candidates;
            switch (TargetToken)
            {
                case "@s":
                    candidates = source.Entity != null ? new[] { source.Entity } : Array.Empty<Entity>();
                    break;
                case "@a":
                case "@p":
                case "@r":
                    candidates = subsystemPlayers != null
                        ? subsystemPlayers.ComponentPlayers.Select(p => p.Entity).Where(e => e != null)
                        : Array.Empty<Entity>();
                    break;
                case "@e":
                default:
                    candidates = source.Project.Entities.Where(e => e != null && e.FindComponent<ComponentBody>() != null);
                    break;
            }

            List<Entity> filtered = new List<Entity>();
            foreach (Entity entity in candidates)
            {
                if (MatchesFilters(entity, origin))
                    filtered.Add(entity);
            }

            if (Sort == EntitySortMode.Nearest)
                filtered.Sort((a, b) => Vector3.DistanceSquared(GetPos(a), origin).CompareTo(Vector3.DistanceSquared(GetPos(b), origin)));
            else if (Sort == EntitySortMode.Furthest)
                filtered.Sort((a, b) => Vector3.DistanceSquared(GetPos(b), origin).CompareTo(Vector3.DistanceSquared(GetPos(a), origin)));
            else if (Sort == EntitySortMode.Random && filtered.Count > 1)
            {
                Game.Random rng = source.SubsystemConsole?.m_random ?? new Game.Random();
                for (int i = filtered.Count - 1; i > 0; i--)
                {
                    int j = rng.Int(i + 1);
                    Entity tmp = filtered[i]; filtered[i] = filtered[j]; filtered[j] = tmp;
                }
            }

            if (Limit.HasValue && filtered.Count > Limit.Value)
                filtered.RemoveRange(Limit.Value, filtered.Count - Limit.Value);

            return filtered;
        }

        public List<ComponentPlayer> ResolvePlayers(CommandSource source)
        {
            List<ComponentPlayer> players = new List<ComponentPlayer>();
            foreach (Entity e in ResolveEntities(source))
            {
                ComponentPlayer p = e.FindComponent<ComponentPlayer>();
                if (p != null) players.Add(p);
            }
            return players;
        }

        // Khớp nếu template của entity kế thừa (trực tiếp hoặc gián tiếp) từ template tên "typeName", ví dụ Wolf_Gray -> Wolf.
        private static bool InheritsFromTemplate(Entity entity, string typeName)
        {
            DatabaseObject current = entity.ValuesDictionary?.DatabaseObject;
            for (int depth = 0; current != null && depth < 32; depth++)
            {
                if (string.Equals(current.Name, typeName, StringComparison.OrdinalIgnoreCase)) return true;
                current = current.EffectiveInheritanceParent;
            }
            return false;
        }

        private bool MatchesFilters(Entity entity, Vector3 origin)
        {
            if (MinDistance.HasValue || MaxDistance.HasValue)
            {
                float dist = Vector3.Distance(GetPos(entity), origin);
                if (MinDistance.HasValue && dist < MinDistance.Value) return false;
                if (MaxDistance.HasValue && dist > MaxDistance.Value) return false;
            }

            if (!string.IsNullOrEmpty(TypeFilter))
            {
                string templateName = entity.ValuesDictionary?.DatabaseObject?.Name ?? string.Empty;
                ComponentCreature creature = entity.FindComponent<ComponentCreature>();
                string displayName = creature?.DisplayName ?? string.Empty;
                bool isPlayer = entity.FindComponent<ComponentPlayer>() != null;

                bool matched =
                    string.Equals(templateName, TypeFilter, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(displayName, TypeFilter, StringComparison.OrdinalIgnoreCase) ||
                    (isPlayer && string.Equals(TypeFilter, "player", StringComparison.OrdinalIgnoreCase)) ||
                    InheritsFromTemplate(entity, TypeFilter);

                if (NegateType ? matched : !matched) return false;
            }

            if (!string.IsNullOrEmpty(NameFilter))
            {
                ComponentPlayer player = entity.FindComponent<ComponentPlayer>();
                ComponentCreature creature = entity.FindComponent<ComponentCreature>();
                string entityName = player?.PlayerData?.Name ?? creature?.DisplayName ?? entity.ValuesDictionary?.DatabaseObject?.Name ?? string.Empty;
                bool matched = string.Equals(entityName, NameFilter, StringComparison.OrdinalIgnoreCase);
                if (NegateName ? matched : !matched) return false;
            }

            return true;
        }

        private static Vector3 GetPos(Entity entity) => entity?.FindComponent<ComponentBody>()?.Position ?? Vector3.Zero;
        public override string ToString() => Raw;
    }

    public sealed class EntitySelectorArgumentType : ArgumentTypeBase<EntitySelector>
    {
        public static readonly EntitySelectorArgumentType Instance = new EntitySelectorArgumentType();
        public static EntitySelectorArgumentType Entities() => Instance;
        public static EntitySelector GetSelector<TSource>(CommandContext<TSource> ctx, string name) => ctx.GetArgument<EntitySelector>(name);
        public override IEnumerable<string> Examples => new[] { "@s", "@p", "@a", "@r", "@e[type=Wolf,distance=..15]" };

        public override EntitySelector Parse(BrigadierStringReader reader) => EntitySelector.Parse(reader);

        private static readonly string[] s_selectorKeys = { "type=", "name=", "distance=", "limit=", "sort=", "r=", "rm=", "c=", "x=", "y=", "z=" };
        private static readonly string[] s_sortModes = { "nearest", "furthest", "random", "arbitrary" };

        public override Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            string rem = builder.Remaining;

            // Gợi ý ngữ cảnh bên trong bộ lọc @e[type=..., sort=..., ...]
            int openBracket = rem.IndexOf('[');
            if (openBracket >= 2 && rem[0] == '@' && rem.IndexOf(']', openBracket) < 0)
            {
                int lastComma = rem.LastIndexOf(',');
                int partStartRel = Math.Max(openBracket, lastComma) + 1;
                while (partStartRel < rem.Length && char.IsWhiteSpace(rem[partStartRel]))
                    partStartRel++;

                string currentPart = rem.Substring(partStartRel);
                int eqIdx = currentPart.IndexOf('=');

                if (eqIdx < 0)
                {
                    SuggestionsBuilder keyBuilder = builder.CreateOffset(builder.Start + partStartRel);
                    foreach (string key in s_selectorKeys)
                    {
                        if (key.StartsWith(currentPart, StringComparison.OrdinalIgnoreCase))
                            keyBuilder.Suggest(key, "Bộ lọc thực thể");
                    }
                    return keyBuilder.BuildFuture();
                }

                string keyName = currentPart.Substring(0, eqIdx).Trim().ToLowerInvariant();
                int valStartRel = partStartRel + eqIdx + 1;
                while (valStartRel < rem.Length && char.IsWhiteSpace(rem[valStartRel]))
                    valStartRel++;

                string valPrefix = rem.Substring(valStartRel);
                bool negated = valPrefix.StartsWith("!");
                if (negated)
                {
                    valStartRel++;
                    valPrefix = valPrefix.Substring(1);
                }

                SuggestionsBuilder valBuilder = builder.CreateOffset(builder.Start + valStartRel);
                if (keyName == "sort")
                {
                    foreach (string mode in s_sortModes)
                    {
                        if (mode.StartsWith(valPrefix, StringComparison.OrdinalIgnoreCase))
                            valBuilder.Suggest(mode, "Thứ tự sắp xếp");
                    }
                }
                else if (keyName == "type")
                {
                    if ("player".StartsWith(valPrefix, StringComparison.OrdinalIgnoreCase))
                        valBuilder.Suggest("player", "Người chơi");

                    if (DatabaseManager.m_valueDictionaries != null)
                    {
                        int count = 0;
                        foreach (string tpl in DatabaseManager.m_valueDictionaries.Keys)
                        {
                            if (!string.IsNullOrEmpty(tpl) && tpl.StartsWith(valPrefix, StringComparison.OrdinalIgnoreCase))
                            {
                                valBuilder.Suggest(tpl, "Thực thể");
                                if (++count >= 8) break;
                            }
                        }
                    }
                }
                else if (keyName == "name" && context.Source is CommandSource nameSrc && nameSrc.SubsystemConsole?.m_subsystemPlayers != null)
                {
                    foreach (ComponentPlayer p in nameSrc.SubsystemConsole.m_subsystemPlayers.ComponentPlayers)
                    {
                        string pname = p.PlayerData?.Name;
                        if (!string.IsNullOrWhiteSpace(pname) && pname.StartsWith(valPrefix, StringComparison.OrdinalIgnoreCase))
                            valBuilder.Suggest(pname.Contains(' ') ? $"\"{pname}\"" : pname, "Người chơi");
                    }
                }
                return valBuilder.BuildFuture();
            }

            foreach ((string, string) item in new[] { ("@s", "Nguồn hiện tại"), ("@p", "Người chơi gần nhất"), ("@a", "Tất cả người chơi"), ("@r", "Người chơi ngẫu nhiên"), ("@e", "Tất cả thực thể") })
            {
                if (item.Item1.StartsWith(rem, StringComparison.OrdinalIgnoreCase))
                    builder.Suggest(item.Item1, item.Item2);
            }

            if (context.Source is CommandSource src && src.SubsystemConsole?.m_subsystemPlayers != null)
            {
                foreach (ComponentPlayer p in src.SubsystemConsole.m_subsystemPlayers.ComponentPlayers)
                {
                    string name = p.PlayerData?.Name;
                    if (!string.IsNullOrWhiteSpace(name) && name.StartsWith(rem, StringComparison.OrdinalIgnoreCase))
                        builder.Suggest(name.Contains(' ') ? $"\"{name}\"" : name, "Người chơi");
                }
            }
            return builder.BuildFuture();
        }
    }

    public sealed class BlockArgumentType : ArgumentTypeBase<Block>
    {
        public static readonly BlockArgumentType Instance = new BlockArgumentType();
        public static BlockArgumentType Block() => Instance;
        public static Block GetBlock<TSource>(CommandContext<TSource> ctx, string name) => ctx.GetArgument<Block>(name);
        public override IEnumerable<string> Examples => new[] { "GraniteBlock", "AirBlock", "4" };

        public override Block Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            string token = reader.ReadString();
            Block block = ResolveBlock(token);
            if (block == null)
            {
                reader.Cursor = start;
                throw CommandSyntaxException.Create(reader, $"Block '{token}' was not found.");
            }
            return block;
        }

        public override Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            if (BlocksManager.Blocks == null)
                return Suggestions.EmptyTask();

            int count = 0;
            foreach (Block b in BlocksManager.Blocks)
            {
                if (b == null) continue;
                string name = b.GetType().Name;
                if (name.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                {
                    builder.Suggest(name, $"ID {b.BlockIndex}");
                    if (++count >= 8) break;
                }
            }
            return builder.BuildFuture();
        }

        public static Block ResolveBlock(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier) || BlocksManager.Blocks == null)
                return null;

            if (int.TryParse(identifier, out int id))
                return id >= 0 && id < BlocksManager.Blocks.Length ? BlocksManager.Blocks[id] : null;

            return BlocksManager.Blocks.FirstOrDefault(b =>
                       b != null &&
                       (string.Equals(b.GetType().Name, identifier, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(b.GetType().Name, identifier + "Block", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(b.CraftingId, identifier, StringComparison.OrdinalIgnoreCase)))
                   ?? BlocksManager.Blocks.FirstOrDefault(b =>
                       b != null &&
                       b.GetType().Name.Contains(identifier, StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class ColorArgumentType : ArgumentTypeBase<Color>
    {
        public static readonly ColorArgumentType Instance = new ColorArgumentType();
        public static ColorArgumentType ColorArg() => Instance;
        public static Color GetColor<TSource>(CommandContext<TSource> ctx, string name) => ctx.GetArgument<Color>(name);
        public override IEnumerable<string> Examples => new[] { "red", "cyan", "#FF8800", "255,128,0" };

        private static readonly Dictionary<string, Color> s_named = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            ["white"] = Color.White, ["black"] = Color.Black, ["red"] = Color.Red,
            ["green"] = Color.Green, ["blue"] = Color.Blue, ["yellow"] = Color.Yellow,
            ["cyan"] = Color.Cyan, ["magenta"] = Color.Magenta, ["gray"] = Color.Gray,
            ["orange"] = new Color(255, 165, 0), ["gold"] = new Color(255, 215, 0),
            ["purple"] = new Color(160, 32, 240), ["pink"] = new Color(255, 105, 180)
        };

        public override Color Parse(BrigadierStringReader reader)
        {
            int start = reader.Cursor;
            string token = reader.ReadToken();
            if (s_named.TryGetValue(token, out Color named))
                return named;

            if (token.StartsWith("#") && (token.Length == 7 || token.Length == 9))
            {
                if (byte.TryParse(token.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
                    byte.TryParse(token.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
                    byte.TryParse(token.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                {
                    byte a = 255;
                    if (token.Length == 9 &&
                        !byte.TryParse(token.Substring(7, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a))
                    {
                        reader.Cursor = start;
                        throw CommandSyntaxException.Create(reader, $"Invalid color '{token}'.");
                    }
                    return new Color(r, g, b, a);
                }
            }

            string[] parts = token.Split(',');
            if ((parts.Length == 3 || parts.Length == 4) &&
                byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte cr) &&
                byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte cg) &&
                byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte cb))
            {
                byte ca = 255;
                if (parts.Length == 4 &&
                    !byte.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out ca))
                {
                    reader.Cursor = start;
                    throw CommandSyntaxException.Create(reader, $"Invalid color '{token}'.");
                }
                return new Color(cr, cg, cb, ca);
            }

            reader.Cursor = start;
            throw CommandSyntaxException.Create(reader, $"Invalid color '{token}'.");
        }

        public override Task<Suggestions> ListSuggestions<TSource>(CommandContext<TSource> context, SuggestionsBuilder builder)
        {
            foreach (string name in s_named.Keys)
            {
                if (name.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                    builder.Suggest(name, "Màu sắc");
            }
            return builder.BuildFuture();
        }
    }
}
