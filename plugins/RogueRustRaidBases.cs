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
    [Info("RogueRustRaidBases", "RogueAssassin", "1.10.1")]
    [Description("Spawns tiered raid bases with defences and weighted loot for players to raid.")]
    public sealed class RogueRustRaidBases : RogueRustPlugin
    {
        private const string PluginVersion = "1.10.1";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 10, 1);
        private static readonly VersionNumber MinimumExtension = new VersionNumber(4, 4, 94);

        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UsePermission = "roguerustraidbases.use";
        [RoguePermission(Default = RoguePermissionLevel.Admin)] private const string AdminPermission = "roguerustraidbases.admin";

        private const string UiCounter = "rrrb.counter";
        private const string ColourWindow = "0.008 0.020 0.028 0.88";
        private const string ColourText = "0.92 0.95 0.96 1";
        private const string ColourCleared = "0.45 0.90 0.55 1";
        private const string RadiusMarkerPrefab = "assets/prefabs/tools/map/genericradiusmarker.prefab";
        private const string LabelMarkerPrefab = "assets/prefabs/deployable/vendingmachine/vending_mapmarker.prefab";

        private Configuration _config;
        private readonly List<Base> _bases = new List<Base>();
        // Every entity of every live base, so the hooks cost one lookup.
        private readonly Dictionary<ulong, Base> _entities = new Dictionary<ulong, Base>();
        private readonly Dictionary<int, float> _sulfur = new Dictionary<int, float>();
        // What each player's counter currently says, so a panel is only rebuilt when the words change.
        private readonly Dictionary<ulong, string> _counterShown = new Dictionary<ulong, string>();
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
            public readonly List<Door> Doors = new List<Door>();
            public readonly List<AutoTurret> Guards = new List<AutoTurret>();
            public readonly Dictionary<int, float> FloorY = new Dictionary<int, float>();
            public bool Dormant;
            public float Span;
            public int CoreRoom = -1;
            public int DefenderSquad;
            public readonly List<int> Squads = new List<int>();
            public readonly HashSet<int> DoorRooms = new HashSet<int>();
            public readonly List<KeyValuePair<int, Vector3>> Floors = new List<KeyValuePair<int, Vector3>>();
            public int ItemsStart;
            public int ItemsLeft;
            public float BreachSulfur;
            public float RefundSulfur;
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
            [JsonProperty("Raid Cost Refund And Loot Counter", Order = 35)] public RefundSettings Refund = new RefundSettings();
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
            [JsonProperty("Indoor Guard Turrets Stay Off Until The Base Is Attacked")] public bool DormantGuards = true;
            [JsonProperty("Scientists Guard Raid Bases")] public bool Scientists = true;
            [JsonProperty("Tool Cupboard Room Moves With Each Base")] public bool MovingCore = true;
            [JsonProperty("Diagnostic Logging (Loot, Sizes And Guard Positions In The Console)")] public bool Diagnostics = false;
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

        private sealed class RefundSettings
        {
            [JsonProperty("Put Back The Explosives It Costs To Get In (Each Tier Sets The Percent)")] public bool Enabled = true;
            [JsonProperty("Calibration (Times The Calculated Breach Cost)")] public float Calibration = 1f;
            [JsonProperty("Refund Items (Item To Weight)")] public Dictionary<string, float> Items = new Dictionary<string, float>
            {
                ["ammo.rocket.basic"] = 40f, ["explosive.satchel"] = 25f, ["explosive.timed"] = 25f, ["grenade.beancan"] = 10f
            };
            [JsonProperty("Show The Loot Counter Above The Hotbar")] public bool Counter = true;
            [JsonProperty("Loot Counter Distance (Metres)")] public float CounterDistance = 70f;
        }

        private sealed class LocationSettings
        {
            [JsonProperty("Keep This Far From Player Bases (Metres)")] public float FromBases = 50f;
            [JsonProperty("Keep This Far From Players (Metres)")] public float FromPlayers = 80f;
            [JsonProperty("Keep This Far From The Map Edge (Metres)")] public float FromEdge = 200f;
            [JsonProperty("Largest Height Difference Under A Flat Base (Metres)")] public float Flatness = 1.5f;
            [JsonProperty("Build In Terraces On Sloping Ground")] public bool Terraces = true;
            [JsonProperty("Largest Height Difference Under A Terraced Base (Metres)")] public float TerraceHeight = 6f;
            [JsonProperty("Keep This Far From Recent Raid Base Spots (Metres, 0 = Off)")] public float FromRecent = 400f;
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
            [JsonProperty("Middle Doors (Between The Entrance And The Core, Empty = Same As Outer)")] public string MiddleDoor = string.Empty;
            [JsonProperty("Decoy Doors (0-4, Into Trapped Side Rooms That Are Not The Way In)")] public int Decoys = 0;
            [JsonProperty("Guaranteed Loot (Item To Amount, Always In A Core Box)")] public Dictionary<string, int> Reserve = new Dictionary<string, int>();
            [JsonProperty("Roof Turrets (0-8)")] public int Turrets = 0;
            [JsonProperty("Turret Weapon")] public string TurretWeapon = "pistol.semiauto";
            [JsonProperty("Turret Ammunition")] public string TurretAmmo = "ammo.pistol";
            [JsonProperty("Turret Ammunition Amount")] public int TurretRounds = 60;
            [JsonProperty("Shotgun Traps (0-8)")] public int Traps = 0;
            [JsonProperty("Outdoor Guards (0-8, Scientists Around The Base)")] public int Guards = 0;
            [JsonProperty("Indoor Defenders (0-6, Appear When The Base Is First Damaged)")] public int Defenders = 0;
            [JsonProperty("Guard Mix (Rifle, Shotgun Or Heavy To Weight)")] public Dictionary<string, int> GuardMix = new Dictionary<string, int>();
            [JsonProperty("Storeys (1-4, Upper Storeys Are Sealed And Hold Turrets And Boxes)")] public int Storeys = 1;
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
            [JsonProperty("Refund Of Breach Cost (Percent Of The Explosives Needed To Blast Through Every Door On The Way In)")] public float Refund = 100f;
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
            [JsonProperty("Tool Cupboard Floor (Ground, 1, 2 Or 3 To Weight, Empty = Any)")] public Dictionary<string, float> CoreFloors = new Dictionary<string, float>();
            [JsonProperty("Outdoor Guards (-1 = Same As Tier)")] public int Guards = -1;
            [JsonProperty("Indoor Defenders (-1 = Same As Tier)")] public int Defenders = -1;
            [JsonProperty("Core Boxes (-1 = Same As Tier)")] public int CoreBoxes = -1;
            [JsonProperty("Outer Boxes (-1 = Same As Tier)")] public int OuterBoxes = -1;
            [JsonProperty("Outer Walls (Empty = Same As Tier)")] public string OuterGrade = string.Empty;
            [JsonProperty("Core Walls (Empty = Same As Tier)")] public string CoreGrade = string.Empty;
            [JsonProperty("Outer Doors (Empty = Same As Tier)")] public string OuterDoor = string.Empty;
            [JsonProperty("Core Door (Empty = Same As Tier)")] public string CoreDoor = string.Empty;
            [JsonProperty("Middle Doors (Empty = Same As Tier)")] public string MiddleDoor = string.Empty;
            [JsonProperty("Decoy Doors (-1 = Same As Tier)")] public int Decoys = -1;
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
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("3x3", 35f, "5x5", 65f),
                            Layouts = Weights("Square ring", 15f, "Cross", 10f, "L-shape", 12f, "Diagonal", 8f, "Courtyard", 8f, "Long hall", 12f, "S-shape", 10f, "C-shape", 10f, "Hook", 8f, "Wedge", 7f) },
                        new Variant { Name = "Trapper", Weight = 25f, Sizes = Weights("3x3", 30f, "5x5", 70f), Traps = 3, OuterBoxes = 2, Decoys = 1,
                            Layouts = Weights("Square ring", 10f, "L-shape", 15f, "T-shape", 15f, "Courtyard", 12f, "Comb", 15f, "U-shape", 12f, "Hook", 11f, "C-shape", 10f) },
                        new Variant { Name = "Stash", Weight = 25f, Sizes = Weights("3x3", 30f, "5x5", 70f), CoreBoxes = 3,
                            MixMultipliers = Weights("Resources", 2f, "Components", 1.5f),
                            Layouts = Weights("Cross", 15f, "Fat cross", 15f, "Octagon", 10f, "Diamond", 10f, "Windmill", 15f, "Cloister", 12f, "Wedge", 12f, "Four towers", 11f) },
                        new Variant { Name = "Shack", Weight = 20f, Sizes = Weights("3x3", 100f), Traps = 0, Guards = 1, Amount = 0.8f },
                        new Variant { Name = "Lookout", Weight = 20f, Sizes = Weights("3x3", 40f, "5x5", 60f), Turrets = 1, Storeys = 2, PrizeChance = 5f }
                    };
                case "medium":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("3x3", 20f, "5x5", 65f, "7x7", 15f),
                            Layouts = Weights("Square ring", 10f, "Cross", 8f, "Fat cross", 8f, "L-shape", 8f, "T-shape", 8f, "Octagon", 6f, "Courtyard", 6f, "U-shape", 9f, "Windmill", 9f, "S-shape", 8f, "Hook", 8f, "C-shape", 6f, "Comb", 6f) },
                        new Variant { Name = "Fortress", Weight = 25f, Sizes = Weights("5x5", 70f, "7x7", 30f), Turrets = 2, Traps = 1, Storeys = 2,
                            Layouts = Weights("Square ring", 15f, "Octagon", 15f, "Courtyard", 18f, "H-shape", 12f, "Cloister", 15f, "Four towers", 13f, "U-shape", 12f) },
                        new Variant { Name = "Armoury", Weight = 25f, Sizes = Weights("3x3", 25f, "5x5", 60f, "7x7", 15f), PrizeChance = 5f,
                            MixMultipliers = Weights("Guns", 2f, "Ammo", 2f, "Attachments", 2f),
                            Layouts = Weights("Cross", 12f, "L-shape", 12f, "T-shape", 12f, "Diamond", 12f, "Wedge", 14f, "Windmill", 14f, "Long hall", 12f, "S-shape", 12f) },
                        new Variant { Name = "Bunkhouse", Weight = 20f, Sizes = Weights("5x5", 70f, "7x7", 30f), Guards = 2, Defenders = 3 },
                        new Variant { Name = "Maze", Weight = 20f, Sizes = Weights("5x5", 60f, "7x7", 40f), Decoys = 3, Traps = 3,
                            Layouts = Weights("Square ring", 20f, "Comb", 20f, "Cloister", 15f, "Windmill", 15f, "Fat cross", 15f, "U-shape", 15f) }
                    };
                case "hard":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("5x5", 40f, "7x7", 45f, "9x9", 15f) },
                        new Variant { Name = "Bunker", Weight = 25f, Sizes = Weights("5x5", 35f, "7x7", 50f, "9x9", 15f), OuterGrade = "Metal", Turrets = 3, Storeys = 2,
                            Layouts = Weights("Square ring", 12f, "Octagon", 15f, "Courtyard", 12f, "H-shape", 10f, "Cloister", 18f, "Four towers", 18f, "C-shape", 15f) },
                        new Variant { Name = "Vault", Weight = 25f, Sizes = Weights("5x5", 40f, "7x7", 60f), CoreBoxes = 4, Traps = 4, Storeys = 2, PrizeChance = 15f, Decoys = 2,
                            MixMultipliers = Weights("Components", 1.5f, "Electrical", 1.5f),
                            Layouts = Weights("Cross", 10f, "Fat cross", 12f, "L-shape", 10f, "T-shape", 10f, "Diamond", 8f, "Windmill", 15f, "Comb", 15f, "Wedge", 10f, "Hook", 10f) },
                        new Variant { Name = "Citadel", Weight = 20f, Sizes = Weights("5x5", 50f, "7x7", 50f), Storeys = 3 },
                        new Variant { Name = "Ambush", Weight = 20f, Sizes = Weights("5x5", 50f, "7x7", 50f), Turrets = 1, Traps = 6, Decoys = 3, Defenders = 3 }
                    };
                case "expert":
                    return new List<Variant>
                    {
                        new Variant { Name = "Standard", Weight = 50f, Sizes = Weights("5x5", 20f, "7x7", 50f, "9x9", 30f), Storeys = 2 },
                        new Variant { Name = "Warchest", Weight = 25f, Sizes = Weights("7x7", 55f, "9x9", 45f), Turrets = 3, Storeys = 3,
                            MixMultipliers = Weights("Explosives", 2f, "Resources", 1.5f),
                            Layouts = Weights("Octagon", 14f, "Courtyard", 14f, "H-shape", 10f, "Fat cross", 10f, "Cloister", 18f, "Four towers", 17f, "U-shape", 17f) },
                        new Variant { Name = "Gauntlet", Weight = 25f, Sizes = Weights("5x5", 30f, "7x7", 50f, "9x9", 20f), Traps = 4, OuterBoxes = 2, CoreBoxes = 3, Storeys = 2, Decoys = 3, PrizeChance = 10f,
                            Layouts = Weights("Cross", 12f, "L-shape", 12f, "T-shape", 10f, "Diagonal", 8f, "Courtyard", 8f, "Windmill", 14f, "Comb", 14f, "S-shape", 11f, "Hook", 11f) },
                        new Variant { Name = "Labyrinth", Weight = 20f, Sizes = Weights("7x7", 50f, "9x9", 50f), Decoys = 4, Traps = 6 },
                        new Variant { Name = "Keep", Weight = 20f, Sizes = Weights("5x5", 40f, "7x7", 60f), CoreGrade = "TopTier", Storeys = 4, Defenders = 5, PrizeChance = 10f }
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

        // Always in a core box, whatever the dice say, so a base is never a bad trip however few of its rolls land.
        private static Dictionary<string, int> DefaultReserve(string tier)
        {
            switch ((tier ?? string.Empty).ToLowerInvariant())
            {
                case "easy": return new Dictionary<string, int> { ["scrap"] = 100, ["ammo.pistol"] = 60 };
                case "medium": return new Dictionary<string, int> { ["scrap"] = 250, ["ammo.rifle"] = 60, ["metal.refined"] = 30 };
                case "hard": return new Dictionary<string, int> { ["scrap"] = 500, ["ammo.rifle"] = 120, ["metal.refined"] = 100, ["gears"] = 6 };
                case "expert": return new Dictionary<string, int> { ["scrap"] = 1000, ["ammo.rifle"] = 240, ["metal.refined"] = 250, ["techparts"] = 10 };
                default: return new Dictionary<string, int>();
            }
        }

        private struct TierDefaults { public string MiddleDoor; public int Decoys; }

        private static TierDefaults DefaultsFor(string tier)
        {
            switch ((tier ?? string.Empty).ToLowerInvariant())
            {
                case "easy": return new TierDefaults { MiddleDoor = "Metal", Decoys = 0 };
                case "medium": return new TierDefaults { MiddleDoor = "Metal", Decoys = 1 };
                case "hard": return new TierDefaults { MiddleDoor = "Armoured", Decoys = 1 };
                case "expert": return new TierDefaults { MiddleDoor = "Armoured", Decoys = 2 };
                default: return new TierDefaults { MiddleDoor = string.Empty, Decoys = 0 };
            }
        }

        private static float DefaultRefund(string tier)
        {
            switch ((tier ?? string.Empty).ToLowerInvariant())
            {
                case "easy": return 100f;
                case "medium": return 125f;
                case "hard": return 150f;
                case "expert": return 200f;
                default: return 100f;
            }
        }

        private static List<Tier> DefaultTiers()
        {
            var tiers = new List<Tier>
            {
                new Tier { Name = "Easy", Weight = 45f, Colour = "#4CAF50", Rings = 2, OuterGrade = "Wood", CoreGrade = "Stone",
                    OuterDoor = "Wood", MiddleDoor = "Metal", CoreDoor = "Metal", Decoys = 0, Turrets = 0, Traps = 1, CoreBoxes = 2, OuterBoxes = 1, Rolls = 5,
                    Mix = Mix("Lvl1", 4f, 4f), Cupboard = Stock(1500, 1000, 200, 0),
                    Reserve = DefaultReserve("Easy"), PrizeTable = "Prize", PrizeChance = 10f, PrizeItems = 1, BoomTable = "Boom", BoomChance = 4f, Refund = 100f },
                new Tier { Name = "Medium", Weight = 30f, Colour = "#FFC107", Rings = 2, OuterGrade = "Stone", CoreGrade = "Metal",
                    OuterDoor = "Metal", MiddleDoor = "Metal", CoreDoor = "Metal", Decoys = 1, Turrets = 1, Traps = 2, CoreBoxes = 3, OuterBoxes = 2, Rolls = 5,
                    Amount = 1.5f, Mix = Mix("Lvl2", 6f, 5f), Cupboard = Stock(3000, 3000, 1000, 10),
                    Reserve = DefaultReserve("Medium"), PrizeTable = "Prize", PrizeChance = 25f, PrizeItems = 1, BoomTable = "Boom", BoomChance = 8f, Refund = 125f },
                new Tier { Name = "Hard", Weight = 18f, Colour = "#FF9100", Rings = 3, OuterGrade = "Stone", CoreGrade = "Metal",
                    OuterDoor = "Metal", MiddleDoor = "Armoured", CoreDoor = "Armoured", Decoys = 1, Turrets = 2, TurretWeapon = "smg.2", Traps = 3, CoreBoxes = 3,
                    OuterBoxes = 3, Rolls = 6, Amount = 2f, Mix = Mix("Lvl3", 8f, 6f), Cupboard = Stock(5000, 6000, 3000, 40),
                    Reserve = DefaultReserve("Hard"), PrizeTable = "Prize Elite", PrizeChance = 40f, PrizeItems = 1, BoomTable = "Boom", BoomChance = 15f, Refund = 150f },
                new Tier { Name = "Expert", Weight = 7f, Colour = "#8B0000", Rings = 3, OuterGrade = "Metal", CoreGrade = "TopTier",
                    OuterDoor = "Armoured", MiddleDoor = "Armoured", CoreDoor = "Armoured", Decoys = 2, Turrets = 4, TurretWeapon = "rifle.semiauto", TurretAmmo = "ammo.rifle",
                    TurretRounds = 120, Traps = 4, CoreBoxes = 4, OuterBoxes = 4, Rolls = 7, Amount = 3f, Mix = Mix("Lvl4", 10f, 8f),
                    Cupboard = Stock(8000, 10000, 6000, 150),
                    Reserve = DefaultReserve("Expert"), PrizeTable = "Prize Elite", PrizeChance = 75f, PrizeItems = 2, BoomTable = "Boom Elite", BoomChance = 25f, Refund = 200f }
            };
            foreach (Tier tier in tiers)
            {
                tier.Variants = DefaultVariants(tier.Name);
                DefaultGuards(tier);
            }
            return tiers;
        }

        private static void DefaultGuards(Tier tier)
        {
            string name = (tier.Name ?? string.Empty).ToLowerInvariant();
            if (name == "easy") SetGuards(tier, 2, 0, 1, 0, 0);
            else if (name == "medium") SetGuards(tier, 3, 1, 2, 1, 0);
            else if (name == "hard") SetGuards(tier, 4, 2, 2, 1, 1);
            else if (name == "expert") SetGuards(tier, 5, 3, 1, 1, 2);
            else SetGuards(tier, 0, 0, 1, 0, 0);
        }

        private static void SetGuards(Tier tier, int outdoor, int indoor, int rifle, int shotgun, int heavy)
        {
            tier.Guards = outdoor;
            tier.Defenders = indoor;
            tier.GuardMix = new Dictionary<string, int> { { "Rifle", rifle }, { "Shotgun", shotgun }, { "Heavy", heavy } };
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
            if (_config.Refund == null) _config.Refund = new RefundSettings();
            if (_config.Refund.Items == null) _config.Refund.Items = new RefundSettings().Items;
            _config.Refund.Calibration = Mathf.Clamp(_config.Refund.Calibration, 0.1f, 10f);
            _config.Refund.CounterDistance = Mathf.Clamp(_config.Refund.CounterDistance, 20f, 300f);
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
            _config.Location.FromRecent = Mathf.Clamp(_config.Location.FromRecent, 0f, 1500f);
            _config.Location.TerraceStep = Mathf.Clamp(_config.Location.TerraceStep, 0.5f, 3f);
            foreach (Tier tier in _config.Tiers)
            {
                tier.Rings = Mathf.Clamp(tier.Rings, 2, 5);
                tier.Turrets = Mathf.Clamp(tier.Turrets, 0, 8);
                tier.Traps = Mathf.Clamp(tier.Traps, 0, 8);
                tier.Decoys = Mathf.Clamp(tier.Decoys, 0, 4);
                if (tier.Reserve == null) tier.Reserve = new Dictionary<string, int>();
                if (tier.MiddleDoor == null) tier.MiddleDoor = string.Empty;
                tier.CoreBoxes = Mathf.Clamp(tier.CoreBoxes, 1, 4);
                tier.OuterBoxes = Mathf.Clamp(tier.OuterBoxes, 0, 8);
                tier.Rolls = Mathf.Clamp(tier.Rolls, 1, 30);
                tier.Storeys = Mathf.Clamp(tier.Storeys, 1, 4);
                tier.PrizeItems = Mathf.Clamp(tier.PrizeItems, 1, 6);
                tier.Guards = Mathf.Clamp(tier.Guards, 0, 8);
                tier.Defenders = Mathf.Clamp(tier.Defenders, 0, 6);
                if (tier.GuardMix == null) tier.GuardMix = new Dictionary<string, int>();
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
                    variant.Decoys = Mathf.Clamp(variant.Decoys, -1, 4);
                    variant.Storeys = Mathf.Clamp(variant.Storeys, -1, 4);
                    variant.Guards = Mathf.Clamp(variant.Guards, -1, 8);
                    variant.Defenders = Mathf.Clamp(variant.Defenders, -1, 6);
                    if (variant.CoreFloors == null) variant.CoreFloors = new Dictionary<string, float>();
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
            if (_config.Version < new VersionNumber(1, 6, 0))
            {
                // 1.6.0 puts the cost of getting in back as explosives. A tier from an older file has no percent, so it gets the default for its name.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.5.bak", true); } catch { }
                foreach (Tier tier in _config.Tiers)
                {
                    tier.Refund = DefaultRefund(tier.Name);
                    // Tougher doors deeper in, decoy doors and a guaranteed share of loot arrive in 1.6.0.
                    TierDefaults defaults = DefaultsFor(tier.Name);
                    tier.MiddleDoor = defaults.MiddleDoor;
                    tier.Decoys = defaults.Decoys;
                    tier.Reserve = DefaultReserve(tier.Name);
                    // Ten more floor plans arrive with this version, so the variants take the new weights. The old file is kept beside the new one.
                    if (_config.Version >= new VersionNumber(1, 5, 0)) tier.Variants = DefaultVariants(tier.Name);
                }
            }
            foreach (Tier tier in _config.Tiers) tier.Refund = Mathf.Clamp(tier.Refund, 0f, 1000f);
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
            // 1.7.0 adds scientists. An older file has none set, so each tier gets the numbers for its name.
            if (_config.Version < new VersionNumber(1, 7, 0))
                foreach (Tier tier in _config.Tiers) DefaultGuards(tier);
            // 1.9.0 moves the cupboard room and adds variants. Saved variants are replaced once; the old file is kept beside the new one.
            if (_config.Version < new VersionNumber(1, 9, 0))
            {
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.8.bak", true); } catch { }
                foreach (Tier tier in _config.Tiers) tier.Variants = DefaultVariants(tier.Name);
            }
            // 1.9.1 sets Hard and Expert further apart on the map. Colours you chose yourself are kept.
            if (_config.Version < new VersionNumber(1, 9, 1))
                foreach (Tier tier in _config.Tiers)
                {
                    if (tier.Name == "Hard" && tier.Colour == "#F26B21") tier.Colour = "#FF9100";
                    if (tier.Name == "Expert" && tier.Colour == "#D32F2F") tier.Colour = "#8B0000";
                }
            // 1.10.0 lets bases onto steeper ground. A limit you chose yourself is kept.
            if (_config.Version < new VersionNumber(1, 10, 0) && Mathf.Approximately(_config.Location.TerraceHeight, 3.5f))
                _config.Location.TerraceHeight = 6f;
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
            Repeat(TimeSpan.FromSeconds(2), UpdateCounter, "raidbases-counter");
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player != null) _counterShown.Remove(player.userID);
        }

        private void Unload()
        {
            _unloading = true;
            foreach (BasePlayer player in BasePlayer.activePlayerList) if (player != null) DestroyUi(player, UiCounter);
            _counterShown.Clear();
            _sulfur.Clear();
            foreach (Base raid in _bases.ToArray()) Despawn(raid, false);
        }

        // Circle colours only reach players who are online when they are sent, so send them again once a player
        // has finished loading and wakes up.
        private void OnPlayerSleepEnded(BasePlayer player)
        {
            foreach (Base raid in _bases)
                foreach (BaseEntity entity in raid.Spawned)
                    if (entity is MapMarkerGenericRadius circle && !circle.IsDestroyed) circle.SendUpdate();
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
                    Interface.CallHook("OnRogueRaidBaseLooted", raid.Tier.Name, raid.Position);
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
                Flatness = place.Flatness, TerraceHeight = place.Terraces ? place.TerraceHeight : 0f, TerraceStep = place.TerraceStep, Attempts = 400
            };
        }

        #endregion

        #region Building

        // Where the last bases stood, newest last, so the next one is built somewhere else. Kept across restarts.
        private const string RecentKey = "RogueRustRaidBases/recent_spots";
        private const int RecentRemembered = 12;
        private RecentSpots _recent;

        private sealed class RecentSpots
        {
            public List<float[]> Spots = new List<float[]>();
        }

        private RecentSpots Recent => _recent ?? (_recent = LoadData(RecentKey, () => new RecentSpots()) ?? new RecentSpots());

        private bool NearRecent(Vector3 position)
        {
            float limit = _config.Location.FromRecent * _config.Location.FromRecent;
            foreach (float[] spot in Recent.Spots)
            {
                float x = spot[0] - position.x, z = spot[1] - position.z;
                if (x * x + z * z < limit) return true;
            }
            return false;
        }

        private void Remember(Vector3 position)
        {
            Recent.Spots.Add(new[] { position.x, position.z });
            while (Recent.Spots.Count > RecentRemembered) Recent.Spots.RemoveAt(0);
            // Only a note of where bases have been, so a busy file must never stop one being built.
            SaveDataInBackground(RecentKey, Recent);
        }

        // Looking for a site can take thousands of surveys on a built-up map, so only this much of each tick goes on it.
        private const int SearchMilliseconds = 2;
        private bool _searching;
        private int _searchGeneration;

        // Chooses a variant, a size, a floor plan and a place (or uses the one given) and builds there. Returns why it could
        // not when that is known at once, or null. A search that takes longer than one tick reports failure to "failed".
        private string Spawn(Tier tier, Vector3? where, string layout = null, Variant wanted = null, Action<string> failed = null)
        {
            if (_searching || _bases.Any(other => !other.Built)) return "Another base is still being built.";
            Variant variant = wanted ?? PickVariant(tier);
            Tier resolved = Resolve(tier, variant);

            _searching = true;
            bool first = true;
            string immediate = null;
            IEnumerator<bool> search = Search(tier, resolved, variant, where, layout, message =>
            {
                if (first) immediate = message;
                else failed?.Invoke(message);
            });
            Advance(search, _searchGeneration);
            first = false;
            return immediate;
        }

        private void Advance(IEnumerator<bool> search, int generation)
        {
            if (_unloading || generation != _searchGeneration) return;
            bool more = false;
            try { more = search.MoveNext(); }
            catch (Exception exception) { LogError("Spawn", "Spawning a raid base failed.", exception); }
            if (more) NextTick(() => Advance(search, generation));
            else _searching = false;
        }

        // A big base needs a lot of ground. When there is none, or the ground will not take the shape, a smaller one is tried.
        // Each "yield" hands the tick back to the server.
        private IEnumerator<bool> Search(Tier tier, Tier resolved, Variant variant, Vector3? where, string layout, Action<string> failed)
        {
            long budget = System.Diagnostics.Stopwatch.Frequency * SearchMilliseconds / 1000;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            string problem = "nowhere suits";
            for (int reach = PickReach(tier, variant); reach >= 1; reach--)
            {
                for (int attempt = 0; attempt < (where.HasValue ? 1 : 6); attempt++)
                {
                    StructureSite site = null;
                    if (where.HasValue) site = SiteAt(where.Value, reach);
                    else
                    {
                        // One survey per call, so the search can stop between any two of them.
                        StructureSiteRequest wantedSite = SiteRequest(reach);
                        int surveys = wantedSite.Attempts;
                        wantedSite.Attempts = 1;
                        bool found = false;
                        // Somewhere new is insisted on for the first three quarters of the surveys; after that any good place will do.
                        int anywhere = surveys / 4;
                        while (surveys-- > 0 && !(found = Rogue.Structures.TryFindSite(wantedSite, out site) &&
                                                           (surveys < anywhere || !NearRecent(site.Position))))
                        {
                            if (System.Diagnostics.Stopwatch.GetTimestamp() - started < budget) continue;
                            yield return true;
                            started = System.Diagnostics.Stopwatch.GetTimestamp();
                        }
                        if (!found) break;
                    }

                    // The site is planned, checked and started in the tick it was found, so nothing can move onto it between.
                    StructureRequest request = PlanRequest(resolved, variant, site, reach, layout);
                    StructurePlan plan = Rogue.Structures.Plan(request, out problem);
                    if (plan == null) continue;
                    // Nothing may stand under the terrain and no ground may come up through a floor.
                    if (!Rogue.Structures.TryVerify(plan, site, out problem)) continue;
                    // Bigger bases hold more; the base keeps what the plan was given.
                    resolved.OuterBoxes = request.OuterBoxes;
                    resolved.Traps = request.Traps;
                    resolved.Turrets = request.Turrets;
                    Remember(site.Position);
                    Raise(resolved, variant, site, plan);
                    yield break;
                }
            }
            LogWarning("Spawn", "No place for a " + tier.Name + " base: " + problem);
            failed("No clear place was found (" + problem + ").");
        }

        private void Raise(Tier resolved, Variant variant, StructureSite site, StructurePlan plan)
        {
            int cells = 2 * plan.Reach + 1;
            var raid = new Base
            {
                Id = ++_sequence,
                Tier = resolved,
                Variant = variant != null ? variant.Name : string.Empty,
                Shape = plan.Shape + " " + cells + "x" + cells + (plan.Storeys > 1 ? ", " + plan.Storeys + " storeys" : string.Empty) +
                        (plan.Terraces > 1 ? ", " + plan.Terraces + " terraces" : string.Empty) +
                        (plan.CoreStorey > 1 ? ", cupboard on floor " + (plan.CoreStorey - 1) : string.Empty),
                Position = site.Position,
                Rotation = site.Rotation,
                // From the middle to a corner of the plan.
                Span = (plan.Reach + 0.5f) * 3f * 1.42f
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
                MiddleDoor = resolved.MiddleDoor,
                BuildingSkin = resolved.BuildingSkin,
                BuildingColour = resolved.BuildingColour,
                TurretWeapon = resolved.TurretWeapon,
                TurretAmmo = resolved.TurretAmmo,
                TurretRounds = resolved.TurretRounds,
                OnEntity = (entity, piece) => Track(raid, entity, piece),
                OnDone = build => Finished(raid, build)
            });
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
            int storeys = Mathf.Clamp(resolved.Storeys, 1, 4);
            int coreStorey = PickCoreStorey(variant);
            return new StructureRequest
            {
                Shape = layout ?? PickLayout(variant),
                Reach = reach,
                Levels = reach >= 3 ? 3 : 2,
                CoreBoxes = resolved.CoreBoxes,
                OuterBoxes = Math.Min(8, resolved.OuterBoxes + bonus),
                Traps = Math.Min(8, resolved.Traps + bonus),
                Turrets = Math.Min(8, resolved.Turrets + bonus / 2),
                Decoys = resolved.Decoys,
                Storeys = storeys,
                CoreStorey = coreStorey,
                MoveCore = _config.General.MovingCore,
                Mirror = true,
                UpperBoxes = storeys > 1 ? Math.Min(6, (storeys - 1) * 2) : 0,
                Elevation = site.Elevation,
                Ground = site.Ground,
                TerraceStep = site.TerraceStep
            };
        }

        // The floor the tool cupboard is on: any of the four with equal odds unless the variant weighs them. 1 is the ground.
        private static int PickCoreStorey(Variant variant)
        {
            int any = UnityEngine.Random.Range(1, 5);
            if (variant == null || variant.CoreFloors == null) return any;
            var options = new List<KeyValuePair<int, float>>();
            foreach (KeyValuePair<string, float> pair in variant.CoreFloors)
            {
                int floor = 0;
                if (pair.Value > 0f && (string.Equals(pair.Key, "Ground", StringComparison.OrdinalIgnoreCase) || int.TryParse(pair.Key, out floor)) && floor >= 0 && floor <= 3)
                    options.Add(new KeyValuePair<int, float>(floor + 1, pair.Value));
            }
            return Pick(options, any);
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
            if (variant.Decoys >= 0) result.Decoys = variant.Decoys;
            if (!string.IsNullOrEmpty(variant.MiddleDoor)) result.MiddleDoor = variant.MiddleDoor;
            if (variant.Storeys >= 1) result.Storeys = variant.Storeys;
            if (variant.Guards >= 0) result.Guards = variant.Guards;
            if (variant.Defenders >= 0) result.Defenders = variant.Defenders;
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
            if (piece.Kind == StructurePieceKind.Foundation && !raid.FloorY.ContainsKey(piece.Room)) raid.FloorY[piece.Room] = piece.Y;
            if (piece.Kind == StructurePieceKind.Foundation)
                raid.Floors.Add(new KeyValuePair<int, Vector3>(piece.Room, entity.transform.position));
            if (piece.Kind == StructurePieceKind.Cupboard) raid.CoreRoom = piece.Room;
            if (piece.Kind == StructurePieceKind.Door || piece.Kind == StructurePieceKind.Hatch)
            {
                // A door is recorded against the room that leads through it, which makes these the rooms on the way in.
                if (piece.Tier != StructureTier.Decoy) raid.DoorRooms.Add(piece.Room);
                // A decoy door is not on the way in, so it is not part of what the raid costs.
                Door door = entity as Door;
                if (door != null && piece.Tier != StructureTier.Decoy) raid.Doors.Add(door);
            }
            else if (piece.Kind == StructurePieceKind.Turret)
            {
                // A turret within a metre of its room's floor is an indoor guard; roof sentries stand a whole wall higher.
                AutoTurret turret = entity as AutoTurret;
                float floor;
                if (turret != null && raid.FloorY.TryGetValue(piece.Room, out floor) && piece.Y - floor < 1f) raid.Guards.Add(turret);
            }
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
            if (_config.General.DormantGuards && raid.Guards.Count > 0)
            {
                foreach (AutoTurret guard in raid.Guards) PowerTurret(guard, false);
                raid.Dormant = true;
            }
            PostGuards(raid);
            raid.ItemsStart = raid.ItemsLeft = CountItems(raid);
            float now = Time.realtimeSinceStartup;
            raid.Expires = now + _config.Schedule.Lifetime * 60f;
            raid.HardExpires = raid.Expires + _config.Schedule.Overtime * 60f;
            raid.Built = true;
            if (_config.General.Markers) AddMarkers(raid);
            string grid = GridReference(raid.Position);
            Announce("Announce.Spawned", raid.Tier.Name, grid);
            Interface.CallHook("OnRogueRaidBaseSpawned", raid.Tier.Name, raid.Position);
            Diagnostic("Loot", raid.Tier.Name + " base #" + raid.Id + ": " + raid.Doors.Count + " door(s) to breach, about " + Mathf.Round(raid.BreachSulfur) +
                " sulfur of explosives, " + Mathf.Round(raid.RefundSulfur) + " sulfur put back (" + raid.Tier.Refund + "%), " + raid.ItemsStart + " items in all.");
            Diagnostic("Spawn", "Built " + raid.Tier.Name + " base #" + raid.Id + " (" + raid.Variant + ", " + raid.Shape + ") at " + grid + " (" + raid.Spawned.Count + " entities" + (build.Buried > 0 ? ", " + build.Buried + " BELOW THE GROUND" : string.Empty) + ").");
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
            DismissGuards(raid);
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

            // A guaranteed share, in the first core box that is still standing, so a bad roll never leaves a base thin.
            StorageContainer reserveBox = raid.CoreBoxes.FirstOrDefault(box => box != null && !box.IsDestroyed);
            if (reserveBox != null && tier.Reserve != null && tier.Reserve.Count > 0) Rogue.Loot.Stock(reserveBox.inventory, tier.Reserve, _config.Blocked);

            // The cost of getting in goes back first, so a full box cannot crowd it out either.
            Refund(raid);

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

        // What an item costs in sulfur, worked out from the game's own recipes so it stays right after an update. Gunpowder counts as the
        // sulfur in it; charcoal, metal and the rest are treated as free.
        private float SulfurValue(ItemDefinition item, int depth = 0)
        {
            if (item == null || depth > 6) return 0f;
            float known;
            if (_sulfur.TryGetValue(item.itemid, out known)) return known;
            float value = 0f;
            if (item.shortname == "sulfur") value = 1f;
            else
            {
                ItemBlueprint recipe = item.Blueprint;
                if (recipe != null && recipe.ingredients != null && recipe.amountToCreate > 0)
                {
                    foreach (ItemAmount part in recipe.ingredients) value += SulfurValue(part.itemDef, depth + 1) * part.amount;
                    value /= recipe.amountToCreate;
                }
            }
            _sulfur[item.itemid] = value;
            return value;
        }

        // The explosion a rocket, satchel, C4 or beancan makes, found through the item's own prefab.
        private static TimedExplosive ExplosiveOf(ItemDefinition item)
        {
            if (item == null) return null;
            GameObject prefab = null;
            ItemModProjectile projectile = item.GetComponent<ItemModProjectile>();
            if (projectile != null) prefab = projectile.projectileObject.Get();
            else
            {
                ItemModEntity held = item.GetComponent<ItemModEntity>();
                GameObject heldPrefab = held != null ? held.entityPrefab.Get() : null;
                ThrownWeapon thrown = heldPrefab != null ? heldPrefab.GetComponent<ThrownWeapon>() : null;
                if (thrown != null) prefab = thrown.prefabToThrow.Get();
            }
            return prefab != null ? prefab.GetComponent<TimedExplosive>() : null;
        }

        private static float DamageTo(BaseCombatEntity target, TimedExplosive explosive)
        {
            if (explosive == null || explosive.damageTypes == null) return 0f;
            float total = 0f;
            foreach (var entry in explosive.damageTypes)
            {
                float resist = target.baseProtection != null ? target.baseProtection.Get(entry.type) : 0f;
                total += entry.amount * (1f - Mathf.Clamp01(resist));
            }
            return total;
        }

        // How many of one explosive it takes to destroy a door.
        private int UnitsFor(Door door, ItemDefinition item)
        {
            float damage = DamageTo(door, ExplosiveOf(item));
            return damage <= 0f ? 0 : Mathf.CeilToInt(door.MaxHealth() / damage);
        }

        // The cheapest explosive that opens one door, in sulfur.
        private float CheapestBreach(Door door)
        {
            float best = 0f;
            foreach (string name in _config.Refund.Items.Keys)
            {
                ItemDefinition item = ItemManager.FindItemDefinition(name);
                float each = SulfurValue(item);
                int units = UnitsFor(door, item);
                if (each <= 0f || units <= 0) continue;
                float cost = units * each;
                if (best <= 0f || cost < best) best = cost;
            }
            return best;
        }

        // Every door on the way in has to be blasted, so the cost is the sum of the cheapest way through each.
        private float BreachSulfur(Base raid)
        {
            float total = 0f;
            foreach (Door door in raid.Doors)
                if (door != null && !door.IsDestroyed) total += CheapestBreach(door);
            return total * _config.Refund.Calibration;
        }

        private void Refund(Base raid)
        {
            RefundSettings settings = _config.Refund;
            float percent = raid.Tier.Refund;
            if (!settings.Enabled || percent <= 0f) return;
            List<StorageContainer> boxes = raid.CoreBoxes.Where(box => box != null && !box.IsDestroyed).ToList();
            if (boxes.Count == 0) return;

            raid.BreachSulfur = BreachSulfur(raid);
            float budget = raid.RefundSulfur = raid.BreachSulfur * percent / 100f;
            if (budget <= 0f) return;

            var options = new List<KeyValuePair<ItemDefinition, float>>();
            var values = new Dictionary<ItemDefinition, float>();
            ItemDefinition cheapest = null;
            foreach (KeyValuePair<string, float> pair in settings.Items)
            {
                ItemDefinition item = ItemManager.FindItemDefinition(pair.Key);
                float value = SulfurValue(item);
                if (item == null || pair.Value <= 0f || value <= 0f) continue;
                options.Add(new KeyValuePair<ItemDefinition, float>(item, pair.Value));
                values[item] = value;
                if (cheapest == null || value < values[cheapest]) cheapest = item;
            }
            if (options.Count == 0) return;

            var counts = new Dictionary<ItemDefinition, int>();
            float spent = 0f;
            for (int guard = 0; guard < 400 && spent < budget; guard++)
            {
                ItemDefinition pick = Pick(options, cheapest);
                // An item worth much more than what is left is swapped for the cheapest one, so the total lands close to the budget.
                if (spent + values[pick] > budget + values[pick] * 0.5f) pick = cheapest;
                if (spent + values[pick] > budget + values[pick] * 0.5f) break;
                int have;
                counts.TryGetValue(pick, out have);
                counts[pick] = have + 1;
                spent += values[pick];
            }

            int next = UnityEngine.Random.Range(0, boxes.Count);
            foreach (KeyValuePair<ItemDefinition, int> pair in counts)
            {
                int remaining = pair.Value;
                while (remaining > 0)
                {
                    int take = Math.Min(remaining, Math.Max(1, pair.Key.stackable));
                    Item stack = ItemManager.Create(pair.Key, take);
                    bool placed = false;
                    for (int attempt = 0; attempt < boxes.Count && !placed; attempt++)
                        placed = stack.MoveToContainer(boxes[(next + attempt) % boxes.Count].inventory);
                    next++;
                    if (!placed) { stack.Remove(); LogWarning("Loot", "The core boxes were full, so " + take + " x " + pair.Key.shortname + " was not put back."); }
                    remaining -= take;
                }
            }
        }

        private static int CountItems(Base raid)
        {
            int count = 0;
            foreach (StorageContainer box in raid.Boxes)
                if (box != null && !box.IsDestroyed && box.inventory != null) count += box.inventory.itemList.Count;
            if (raid.Cupboard != null && !raid.Cupboard.IsDestroyed && raid.Cupboard.inventory != null) count += raid.Cupboard.inventory.itemList.Count;
            return count;
        }

        #endregion

        #region Loot counter

        // Every couple of seconds each player near a base is shown how many items are left in it, just above their hotbar.
        // Nothing is sent unless the words change, and nobody else sees it.
        private void UpdateCounter()
        {
            if (!_ready || _unloading || !_config.Refund.Counter) return;
            bool any = false;
            foreach (Base raid in _bases)
                if (raid.Built) { raid.ItemsLeft = CountItems(raid); any = true; }
            if (!any && _counterShown.Count == 0) return;

            float range = _config.Refund.CounterDistance * _config.Refund.CounterDistance;
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                if (player == null || player.IsNpc || !player.IsConnected) continue;
                Base near = null;
                if (any && !player.IsDead() && !player.IsSleeping())
                {
                    float best = range;
                    foreach (Base raid in _bases)
                    {
                        if (!raid.Built) continue;
                        float distance = (player.transform.position - raid.Position).sqrMagnitude;
                        if (distance < best) { best = distance; near = raid; }
                    }
                }

                string shown;
                _counterShown.TryGetValue(player.userID, out shown);
                if (near == null)
                {
                    if (shown == null) continue;
                    _counterShown.Remove(player.userID);
                    DestroyUi(player, UiCounter);
                    continue;
                }

                bool cleared = near.ItemsLeft <= 0;
                string text = cleared
                    ? string.Format(CultureInfo.InvariantCulture, Message("Counter.Cleared", player), near.Tier.Name)
                    : string.Format(CultureInfo.InvariantCulture, Message("Counter.Left", player), near.Tier.Name, near.ItemsLeft, near.ItemsStart);
                if (text == shown) continue;
                _counterShown[player.userID] = text;

                RogueUiDocument ui = CreateUi(UiCounter);
                ui.Panel(UiCounter, "Overlay", new RogueUiRect("0.5 0", "0.5 0", "-120 78", "120 106"), ColourWindow, false);
                ui.Label("rrrb.counter.text", UiCounter, new RogueUiRect("0.03 0.05", "0.97 0.95", "0 0", "0 0"), text, 12, cleared ? ColourCleared : ColourText, "MiddleCenter");
                ShowUi(player, ui);
            }
        }

        #endregion

        #region Protection

        private bool Ours(BaseNetworkable entity)
        {
            return entity != null && entity.net != null && _entities.ContainsKey(entity.net.ID.Value);
        }

        // Raid bases take raid damage but never decay away. The first real hit on a base wakes its indoor guards.
        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            Base raid;
            if (_entities.Count == 0 || info == null || entity == null || entity.net == null || !_entities.TryGetValue(entity.net.ID.Value, out raid)) return null;
            if (info.damageTypes.Has(Rust.DamageType.Decay)) return true;
            // The base's own scientists neither damage it nor set off its defences.
            if (info.Initiator is Rust.Ai.Gen2.BaseNPC2) return true;
            if (raid.Dormant) Wake(raid);
            return null;
        }

        private void Wake(Base raid)
        {
            raid.Dormant = false;
            foreach (AutoTurret guard in raid.Guards) PowerTurret(guard, true);
            if (raid.DefenderSquad != 0) Rogue.Npcs.Wake(raid.DefenderSquad);
        }

        // The base's turrets leave its own scientists alone.
        private object OnTurretTarget(AutoTurret turret, BaseCombatEntity target)
        {
            return target is Rust.Ai.Gen2.BaseNPC2 && Ours(turret) ? (object)false : null;
        }

        #region Scientists

        private void PostGuards(Base raid)
        {
            if (!_config.General.Scientists || raid.Tier.Guards + raid.Tier.Defenders == 0)
            {
                ReportBuilt(raid);
                return;
            }
            // The game has to learn about the new walls and floors before anyone can stand on or around them.
            Rogue.Npcs.RefreshNavigation(raid.Position, raid.Span + 20f);
            // Set now, so a hit before the defenders are listed is not lost.
            if (raid.Tier.Defenders > 0) raid.Dormant = true;
            timer.Once(5f, () =>
            {
                if (_unloading || !_bases.Contains(raid)) return;
                PostOutdoorGuards(raid);
                PostDefenders(raid);
                ReportBuilt(raid);
            });
        }

        // The one line every base gets. It waits for the guards, so their number and kinds are known.
        private void ReportBuilt(Base raid)
        {
            NpcKind[] kinds = raid.Squads.SelectMany(squad => Rogue.Npcs.Kinds(squad)).ToArray();
            string guards = kinds.Length == 0 ? "no guards" : kinds.Length + (kinds.Length == 1 ? " guard (" : " guards (") +
                kinds.Count(kind => kind == NpcKind.Rifle) + " Rifle, " + kinds.Count(kind => kind == NpcKind.Shotgun) + " Shotgun, " +
                kinds.Count(kind => kind == NpcKind.Heavy) + " Heavy)";
            Puts("Built " + raid.Tier.Name + " Base (Type: " + (string.IsNullOrEmpty(raid.Variant) ? "Standard" : raid.Variant) +
                ") at Location " + GridReference(raid.Position) + " with " + guards);
        }

        private void Diagnostic(string area, string message)
        {
            if (_config.General.Diagnostics) LogInformation(area, message);
        }

        private void PostOutdoorGuards(Base raid)
        {
            if (raid.Tier.Guards == 0) return;
            IReadOnlyList<Vector3> places = Rogue.Npcs.FindPlaces(raid.Position, raid.Tier.Guards, raid.Span + 3f, raid.Span + 14f);
            if (places.Count == 0)
            {
                LogWarning("Guards", "No ground the scientists can walk on was found around base #" + raid.Id + ".");
                return;
            }
            raid.Squads.Add(Rogue.Npcs.CreateSquad(Squad(raid, "outdoor guard(s)", places, 30f, false)));
        }

        private void PostDefenders(Base raid)
        {
            if (raid.Tier.Defenders == 0) return;
            // Rooms on the way in come first, one defender to a room before any room takes a second. The core is left to the loot.
            List<Vector3> places = raid.Floors
                .Where(floor => floor.Key != raid.CoreRoom && raid.DoorRooms.Contains(floor.Key))
                .GroupBy(floor => floor.Key)
                .SelectMany(room => room.OrderBy(floor => UnityEngine.Random.value).Select((floor, place) => new { floor.Value, place }))
                .OrderBy(entry => entry.place)
                .Take(raid.Tier.Defenders)
                .Select(entry => entry.Value + Vector3.up * 0.1f)
                .ToList();
            if (places.Count == 0) return;
            // Already woken if the base was hit while the navigation was being rebuilt.
            raid.DefenderSquad = Rogue.Npcs.CreateSquad(Squad(raid, "indoor defender(s)", places, 20f, raid.Dormant));
            raid.Squads.Add(raid.DefenderSquad);
        }

        private NpcSquadPlan Squad(Base raid, string role, IReadOnlyList<Vector3> places, float leash, bool dormant)
        {
            var presets = new List<NpcPreset>();
            foreach (KeyValuePair<string, int> entry in raid.Tier.GuardMix)
            {
                NpcKind kind;
                if (entry.Value > 0 && Enum.TryParse(entry.Key, true, out kind)) presets.Add(new NpcPreset { Kind = kind, Weight = entry.Value });
            }
            return new NpcSquadPlan
            {
                Owner = Name,
                Centre = Rogue.Npcs.Point(raid.Position),
                Homes = places.Select(place => Rogue.Npcs.Point(place)).ToArray(),
                Presets = presets,
                Leash = leash,
                Dormant = dormant,
                Spawned = ReportAppearances(raid, role, places.Count)
            };
        }

        // They appear a couple a second, so one line is written for the group once they have had time to.
        private Action<ulong, NpcPoint> ReportAppearances(Base raid, string role, int wanted)
        {
            var seen = new List<string>();
            return (id, at) =>
            {
                seen.Add("(" + at.X.ToString("0") + ", " + at.Y.ToString("0.0") + ", " + at.Z.ToString("0") + ")");
                if (seen.Count != 1) return;
                timer.Once(8f, () =>
                {
                    Diagnostic("Guards", "Base #" + raid.Id + " " + raid.Tier.Name + ": " + seen.Count + " of " + wanted + " " + role +
                        " appeared at " + string.Join(" ", seen) + ".");
                    // Cleared so a squad that comes back after everyone left is reported again.
                    seen.Clear();
                });
            };
        }

        private void DismissGuards(Base raid)
        {
            if (raid.Squads.Count == 0) return;
            foreach (int squad in raid.Squads) Rogue.Npcs.Remove(squad);
            raid.Squads.Clear();
            Vector3 position = raid.Position;
            float span = raid.Span + 20f;
            if (!_unloading) timer.Once(5f, () => Rogue.Npcs.RefreshNavigation(position, span));
        }

        #endregion

        private static void PowerTurret(AutoTurret turret, bool on)
        {
            if (turret == null || turret.IsDestroyed) return;
            turret.SetFlagLocal(IOEntity.Flag_HasPower, on, false);
            if (on) turret.InitiateStartup(); else turret.InitiateShutdown();
            turret.SendNetworkUpdate();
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
                if (action == "cost")
                {
                    var report = new System.Text.StringBuilder();
                    foreach (Base raid in _bases.Where(b => b.Built))
                    {
                        report.AppendLine(raid.Tier.Name + " base at " + GridReference(raid.Position) + ": " + raid.Doors.Count + " door(s), breach about " +
                            Mathf.Round(raid.BreachSulfur) + " sulfur, " + Mathf.Round(raid.RefundSulfur) + " put back (" + raid.Tier.Refund + "%), " +
                            raid.ItemsLeft + " of " + raid.ItemsStart + " items left.");
                        foreach (Door door in raid.Doors)
                        {
                            if (door == null || door.IsDestroyed) continue;
                            var line = new System.Text.StringBuilder("  " + door.ShortPrefabName + " " + Mathf.Round(door.MaxHealth()) + " hp:");
                            foreach (string name in _config.Refund.Items.Keys)
                            {
                                ItemDefinition item = ItemManager.FindItemDefinition(name);
                                int units = UnitsFor(door, item);
                                if (units > 0) line.Append(" " + units + " x " + name);
                            }
                            report.AppendLine(line.ToString());
                        }
                    }
                    return RogueCommandResult.Ok(report.Length == 0 ? Message("List.None", player) : report.ToString().TrimEnd());
                }
                if (action == "clear")
                {
                    int count = _bases.Count;
                    // A base still looking for its site must not appear after everything was cleared.
                    _searchGeneration++;
                    _searching = false;
                    foreach (Base raid in _bases.ToArray()) Despawn(raid, true);
                    return RogueCommandResult.Ok("Removed " + count + " raid base(s).");
                }
                if (action == "spawn")
                {
                    Tier tier = args.Length > 1 ? FindTier(args[1]) : PickTier();
                    if (tier == null) return RogueCommandResult.Fail("Tiers: " + string.Join(", ", _config.Tiers.Select(t => t.Name)));
                    // /raidbase spawn [tier] [variant] [layout] [here], in any order after the tier.
                    Vector3? where = null;
                    string layout = null;
                    Variant variant = null;
                    for (int i = 2; i < args.Length; i++)
                    {
                        if (args[i].Equals("here", StringComparison.OrdinalIgnoreCase))
                            where = player.transform.position + player.eyes.HeadForward() * 15f;
                        else if (!TryChoose(tier, args[i], ref variant, ref layout))
                            return RogueCommandResult.Fail(Choices(tier));
                    }
                    string problem = Spawn(tier, where, layout, variant,
                        message => { if (player != null && player.IsConnected) player.ChatMessage(_config.General.Prefix + message); });
                    return problem == null ? RogueCommandResult.Ok(Building(tier, variant)) : RogueCommandResult.Fail(problem);
                }
                return RogueCommandResult.Fail("/raidbase spawn [tier] [variant] [layout] [here] | clear | cost");
            }

            Base[] up = _bases.Where(raid => raid.Built).ToArray();
            if (up.Length == 0) return RogueCommandResult.Ok(Message("List.None", player));
            float now = Time.realtimeSinceStartup;
            return RogueCommandResult.Ok(string.Join("\n", up.Select(raid => string.Format(CultureInfo.InvariantCulture,
                Message("List.Entry", player), raid.Tier.Name, GridReference(raid.Position),
                Mathf.Max(1, Mathf.CeilToInt((raid.Expires - now) / 60f))))));
        }

        // For the server console and schedulers: rrraid.spawn [tier] [variant] [layout]
        private void SpawnConsoleCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer caller = arg.Player();
            if (caller != null && !HasPermission(caller, AdminPermission)) return;
            if (!_ready) { arg.ReplyWith("Raid bases are not ready."); return; }
            Tier tier = arg.Args != null && arg.Args.Length > 0 ? FindTier(arg.Args[0].ToString()) : PickTier();
            if (tier == null) { arg.ReplyWith("Tiers: " + string.Join(", ", _config.Tiers.Select(t => t.Name))); return; }
            string layout = null;
            Variant variant = null;
            for (int i = 1; arg.Args != null && i < arg.Args.Length; i++)
                if (!TryChoose(tier, arg.Args[i].ToString(), ref variant, ref layout)) { arg.ReplyWith(Choices(tier)); return; }
            // A failure found later is in the server log, and is shown to an admin who ran this from their own console.
            arg.ReplyWith(Spawn(tier, null, layout, variant,
                message => { if (caller != null && caller.IsConnected) caller.ConsoleMessage(message); }) ?? Building(tier, variant));
        }

        // A word after the tier names either one of that tier's variants or a floor plan.
        private bool TryChoose(Tier tier, string word, ref Variant variant, ref string layout)
        {
            Variant named = tier.Variants == null ? null : tier.Variants.FirstOrDefault(entry => entry != null &&
                string.Equals((entry.Name ?? string.Empty).Replace(" ", string.Empty), word, StringComparison.OrdinalIgnoreCase));
            if (named != null) { variant = named; return true; }
            string shape = Rogue.Structures.FindShape(word);
            if (shape == null) return false;
            layout = shape;
            return true;
        }

        private string Choices(Tier tier)
        {
            string variants = tier.Variants == null ? string.Empty : string.Join(", ", tier.Variants.Where(entry => entry != null).Select(entry => entry.Name));
            return tier.Name + " variants: " + variants + ". Layouts: " + string.Join(", ", Rogue.Structures.Shapes);
        }

        private static string Building(Tier tier, Variant variant)
        {
            return "Building a " + tier.Name + (variant == null ? string.Empty : " " + variant.Name) + " raid base.";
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
                    ["Counter.Left"] = "{0} base: {1} of {2} items left",
                    ["Counter.Cleared"] = "{0} base: cleared",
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
