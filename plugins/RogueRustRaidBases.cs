using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Ext.RogueRust;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("RogueRustRaidBases", "RogueAssassin", "1.5.1")]
    [Description("Spawns tiered raid bases with defences and weighted loot for players to raid.")]
    public sealed class RogueRustRaidBases : RogueRustPlugin
    {
        private const string PluginVersion = "1.5.1";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 5, 1);
        private static readonly VersionNumber MinimumExtension = new VersionNumber(4, 4, 87);

        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UsePermission = "roguerustraidbases.use";
        [RoguePermission(Default = RoguePermissionLevel.Admin)] private const string AdminPermission = "roguerustraidbases.admin";

        private const string RadiusMarkerPrefab = "assets/prefabs/tools/map/genericradiusmarker.prefab";
        private const string LabelMarkerPrefab = "assets/prefabs/deployable/vendingmachine/vending_mapmarker.prefab";

        private Configuration _config;
        private readonly List<Base> _bases = new List<Base>();
        // Every entity of every live base, so the hooks cost one lookup.
        private readonly Dictionary<ulong, Base> _entities = new Dictionary<ulong, Base>();
        private float _nextSpawn;
        private int _sequence;
        private bool _ready;
        private bool _unloading;

        private sealed class Base
        {
            public int Id;
            public Tier Tier;
            public Vector3 Position;
            public Quaternion Rotation;
            public uint BuildingId;
            public float Expires;
            public float HardExpires;
            public bool Built;
            public bool Looted;
            public StorageContainer Cupboard;
            public string Variant = string.Empty;
            public string Shape = string.Empty;
            public StructureBuild Build;
            public readonly List<BaseEntity> Spawned = new List<BaseEntity>();
            public readonly List<StorageContainer> CoreBoxes = new List<StorageContainer>();
            public readonly List<StorageContainer> Boxes = new List<StorageContainer>();
        }

        #region Configuration

        private sealed class Configuration
        {
            [JsonProperty("General", Order = 10)] public GeneralSettings General = new GeneralSettings();
            [JsonProperty("Schedule", Order = 20)] public ScheduleSettings Schedule = new ScheduleSettings();
            [JsonProperty("Location", Order = 30)] public LocationSettings Location = new LocationSettings();
            [JsonProperty("Tiers", Order = 40)] public List<Tier> Tiers = DefaultTiers();
            [JsonProperty("Loot Table Overrides (A Table Here Replaces The Built-In One Of The Same Name)", Order = 50)]
            public Dictionary<string, List<LootEntry>> Overrides = new Dictionary<string, List<LootEntry>>();
            [JsonProperty("Items Never Placed In Loot (Short Names, * Matches Anything, Added To The Shared RogueRust Blocklist)", Order = 60)]
            public List<string> Blocked = new List<string>();
            // Before 1.5.0 every table was kept in this file. They are read once, and only the ones that were edited are kept as overrides.
            [JsonProperty("Loot Tables", Order = 70)] public Dictionary<string, List<LootEntry>> Legacy;
            public bool ShouldSerializeLegacy() { return false; }
            [JsonProperty("Version (DO NOT CHANGE)", Order = int.MaxValue)] public VersionNumber Version = CurrentVersion;
        }

        private sealed class GeneralSettings
        {
            [JsonProperty("Chat Prefix")] public string Prefix = "<color=#F26B21>[Raid Base]</color> ";
            [JsonProperty("Announce Spawns And Removals In Chat")] public bool Announce = true;
            [JsonProperty("Show On The Map")] public bool Markers = true;
            [JsonProperty("Chance A Gun, Tool Or Clothing Item Is Skinned (Percent)")] public float SkinChance = 75f;
        }

        private sealed class ScheduleSettings
        {
            [JsonProperty("Spawn Automatically")] public bool Enabled = true;
            [JsonProperty("Most Bases At Once")] public int Maximum = 3;
            [JsonProperty("Minutes Between Spawns (Shortest)")] public float MinimumMinutes = 30f;
            [JsonProperty("Minutes Between Spawns (Longest)")] public float MaximumMinutes = 60f;
            [JsonProperty("Fewest Players Online To Spawn")] public int MinimumPlayers = 1;
            [JsonProperty("Minutes A Base Lasts")] public float Lifetime = 60f;
            [JsonProperty("Most Extra Minutes While Players Are Still There")] public float Overtime = 30f;
            [JsonProperty("Minutes Before Removal Once Every Box Is Empty Or Destroyed")] public float LootedMinutes = 5f;
        }

        private sealed class LocationSettings
        {
            [JsonProperty("Keep This Far From Player Bases (Metres)")] public float FromBases = 50f;
            [JsonProperty("Keep This Far From Players (Metres)")] public float FromPlayers = 80f;
            [JsonProperty("Keep This Far From The Map Edge (Metres)")] public float FromEdge = 200f;
            [JsonProperty("Largest Height Difference Under A Flat Base (Metres)")] public float Flatness = 1.5f;
            [JsonProperty("Build In Terraces On Sloping Ground")] public bool Terraces = true;
            [JsonProperty("Largest Height Difference Under A Terraced Base (Metres)")] public float TerraceHeight = 3.5f;
            [JsonProperty("Terrace Step (Metres, Ground Is Followed In Steps Of This Size)")] public float TerraceStep = 1f;
        }

        private sealed class Tier
        {
            [JsonProperty("Name")] public string Name = string.Empty;
            [JsonProperty("Spawn Weight (Higher = More Common)")] public float Weight = 1f;
            [JsonProperty("Map Colour (Hex)")] public string Colour = "#4CAF50";
            [JsonProperty("Wall Rings (2 = 3x3 Base, 3 = 5x5, 4 = 7x7, 5 = 9x9)")] public int Rings = 2;
            [JsonProperty("Outer Walls (Wood, Stone, Metal, TopTier)")] public string OuterGrade = "Stone";
            [JsonProperty("Core Walls (Wood, Stone, Metal, TopTier)")] public string CoreGrade = "Stone";
            [JsonProperty("Outer Doors (Wood, Metal, Armoured)")] public string OuterDoor = "Metal";
            [JsonProperty("Core Door (Wood, Metal, Armoured)")] public string CoreDoor = "Metal";
            [JsonProperty("Roof Turrets (0-8)")] public int Turrets = 0;
            [JsonProperty("Turret Weapon")] public string TurretWeapon = "pistol.semiauto";
            [JsonProperty("Turret Ammunition")] public string TurretAmmo = "ammo.pistol";
            [JsonProperty("Turret Ammunition Amount")] public int TurretRounds = 60;
            [JsonProperty("Shotgun Traps (0-8)")] public int Traps = 0;
            [JsonProperty("Storeys (1-3, Upper Storeys Are Sealed And Hold Turrets And Boxes)")] public int Storeys = 1;
            [JsonProperty("Core Boxes (1-4)")] public int CoreBoxes = 2;
            [JsonProperty("Outer Boxes (0-8)")] public int OuterBoxes = 1;
            [JsonProperty("Items In Each Box")] public int Rolls = 5;
            [JsonProperty("Loot Amount Multiplier")] public float Amount = 1f;
            [JsonProperty("Building Skin ID (0 = Plain)")] public ulong BuildingSkin = 0UL;
            [JsonProperty("Building Colour (0 = Default)")] public uint BuildingColour = 0u;
            [JsonProperty("Tool Cupboard Stock (Item To Amount)")] public Dictionary<string, int> Cupboard = new Dictionary<string, int>();
            [JsonProperty("Loot Mix (Table Name To Weight)")] public Dictionary<string, float> Mix = new Dictionary<string, float>();
            [JsonProperty("Prize Table")] public string PrizeTable = "Prize";
            [JsonProperty("Prize Chance Per Base (Percent)")] public float PrizeChance = 0f;
            [JsonProperty("Prize Items")] public int PrizeItems = 1;
            [JsonProperty("Boom Table")] public string BoomTable = "Boom";
            [JsonProperty("Boom Chance Per Base (Percent)")] public float BoomChance = 0f;
            [JsonProperty("Variants (One Is Picked For Each Base, Players Are Not Told Which)")] public List<Variant> Variants = new List<Variant>();

            // The settings one base is built from: this tier with a variant's changes on top.
            public Tier Copy()
            {
                var copy = (Tier)MemberwiseClone();
                copy.Mix = new Dictionary<string, float>(Mix);
                return copy;
            }
        }

        // A way of building a tier. Only what is set here changes; everything else comes from the tier.
        private sealed class Variant
        {
            [JsonProperty("Name")] public string Name = "Standard";
            [JsonProperty("Spawn Weight (Higher = More Common)")] public float Weight = 1f;
            [JsonProperty("Sizes (3x3, 5x5, 7x7 Or 9x9 To Weight, Empty = The Tier's Size)")] public Dictionary<string, float> Sizes = new Dictionary<string, float>();
            [JsonProperty("Layouts (Name To Weight, Empty = Any)")] public Dictionary<string, float> Layouts = new Dictionary<string, float>();
            [JsonProperty("Roof Turrets (-1 = Same As Tier)")] public int Turrets = -1;
            [JsonProperty("Shotgun Traps (-1 = Same As Tier)")] public int Traps = -1;
            [JsonProperty("Storeys (-1 = Same As Tier)")] public int Storeys = -1;
            [JsonProperty("Core Boxes (-1 = Same As Tier)")] public int CoreBoxes = -1;
            [JsonProperty("Outer Boxes (-1 = Same As Tier)")] public int OuterBoxes = -1;
            [JsonProperty("Outer Walls (Empty = Same As Tier)")] public string OuterGrade = string.Empty;
            [JsonProperty("Core Walls (Empty = Same As Tier)")] public string CoreGrade = string.Empty;
            [JsonProperty("Outer Doors (Empty = Same As Tier)")] public string OuterDoor = string.Empty;
            [JsonProperty("Core Door (Empty = Same As Tier)")] public string CoreDoor = string.Empty;
            [JsonProperty("Loot Amount Multiplier (Times The Tier's)")] public float Amount = 1f;
            [JsonProperty("Prize Chance Change (Percent Points)")] public float PrizeChance = 0f;
            [JsonProperty("Loot Mix Multipliers (End Of Table Name To Multiplier)")] public Dictionary<string, float> MixMultipliers = new Dictionary<string, float>();
        }

        private static Dictionary<string, float> Weights(params object[] pairs)
        {
            var result = new Dictionary<string, float>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) result[(string)pairs[i]] = Convert.ToSingle(pairs[i + 1], CultureInfo.InvariantCulture);
            return result;
        }

        private static List<Variant> DefaultVariants(string tier)
        {
            switch ((tier ?? string.Empty).ToLowerInvariant())
            {
                case "easy":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("3x3", 55f, "5x5", 45f),
                            Layouts = Weights("Square ring", 30f, "Cross", 20f, "L-shape", 20f, "Diagonal", 15f, "Courtyard", 15f) },
                        new Variant { Name = "Trapper", Weight = 25f, Sizes = Weights("3x3", 40f, "5x5", 60f), Traps = 3, OuterBoxes = 2,
                            Layouts = Weights("Square ring", 20f, "L-shape", 30f, "T-shape", 25f, "Courtyard", 25f) },
                        new Variant { Name = "Stash", Weight = 25f, Sizes = Weights("3x3", 50f, "5x5", 50f), CoreBoxes = 3,
                            MixMultipliers = Weights("Resources", 2f, "Components", 1.5f),
                            Layouts = Weights("Cross", 30f, "Fat cross", 30f, "Octagon", 20f, "Diamond", 20f) }
                    };
                case "medium":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("3x3", 30f, "5x5", 55f, "7x7", 15f),
                            Layouts = Weights("Square ring", 20f, "Cross", 15f, "Fat cross", 15f, "L-shape", 15f, "T-shape", 15f, "Octagon", 10f, "Courtyard", 10f) },
                        new Variant { Name = "Fortress", Weight = 25f, Sizes = Weights("5x5", 70f, "7x7", 30f), Turrets = 2, Traps = 1, Storeys = 2,
                            Layouts = Weights("Square ring", 25f, "Octagon", 25f, "Courtyard", 30f, "H-shape", 20f) },
                        new Variant { Name = "Armoury", Weight = 25f, Sizes = Weights("3x3", 25f, "5x5", 60f, "7x7", 15f), PrizeChance = 5f,
                            MixMultipliers = Weights("Guns", 2f, "Ammo", 2f, "Attachments", 2f),
                            Layouts = Weights("Cross", 25f, "L-shape", 25f, "T-shape", 25f, "Diamond", 25f) }
                    };
                case "hard":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("5x5", 40f, "7x7", 45f, "9x9", 15f) },
                        new Variant { Name = "Bunker", Weight = 25f, Sizes = Weights("5x5", 35f, "7x7", 50f, "9x9", 15f), OuterGrade = "Metal", Turrets = 3, Storeys = 2,
                            Layouts = Weights("Square ring", 25f, "Octagon", 30f, "Courtyard", 25f, "H-shape", 20f) },
                        new Variant { Name = "Vault", Weight = 25f, Sizes = Weights("5x5", 40f, "7x7", 60f), CoreBoxes = 4, Traps = 4, Storeys = 2, PrizeChance = 15f,
                            MixMultipliers = Weights("Components", 1.5f, "Electrical", 1.5f),
                            Layouts = Weights("Cross", 20f, "Fat cross", 25f, "L-shape", 20f, "T-shape", 20f, "Diamond", 15f) }
                    };
                case "expert":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("5x5", 20f, "7x7", 50f, "9x9", 30f), Storeys = 2 },
                        new Variant { Name = "Warchest", Weight = 25f, Sizes = Weights("7x7", 55f, "9x9", 45f), Turrets = 3, Storeys = 3,
                            MixMultipliers = Weights("Explosives", 2f, "Resources", 1.5f),
                            Layouts = Weights("Octagon", 30f, "Courtyard", 30f, "H-shape", 20f, "Fat cross", 20f) },
                        new Variant { Name = "Gauntlet", Weight = 25f, Sizes = Weights("5x5", 30f, "7x7", 50f, "9x9", 20f), Traps = 4, OuterBoxes = 2, CoreBoxes = 3, Storeys = 2, PrizeChance = 10f,
                            Layouts = Weights("Cross", 25f, "L-shape", 25f, "T-shape", 20f, "Diagonal", 15f, "Courtyard", 15f) }
                    };
                default:
                    return new List<Variant> { new Variant { Name = "Standard", Weight = 1f } };
            }
        }
        // Every level draws from the same eleven kinds of loot. Higher levels lean towards explosives and attachments.
        private static Dictionary<string, float> Mix(string level, float explosives, float attachments)
        {
            return new Dictionary<string, float>
            {
                [level + " Guns"] = 10f, [level + " Ammo"] = 14f, [level + " Armor"] = 9f, [level + " Clothing"] = 7f,
                [level + " Resources"] = 20f, [level + " Components"] = 10f, [level + " Electrical"] = 6f, [level + " Supplies"] = 6f,
                [level + " Explosives"] = explosives, [level + " Attachments"] = attachments, [level + " Scrap"] = 6f
            };
        }

        private static Dictionary<string, int> Stock(int wood, int stones, int metal, int refined)
        {
            var stock = new Dictionary<string, int> { ["wood"] = wood, ["stones"] = stones };
            if (metal > 0) stock["metal.fragments"] = metal;
            if (refined > 0) stock["metal.refined"] = refined;
            return stock;
        }

        private static List<Tier> DefaultTiers()
        {
            var tiers = new List<Tier>
            {
                new Tier { Name = "Easy", Weight = 45f, Colour = "#4CAF50", Rings = 2, OuterGrade = "Wood", CoreGrade = "Stone",
                    OuterDoor = "Wood", CoreDoor = "Metal", Turrets = 0, Traps = 1, CoreBoxes = 2, OuterBoxes = 1, Rolls = 5,
                    Mix = Mix("Lvl1", 4f, 4f), Cupboard = Stock(1500, 1000, 200, 0),
                    PrizeTable = "Prize", PrizeChance = 10f, PrizeItems = 1, BoomTable = "Boom", BoomChance = 4f },
                new Tier { Name = "Medium", Weight = 30f, Colour = "#FFC107", Rings = 2, OuterGrade = "Stone", CoreGrade = "Metal",
                    OuterDoor = "Metal", CoreDoor = "Metal", Turrets = 1, Traps = 2, CoreBoxes = 3, OuterBoxes = 2, Rolls = 5,
                    Amount = 1.5f, Mix = Mix("Lvl2", 6f, 5f), Cupboard = Stock(3000, 3000, 1000, 10),
                    PrizeTable = "Prize", PrizeChance = 25f, PrizeItems = 1, BoomTable = "Boom", BoomChance = 8f },
                new Tier { Name = "Hard", Weight = 18f, Colour = "#F26B21", Rings = 3, OuterGrade = "Stone", CoreGrade = "Metal",
                    OuterDoor = "Metal", CoreDoor = "Armoured", Turrets = 2, TurretWeapon = "smg.2", Traps = 3, CoreBoxes = 3,
                    OuterBoxes = 3, Rolls = 6, Amount = 2f, Mix = Mix("Lvl3", 8f, 6f), Cupboard = Stock(5000, 6000, 3000, 40),
                    PrizeTable = "Prize Elite", PrizeChance = 40f, PrizeItems = 1, BoomTable = "Boom", BoomChance = 15f },
                new Tier { Name = "Expert", Weight = 7f, Colour = "#D32F2F", Rings = 3, OuterGrade = "Metal", CoreGrade = "TopTier",
                    OuterDoor = "Armoured", CoreDoor = "Armoured", Turrets = 4, TurretWeapon = "rifle.semiauto", TurretAmmo = "ammo.rifle",
                    TurretRounds = 120, Traps = 4, CoreBoxes = 4, OuterBoxes = 4, Rolls = 7, Amount = 3f, Mix = Mix("Lvl4", 10f, 8f),
                    Cupboard = Stock(8000, 10000, 6000, 150),
                    PrizeTable = "Prize Elite", PrizeChance = 75f, PrizeItems = 2, BoomTable = "Boom Elite", BoomChance = 25f }
            };
            foreach (Tier tier in tiers) tier.Variants = DefaultVariants(tier.Name);
            return tiers;
        }

        protected override void LoadDefaultConfig()
        {
            _config = new Configuration();
            SaveConfig();
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            // RogueRust config standard: replace pre-initialized collections instead of appending loaded values.
            Config.Settings.ObjectCreationHandling = ObjectCreationHandling.Replace;
            try
            {
                _config = Config.ReadObject<Configuration>();
            }
            catch (Exception exception)
            {
                // Keep the file that could not be read, so one typo does not cost the owner their loot tables.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".invalid", true); } catch { }
                LogError("Configuration", "Invalid configuration: " + exception.Message);
                _config = new Configuration();
            }

            if (_config == null) _config = new Configuration();
            if (_config.General == null) _config.General = new GeneralSettings();
            if (_config.Schedule == null) _config.Schedule = new ScheduleSettings();
            if (_config.Location == null) _config.Location = new LocationSettings();
            if (_config.Tiers == null || _config.Tiers.Count == 0) _config.Tiers = DefaultTiers();
            if (_config.Overrides == null) _config.Overrides = new Dictionary<string, List<LootEntry>>();
            if (_config.Blocked == null) _config.Blocked = new List<string>();
            _config.Overrides = _config.Overrides.Where(pair => pair.Value != null).ToDictionary(pair => pair.Key, pair => pair.Value);

            ScheduleSettings schedule = _config.Schedule;
            schedule.Maximum = Mathf.Clamp(schedule.Maximum, 0, 10);
            schedule.MinimumMinutes = Mathf.Clamp(schedule.MinimumMinutes, 1f, 1440f);
            schedule.MaximumMinutes = Mathf.Clamp(schedule.MaximumMinutes, schedule.MinimumMinutes, 1440f);
            schedule.Lifetime = Mathf.Clamp(schedule.Lifetime, 5f, 1440f);
            schedule.Overtime = Mathf.Clamp(schedule.Overtime, 0f, 1440f);
            schedule.LootedMinutes = Mathf.Clamp(schedule.LootedMinutes, 0f, 120f);
            _config.Location.TerraceHeight = Mathf.Clamp(_config.Location.TerraceHeight, 0f, 12f);
            _config.Location.TerraceStep = Mathf.Clamp(_config.Location.TerraceStep, 0.5f, 3f);
            foreach (Tier tier in _config.Tiers)
            {
                tier.Rings = Mathf.Clamp(tier.Rings, 2, 5);
                tier.Turrets = Mathf.Clamp(tier.Turrets, 0, 8);
                tier.Traps = Mathf.Clamp(tier.Traps, 0, 8);
                tier.CoreBoxes = Mathf.Clamp(tier.CoreBoxes, 1, 4);
                tier.OuterBoxes = Mathf.Clamp(tier.OuterBoxes, 0, 8);
                tier.Rolls = Mathf.Clamp(tier.Rolls, 1, 30);
                tier.Storeys = Mathf.Clamp(tier.Storeys, 1, 3);
                tier.PrizeItems = Mathf.Clamp(tier.PrizeItems, 1, 6);
                tier.Amount = Mathf.Clamp(tier.Amount, 0.1f, 20f);
                if (tier.Cupboard == null) tier.Cupboard = Stock(1500, 1000, 200, 0);
                if (tier.Mix == null) tier.Mix = Mix("Lvl1", 4f, 4f);
                // Configs from before 1.3.0 have no variants. They get the defaults and keep every other setting. A variant from
                // 1.3.0 that lists no sizes keeps the tier's size, and its layouts are used where the name still exists.
                if (tier.Variants == null) tier.Variants = new List<Variant>();
                tier.Variants.RemoveAll(variant => variant == null);
                if (tier.Variants.Count == 0) tier.Variants = DefaultVariants(tier.Name);
                foreach (Variant variant in tier.Variants)
                {
                    if (variant.Layouts == null) variant.Layouts = new Dictionary<string, float>();
                    if (variant.Sizes == null) variant.Sizes = new Dictionary<string, float>();
                    if (variant.MixMultipliers == null) variant.MixMultipliers = new Dictionary<string, float>();
                    variant.Weight = Mathf.Max(0f, variant.Weight);
                    variant.Amount = Mathf.Clamp(variant.Amount, 0.1f, 20f);
                    variant.Turrets = Mathf.Clamp(variant.Turrets, -1, 8);
                    variant.Traps = Mathf.Clamp(variant.Traps, -1, 8);
                    variant.Storeys = Mathf.Clamp(variant.Storeys, -1, 3);
                    variant.CoreBoxes = Mathf.Clamp(variant.CoreBoxes, -1, 4);
                    variant.OuterBoxes = Mathf.Clamp(variant.OuterBoxes, -1, 8);
                }
            }
            if (_config.Version < new VersionNumber(1, 1, 0))
            {
                // 1.1.0 replaced the shared loot tables with level tables. The old file is kept beside the new one.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.0.bak", true); } catch { }
                _config.Tiers = DefaultTiers();
                _config.Legacy = null;
                _config.Overrides.Clear();
            }
            else if (_config.Version < new VersionNumber(1, 2, 0))
            {
                // 1.2.0 added armour, explosives, attachments and scrap tables to every level. The old file is kept beside the new one.
                _config.Blocked.RemoveAll(item => item == "scrap");
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.1.bak", true); } catch { }
                _config.Tiers = DefaultTiers();
                _config.Legacy = null;
                _config.Overrides.Clear();
            }
            if (_config.Version < new VersionNumber(1, 5, 1) && Mathf.Approximately(_config.Location.TerraceHeight, 4.5f)) _config.Location.TerraceHeight = 3.5f;
            if (_config.Version < new VersionNumber(1, 5, 0))
            {
                // 1.5.0 moved the loot tables into the RogueRust extension and added storeys. The old file is kept beside the new one.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.4.bak", true); } catch { }
                foreach (Tier tier in _config.Tiers) tier.Variants = DefaultVariants(tier.Name);
            }
            if (_config.Legacy != null)
            {
                // Only a table that differs from the built-in one is kept, as an override. Stock tables now come from the extension.
                foreach (KeyValuePair<string, List<LootEntry>> pair in _config.Legacy)
                {
                    List<LootEntry> stock;
                    if (pair.Value != null && !(RogueLootTables.Defaults.TryGetValue(pair.Key, out stock) && RogueLootTables.SameAs(pair.Value, stock)))
                        _config.Overrides[pair.Key] = pair.Value;
                }
                _config.Legacy = null;
            }
            if (_config.Version < CurrentVersion) _config.Version = CurrentVersion;
            SaveConfigIfChanged(_config, JsonConvert.SerializeObject(_config, Config.Settings), CurrentVersion);
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        #endregion

        #region Lifecycle

        private void Init()
        {
            cmd.AddConsoleCommand("rrraid.spawn", this, nameof(SpawnConsoleCommand));
            // Damage is the busiest hook on the server. Listen only while a raid base is standing.
            Unsubscribe(nameof(OnEntityTakeDamage));
            LogInformation("Lifecycle", Name + " " + PluginVersion + " initialized.");
        }

        private bool _damageHooked;

        private void UpdateDamageHook()
        {
            bool wanted = _entities.Count != 0;
            if (wanted == _damageHooked) return;
            _damageHooked = wanted;
            if (wanted) Subscribe(nameof(OnEntityTakeDamage));
            else Unsubscribe(nameof(OnEntityTakeDamage));
        }

        private void OnServerInitialized()
        {
            if (RogueRustExtension.CurrentVersion < MinimumExtension)
            {
                LogError("Lifecycle", "RogueRust " + MinimumExtension + " or newer is required; this server has " +
                    RogueRustExtension.CurrentVersion + ". The plugin stays idle until the DLL is updated.");
                return;
            }

            // Named once at load, so a mistyped shortname is noticed before it is missing from a box.
            string[] unknown = RogueLootTables.Defaults.Values.Concat(_config.Overrides.Values).SelectMany(table => table)
                .Select(entry => entry.Item).Where(item => ItemManager.FindItemDefinition(item) == null).Distinct().ToArray();
            if (unknown.Length != 0) LogWarning("Loot", "Not items, so they are skipped: " + string.Join(", ", unknown));

            _ready = true;
            ScheduleNext();
            Repeat(TimeSpan.FromSeconds(15), Tick, "raidbases-tick");
        }

        private void Unload()
        {
            _unloading = true;
            foreach (Base raid in _bases.ToArray()) Despawn(raid, false);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            // Radius markers only reach players who are online when they are sent.
            timer.Once(10f, () =>
            {
                foreach (Base raid in _bases)
                    foreach (BaseEntity entity in raid.Spawned)
                        if (entity is MapMarkerGenericRadius circle && !circle.IsDestroyed) circle.SendUpdate();
            });
        }

        private void ScheduleNext()
        {
            _nextSpawn = Time.realtimeSinceStartup +
                UnityEngine.Random.Range(_config.Schedule.MinimumMinutes, _config.Schedule.MaximumMinutes) * 60f;
        }

        private void Tick()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = _bases.Count - 1; i >= 0; i--)
            {
                Base raid = _bases[i];
                if (!raid.Built) continue;
                if (!raid.Looted && raid.Boxes.All(IsEmpty) && IsEmpty(raid.Cupboard))
                {
                    raid.Looted = true;
                    raid.Expires = raid.HardExpires = now + _config.Schedule.LootedMinutes * 60f;
                    Announce("Announce.Looted", raid.Tier.Name, GridReference(raid.Position));
                }
                if (now < raid.Expires) continue;
                // Do not pull a base out from under the people raiding it.
                if (now < raid.HardExpires && PlayerNear(raid.Position, 30f)) continue;
                Despawn(raid, true);
            }

            ScheduleSettings schedule = _config.Schedule;
            if (!schedule.Enabled || now < _nextSpawn) return;
            ScheduleNext();
            if (_bases.Count >= schedule.Maximum || BasePlayer.activePlayerList.Count < schedule.MinimumPlayers) return;
            Spawn(PickTier(), null);
        }

        private static bool IsEmpty(StorageContainer box)
        {
            return box == null || box.IsDestroyed || box.inventory.itemList.Count == 0;
        }

        private Tier PickTier()
        {
            float total = _config.Tiers.Sum(tier => Mathf.Max(0f, tier.Weight));
            float roll = UnityEngine.Random.Range(0f, total);
            foreach (Tier tier in _config.Tiers)
            {
                roll -= Mathf.Max(0f, tier.Weight);
                if (roll <= 0f && tier.Weight > 0f) return tier;
            }
            return _config.Tiers[0];
        }

        #endregion

        #region Location

        private static bool PlayerNear(Vector3 position, float radius)
        {
            float limit = radius * radius;
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                if (player != null && !player.IsDead() && (player.transform.position - position).sqrMagnitude < limit) return true;
            return false;
        }

        private StructureSiteRequest SiteRequest(int reach)
        {
            LocationSettings place = _config.Location;
            return new StructureSiteRequest
            {
                Reach = reach, FromEdge = place.FromEdge, FromBases = place.FromBases, FromPlayers = place.FromPlayers,
                Flatness = place.Flatness, TerraceHeight = place.Terraces ? place.TerraceHeight : 0f, TerraceStep = place.TerraceStep, Attempts = 150
            };
        }

        #endregion

        #region Building

        // Chooses a variant, a size, a floor plan and a place (or uses the one given) and builds there. Returns why it could not, or null.
        private string Spawn(Tier tier, Vector3? where, string layout = null)
        {
            if (_bases.Any(other => !other.Built)) return "Another base is still being built.";
            Variant variant = PickVariant(tier);
            Tier resolved = Resolve(tier, variant);

            StructureSite site;
            StructurePlan plan;
            string problem;
            if (!Choose(tier, resolved, variant, where, layout, out site, out plan, out problem))
            {
                LogWarning("Spawn", "No place for a " + tier.Name + " base: " + problem);
                return "No clear place was found (" + problem + ").";
            }

            int cells = 2 * plan.Reach + 1;
            var raid = new Base
            {
                Id = ++_sequence,
                Tier = resolved,
                Variant = variant != null ? variant.Name : string.Empty,
                Shape = plan.Shape + " " + cells + "x" + cells + (plan.Storeys > 1 ? ", " + plan.Storeys + " storeys" : string.Empty) +
                        (plan.Terraces > 1 ? ", " + plan.Terraces + " terraces" : string.Empty),
                Position = site.Position,
                Rotation = site.Rotation
            };
            _bases.Add(raid);
            raid.Build = Rogue.Structures.Build(plan, new StructureBuildOptions
            {
                Origin = site.Position,
                Rotation = site.Rotation,
                OuterGrade = resolved.OuterGrade,
                CoreGrade = resolved.CoreGrade,
                OuterDoor = resolved.OuterDoor,
                CoreDoor = resolved.CoreDoor,
                BuildingSkin = resolved.BuildingSkin,
                BuildingColour = resolved.BuildingColour,
                TurretWeapon = resolved.TurretWeapon,
                TurretAmmo = resolved.TurretAmmo,
                TurretRounds = resolved.TurretRounds,
                OnEntity = (entity, piece) => Track(raid, entity, piece),
                OnDone = build => Finished(raid, build)
            });
            return null;
        }

        // A big base needs a lot of ground. When there is none, or the ground will not take the shape, a smaller one is tried.
        private bool Choose(Tier tier, Tier resolved, Variant variant, Vector3? where, string layout,
            out StructureSite site, out StructurePlan plan, out string problem)
        {
            site = null;
            plan = null;
            problem = "nowhere suits";
            for (int reach = PickReach(tier, variant); reach >= 1; reach--)
            {
                for (int attempt = 0; attempt < (where.HasValue ? 1 : 6); attempt++)
                {
                    if (where.HasValue) site = SiteAt(where.Value, reach);
                    else if (!Rogue.Structures.TryFindSite(SiteRequest(reach), out site)) break;

                    StructureRequest request = PlanRequest(resolved, variant, site, reach, layout);
                    plan = Rogue.Structures.Plan(request, out problem);
                    if (plan == null) continue;
                    // Nothing may stand under the terrain and no ground may come up through a floor.
                    if (!Rogue.Structures.TryVerify(plan, site, out problem)) { plan = null; continue; }
                    // Bigger bases hold more; the base keeps what the plan was given.
                    resolved.OuterBoxes = request.OuterBoxes;
                    resolved.Traps = request.Traps;
                    resolved.Turrets = request.Turrets;
                    return true;
                }
            }
            return false;
        }

        // An admin's own spot is used as it is. The checks only decide whether the base follows the ground in terraces.
        private StructureSite SiteAt(Vector3 position, int reach)
        {
            StructureSiteRequest request = SiteRequest(reach);
            request.FromBases = 0f;
            request.FromPlayers = 0f;
            request.CheckObstacles = false;
            StructureSite site;
            string reason;
            if (Rogue.Structures.TrySurvey(position, Quaternion.identity, request, out site, out reason)) return site;
            float ground;
            if (World.TryGetTerrainHeight(position, out ground)) position.y = ground + 0.3f;
            return StructureSite.Flat(position, Quaternion.identity, reach);
        }

        // Bigger bases get one more box and trap for each size above the tier's own, and a turret for every second.
        private StructureRequest PlanRequest(Tier resolved, Variant variant, StructureSite site, int reach, string layout)
        {
            int bonus = Math.Max(0, reach - Math.Max(1, resolved.Rings - 1));
            int storeys = Mathf.Clamp(resolved.Storeys, 1, 3);
            return new StructureRequest
            {
                Shape = layout ?? PickLayout(variant),
                Reach = reach,
                Levels = reach >= 3 ? 3 : 2,
                CoreBoxes = resolved.CoreBoxes,
                OuterBoxes = Math.Min(8, resolved.OuterBoxes + bonus),
                Traps = Math.Min(8, resolved.Traps + bonus),
                Turrets = Math.Min(8, resolved.Turrets + bonus / 2),
                Storeys = storeys,
                UpperBoxes = storeys > 1 ? Math.Min(6, (storeys - 1) * 2) : 0,
                Elevation = site.Elevation,
                Ground = site.Ground,
                TerraceStep = site.TerraceStep
            };
        }

        // The tier's size, or one of the variant's sizes drawn by weight.
        private static int PickReach(Tier tier, Variant variant)
        {
            int fallback = Mathf.Clamp(tier.Rings - 1, 1, 4);
            if (variant == null || variant.Sizes == null || variant.Sizes.Count == 0) return fallback;
            var options = new List<KeyValuePair<int, float>>();
            foreach (KeyValuePair<string, float> pair in variant.Sizes)
            {
                int cells;
                if (pair.Value > 0f && !string.IsNullOrEmpty(pair.Key) && int.TryParse(pair.Key.Split('x')[0], out cells) && cells >= 3 && cells <= 9 && cells % 2 == 1)
                    options.Add(new KeyValuePair<int, float>((cells - 1) / 2, pair.Value));
            }
            return Pick(options, fallback);
        }

        // A floor plan drawn by weight from the variant, or null to let any plan that fits be chosen.
        private string PickLayout(Variant variant)
        {
            if (variant == null || variant.Layouts == null) return null;
            var options = new List<KeyValuePair<string, float>>();
            foreach (KeyValuePair<string, float> pair in variant.Layouts)
            {
                string name = Rogue.Structures.FindShape(pair.Key);
                if (name != null && pair.Value > 0f) options.Add(new KeyValuePair<string, float>(name, pair.Value));
            }
            return Pick(options, null);
        }

        private static T Pick<T>(List<KeyValuePair<T, float>> options, T fallback)
        {
            if (options.Count == 0) return fallback;
            float roll = UnityEngine.Random.Range(0f, options.Sum(pair => pair.Value));
            foreach (KeyValuePair<T, float> pair in options)
            {
                roll -= pair.Value;
                if (roll <= 0f) return pair.Key;
            }
            return options[options.Count - 1].Key;
        }
        private static Variant PickVariant(Tier tier)
        {
            if (tier.Variants == null) return null;
            List<Variant> options = tier.Variants.Where(variant => variant != null && variant.Weight > 0f).ToList();
            if (options.Count == 0) return null;
            float roll = UnityEngine.Random.Range(0f, options.Sum(variant => variant.Weight));
            foreach (Variant variant in options)
            {
                roll -= variant.Weight;
                if (roll <= 0f) return variant;
            }
            return options[options.Count - 1];
        }

        // The tier with the variant's changes on top. This is what one base is built from.
        private static Tier Resolve(Tier tier, Variant variant)
        {
            Tier result = tier.Copy();
            if (variant == null) return result;
            if (variant.Turrets >= 0) result.Turrets = variant.Turrets;
            if (variant.Traps >= 0) result.Traps = variant.Traps;
            if (variant.Storeys >= 1) result.Storeys = variant.Storeys;
            if (variant.CoreBoxes >= 0) result.CoreBoxes = Mathf.Max(1, variant.CoreBoxes);
            if (variant.OuterBoxes >= 0) result.OuterBoxes = variant.OuterBoxes;
            if (!string.IsNullOrEmpty(variant.OuterGrade)) result.OuterGrade = variant.OuterGrade;
            if (!string.IsNullOrEmpty(variant.CoreGrade)) result.CoreGrade = variant.CoreGrade;
            if (!string.IsNullOrEmpty(variant.OuterDoor)) result.OuterDoor = variant.OuterDoor;
            if (!string.IsNullOrEmpty(variant.CoreDoor)) result.CoreDoor = variant.CoreDoor;
            result.Amount = Mathf.Clamp(result.Amount * variant.Amount, 0.1f, 20f);
            result.PrizeChance = Mathf.Clamp(result.PrizeChance + variant.PrizeChance, 0f, 100f);
            if (variant.MixMultipliers != null && variant.MixMultipliers.Count > 0)
            {
                foreach (string table in result.Mix.Keys.ToList())
                    foreach (KeyValuePair<string, float> change in variant.MixMultipliers)
                        if (table.EndsWith(change.Key, StringComparison.OrdinalIgnoreCase))
                            result.Mix[table] = result.Mix[table] * Mathf.Max(0f, change.Value);
            }
            return result;
        }

        // Called for every entity the DLL puts up, so the plugin knows which are its own.
        private void Track(Base raid, BaseEntity entity, StructurePiece piece)
        {
            Keep(raid, entity);
            StorageContainer box = entity as StorageContainer;
            if (box == null) return;
            if (piece.Kind == StructurePieceKind.Cupboard) raid.Cupboard = box;
            else if (piece.Kind == StructurePieceKind.CoreBox) { raid.Boxes.Add(box); raid.CoreBoxes.Add(box); }
            else if (piece.Kind == StructurePieceKind.OuterBox) raid.Boxes.Add(box);
        }

        private void Finished(Base raid, StructureBuild build)
        {
            if (_unloading || !_bases.Contains(raid)) return;
            if (build.Error != null)
            {
                LogError("Build", "Building a " + raid.Tier.Name + " base failed: " + build.Error);
                Despawn(raid, false);
                return;
            }

            FillLoot(raid);
            float now = Time.realtimeSinceStartup;
            raid.Expires = now + _config.Schedule.Lifetime * 60f;
            raid.HardExpires = raid.Expires + _config.Schedule.Overtime * 60f;
            raid.Built = true;
            if (_config.General.Markers) AddMarkers(raid);
            string grid = GridReference(raid.Position);
            Announce("Announce.Spawned", raid.Tier.Name, grid);
            LogInformation("Spawn", "Built " + raid.Tier.Name + " base #" + raid.Id + " (" + raid.Variant + ", " + raid.Shape + ") at " + grid + " (" + raid.Spawned.Count + " entities" + (build.Buried > 0 ? ", " + build.Buried + " BELOW THE GROUND" : string.Empty) + ").");
        }
        private void Keep(Base raid, BaseEntity entity)
        {
            raid.Spawned.Add(entity);
            if (entity.net != null) _entities[entity.net.ID.Value] = raid;
            UpdateDamageHook();
        }

        private void AddMarkers(Base raid)
        {
            MapMarkerGenericRadius circle = GameManager.server.CreateEntity(RadiusMarkerPrefab, raid.Position) as MapMarkerGenericRadius;
            if (circle != null)
            {
                Color colour;
                if (!ColorUtility.TryParseHtmlString(raid.Tier.Colour, out colour)) colour = Color.red;
                circle.enableSaving = false;
                circle.alpha = 0.6f;
                circle.radius = 0.25f;
                circle.color1 = colour;
                circle.color2 = Color.black;
                circle.Spawn();
                circle.SendUpdate();
                raid.Spawned.Add(circle);
            }

            VendingMachineMapMarker label = GameManager.server.CreateEntity(LabelMarkerPrefab, raid.Position) as VendingMachineMapMarker;
            if (label != null)
            {
                label.enableSaving = false;
                label.markerShopName = raid.Tier.Name + " Raid Base";
                label.Spawn();
                raid.Spawned.Add(label);
            }
        }

        private void Despawn(Base raid, bool announce)
        {
            if (!_bases.Remove(raid)) return;
            if (raid.Build != null) raid.Build.Cancel();
            // Newest first: deployables go before the blocks they stand on.
            for (int i = raid.Spawned.Count - 1; i >= 0; i--)
            {
                BaseEntity entity = raid.Spawned[i];
                if (entity == null || entity.IsDestroyed) continue;
                if (entity.net != null) _entities.Remove(entity.net.ID.Value);
                // Emptied first, so removing a base never showers its loot on the ground.
                Empty(entity);
                entity.Kill();
            }
            foreach (ulong id in _entities.Where(pair => pair.Value == raid).Select(pair => pair.Key).ToArray()) _entities.Remove(id);
            UpdateDamageHook();
            if (announce && !_unloading) Announce("Announce.Removed", raid.Tier.Name, GridReference(raid.Position));
        }

        private static void Empty(BaseEntity entity)
        {
            ItemContainer inventory = (entity as StorageContainer)?.inventory ?? (entity as ContainerIOEntity)?.inventory;
            if (inventory == null) return;
            foreach (Item item in inventory.itemList.ToArray())
            {
                item.RemoveFromContainer();
                item.Remove();
            }
        }

        #endregion

        #region Loot

        private void FillLoot(Base raid)
        {
            Tier tier = raid.Tier;
            if (raid.Cupboard != null && !raid.Cupboard.IsDestroyed) Rogue.Loot.Stock(raid.Cupboard.inventory, tier.Cupboard, _config.Blocked);

            // Prize and boom are one roll each for the whole base, always in the core; the extension puts them in first so a full box cannot crowd them out.
            Rogue.Loot.Fill(
                raid.Boxes.Where(box => box != null && !box.IsDestroyed).Select(box => box.inventory).ToList(),
                raid.CoreBoxes.Where(box => box != null && !box.IsDestroyed).Select(box => box.inventory).ToList(),
                new LootPlan
                {
                    Mix = tier.Mix, Rolls = tier.Rolls, Amount = tier.Amount,
                    PrizeTable = tier.PrizeTable, PrizeChance = tier.PrizeChance, PrizeItems = tier.PrizeItems,
                    BoomTable = tier.BoomTable, BoomChance = tier.BoomChance,
                    SkinChance = _config.General.SkinChance, Tables = _config.Overrides, Blocked = _config.Blocked
                });
        }

        #endregion

        #region Protection

        private bool Ours(BaseNetworkable entity)
        {
            return entity != null && entity.net != null && _entities.ContainsKey(entity.net.ID.Value);
        }

        // Raid bases take raid damage but never decay away.
        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (_entities.Count == 0 || info == null || !Ours(entity) || !info.damageTypes.Has(Rust.DamageType.Decay)) return null;
            return true;
        }

        // A destroyed turret must not hand out a free gun and ammunition.
        private void OnEntityDeath(AutoTurret turret, HitInfo info)
        {
            if (Ours(turret)) Empty(turret);
        }

        private object CanPickupEntity(BasePlayer player, BaseEntity entity)
        {
            return Ours(entity) ? (object)false : null;
        }

        private object OnStructureUpgrade(BaseCombatEntity entity, BasePlayer player, BuildingGrade.Enum grade)
        {
            return Ours(entity) ? (object)false : null;
        }

        // Current Rust builds pass the skin as well, which is a different hook from the one above.
        private object OnStructureUpgrade(BuildingBlock block, BasePlayer player, BuildingGrade.Enum grade, ulong skin)
        {
            return Ours(block) ? (object)false : null;
        }

        // Newly built blocks could otherwise be demolished or turned by whoever takes the cupboard.
        private object OnStructureDemolish(BaseCombatEntity entity, BasePlayer player, bool immediate)
        {
            return Ours(entity) ? (object)false : null;
        }

        private object OnStructureRotate(BaseCombatEntity entity, BasePlayer player)
        {
            return Ours(entity) ? (object)false : null;
        }

        private object CanRogueRustRemove(BasePlayer player, BaseEntity entity, string mode)
        {
            return Ours(entity) ? Message("Error.NoRemove", player) : null;
        }

        private object canRemove(BasePlayer player, BaseEntity entity)
        {
            return Ours(entity) ? Message("Error.NoRemove", player) : null;
        }

        // Other plugins can ask whether something belongs to a raid base.
        private object IsRaidBaseEntity(BaseEntity entity)
        {
            return Ours(entity) ? (object)true : null;
        }

        #endregion

        #region Commands

        [RogueCommand("raidbase", Aliases = new[] { "raidbases", "rb" }, Description = "Lists the raid bases that are up and where they are.",
            Usage = "/raidbase", Category = "Events", Permission = UsePermission, CooldownSeconds = 1.0, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult RaidBaseCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready) return RogueCommandResult.Fail(Message("Error.NotReady", player));

            string action = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            if (action.Length != 0 && HasPermission(player, AdminPermission))
            {
                if (action == "clear")
                {
                    int count = _bases.Count;
                    foreach (Base raid in _bases.ToArray()) Despawn(raid, true);
                    return RogueCommandResult.Ok("Removed " + count + " raid base(s).");
                }
                if (action == "spawn")
                {
                    Tier tier = args.Length > 1 ? FindTier(args[1]) : PickTier();
                    if (tier == null) return RogueCommandResult.Fail("Tiers: " + string.Join(", ", _config.Tiers.Select(t => t.Name)));
                    // /raidbase spawn [tier] [layout] [here], in any order after the tier.
                    Vector3? where = null;
                    string layout = null;
                    for (int i = 2; i < args.Length; i++)
                    {
                        if (args[i].Equals("here", StringComparison.OrdinalIgnoreCase))
                            where = player.transform.position + player.eyes.HeadForward() * 15f;
                        else if ((layout = Rogue.Structures.FindShape(args[i])) == null)
                            return RogueCommandResult.Fail("Layouts: " + string.Join(", ", Rogue.Structures.Shapes));
                    }
                    string problem = Spawn(tier, where, layout);
                    return problem == null ? RogueCommandResult.Ok("Building a " + tier.Name + " raid base.") : RogueCommandResult.Fail(problem);
                }
                return RogueCommandResult.Fail("/raidbase spawn [tier] [layout] [here] | clear");
            }

            Base[] up = _bases.Where(raid => raid.Built).ToArray();
            if (up.Length == 0) return RogueCommandResult.Ok(Message("List.None", player));
            float now = Time.realtimeSinceStartup;
            return RogueCommandResult.Ok(string.Join("\n", up.Select(raid => string.Format(CultureInfo.InvariantCulture,
                Message("List.Entry", player), raid.Tier.Name, GridReference(raid.Position),
                Mathf.Max(1, Mathf.CeilToInt((raid.Expires - now) / 60f))))));
        }

        // For the server console and schedulers: rrraid.spawn [tier] [layout]
        private void SpawnConsoleCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer caller = arg.Player();
            if (caller != null && !HasPermission(caller, AdminPermission)) return;
            if (!_ready) { arg.ReplyWith("Raid bases are not ready."); return; }
            Tier tier = arg.Args != null && arg.Args.Length > 0 ? FindTier(arg.Args[0].ToString()) : PickTier();
            if (tier == null) { arg.ReplyWith("Tiers: " + string.Join(", ", _config.Tiers.Select(t => t.Name))); return; }
            string layout = arg.Args != null && arg.Args.Length > 1 ? Rogue.Structures.FindShape(arg.Args[1].ToString()) : null;
            if (arg.Args != null && arg.Args.Length > 1 && layout == null) { arg.ReplyWith("Layouts: " + string.Join(", ", Rogue.Structures.Shapes)); return; }
            arg.ReplyWith(Spawn(tier, null, layout) ?? "Building a " + tier.Name + " raid base.");
        }

        private Tier FindTier(string name)
        {
            return _config.Tiers.FirstOrDefault(tier => tier.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        #endregion

        #region Messages

        private void Announce(string key, params object[] arguments)
        {
            if (!_config.General.Announce) return;
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                player.ChatMessage(_config.General.Prefix + string.Format(CultureInfo.InvariantCulture, Message(key, player), arguments));
        }

        protected override IReadOnlyDictionary<string, string> DefaultMessages
        {
            get
            {
                return new Dictionary<string, string>
                {
                    ["Announce.Spawned"] = "A {0} raid base has appeared at {1}.",
                    ["Announce.Looted"] = "The {0} raid base at {1} has been cleaned out.",
                    ["Announce.Removed"] = "The {0} raid base at {1} is gone.",
                    ["List.None"] = "There are no raid bases right now.",
                    ["List.Entry"] = "{0} raid base at {1}, {2} minute(s) left.",
                    ["Error.NotReady"] = "Raid bases are not available right now.",
                    ["Error.NoRemove"] = "Raid bases cannot be removed."
                };
            }
        }

        #endregion
    }
}
