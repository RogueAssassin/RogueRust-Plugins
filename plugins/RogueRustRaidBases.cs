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
    [Info("RogueRustRaidBases", "RogueAssassin", "1.2.2")]
    [Description("Spawns tiered raid bases with defences and weighted loot for players to raid.")]
    public sealed class RogueRustRaidBases : RogueRustPlugin
    {
        private const string PluginVersion = "1.2.2";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 2, 2);
        private static readonly VersionNumber MinimumExtension = new VersionNumber(4, 4, 83);

        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UsePermission = "roguerustraidbases.use";
        [RoguePermission(Default = RoguePermissionLevel.Admin)] private const string AdminPermission = "roguerustraidbases.admin";

        private const string FoundationPrefab = "assets/prefabs/building core/foundation/foundation.prefab";
        private const string WallPrefab = "assets/prefabs/building core/wall/wall.prefab";
        private const string DoorwayPrefab = "assets/prefabs/building core/wall.doorway/wall.doorway.prefab";
        private const string FloorPrefab = "assets/prefabs/building core/floor/floor.prefab";
        private const string CupboardPrefab = "assets/prefabs/deployable/tool cupboard/cupboard.tool.deployed.prefab";
        private const string BoxPrefab = "assets/prefabs/deployable/large wood storage/box.wooden.large.prefab";
        private const string WoodDoorPrefab = "assets/prefabs/building/door.hinged/door.hinged.wood.prefab";
        private const string MetalDoorPrefab = "assets/prefabs/building/door.hinged/door.hinged.metal.prefab";
        private const string ArmouredDoorPrefab = "assets/prefabs/building/door.hinged/door.hinged.toptier.prefab";
        private const string CodeLockPrefab = "assets/prefabs/locks/keypad/lock.code.prefab";
        private const string TurretPrefab = "assets/prefabs/npc/autoturret/autoturret_deployed.prefab";
        private const string TrapPrefab = "assets/prefabs/deployable/single shot trap/guntrap.deployed.prefab";
        private const string RadiusMarkerPrefab = "assets/prefabs/tools/map/genericradiusmarker.prefab";
        private const string LabelMarkerPrefab = "assets/prefabs/deployable/vendingmachine/vending_mapmarker.prefab";

        private const float Cell = 3f;
        private const float WallHeight = 3f;

        // Outward direction of each side (north, east, south, west) and the turn a wall needs to face it.
        private static readonly Vector3[] Sides = { new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, -1f), new Vector3(-1f, 0f, 0f) };
        private static readonly float[] SideYaw = { 270f, 0f, 90f, 180f };

        private const int BlockedTopology =
            TerrainTopology.OCEAN | TerrainTopology.OFFSHORE | TerrainTopology.LAKE | TerrainTopology.RIVER |
            TerrainTopology.CLIFF | TerrainTopology.CLIFFSIDE | TerrainTopology.MONUMENT | TerrainTopology.BUILDING |
            TerrainTopology.ROAD | TerrainTopology.RAIL;

        [PluginReference] private Plugin RogueRustSkins;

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
            [JsonProperty("Loot Tables", Order = 50)] public Dictionary<string, List<LootEntry>> Tables = DefaultTables();
            [JsonProperty("Items Never Placed In Loot", Order = 60)]
            public List<string> Blocked = new List<string> { "samsite", "ammo.rocket.sam", "ammo.rocket.mlrs" };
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
            [JsonProperty("Largest Height Difference Under A Base (Metres)")] public float Flatness = 1.5f;
        }

        private sealed class Tier
        {
            [JsonProperty("Name")] public string Name = string.Empty;
            [JsonProperty("Spawn Weight (Higher = More Common)")] public float Weight = 1f;
            [JsonProperty("Map Colour (Hex)")] public string Colour = "#4CAF50";
            [JsonProperty("Wall Rings (2 = 3x3 Base, 3 = 5x5 Base)")] public int Rings = 2;
            [JsonProperty("Outer Walls (Wood, Stone, Metal, TopTier)")] public string OuterGrade = "Stone";
            [JsonProperty("Core Walls (Wood, Stone, Metal, TopTier)")] public string CoreGrade = "Stone";
            [JsonProperty("Outer Doors (Wood, Metal, Armoured)")] public string OuterDoor = "Metal";
            [JsonProperty("Core Door (Wood, Metal, Armoured)")] public string CoreDoor = "Metal";
            [JsonProperty("Roof Turrets (0-4)")] public int Turrets = 0;
            [JsonProperty("Turret Weapon")] public string TurretWeapon = "pistol.semiauto";
            [JsonProperty("Turret Ammunition")] public string TurretAmmo = "ammo.pistol";
            [JsonProperty("Turret Ammunition Amount")] public int TurretRounds = 60;
            [JsonProperty("Shotgun Traps (0-4)")] public int Traps = 0;
            [JsonProperty("Core Boxes (1-4)")] public int CoreBoxes = 2;
            [JsonProperty("Outer Boxes (0-4)")] public int OuterBoxes = 1;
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
        }

        private sealed class LootEntry
        {
            [JsonProperty("Item")] public string Item = string.Empty;
            [JsonProperty("Minimum")] public int Minimum = 1;
            [JsonProperty("Maximum")] public int Maximum = 1;
            [JsonProperty("Weight")] public float Weight = 1f;
            [JsonProperty("Skin IDs (Optional, One Is Picked)")] public List<ulong> Skins = new List<ulong>();
        }

        private static LootEntry L(string item, int minimum, int maximum, float weight)
        {
            return new LootEntry { Item = item, Minimum = minimum, Maximum = maximum, Weight = weight };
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
            return new List<Tier>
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
        }

        private static Dictionary<string, List<LootEntry>> DefaultTables()
        {
            return new Dictionary<string, List<LootEntry>>
            {
                ["Lvl1 Guns"] = new List<LootEntry>
                {
                    L("bow.hunting", 1, 1, 12f), L("crossbow", 1, 1, 8f), L("pistol.eoka", 1, 1, 10f), L("pistol.nailgun", 1, 1, 8f),
                    L("shotgun.waterpipe", 1, 1, 8f), L("pistol.revolver", 1, 1, 6f)
                },
                ["Lvl1 Ammo"] = new List<LootEntry>
                {
                    L("arrow.wooden", 12, 32, 12f), L("ammo.handmade.shell", 8, 20, 10f), L("ammo.nailgun.nails", 12, 32, 8f),
                    L("ammo.pistol", 20, 60, 8f)
                },
                ["Lvl1 Armor"] = new List<LootEntry>
                {
                    L("wood.armor.jacket", 1, 1, 10f), L("wood.armor.pants", 1, 1, 10f), L("wood.armor.helmet", 1, 1, 8f),
                    L("bucket.helmet", 1, 1, 8f), L("attire.hide.vest", 1, 1, 6f), L("attire.hide.pants", 1, 1, 6f),
                    L("attire.hide.boots", 1, 1, 6f)
                },
                ["Lvl1 Clothing"] = new List<LootEntry>
                {
                    L("burlap.shirt", 1, 1, 10f), L("burlap.trousers", 1, 1, 10f), L("burlap.shoes", 1, 1, 8f), L("burlap.headwrap", 1, 1, 8f),
                    L("burlap.gloves", 1, 1, 6f), L("tshirt", 1, 1, 6f), L("hat.beenie", 1, 1, 4f)
                },
                ["Lvl1 Resources"] = new List<LootEntry>
                {
                    L("wood", 500, 1000, 20f), L("stones", 400, 900, 20f), L("metal.fragments", 150, 400, 12f), L("cloth", 40, 100, 12f),
                    L("leather", 30, 80, 8f), L("lowgradefuel", 30, 80, 10f)
                },
                ["Lvl1 Components"] = new List<LootEntry>
                {
                    L("rope", 2, 5, 10f), L("sewingkit", 2, 4, 8f), L("metalpipe", 2, 5, 8f), L("roadsigns", 2, 4, 8f), L("metalblade", 2, 5, 8f)
                },
                ["Lvl1 Electrical"] = new List<LootEntry>
                {
                    L("electric.switch", 1, 3, 10f), L("electric.splitter", 1, 3, 8f), L("electrical.branch", 1, 4, 8f),
                    L("electric.battery.rechargable.small", 1, 2, 6f), L("electric.timer", 1, 2, 5f)
                },
                ["Lvl1 Supplies"] = new List<LootEntry>
                {
                    L("bandage", 3, 6, 12f), L("syringe.medical", 2, 5, 8f), L("apple", 2, 5, 5f), L("hatchet", 1, 1, 5f), L("pickaxe", 1, 1, 5f)
                },
                ["Lvl1 Explosives"] = new List<LootEntry>
                {
                    L("charcoal", 50, 150, 14f), L("gunpowder", 20, 60, 12f), L("sulfur", 20, 60, 10f), L("lowgradefuel", 20, 50, 6f),
                    L("grenade.beancan", 1, 1, 5f)
                },
                ["Lvl1 Attachments"] = new List<LootEntry>
                {
                    L("weapon.mod.flashlight", 1, 1, 10f), L("weapon.mod.simplesight", 1, 1, 10f), L("weapon.mod.lasersight", 1, 1, 6f),
                    L("weapon.mod.muzzlebrake", 1, 1, 4f)
                },
                ["Lvl1 Scrap"] = new List<LootEntry>
                {
                    L("scrap", 10, 30, 20f), L("techparts", 1, 2, 6f)
                },

                ["Lvl2 Guns"] = new List<LootEntry>
                {
                    L("pistol.revolver", 1, 1, 10f), L("pistol.semiauto", 1, 1, 8f), L("shotgun.double", 1, 1, 8f),
                    L("shotgun.pump", 1, 1, 6f), L("smg.2", 1, 1, 5f), L("crossbow", 1, 1, 6f)
                },
                ["Lvl2 Ammo"] = new List<LootEntry>
                {
                    L("ammo.pistol", 20, 60, 14f), L("ammo.shotgun", 8, 20, 10f), L("ammo.handmade.shell", 8, 20, 6f),
                    L("arrow.wooden", 12, 32, 6f), L("ammo.rifle", 20, 60, 6f)
                },
                ["Lvl2 Armor"] = new List<LootEntry>
                {
                    L("coffeecan.helmet", 1, 1, 10f), L("roadsign.jacket", 1, 1, 10f), L("roadsign.kilt", 1, 1, 10f),
                    L("roadsign.gloves", 1, 1, 8f), L("wood.armor.jacket", 1, 1, 4f), L("bone.armor.suit", 1, 1, 3f),
                    L("hazmatsuit", 1, 1, 4f)
                },
                ["Lvl2 Clothing"] = new List<LootEntry>
                {
                    L("hoodie", 1, 1, 10f), L("pants", 1, 1, 10f), L("shoes.boots", 1, 1, 8f), L("tshirt", 1, 1, 6f),
                    L("hat.boonie", 1, 1, 5f), L("sunglasses", 1, 1, 4f)
                },
                ["Lvl2 Resources"] = new List<LootEntry>
                {
                    L("wood", 500, 1000, 16f), L("stones", 400, 900, 16f), L("metal.fragments", 150, 400, 18f), L("metal.refined", 5, 15, 6f),
                    L("cloth", 40, 100, 10f), L("lowgradefuel", 30, 80, 10f), L("sulfur", 100, 300, 8f)
                },
                ["Lvl2 Components"] = new List<LootEntry>
                {
                    L("gears", 2, 5, 10f), L("metalpipe", 2, 5, 10f), L("metalspring", 1, 3, 8f), L("roadsigns", 2, 4, 8f),
                    L("sheetmetal", 2, 4, 8f), L("tarp", 1, 3, 8f), L("semibody", 1, 2, 5f)
                },
                ["Lvl2 Electrical"] = new List<LootEntry>
                {
                    L("electric.solarpanel.large", 1, 2, 8f), L("electric.battery.rechargable.medium", 1, 1, 6f),
                    L("electrical.combiner", 1, 3, 8f), L("electric.doorcontroller", 1, 2, 8f), L("electric.hbhfsensor", 1, 2, 6f),
                    L("electric.sirenlight", 1, 2, 4f)
                },
                ["Lvl2 Supplies"] = new List<LootEntry>
                {
                    L("syringe.medical", 2, 5, 14f), L("largemedkit", 1, 2, 6f), L("ladder.wooden.wall", 1, 2, 4f), L("supply.signal", 1, 1, 1f)
                },
                ["Lvl2 Explosives"] = new List<LootEntry>
                {
                    L("gunpowder", 40, 120, 14f), L("sulfur", 50, 150, 12f), L("charcoal", 100, 250, 10f), L("grenade.beancan", 1, 2, 8f),
                    L("explosive.satchel", 1, 1, 4f), L("explosives", 2, 6, 4f), L("explosive.timed", 1, 1, 1f)
                },
                ["Lvl2 Attachments"] = new List<LootEntry>
                {
                    L("weapon.mod.flashlight", 1, 1, 8f), L("weapon.mod.simplesight", 1, 1, 8f), L("weapon.mod.lasersight", 1, 1, 8f),
                    L("weapon.mod.muzzlebrake", 1, 1, 8f), L("weapon.mod.muzzleboost", 1, 1, 6f), L("weapon.mod.holosight", 1, 1, 6f),
                    L("weapon.mod.small.scope", 1, 1, 4f)
                },
                ["Lvl2 Scrap"] = new List<LootEntry>
                {
                    L("scrap", 20, 60, 20f), L("techparts", 1, 3, 10f)
                },

                ["Lvl3 Guns"] = new List<LootEntry>
                {
                    L("smg.thompson", 1, 1, 10f), L("smg.2", 1, 1, 8f), L("smg.mp5", 1, 1, 6f), L("rifle.semiauto", 1, 1, 8f),
                    L("shotgun.pump", 1, 1, 6f), L("pistol.python", 1, 1, 6f), L("rifle.ak", 1, 1, 2f)
                },
                ["Lvl3 Ammo"] = new List<LootEntry>
                {
                    L("ammo.pistol", 20, 60, 12f), L("ammo.rifle", 20, 60, 14f), L("ammo.shotgun.slug", 8, 20, 6f),
                    L("ammo.pistol.hv", 20, 60, 5f), L("ammo.rifle.hv", 20, 60, 4f)
                },
                ["Lvl3 Armor"] = new List<LootEntry>
                {
                    L("metal.facemask", 1, 1, 10f), L("metal.plate.torso", 1, 1, 10f), L("riot.helmet", 1, 1, 8f),
                    L("roadsign.jacket", 1, 1, 6f), L("roadsign.kilt", 1, 1, 6f), L("coffeecan.helmet", 1, 1, 5f),
                    L("hazmatsuit", 1, 1, 6f), L("heavy.plate.helmet", 1, 1, 1f), L("heavy.plate.jacket", 1, 1, 1f),
                    L("heavy.plate.pants", 1, 1, 1f)
                },
                ["Lvl3 Clothing"] = new List<LootEntry>
                {
                    L("jacket", 1, 1, 8f), L("hoodie", 1, 1, 8f), L("pants", 1, 1, 8f), L("shoes.boots", 1, 1, 8f),
                    L("tactical.gloves", 1, 1, 6f), L("hat.cap", 1, 1, 4f)
                },
                ["Lvl3 Resources"] = new List<LootEntry>
                {
                    L("metal.fragments", 150, 400, 18f), L("metal.refined", 5, 15, 12f), L("stones", 400, 900, 10f),
                    L("wood", 500, 1000, 10f), L("sulfur", 100, 300, 8f), L("lowgradefuel", 30, 80, 8f), L("cloth", 40, 100, 6f)
                },
                ["Lvl3 Components"] = new List<LootEntry>
                {
                    L("gears", 2, 5, 10f), L("metalspring", 1, 3, 10f), L("semibody", 1, 2, 8f), L("smgbody", 1, 1, 8f),
                    L("riflebody", 1, 1, 4f), L("techparts", 1, 3, 8f), L("sheetmetal", 2, 4, 8f)
                },
                ["Lvl3 Electrical"] = new List<LootEntry>
                {
                    L("electric.solarpanel.large", 1, 2, 8f), L("electric.battery.rechargable.medium", 1, 1, 8f),
                    L("electric.laserdetector", 1, 2, 6f), L("cctv.camera", 1, 2, 6f), L("targeting.computer", 1, 1, 5f),
                    L("smart.switch", 1, 2, 5f), L("electric.teslacoil", 1, 1, 3f)
                },
                ["Lvl3 Supplies"] = new List<LootEntry>
                {
                    L("syringe.medical", 2, 5, 14f), L("largemedkit", 1, 2, 8f), L("jackhammer", 1, 1, 4f), L("supply.signal", 1, 1, 2f)
                },
                ["Lvl3 Explosives"] = new List<LootEntry>
                {
                    L("gunpowder", 100, 250, 10f), L("sulfur", 100, 250, 10f), L("explosives", 5, 15, 8f), L("explosive.satchel", 1, 1, 8f),
                    L("grenade.f1", 1, 1, 6f), L("ammo.rifle.explosive", 8, 16, 6f), L("explosive.timed", 1, 1, 4f),
                    L("ammo.rocket.basic", 1, 1, 3f)
                },
                ["Lvl3 Attachments"] = new List<LootEntry>
                {
                    L("weapon.mod.holosight", 1, 1, 10f), L("weapon.mod.muzzleboost", 1, 1, 8f), L("weapon.mod.muzzlebrake", 1, 1, 8f),
                    L("weapon.mod.small.scope", 1, 1, 8f), L("weapon.mod.extendedmags", 1, 1, 6f), L("weapon.mod.lasersight", 1, 1, 6f),
                    L("weapon.mod.silencer", 1, 1, 5f), L("weapon.mod.targetingattachment", 1, 1, 3f)
                },
                ["Lvl3 Scrap"] = new List<LootEntry>
                {
                    L("scrap", 30, 80, 18f), L("techparts", 2, 4, 12f)
                },

                ["Lvl4 Guns"] = new List<LootEntry>
                {
                    L("rifle.ak", 1, 1, 10f), L("rifle.lr300", 1, 1, 8f), L("rifle.bolt", 1, 1, 6f), L("rifle.m39", 1, 1, 6f),
                    L("smg.mp5", 1, 1, 8f), L("shotgun.spas12", 1, 1, 6f), L("pistol.m92", 1, 1, 6f), L("rifle.l96", 1, 1, 2f),
                    L("lmg.m249", 1, 1, 1f)
                },
                ["Lvl4 Ammo"] = new List<LootEntry>
                {
                    L("ammo.rifle", 20, 60, 16f), L("ammo.rifle.hv", 20, 60, 8f), L("ammo.rifle.incendiary", 20, 60, 5f),
                    L("ammo.pistol.hv", 20, 60, 6f), L("ammo.shotgun.slug", 8, 20, 6f)
                },
                ["Lvl4 Armor"] = new List<LootEntry>
                {
                    L("metal.facemask", 1, 1, 10f), L("metal.plate.torso", 1, 1, 10f), L("riot.helmet", 1, 1, 6f),
                    L("hazmatsuit", 1, 1, 5f), L("roadsign.kilt", 1, 1, 4f), L("heavy.plate.helmet", 1, 1, 4f),
                    L("heavy.plate.jacket", 1, 1, 4f), L("heavy.plate.pants", 1, 1, 4f)
                },
                ["Lvl4 Clothing"] = new List<LootEntry>
                {
                    L("hoodie", 1, 1, 8f), L("pants", 1, 1, 8f), L("shoes.boots", 1, 1, 8f), L("tactical.gloves", 1, 1, 8f),
                    L("jacket", 1, 1, 6f), L("hat.cap", 1, 1, 4f)
                },
                ["Lvl4 Resources"] = new List<LootEntry>
                {
                    L("metal.refined", 5, 15, 18f), L("metal.fragments", 150, 400, 14f), L("sulfur", 100, 300, 10f),
                    L("stones", 400, 900, 8f), L("wood", 500, 1000, 8f), L("lowgradefuel", 30, 80, 6f)
                },
                ["Lvl4 Components"] = new List<LootEntry>
                {
                    L("riflebody", 1, 1, 10f), L("smgbody", 1, 1, 8f), L("techparts", 1, 3, 12f), L("gears", 2, 5, 8f),
                    L("metalspring", 1, 3, 8f)
                },
                ["Lvl4 Electrical"] = new List<LootEntry>
                {
                    L("autoturret", 1, 1, 5f), L("targeting.computer", 1, 1, 8f), L("cctv.camera", 1, 2, 8f),
                    L("electric.solarpanel.large", 1, 2, 8f), L("electric.battery.rechargable.large", 1, 1, 6f),
                    L("electric.teslacoil", 1, 1, 5f), L("electrical.memorycell", 1, 2, 4f)
                },
                ["Lvl4 Supplies"] = new List<LootEntry>
                {
                    L("largemedkit", 1, 2, 12f), L("syringe.medical", 2, 5, 14f), L("jackhammer", 1, 1, 5f), L("supply.signal", 1, 1, 3f)
                },
                ["Lvl4 Explosives"] = new List<LootEntry>
                {
                    L("explosives", 10, 30, 10f), L("explosive.timed", 1, 1, 10f), L("explosive.satchel", 1, 1, 8f),
                    L("ammo.rifle.explosive", 8, 16, 8f), L("grenade.f1", 1, 1, 6f), L("ammo.rocket.basic", 1, 1, 6f),
                    L("sulfur", 150, 400, 6f), L("ammo.rocket.hv", 1, 1, 3f), L("ammo.rocket.fire", 1, 1, 3f)
                },
                ["Lvl4 Attachments"] = new List<LootEntry>
                {
                    L("weapon.mod.silencer", 1, 1, 10f), L("weapon.mod.8x.scope", 1, 1, 8f), L("weapon.mod.extendedmags", 1, 1, 8f),
                    L("weapon.mod.holosight", 1, 1, 8f), L("weapon.mod.burstmodule", 1, 1, 6f), L("weapon.mod.small.scope", 1, 1, 6f),
                    L("weapon.mod.muzzleboost", 1, 1, 6f), L("weapon.mod.targetingattachment", 1, 1, 4f)
                },
                ["Lvl4 Scrap"] = new List<LootEntry>
                {
                    L("scrap", 40, 100, 16f), L("techparts", 2, 5, 14f)
                },

                ["Prize"] = new List<LootEntry>
                {
                    L("weapon.mod.holosight", 1, 1, 10f), L("weapon.mod.muzzleboost", 1, 1, 8f), L("weapon.mod.muzzlebrake", 1, 1, 8f),
                    L("weapon.mod.extendedmags", 1, 1, 5f), L("weapon.mod.small.scope", 1, 1, 4f)
                },
                ["Prize Elite"] = new List<LootEntry>
                {
                    L("weapon.mod.silencer", 1, 1, 10f), L("weapon.mod.8x.scope", 1, 1, 10f), L("weapon.mod.extendedmags", 1, 1, 6f),
                    L("weapon.mod.burstmodule", 1, 1, 4f), L("rifle.l96", 1, 1, 2f), L("lmg.m249", 1, 1, 1f)
                },
                ["Boom"] = new List<LootEntry>
                {
                    L("grenade.beancan", 1, 3, 10f), L("explosive.satchel", 1, 2, 6f), L("ammo.rifle.explosive", 8, 20, 4f)
                },
                ["Boom Elite"] = new List<LootEntry>
                {
                    L("explosive.satchel", 2, 4, 10f), L("ammo.rifle.explosive", 20, 40, 6f), L("explosives", 5, 15, 4f),
                    L("explosive.timed", 1, 1, 3f), L("ammo.rocket.basic", 1, 1, 3f)
                }
            };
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
            if (_config.Tables == null) _config.Tables = DefaultTables();
            if (_config.Blocked == null) _config.Blocked = new Configuration().Blocked;

            ScheduleSettings schedule = _config.Schedule;
            schedule.Maximum = Mathf.Clamp(schedule.Maximum, 0, 10);
            schedule.MinimumMinutes = Mathf.Clamp(schedule.MinimumMinutes, 1f, 1440f);
            schedule.MaximumMinutes = Mathf.Clamp(schedule.MaximumMinutes, schedule.MinimumMinutes, 1440f);
            schedule.Lifetime = Mathf.Clamp(schedule.Lifetime, 5f, 1440f);
            schedule.Overtime = Mathf.Clamp(schedule.Overtime, 0f, 1440f);
            schedule.LootedMinutes = Mathf.Clamp(schedule.LootedMinutes, 0f, 120f);
            foreach (Tier tier in _config.Tiers)
            {
                tier.Rings = Mathf.Clamp(tier.Rings, 2, 3);
                tier.Turrets = Mathf.Clamp(tier.Turrets, 0, 4);
                tier.Traps = Mathf.Clamp(tier.Traps, 0, 4);
                tier.CoreBoxes = Mathf.Clamp(tier.CoreBoxes, 1, 4);
                tier.OuterBoxes = Mathf.Clamp(tier.OuterBoxes, 0, 4);
                tier.Rolls = Mathf.Clamp(tier.Rolls, 1, 30);
                tier.PrizeItems = Mathf.Clamp(tier.PrizeItems, 1, 6);
                tier.Amount = Mathf.Clamp(tier.Amount, 0.1f, 20f);
                if (tier.Cupboard == null) tier.Cupboard = Stock(1500, 1000, 200, 0);
                if (tier.Mix == null) tier.Mix = Mix("Lvl1", 4f, 4f);
            }
            if (_config.Version < new VersionNumber(1, 1, 0))
            {
                // 1.1.0 replaced the shared loot tables with level tables. The old file is kept beside the new one.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.0.bak", true); } catch { }
                _config.Tiers = DefaultTiers();
                _config.Tables = DefaultTables();
            }
            else if (_config.Version < new VersionNumber(1, 2, 0))
            {
                // 1.2.0 added armour, explosives, attachments and scrap tables to every level. The old file is kept beside the new one.
                _config.Blocked.RemoveAll(item => item == "scrap");
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".1.1.bak", true); } catch { }
                _config.Tiers = DefaultTiers();
                _config.Tables = DefaultTables();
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
            string[] unknown = _config.Tables.Values.Where(table => table != null).SelectMany(table => table)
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

        private bool TryPickSite(Tier tier, out Vector3 site, out Quaternion rotation)
        {
            float half = World.WorldSize * 0.5f - _config.Location.FromEdge;
            for (int attempt = 0; attempt < 400 && half > 0f; attempt++)
            {
                site = new Vector3(UnityEngine.Random.Range(-half, half), 0f, UnityEngine.Random.Range(-half, half));
                rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                if (Suits(tier, ref site, rotation)) return true;
            }
            site = Vector3.zero;
            rotation = Quaternion.identity;
            return false;
        }

        // Also sets the height of the floor: just above the highest ground under the base.
        private bool Suits(Tier tier, ref Vector3 site, Quaternion rotation)
        {
            int reach = tier.Rings - 1;
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int x = -reach - 1; x <= reach + 1; x++)
            {
                for (int z = -reach - 1; z <= reach + 1; z++)
                {
                    Vector3 point = site + rotation * new Vector3(x * Cell, 0f, z * Cell);
                    float ground;
                    if (!World.TryGetTerrainHeight(point, out ground)) return false;
                    float water;
                    if (World.TryGetWaterHeight(point, out water) && ground < water + 0.5f) return false;
                    int topology;
                    point.y = ground;
                    if (World.TryGetTopology(point, out topology) && (topology & BlockedTopology) != 0) return false;
                    lowest = Mathf.Min(lowest, ground);
                    highest = Mathf.Max(highest, ground);
                }
            }
            if (highest - lowest > _config.Location.Flatness) return false;
            site.y = highest + 0.3f;

            float footprint = (reach + 1) * Cell + 2f;
            // Rocks, trees and anywhere the game itself forbids building.
            if (Physics.CheckSphere(site + Vector3.up * 3f, footprint, LayerMask.GetMask("World", "Tree", "Prevent Building"),
                    QueryTriggerInteraction.Collide)) return false;
            if (_config.Location.FromBases > 0f && Physics.CheckSphere(site, _config.Location.FromBases,
                    LayerMask.GetMask("Construction", "Deployed"), QueryTriggerInteraction.Ignore)) return false;
            return _config.Location.FromPlayers <= 0f || !PlayerNear(site, _config.Location.FromPlayers);
        }

        #endregion

        #region Building

        // Chooses a place (or uses the one given) and builds there. Returns why it could not, or null.
        private string Spawn(Tier tier, Vector3? where)
        {
            if (_bases.Any(other => !other.Built)) return "Another base is still being built.";
            Vector3 site;
            Quaternion rotation;
            if (where.HasValue)
            {
                site = where.Value;
                rotation = Quaternion.identity;
                float ground;
                if (World.TryGetTerrainHeight(site, out ground)) site.y = ground + 0.3f;
            }
            else if (!TryPickSite(tier, out site, out rotation))
            {
                LogWarning("Spawn", "No clear, flat place was found for a " + tier.Name + " base.");
                return "No clear, flat place was found.";
            }

            var raid = new Base
            {
                Id = ++_sequence,
                Tier = tier,
                Position = site,
                Rotation = rotation,
                BuildingId = BuildingManager.server.NewBuildingID()
            };
            _bases.Add(raid);
            BuildStep(raid, Plan(raid), 0);
            return null;
        }

        // A few pieces each tick, so a large base never stalls the server.
        private void BuildStep(Base raid, List<Action> steps, int index)
        {
            if (_unloading || !_bases.Contains(raid)) return;
            try
            {
                for (int i = 0; i < 6 && index < steps.Count; i++) steps[index++]();
            }
            catch (Exception exception)
            {
                LogError("Build", "Building a " + raid.Tier.Name + " base failed: " + exception);
                Despawn(raid, false);
                return;
            }
            if (index < steps.Count) { NextTick(() => BuildStep(raid, steps, index)); return; }

            FillLoot(raid);
            float now = Time.realtimeSinceStartup;
            raid.Expires = now + _config.Schedule.Lifetime * 60f;
            raid.HardExpires = raid.Expires + _config.Schedule.Overtime * 60f;
            raid.Built = true;
            if (_config.General.Markers) AddMarkers(raid);
            string grid = GridReference(raid.Position);
            Announce("Announce.Spawned", raid.Tier.Name, grid);
            LogInformation("Spawn", "Built " + raid.Tier.Name + " base #" + raid.Id + " at " + grid + " (" + raid.Spawned.Count + " entities).");
        }

        private List<Action> Plan(Base raid)
        {
            Tier tier = raid.Tier;
            var steps = new List<Action>();
            int reach = tier.Rings - 1;

            for (int x = -reach; x <= reach; x++)
            {
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = new Vector3(x * Cell, 0f, z * Cell);
                    BuildingGrade.Enum grade = x == 0 && z == 0 ? Grade(tier.CoreGrade) : Grade(tier.OuterGrade);
                    steps.Add(() => Block(raid, FoundationPrefab, cell, 0f, grade));
                }
            }

            // One doorway in each ring of walls, each on the far side from the last, so there is no
            // straight run from the outside to the core.
            int firstSide = UnityEngine.Random.Range(0, 4);
            int coreSide = 0;
            for (int ring = reach; ring >= 0; ring--)
            {
                int doorSide = (firstSide + (reach - ring) * 2) % 4;
                int doorSlot = UnityEngine.Random.Range(-ring, ring + 1);
                if (ring == 0) coreSide = doorSide;
                bool core = ring == 0;
                BuildingGrade.Enum grade = Grade(core ? tier.CoreGrade : tier.OuterGrade);
                string door = Door(core ? tier.CoreDoor : tier.OuterDoor);

                for (int side = 0; side < 4; side++)
                {
                    Vector3 outward = Sides[side];
                    var along = new Vector3(outward.z, 0f, -outward.x);
                    float yaw = SideYaw[side];
                    for (int slot = -ring; slot <= ring; slot++)
                    {
                        Vector3 position = outward * ((ring + 0.5f) * Cell) + along * (slot * Cell);
                        if (side == doorSide && slot == doorSlot)
                        {
                            steps.Add(() => Block(raid, DoorwayPrefab, position, yaw, grade));
                            steps.Add(() => LockedDoor(raid, door, position, yaw));
                        }
                        else steps.Add(() => Block(raid, WallPrefab, position, yaw, grade));
                    }
                }
            }

            for (int x = -reach; x <= reach; x++)
            {
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = new Vector3(x * Cell, WallHeight, z * Cell);
                    BuildingGrade.Enum grade = x == 0 && z == 0 ? Grade(tier.CoreGrade) : Grade(tier.OuterGrade);
                    steps.Add(() => Block(raid, FloorPrefab, cell, 0f, grade));
                }
            }

            // The core: cupboard facing the door, boxes against the side walls, stacked two high.
            Vector3 doorward = Sides[coreSide];
            var right = new Vector3(doorward.z, 0f, -doorward.x);
            float faceDoor = Quaternion.LookRotation(doorward).eulerAngles.y;
            steps.Add(() => raid.Cupboard = Deploy<StorageContainer>(raid, CupboardPrefab, -doorward * 1.05f, faceDoor));
            for (int i = 0; i < tier.CoreBoxes; i++)
            {
                float hand = i % 2 == 0 ? 1f : -1f;
                Vector3 position = right * (hand * 1.05f) + new Vector3(0f, (i / 2) * 0.8f, 0f);
                float yaw = Quaternion.LookRotation(-right * hand).eulerAngles.y;
                steps.Add(() => Box(raid, position, yaw, true));
            }

            // Outer rooms: the corner cells of the corridor around the core.
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3(i == 0 || i == 1 ? 1f : -1f, 0f, i == 0 || i == 3 ? 1f : -1f);
                Vector3 centre = corner * (reach * Cell);
                if (i < tier.OuterBoxes)
                {
                    Vector3 position = centre + new Vector3(corner.x * 0.9f, 0f, 0f);
                    float yaw = corner.x > 0f ? 270f : 90f;
                    steps.Add(() => Box(raid, position, yaw, false));
                }
                if (i < tier.Traps)
                {
                    Vector3 position = centre + new Vector3(0f, 0f, corner.z * 0.9f);
                    float yaw = corner.z > 0f ? 180f : 0f;
                    steps.Add(() => Trap(raid, position, yaw));
                }
                if (i < tier.Turrets)
                {
                    Vector3 position = centre + new Vector3(0f, WallHeight + 0.05f, 0f);
                    float yaw = Quaternion.LookRotation(corner.normalized).eulerAngles.y;
                    steps.Add(() => Turret(raid, position, yaw));
                }
            }
            return steps;
        }

        private static BuildingGrade.Enum Grade(string name)
        {
            BuildingGrade.Enum grade;
            return Enum.TryParse(name, true, out grade) ? grade : BuildingGrade.Enum.Stone;
        }

        private static string Door(string name)
        {
            if (string.Equals(name, "Wood", StringComparison.OrdinalIgnoreCase)) return WoodDoorPrefab;
            return string.Equals(name, "Armoured", StringComparison.OrdinalIgnoreCase) ? ArmouredDoorPrefab : MetalDoorPrefab;
        }

        private static T Create<T>(Base raid, string prefab, Vector3 local, float yaw) where T : BaseEntity
        {
            T entity = GameManager.server.CreateEntity(prefab, raid.Position + raid.Rotation * local,
                raid.Rotation * Quaternion.Euler(0f, yaw, 0f)) as T;
            if (entity == null) throw new InvalidOperationException("The game has no usable prefab: " + prefab);
            // Never written to the save file: after a restart or crash no half-owned base is left behind.
            entity.enableSaving = false;
            return entity;
        }

        private void Keep(Base raid, BaseEntity entity)
        {
            raid.Spawned.Add(entity);
            if (entity.net != null) _entities[entity.net.ID.Value] = raid;
            UpdateDamageHook();
        }

        private void Block(Base raid, string prefab, Vector3 local, float yaw, BuildingGrade.Enum grade)
        {
            BuildingBlock block = Create<BuildingBlock>(raid, prefab, local, yaw);
            block.grounded = true;
            block.AttachToBuilding(raid.BuildingId);
            block.Spawn();
            block.SetGrade(grade);
            block.SetHealthToMax();
            block.UpdateSkin(false);
            if (raid.Tier.BuildingSkin != 0UL || raid.Tier.BuildingColour != 0u)
            {
                // A skin that does not exist for this grade is ignored and the block stays plain.
                if (Buildings.Apply(block, grade, raid.Tier.BuildingSkin, raid.Tier.BuildingColour, false)) block.SetHealthToMax();
            }
            block.SendNetworkUpdate();
            Keep(raid, block);
        }

        private T Deploy<T>(Base raid, string prefab, Vector3 local, float yaw) where T : BaseEntity
        {
            T entity = Create<T>(raid, prefab, local, yaw);
            if (entity is DecayEntity decaying) decaying.AttachToBuilding(raid.BuildingId);
            if (entity is StabilityEntity stability) stability.grounded = true;
            entity.Spawn();
            Keep(raid, entity);
            return entity;
        }

        private void LockedDoor(Base raid, string prefab, Vector3 local, float yaw)
        {
            Door door = Deploy<Door>(raid, prefab, local, yaw);
            CodeLock codeLock = GameManager.server.CreateEntity(CodeLockPrefab) as CodeLock;
            if (codeLock == null) throw new InvalidOperationException("The game has no usable prefab: " + CodeLockPrefab);
            codeLock.enableSaving = false;
            codeLock.SetParent(door, door.GetSlotAnchorName(BaseEntity.Slot.Lock));
            codeLock.Spawn();
            door.SetSlot(BaseEntity.Slot.Lock, codeLock);
            codeLock.code = UnityEngine.Random.Range(0, 10000).ToString("0000", CultureInfo.InvariantCulture);
            codeLock.hasCode = true;
            codeLock.SetFlagLocal(BaseEntity.Flags.Locked, true, false);
            codeLock.SendNetworkUpdate();
            Keep(raid, codeLock);
        }

        private void Box(Base raid, Vector3 local, float yaw, bool core)
        {
            StorageContainer box = Deploy<StorageContainer>(raid, BoxPrefab, local, yaw);
            raid.Boxes.Add(box);
            if (core) raid.CoreBoxes.Add(box);
        }

        private void Trap(Base raid, Vector3 local, float yaw)
        {
            GunTrap trap = Deploy<GunTrap>(raid, TrapPrefab, local, yaw);
            Put(trap.inventory, "ammo.handmade.shell", 12);
        }

        private void Turret(Base raid, Vector3 local, float yaw)
        {
            AutoTurret turret = Deploy<AutoTurret>(raid, TurretPrefab, local, yaw);
            Put(turret.inventory, raid.Tier.TurretWeapon, 1);
            turret.UpdateAttachedWeapon();
            Put(turret.inventory, raid.Tier.TurretAmmo, raid.Tier.TurretRounds);
            turret.SetPeacekeepermode(false);
            turret.SetFlagLocal(IOEntity.Flag_HasPower, true, false);
            turret.InitiateStartup();
            turret.SendNetworkUpdate();
        }

        private static void Put(ItemContainer container, string shortname, int amount, ulong skin = 0UL)
        {
            if (container == null || amount <= 0) return;
            ItemDefinition definition = ItemManager.FindItemDefinition(shortname);
            if (definition == null) return;
            while (amount > 0)
            {
                int stack = Math.Min(amount, Math.Max(1, definition.stackable));
                Item item = ItemManager.Create(definition, stack);
                if (item == null) return;
                if (skin != 0UL) Paint(item, skin);
                if (!item.MoveToContainer(container)) { item.Remove(); return; }
                amount -= stack;
            }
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
            if (raid.Cupboard != null && !raid.Cupboard.IsDestroyed)
                foreach (KeyValuePair<string, int> stock in tier.Cupboard)
                    if (!_config.Blocked.Contains(stock.Key)) Put(raid.Cupboard.inventory, stock.Key, stock.Value);

            // Prize and boom are one roll each for the whole base, always in the core. They go in
            // first so that a full box can never crowd them out.
            if (raid.CoreBoxes.Count != 0)
            {
                if (UnityEngine.Random.Range(0f, 100f) < tier.PrizeChance)
                    for (int i = 0; i < tier.PrizeItems; i++) Roll(CoreBox(raid), tier.PrizeTable, 1f);
                if (UnityEngine.Random.Range(0f, 100f) < tier.BoomChance) Roll(CoreBox(raid), tier.BoomTable, 1f);
            }

            // Every base gets at least one draw from each table in its mix; the rest follow the weights.
            // They are shuffled so the guaranteed draws land in different boxes each time.
            List<string> guaranteed = tier.Mix.Where(pair => pair.Value > 0f).Select(pair => pair.Key).ToList();
            for (int i = guaranteed.Count - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                string held = guaranteed[i];
                guaranteed[i] = guaranteed[swap];
                guaranteed[swap] = held;
            }
            var promised = new Queue<string>(guaranteed);
            foreach (StorageContainer box in raid.Boxes)
            {
                if (box == null || box.IsDestroyed) continue;
                for (int i = 0; i < tier.Rolls; i++)
                    Roll(box.inventory, promised.Count > 0 ? promised.Dequeue() : PickTable(tier), tier.Amount);
            }
        }

        private static ItemContainer CoreBox(Base raid)
        {
            return raid.CoreBoxes[UnityEngine.Random.Range(0, raid.CoreBoxes.Count)].inventory;
        }

        private static string PickTable(Tier tier)
        {
            float total = tier.Mix.Values.Sum(weight => Mathf.Max(0f, weight));
            float roll = UnityEngine.Random.Range(0f, total);
            foreach (KeyValuePair<string, float> pair in tier.Mix)
            {
                roll -= Mathf.Max(0f, pair.Value);
                if (roll <= 0f && pair.Value > 0f) return pair.Key;
            }
            return string.Empty;
        }

        private void Roll(ItemContainer container, string tableName, float multiplier)
        {
            List<LootEntry> table;
            if (container == null || !_config.Tables.TryGetValue(tableName ?? string.Empty, out table) || table == null) return;
            float total = 0f;
            foreach (LootEntry entry in table)
                if (Allowed(entry)) total += entry.Weight;
            float roll = UnityEngine.Random.Range(0f, total);
            foreach (LootEntry entry in table)
            {
                if (!Allowed(entry)) continue;
                roll -= entry.Weight;
                if (roll > 0f) continue;
                int amount = UnityEngine.Random.Range(entry.Minimum, Math.Max(entry.Minimum, entry.Maximum) + 1);
                // Weapons, clothing and other single items are never multiplied.
                if (entry.Maximum > 1) amount = Mathf.RoundToInt(amount * multiplier);
                Put(container, entry.Item, Math.Max(1, amount), SkinFor(entry));
                return;
            }
        }

        // A skin listed on the loot entry wins; otherwise RogueRustSkins supplies one from its catalogue.
        private ulong SkinFor(LootEntry entry)
        {
            ItemDefinition definition = ItemManager.FindItemDefinition(entry.Item);
            if (definition == null || definition.stackable > 1) return 0UL;
            if (UnityEngine.Random.Range(0f, 100f) >= _config.General.SkinChance) return 0UL;
            if (entry.Skins != null && entry.Skins.Count > 0) return entry.Skins[UnityEngine.Random.Range(0, entry.Skins.Count)];
            object chosen = RogueRustSkins?.Call("API_RandomSkin", definition.itemid);
            return chosen is ulong skin ? skin : 0UL;
        }

        private static void Paint(Item item, ulong skin)
        {
            item.skin = skin;
            BaseEntity held = item.GetHeldEntity();
            if (held != null) { held.skinID = skin; held.SendNetworkUpdate(); }
            item.MarkDirty();
        }

        private bool Allowed(LootEntry entry)
        {
            return entry != null && entry.Weight > 0f && !_config.Blocked.Contains(entry.Item) &&
                   ItemManager.FindItemDefinition(entry.Item) != null;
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
                    Vector3? where = null;
                    if (args.Length > 2 && args[2].Equals("here", StringComparison.OrdinalIgnoreCase))
                        where = player.transform.position + player.eyes.HeadForward() * 15f;
                    string problem = Spawn(tier, where);
                    return problem == null ? RogueCommandResult.Ok("Building a " + tier.Name + " raid base.") : RogueCommandResult.Fail(problem);
                }
                return RogueCommandResult.Fail("/raidbase spawn [tier] [here] | clear");
            }

            Base[] up = _bases.Where(raid => raid.Built).ToArray();
            if (up.Length == 0) return RogueCommandResult.Ok(Message("List.None", player));
            float now = Time.realtimeSinceStartup;
            return RogueCommandResult.Ok(string.Join("\n", up.Select(raid => string.Format(CultureInfo.InvariantCulture,
                Message("List.Entry", player), raid.Tier.Name, GridReference(raid.Position),
                Mathf.Max(1, Mathf.CeilToInt((raid.Expires - now) / 60f))))));
        }

        // For the server console and schedulers: rrraid.spawn [tier]
        private void SpawnConsoleCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer caller = arg.Player();
            if (caller != null && !HasPermission(caller, AdminPermission)) return;
            if (!_ready) { arg.ReplyWith("Raid bases are not ready."); return; }
            Tier tier = arg.Args != null && arg.Args.Length > 0 ? FindTier(arg.Args[0].ToString()) : PickTier();
            if (tier == null) { arg.ReplyWith("Tiers: " + string.Join(", ", _config.Tiers.Select(t => t.Name))); return; }
            arg.ReplyWith(Spawn(tier, null) ?? "Building a " + tier.Name + " raid base.");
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
