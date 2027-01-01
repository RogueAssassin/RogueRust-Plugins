using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Ext.RogueRust;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("RogueRustLocker", "RogueAssassin", "1.6.1")]
    [Description("Auto lock, auto close, helicopter code locks and team or clan access for locks and tool cupboards, with a settings panel.")]
    public sealed class RogueRustLocker : RogueRustPlugin
    {
        private const string PluginVersion = "1.6.1";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 6, 1);
        private static readonly VersionNumber MinimumExtension = new VersionNumber(4, 4, 85);
        private const string DataKey = "RogueRustLocker/data";
        private const string CodeLockShortName = "lock.code";
        private const string UiRoot = "rrlk.backdrop";
        private const string UiMenu = "rrlk.menu";
        private const string BlurMaterial = "assets/content/ui/uibackgroundblur-ingamemenu.mat";

        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UsePermission = "roguerustlocker.use";

        // The same colours as the /info menu.
        private const string ColourDimming = "0 0 0 0.45";
        private const string ColourBar = "0 0 0 0.75";
        private const string ColourPanel = "0.035 0.035 0.031 0.6";
        private const string ColourCell = "0.095 0.095 0.09 0.7";
        private const string ColourButton = "0.12 0.12 0.114 0.85";
        private const string ColourActive = "0.365 0.447 0.224 0.9";
        private const string ColourActiveText = "0.89 0.94 0.79 1";
        private const string ColourDanger = "0.69 0.24 0.18 1";
        private const string ColourText = "0.89 0.86 0.81 1";
        private const string ColourMuted = "0.55 0.53 0.49 1";
        private const float PanelWidth = 540f;
        private const float RowHeight = 40f;

        private Configuration _config;
        private LockerData _data = new LockerData();
        private readonly HashSet<BuildingPrivlidge> _cupboards = new HashSet<BuildingPrivlidge>();
        private readonly Dictionary<long, List<ulong>> _clans = new Dictionary<long, List<ulong>>();
        private readonly HashSet<ulong> _desired = new HashSet<ulong>();
        private readonly Dictionary<ulong, bool> _passCache = new Dictionary<ulong, bool>();
        // The code lock and every item the game redirects to it (its skinned versions).
        private ItemDefinition _codeLock;
        private readonly Dictionary<int, ItemDefinition> _codeLockItems = new Dictionary<int, ItemDefinition>();
        private bool _ready;
        private bool _dirty;

        // What each player chose. Players who never opened the panel simply use the configured defaults.
        private sealed class PlayerSettings
        {
            public bool AutoLock;
            public bool AutoClose;
            public float CloseSeconds;
            public string Code = string.Empty;
            public bool ShareLocks = true;
            public bool ShareCupboards = true;
        }

        // Granted records which cupboard entries this plugin added, so it only ever removes its own.
        private sealed class LockerData
        {
            public Dictionary<ulong, PlayerSettings> Players = new Dictionary<ulong, PlayerSettings>();
            public Dictionary<ulong, HashSet<ulong>> Granted = new Dictionary<ulong, HashSet<ulong>>();
            // Code locks this plugin put an ally on the guest list of: lock id -> players added.
            public Dictionary<ulong, HashSet<ulong>> Guests = new Dictionary<ulong, HashSet<ulong>>();
            // Code locks fitted to helicopters: helicopter id -> what is needed to put the lock back.
            public Dictionary<ulong, HeliLockRecord> HeliLocks = new Dictionary<ulong, HeliLockRecord>();
        }

        private sealed class HeliLockRecord
        {
            public ulong Owner;
            public ulong LockId;
            public string Code = string.Empty;
            public string GuestCode = string.Empty;
            public bool Locked = true;
            // Which code lock was fitted. Empty in data saved before 1.5.1, which means the plain one.
            public string Prefab = string.Empty;
            public ulong Skin;
            public List<ulong> Allowed = new List<ulong>();
            public List<ulong> Guests = new List<ulong>();
        }

        #region Configuration

        private sealed class AutoLockConfig
        {
            [JsonProperty("Enabled", Order = 10)] public bool Enabled = true;
            [JsonProperty("Lock Doors, Hatches And Gates", Order = 20)] public bool Doors = true;
            [JsonProperty("Lock Storage Boxes", Order = 30)] public bool Boxes = true;
            [JsonProperty("Lock Anything Else That Has A Lock Slot", Order = 40)] public bool Other = true;
            [JsonProperty("Use A Code Lock From The Player's Inventory", Order = 50)] public bool ConsumeLock = true;
            [JsonProperty("Auto Lock Is On For New Players", Order = 60)] public bool DefaultOn = false;
        }

        private sealed class AutoCloseConfig
        {
            [JsonProperty("Enabled", Order = 10)] public bool Enabled = false;
            [JsonProperty("Force Auto Close For Every Player", Order = 15)] public bool Force = false;
            [JsonProperty("Auto Close Is On For New Players", Order = 20)] public bool DefaultOn = false;
            [JsonProperty("Default Close Delay Seconds", Order = 30)] public float DefaultSeconds = 10f;
            [JsonProperty("Minimum Close Delay Seconds", Order = 40)] public float MinimumSeconds = 3f;
            [JsonProperty("Maximum Close Delay Seconds", Order = 50)] public float MaximumSeconds = 60f;
        }

        private sealed class SharingConfig
        {
            [JsonProperty("Share With Rust Team Members", Order = 10)] public bool Teams = true;
            [JsonProperty("Share With Rust Clan Members", Order = 20)] public bool Clans = true;
            [JsonProperty("Share Code Locks And Key Locks", Order = 30)] public bool Locks = true;
            [JsonProperty("Code Locks Stop Asking Team And Clan Members For The Code (Adds Them To The Lock Guest List)", Order = 35)] public bool CodeGuests = true;
            [JsonProperty("Share Tool Cupboard Authorisation", Order = 40)] public bool Cupboards = true;
            [JsonProperty("Locks Are Shared For New Players", Order = 50)] public bool DefaultLocks = true;
            [JsonProperty("Cupboards Are Shared For New Players", Order = 60)] public bool DefaultCupboards = true;
            [JsonProperty("Turrets Hold Fire On Team And Clan Members (Follows The Player's Cupboard Choice)", Order = 45)] public bool Turrets = true;
            [JsonProperty("Seconds Between Full Cupboard Checks (15-600)", Order = 70)] public float CheckSeconds = 60f;
        }

        private sealed class HeliLockConfig
        {
            [JsonProperty("Enabled", Order = 10)] public bool Enabled = true;
            [JsonProperty("Lock Position On Each Helicopter (Sideways, Up, Forward In Metres)", Order = 20)]
            public Dictionary<string, float[]> Positions = DefaultHeliPositions();
            [JsonProperty("Lock Turn On Each Helicopter (Degrees; 0 Faces The Keypad Out Of The Left Side)", Order = 30)]
            public Dictionary<string, float> Turns = new Dictionary<string, float>();
        }

        private static Dictionary<string, float[]> DefaultHeliPositions()
        {
            return new Dictionary<string, float[]>
            {
                ["minicopter.entity"] = new[] { -0.32f, 0.85f, 0.25f },
                ["scraptransporthelicopter"] = new[] { -1.25f, 1.45f, 1.9f },
                ["attackhelicopter.entity"] = new[] { -0.62f, 1.35f, 0.9f }
            };
        }

        private sealed class Configuration
        {
            [JsonProperty("Helicopter Locks", Order = 35)] public HeliLockConfig Helicopters = new HeliLockConfig();
            [JsonProperty("Auto Lock", Order = 10)] public AutoLockConfig AutoLock = new AutoLockConfig();
            [JsonProperty("Auto Close", Order = 20)] public AutoCloseConfig AutoClose = new AutoCloseConfig();
            [JsonProperty("Team And Clan Sharing", Order = 30)] public SharingConfig Sharing = new SharingConfig();
            [JsonProperty("Chat Prefix", Order = 40)] public string Prefix = "<color=#2E9AFE>[Locker]</color> ";
            [JsonProperty("Version (DO NOT CHANGE)", Order = int.MaxValue)] public VersionNumber Version = CurrentVersion;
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
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".invalid", true); } catch { }
                LogError("Configuration", "Invalid configuration: " + exception.Message + " Loading safe defaults.");
                _config = new Configuration();
            }

            if (_config == null) _config = new Configuration();
            if (_config.AutoLock == null) _config.AutoLock = new AutoLockConfig();
            if (_config.AutoClose == null) _config.AutoClose = new AutoCloseConfig();
            if (_config.Sharing == null) _config.Sharing = new SharingConfig();
            if (_config.Prefix == null) _config.Prefix = string.Empty;
            if (_config.Helicopters == null) _config.Helicopters = new HeliLockConfig();
            if (_config.Helicopters.Positions == null) _config.Helicopters.Positions = DefaultHeliPositions();
            if (_config.Helicopters.Turns == null) _config.Helicopters.Turns = new Dictionary<string, float>();

            AutoCloseConfig close = _config.AutoClose;
            close.MinimumSeconds = Mathf.Clamp(close.MinimumSeconds, 1f, 300f);
            close.MaximumSeconds = Mathf.Clamp(close.MaximumSeconds, close.MinimumSeconds, 600f);
            close.DefaultSeconds = Mathf.Clamp(close.DefaultSeconds, close.MinimumSeconds, close.MaximumSeconds);
            _config.Sharing.CheckSeconds = Mathf.Clamp(_config.Sharing.CheckSeconds, 15f, 600f);

            _config.Version = CurrentVersion;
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
            // Subscribed only while somebody is holding a code lock.
            Unsubscribe(nameof(OnPlayerInput));
        }

        private void OnServerInitialized()
        {
            if (RogueRustExtension.CurrentVersion < MinimumExtension)
            {
                LogError("Lifecycle", "RogueRust " + MinimumExtension + " or newer is required; this server has " +
                    RogueRustExtension.CurrentVersion + ". The plugin stays idle until the DLL is updated.");
                return;
            }

            FindCodeLockItems();

            _data = LoadData(DataKey, () => new LockerData()) ?? new LockerData();
            if (_data.Players == null) _data.Players = new Dictionary<ulong, PlayerSettings>();
            if (_data.Granted == null) _data.Granted = new Dictionary<ulong, HashSet<ulong>>();
            if (_data.Guests == null) _data.Guests = new Dictionary<ulong, HashSet<ulong>>();
            if (_data.HeliLocks == null) _data.HeliLocks = new Dictionary<ulong, HeliLockRecord>();
            // Entity ids start again on a new map, so last wipe's helicopters mean nothing.
            if (_newSave) { _data.HeliLocks.Clear(); _newSave = false; }

            // One scan at start; spawn and kill hooks keep the set current after that.
            foreach (BaseNetworkable entity in BaseNetworkable.serverEntities)
            {
                if (entity is BuildingPrivlidge cupboard) _cupboards.Add(cupboard);
                else if (entity is CodeLock codeLock) _codeLocks.Add(codeLock);
            }

            _ready = true;
            RestoreHeliLocks();
            foreach (BasePlayer player in BasePlayer.activePlayerList) TrackLockHolder(player, player.GetActiveItem());
            ReconcileAll();
            Repeat(TimeSpan.FromSeconds(_config.Sharing.CheckSeconds), ReconcileAll, "locker-check");
        }

        private void Unload()
        {
            Rogue.Ui.DestroyOwner(Name);
            foreach (BasePlayer player in BasePlayer.activePlayerList) CuiHelper.DestroyUi(player, UiRoot);
            if (_ready)
            {
                CaptureHeliLocks();
                SaveData(DataKey, _data);
            }
            _lockHolders.Clear();
            _cupboards.Clear();
            _clans.Clear();
            _codeLocks.Clear();
            _allies.Clear();
        }

        private void Save()
        {
            SaveDataDebounced(DataKey, _data, TimeSpan.FromSeconds(3));
        }

        // What has changed since the last pass. An event adds to these and one pass handles them all a second later,
        // so a burst of events (a restart's join rush, a base full of locks) costs one pass instead of one each.
        private readonly HashSet<ulong> _pendingOwners = new HashSet<ulong>();
        private readonly HashSet<BuildingPrivlidge> _pendingCupboards = new HashSet<BuildingPrivlidge>();
        private readonly HashSet<CodeLock> _pendingLocks = new HashSet<CodeLock>();
        private bool _passQueued;

        private void QueuePass()
        {
            if (_passQueued) return;
            _passQueued = true;
            // Not Debounce: that restarts its timer on every call, so a busy server could put the pass off for ever.
            Delay(TimeSpan.FromSeconds(1), ProcessPending, "locker-pending");
        }

        private void QueueOwner(ulong ownerId)
        {
            if (!_ready || ownerId == 0UL) return;
            _pendingOwners.Add(ownerId);
            QueuePass();
        }

        private void QueueOwners(IEnumerable<ulong> ownerIds)
        {
            foreach (ulong ownerId in ownerIds) QueueOwner(ownerId);
        }

        private void QueueCupboard(BuildingPrivlidge cupboard)
        {
            if (!_ready || cupboard == null) return;
            _pendingCupboards.Add(cupboard);
            QueuePass();
        }

        private void QueueLock(CodeLock codeLock)
        {
            if (!_ready || codeLock == null) return;
            _pendingLocks.Add(codeLock);
            QueuePass();
        }

        // Everyone whose locks and cupboards can admit this player, and the player themselves.
        private void QueueRelatives(BasePlayer player)
        {
            if (!_ready) return;
            QueueOwner(player.userID);
            RelationshipManager.PlayerTeam team = _config.Sharing.Teams ? TeamOf(player.userID) : null;
            if (team != null) QueueOwners(team.members);
            if (!_config.Sharing.Clans || player.clanId == 0L) return;
            foreach (BasePlayer other in BasePlayer.activePlayerList)
                if (other != null && other.clanId == player.clanId) QueueOwner(other.userID);
            foreach (BasePlayer other in BasePlayer.sleepingPlayerList)
                if (other != null && other.clanId == player.clanId) QueueOwner(other.userID);
        }

        private void ProcessPending()
        {
            _passQueued = false;
            if (!_ready) return;
            // Copied first, so anything a grant below sets off is kept for the next pass.
            var owners = new HashSet<ulong>(_pendingOwners);
            var cupboards = new HashSet<BuildingPrivlidge>(_pendingCupboards);
            var codeLocks = new HashSet<CodeLock>(_pendingLocks);
            _pendingOwners.Clear();
            _pendingCupboards.Clear();
            _pendingLocks.Clear();

            _passCache.Clear();
            _allies.Clear();
            BuildClanMap();

            if (owners.Count != 0)
            {
                foreach (CodeLock codeLock in _codeLocks)
                    if (codeLock != null && !codeLock.IsDestroyed && owners.Contains(LockOwner(codeLock))) codeLocks.Add(codeLock);
                foreach (BuildingPrivlidge cupboard in _cupboards)
                    if (cupboard != null && !cupboard.IsDestroyed && owners.Contains(cupboard.OwnerID)) cupboards.Add(cupboard);
            }

            bool guests = _config.Sharing.Locks && _config.Sharing.CodeGuests;
            var verdicts = new Dictionary<PairKey, bool>();
            foreach (CodeLock codeLock in codeLocks)
            {
                if (codeLock == null || codeLock.IsDestroyed || codeLock.net == null) continue;
                HashSet<ulong> record;
                if (_data.Guests.TryGetValue(codeLock.net.ID.Value, out record))
                {
                    SweepGuests(codeLock, record, !guests, verdicts);
                    if (record.Count == 0) _data.Guests.Remove(codeLock.net.ID.Value);
                }
                if (guests) GrantGuests(codeLock);
            }

            if (_config.Sharing.Cupboards)
                foreach (BuildingPrivlidge cupboard in cupboards)
                    if (cupboard != null && !cupboard.IsDestroyed && cupboard.net != null) Reconcile(cupboard);

            _passCache.Clear();
            _allies.Clear();
            if (_dirty) { _dirty = false; Save(); }
        }

        #endregion

        #region Player settings

        private PlayerSettings NewSettings()
        {
            return new PlayerSettings
            {
                AutoLock = _config.AutoLock.DefaultOn,
                AutoClose = _config.AutoClose.DefaultOn,
                CloseSeconds = _config.AutoClose.DefaultSeconds,
                ShareLocks = _config.Sharing.DefaultLocks,
                ShareCupboards = _config.Sharing.DefaultCupboards
            };
        }

        // For reading: a player with nothing saved gets the defaults, and nothing is stored for them.
        private PlayerSettings Read(ulong userId)
        {
            PlayerSettings settings;
            return _data.Players.TryGetValue(userId, out settings) ? settings : NewSettings();
        }

        private PlayerSettings Edit(ulong userId)
        {
            PlayerSettings settings;
            if (!_data.Players.TryGetValue(userId, out settings)) _data.Players[userId] = settings = NewSettings();
            return settings;
        }

        private bool HasUse(ulong userId)
        {
            bool allowed;
            if (_passCache.TryGetValue(userId, out allowed)) return allowed;
            allowed = Rogue.Permissions.Has(userId.ToString(CultureInfo.InvariantCulture), UsePermission);
            if (_passCache.Count < 512) _passCache[userId] = allowed;
            return allowed;
        }

        private bool SharesLocks(ulong ownerId)
        {
            return ownerId != 0UL && _config.Sharing.Locks && Read(ownerId).ShareLocks && HasUse(ownerId);
        }

        private bool SharesCupboards(ulong ownerId)
        {
            return ownerId != 0UL && _config.Sharing.Cupboards && Read(ownerId).ShareCupboards && HasUse(ownerId);
        }

        private float CloseSecondsFor(PlayerSettings settings)
        {
            AutoCloseConfig close = _config.AutoClose;
            float seconds = settings.CloseSeconds > 0f ? settings.CloseSeconds : close.DefaultSeconds;
            return Mathf.Clamp(seconds, close.MinimumSeconds, close.MaximumSeconds);
        }

        #endregion

        #region Auto lock

        // Fires once per player-placed deployable, not for every entity the server spawns.
        private void OnEntityBuilt(Planner planner, GameObject go)
        {
            if (!_ready || !_config.AutoLock.Enabled || _codeLock == null || planner == null || go == null) return;

            BasePlayer player = planner.GetOwnerPlayer();
            if (player == null || player.IsNpc) return;

            BaseEntity entity = go.ToBaseEntity();
            if (!IsLockable(entity)) return;

            PlayerSettings settings = Read(player.userID);
            if (!settings.AutoLock || !HasUse(player.userID)) return;

            // Let the entity finish spawning before a child is attached to it.
            NextTick(() => PlaceLock(player, entity, settings));
        }

        // Whatever the game gives a lock slot to. The metal shop front is a storage container too, and is left alone.
        private bool IsLockable(BaseEntity entity)
        {
            if (entity == null || entity is ShopFront || entity is BuildingPrivlidge) return false;
            if (!entity.HasSlot(BaseEntity.Slot.Lock)) return false;

            AutoLockConfig config = _config.AutoLock;
            if (entity is Door) return config.Doors;
            if (entity is StorageContainer) return config.Boxes;
            return config.Other;
        }

        private void PlaceLock(BasePlayer player, BaseEntity entity, PlayerSettings settings)
        {
            if (player == null || !player.IsConnected || entity == null || entity.IsDestroyed) return;
            if (entity.GetSlot(BaseEntity.Slot.Lock) != null) return;

            bool consume = _config.AutoLock.ConsumeLock;
            Item item = FindCodeLock(player);
            if (consume && item == null)
            {
                Reply(player, "Lock.NoItem");
                return;
            }

            string code = IsCode(settings.Code) ? settings.Code : RandomCode();
            CodeLock placed;
            if (!TryPlaceCodeLock(entity, player.userID, code, item, out placed)) return;

            if (consume) item.UseItem(1);

            // The lock's owner is allowed in without typing the code.
            placed.whitelistPlayers.Add(player.userID);
            Reply(player, "Lock.Placed", code);
        }

        private void FindCodeLockItems()
        {
            _codeLockItems.Clear();
            _codeLock = ItemManager.FindItemDefinition(CodeLockShortName);
            if (_codeLock == null)
            {
                LogError("Lifecycle", "The game has no '" + CodeLockShortName + "' item, so auto lock is off.");
                return;
            }

            foreach (ItemDefinition definition in ItemManager.itemList)
                if (definition == _codeLock || definition.isRedirectOf == _codeLock) _codeLockItems[definition.itemid] = definition;
        }

        private bool IsCodeLock(Item item) => item != null && item.info != null && _codeLockItems.ContainsKey(item.info.itemid);

        // The code lock the player is holding, otherwise the first one on the hotbar, then in the inventory.
        private Item FindCodeLock(BasePlayer player)
        {
            Item held = player.GetActiveItem();
            if (IsCodeLock(held)) return held;

            PlayerInventory inventory = player.inventory;
            return CodeLockIn(inventory.containerBelt) ?? CodeLockIn(inventory.containerMain) ?? CodeLockIn(inventory.containerWear);
        }

        private Item CodeLockIn(ItemContainer container)
        {
            if (container == null) return null;
            foreach (Item item in container.itemList)
                if (IsCodeLock(item) && item.amount > 0) return item;
            return null;
        }

        private static string LockPrefabOf(ItemDefinition definition)
        {
            ItemModDeployable deployable = definition != null ? definition.GetComponent<ItemModDeployable>() : null;
            return deployable != null ? deployable.entityPrefab.resourcePath : CodeLockPrefab;
        }

        private ItemDefinition ItemOfLock(CodeLock codeLock)
        {
            foreach (ItemDefinition definition in _codeLockItems.Values)
                if (LockPrefabOf(definition) == codeLock.PrefabName) return definition;
            return _codeLock;
        }

        // As Locks.TryPlaceCodeLock, but with the prefab and skin of the player's own lock. Without one, the plain lock.
        private bool TryPlaceCodeLock(BaseEntity parent, ulong ownerId, string code, Item item, out CodeLock placed)
        {
            placed = null;
            if (parent.GetSlot(BaseEntity.Slot.Lock) != null) return false;

            CodeLock codeLock = GameManager.server.CreateEntity(item != null ? LockPrefabOf(item.info) : CodeLockPrefab) as CodeLock;
            if (codeLock == null) return false;

            codeLock.OwnerID = ownerId;
            if (item != null) codeLock.skinID = item.skin;
            codeLock.SetParent(parent, parent.GetSlotAnchorName(BaseEntity.Slot.Lock));
            codeLock.Spawn();
            parent.SetSlot(BaseEntity.Slot.Lock, codeLock);

            codeLock.code = code;
            codeLock.hasCode = true;
            using (var flags = codeLock.StartSetFlags(BaseEntity.FlagsUpdateMode.SendNetworkUpdate))
                flags.Set(BaseEntity.Flags.Locked, true);
            codeLock.SendNetworkUpdate();

            placed = codeLock;
            return true;
        }

        private static bool IsCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 4) return false;
            for (int index = 0; index < code.Length; index++)
                if (code[index] < '0' || code[index] > '9') return false;
            return true;
        }

        private static string RandomCode()
        {
            return UnityEngine.Random.Range(0, 10000).ToString("0000", CultureInfo.InvariantCulture);
        }

        #endregion

        #region Auto close

        // Only runs when a player opens a door by hand.
        private void OnDoorOpened(Door door, BasePlayer player)
        {
            if (!_ready || !_config.AutoClose.Enabled || door == null || door.OwnerID == 0UL) return;

            PlayerSettings settings = Read(door.OwnerID);
            if (!_config.AutoClose.Force && (!settings.AutoClose || !HasUse(door.OwnerID))) return;
            Locks.ScheduleClose(door, CloseSecondsFor(settings));
        }

        private void OnDoorClosed(Door door, BasePlayer player)
        {
            if (_ready && door != null) Locks.CancelClose(door);
        }

        #endregion

        #region Team and clan access

        // Asked each time a player tries to open or close a locked entity. Null leaves the lock as it is.
        private object CanUseLockedEntity(BasePlayer player, BaseLock baseLock)
        {
            if (!_ready || !_config.Sharing.Locks || player == null || baseLock == null) return null;

            return Entitled(LockOwner(baseLock), player.userID, baseLock) ? (object)true : null;
        }

        private static ulong LockOwner(BaseLock baseLock)
        {
            ulong ownerId = baseLock.OwnerID;
            if (ownerId == 0UL)
            {
                BaseEntity parent = baseLock.GetParentEntity();
                if (parent != null) ownerId = parent.OwnerID;
            }
            return ownerId;
        }

        // The cheap checks first: the owner's choice, then the team or clan, then the permission.
        private bool Allied(ulong ownerId, ulong userId)
        {
            if (ownerId == 0UL || ownerId == userId) return false;
            if (!Read(ownerId).ShareLocks) return false;
            if (!Locks.AreAllies(userId, ownerId, _config.Sharing.Teams, _config.Sharing.Clans)) return false;
            return HasUse(ownerId);
        }

        private bool Entitled(ulong ownerId, ulong userId, BaseLock baseLock)
        {
            if (!Allied(ownerId, userId)) return false;
            // Raid bases are opened with explosives and nothing else. RaidBases answers this hook; the lock's
            // owner is normally 0 there, so this only matters if a raid base is ever given an owner.
            return Interface.CallHook("IsRaidBaseEntity", baseLock) == null;
        }

        // The game client decides whether to show the code keypad from the lock's own lists, before the server is asked,
        // so the hook above cannot remove the prompt. The owner's team and clan are put on every code lock's guest list
        // (which opens the lock but does not let them change the code) as soon as it has a code, wherever they are standing,
        // and are taken off again when they stop being allies.
        private readonly HashSet<CodeLock> _codeLocks = new HashSet<CodeLock>();
        // The allies of each owner, worked out once per pass however many locks that owner has.
        private readonly Dictionary<ulong, List<ulong>> _allies = new Dictionary<ulong, List<ulong>>();

        private void OnEntitySpawned(CodeLock codeLock)
        {
            if (codeLock == null) return;
            _codeLocks.Add(codeLock);
            QueueLock(codeLock);
        }

        private void OnEntityKill(CodeLock codeLock)
        {
            if (codeLock == null) return;
            _codeLocks.Remove(codeLock);
            ForgetHeliLock(codeLock);
            if (codeLock.net != null && _data != null && _data.Guests.Remove(codeLock.net.ID.Value)) _dirty = true;
        }

        // Setting or changing a code empties the lock's lists, so the allies are put back a moment later.
        private void CanChangeCode(BasePlayer player, CodeLock codeLock, string code, bool isGuestCode)
        {
            QueueLock(codeLock);
        }

        private void GrantGuests()
        {
            if (!_ready || !_config.Sharing.Locks || !_config.Sharing.CodeGuests) return;
            _passCache.Clear();
            BuildClanMap();
            _allies.Clear();
            // Destroyed locks that never raised a kill hook are dropped here.
            _codeLocks.RemoveWhere(codeLock => codeLock == null || codeLock.IsDestroyed);
            foreach (CodeLock codeLock in _codeLocks) GrantGuests(codeLock);
            _allies.Clear();
            if (_dirty) { _dirty = false; Save(); }
        }

        private void GrantGuests(CodeLock codeLock)
        {
            if (codeLock == null || codeLock.IsDestroyed || codeLock.net == null || !codeLock.hasCode) return;
            ulong owner = LockOwner(codeLock);
            if (owner == 0UL) return;
            List<ulong> allies;
            if (!_allies.TryGetValue(owner, out allies)) _allies[owner] = allies = AlliesOf(owner);

            HashSet<ulong> record = null;
            bool changed = false;
            foreach (ulong userId in allies)
            {
                if (codeLock.guestPlayers.Contains(userId) || codeLock.whitelistPlayers.Contains(userId)) continue;
                if (!changed && Interface.CallHook("IsRaidBaseEntity", codeLock) != null) return;
                codeLock.guestPlayers.Add(userId);
                ulong id = codeLock.net.ID.Value;
                if (record == null && !_data.Guests.TryGetValue(id, out record)) _data.Guests[id] = record = new HashSet<ulong>();
                record.Add(userId);
                changed = true;
            }
            if (!changed) return;
            codeLock.SendNetworkUpdate();
            _dirty = true;
        }

        // Everyone the owner shares locks with: their team, and clan members who are online or sleeping on the server.
        private List<ulong> AlliesOf(ulong owner)
        {
            var result = new List<ulong>();
            if (!SharesLocks(owner)) return result;
            var candidates = new HashSet<ulong>();
            RelationshipManager.PlayerTeam team = _config.Sharing.Teams ? TeamOf(owner) : null;
            if (team != null)
                foreach (ulong member in team.members) candidates.Add(member);
            long clan = _config.Sharing.Clans ? ClanOf(owner) : 0L;
            List<ulong> members;
            if (clan != 0L && _clans.TryGetValue(clan, out members))
                foreach (ulong member in members) candidates.Add(member);
            foreach (ulong member in candidates)
                if (Allied(owner, member)) result.Add(member);
            return result;
        }

        // Takes off anyone this plugin added who is no longer an ally (or when the feature is switched off), and forgets locks that are gone.
        private void SweepGuests()
        {
            if (_data.Guests.Count == 0) return;
            bool all = !_config.Sharing.Locks || !_config.Sharing.CodeGuests;
            List<ulong> gone = new List<ulong>();
            // A base has many locks with the same owner and allies, so each pair is asked about once per sweep.
            var verdicts = new Dictionary<PairKey, bool>();
            foreach (KeyValuePair<ulong, HashSet<ulong>> pair in _data.Guests)
            {
                CodeLock codeLock = BaseNetworkable.serverEntities.Find(new NetworkableId(pair.Key)) as CodeLock;
                if (codeLock == null || codeLock.IsDestroyed) { gone.Add(pair.Key); continue; }

                SweepGuests(codeLock, pair.Value, all, verdicts);
                if (pair.Value.Count == 0) gone.Add(pair.Key);
            }
            foreach (ulong id in gone) _data.Guests.Remove(id);
            if (gone.Count != 0 || all) _dirty = true;
        }

        private void SweepGuests(CodeLock codeLock, HashSet<ulong> record, bool all, Dictionary<PairKey, bool> verdicts)
        {
            ulong owner = LockOwner(codeLock);
            List<ulong> drop = null;
            foreach (ulong user in record)
            {
                bool allied = false;
                if (!all && codeLock.guestPlayers.Contains(user))
                {
                    var key = new PairKey(owner, user);
                    if (!verdicts.TryGetValue(key, out allied)) verdicts[key] = allied = Allied(owner, user);
                }
                if (!allied)
                {
                    if (drop == null) drop = new List<ulong>();
                    drop.Add(user);
                }
            }
            if (drop == null) return;
            foreach (ulong user in drop)
            {
                codeLock.guestPlayers.Remove(user);
                record.Remove(user);
            }
            codeLock.SendNetworkUpdate();
            _dirty = true;
        }

        // An auto turret has its own authorised list, which this plugin does not edit. Instead the turret is told to leave
        // the owner's allies alone. Answers are kept for a few seconds, because a turret asks about the same player again and again.
        private struct PairKey : IEquatable<PairKey>
        {
            public readonly ulong Owner;
            public readonly ulong Player;
            public PairKey(ulong owner, ulong player) { Owner = owner; Player = player; }
            public bool Equals(PairKey other) { return Owner == other.Owner && Player == other.Player; }
            public override bool Equals(object other) { return other is PairKey && Equals((PairKey)other); }
            public override int GetHashCode() { return unchecked((int)(Owner * 397UL) ^ (int)Player ^ (int)(Player >> 32)); }
        }

        private struct Verdict
        {
            public bool Hold;
            public float Until;
        }

        private readonly Dictionary<PairKey, Verdict> _turretVerdicts = new Dictionary<PairKey, Verdict>();

        private object OnTurretTarget(AutoTurret turret, BaseCombatEntity target)
        {
            if (!_ready || !_config.Sharing.Turrets || turret == null) return null;
            BasePlayer player = target as BasePlayer;
            if (player == null || player.IsNpc) return null;
            ulong ownerId = turret.OwnerID;
            if (ownerId == 0UL || ownerId == player.userID) return null;

            float now = Time.realtimeSinceStartup;
            var key = new PairKey(ownerId, player.userID);
            Verdict verdict;
            if (!_turretVerdicts.TryGetValue(key, out verdict) || verdict.Until < now)
            {
                verdict.Hold = SharesCupboards(ownerId) &&
                               Locks.AreAllies(player.userID, ownerId, _config.Sharing.Teams, _config.Sharing.Clans);
                verdict.Until = now + 5f;
                if (_turretVerdicts.Count >= 4096) _turretVerdicts.Clear();
                _turretVerdicts[key] = verdict;
            }
            return verdict.Hold ? (object)false : null;
        }

        private void OnEntitySpawned(BuildingPrivlidge cupboard)
        {
            if (cupboard == null) return;
            _cupboards.Add(cupboard);
            QueueCupboard(cupboard);
        }

        private void OnEntityKill(BuildingPrivlidge cupboard)
        {
            if (cupboard == null) return;
            _cupboards.Remove(cupboard);
            if (cupboard.net != null && _data.Granted.Remove(cupboard.net.ID.Value)) _dirty = true;
        }

        private void OnCupboardAuthorize(BuildingPrivlidge cupboard, BasePlayer player)
        {
            QueueCupboard(cupboard);
        }

        // Team changes redo only what the people involved own. The members are read here, while the one leaving is still listed.
        private void OnTeamAcceptInvite(RelationshipManager.PlayerTeam team, BasePlayer player)
        {
            if (team != null) QueueOwners(team.members);
            if (player != null) QueueOwner(player.userID);
        }

        private void OnTeamLeave(RelationshipManager.PlayerTeam team, BasePlayer player)
        {
            if (team != null) QueueOwners(team.members);
            if (player != null) QueueOwner(player.userID);
        }

        private void OnTeamKick(RelationshipManager.PlayerTeam team, BasePlayer leader, ulong target)
        {
            if (team != null) QueueOwners(team.members);
            QueueOwner(target);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (player != null) QueueRelatives(player);
        }

        private static long ClanOf(ulong userId)
        {
            BasePlayer player = BasePlayer.FindByID(userId) ?? BasePlayer.FindSleeping(userId);
            return player != null ? player.clanId : 0L;
        }

        private static RelationshipManager.PlayerTeam TeamOf(ulong userId)
        {
            return RelationshipManager.TeamsEnabled() ? RelationshipManager.ServerInstance.FindPlayersTeam(userId) : null;
        }

        // Brings every cupboard in line: allies are added, and anyone this plugin added who is no longer an ally is removed.
        private void ReconcileAll()
        {
            if (!_ready) return;
            _passCache.Clear();
            SweepGuests();
            GrantGuests();
            _passCache.Clear();

            if (!_config.Sharing.Cupboards)
            {
                if (_data.Granted.Count != 0) RevokeEverything();
                return;
            }

            BuildClanMap();
            List<BuildingPrivlidge> dead = null;
            foreach (BuildingPrivlidge cupboard in _cupboards)
            {
                if (cupboard == null || cupboard.IsDestroyed || cupboard.net == null)
                {
                    if (dead == null) dead = new List<BuildingPrivlidge>();
                    dead.Add(cupboard);
                    continue;
                }
                Reconcile(cupboard);
            }
            if (dead != null)
                foreach (BuildingPrivlidge gone in dead) _cupboards.Remove(gone);

            if (_dirty) { _dirty = false; Save(); }
        }

        private void BuildClanMap()
        {
            _clans.Clear();
            if (!_config.Sharing.Clans) return;
            AddToClanMap(BasePlayer.activePlayerList);
            AddToClanMap(BasePlayer.sleepingPlayerList);
        }

        private void AddToClanMap(IEnumerable<BasePlayer> players)
        {
            foreach (BasePlayer player in players)
            {
                if (player == null || player.clanId == 0L) continue;
                List<ulong> members;
                if (!_clans.TryGetValue(player.clanId, out members)) _clans[player.clanId] = members = new List<ulong>();
                members.Add(player.userID);
            }
        }

        private void Reconcile(BuildingPrivlidge cupboard)
        {
            ulong id = cupboard.net.ID.Value;
            ulong owner = cupboard.OwnerID;

            _desired.Clear();
            if (SharesCupboards(owner))
            {
                if (_config.Sharing.Teams)
                {
                    RelationshipManager.PlayerTeam team = TeamOf(owner);
                    if (team != null)
                        foreach (ulong member in team.members) _desired.Add(member);
                }
                if (_config.Sharing.Clans)
                {
                    long clan = ClanOf(owner);
                    List<ulong> members;
                    if (clan != 0L && _clans.TryGetValue(clan, out members))
                        foreach (ulong member in members) _desired.Add(member);
                }
                _desired.Remove(owner);
            }

            HashSet<ulong> granted;
            _data.Granted.TryGetValue(id, out granted);

            if (granted != null && granted.Count != 0)
            {
                List<ulong> remove = null;
                foreach (ulong user in granted)
                {
                    // Gone from the list already (the owner removed them by hand), or no longer an ally.
                    if (!_desired.Contains(user) || !cupboard.authorizedPlayers.Contains(user))
                    {
                        if (remove == null) remove = new List<ulong>();
                        remove.Add(user);
                    }
                }
                if (remove != null)
                {
                    foreach (ulong user in remove)
                    {
                        if (!_desired.Contains(user) && cupboard.authorizedPlayers.Contains(user)) Revoke(cupboard, user);
                        granted.Remove(user);
                    }
                    _dirty = true;
                    if (granted.Count == 0) _data.Granted.Remove(id);
                }
            }

            foreach (ulong user in _desired)
            {
                if (cupboard.authorizedPlayers.Contains(user)) continue;
                if (cupboard.AtMaxAuthCapacity()) break;
                Grant(cupboard, user);
                if (!cupboard.authorizedPlayers.Contains(user)) continue;

                HashSet<ulong> record;
                if (!_data.Granted.TryGetValue(id, out record)) _data.Granted[id] = record = new HashSet<ulong>();
                record.Add(user);
                _dirty = true;
            }
        }

        // An online player goes through the game's own method so their client updates at once.
        private static void Grant(BuildingPrivlidge cupboard, ulong userId)
        {
            BasePlayer online = BasePlayer.FindByID(userId);
            if (online != null) cupboard.AddPlayer(online, userId, true);
            else cupboard.authorizedPlayers.Add(userId);
            cupboard.SendNetworkUpdate();
        }

        private static void Revoke(BuildingPrivlidge cupboard, ulong userId)
        {
            BasePlayer online = BasePlayer.FindByID(userId);
            if (online != null) cupboard.RemovePlayer(online, userId);
            else cupboard.authorizedPlayers.Remove(userId);
            cupboard.SendNetworkUpdate();
        }

        private void RevokeEverything()
        {
            foreach (BuildingPrivlidge cupboard in _cupboards)
            {
                if (cupboard == null || cupboard.IsDestroyed || cupboard.net == null) continue;
                HashSet<ulong> granted;
                if (!_data.Granted.TryGetValue(cupboard.net.ID.Value, out granted)) continue;
                foreach (ulong user in granted)
                    if (cupboard.authorizedPlayers.Contains(user)) Revoke(cupboard, user);
            }
            _data.Granted.Clear();
            _dirty = false;
            Save();
        }

        #endregion

        #region Helicopter locks

        // Helicopters have no lock slot, so a real code lock is attached to the body and the plugin keeps people without
        // access out of the seats, the fuel and the storage. The lock is saved by the game with the helicopter, and a copy
        // of its code and access list is kept in the plugin's data so it can be put back if it is ever missing.
        private const string CodeLockPrefab = "assets/prefabs/locks/keypad/lock.code.prefab";
        private const float HeliReach = 5f;
        private readonly HashSet<ulong> _lockHolders = new HashSet<ulong>();
        private bool _newSave;

        private void OnNewSave(string filename)
        {
            _newSave = true;
        }

        private void OnServerSave()
        {
            if (!_ready || _data.HeliLocks.Count == 0) return;
            CaptureHeliLocks();
            Save();
        }

        private void OnActiveItemChanged(BasePlayer player, Item oldItem, Item newItem)
        {
            if (_ready) TrackLockHolder(player, newItem);
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            if (player != null) TrackLockHolder(player, null);
        }

        private void TrackLockHolder(BasePlayer player, Item item)
        {
            if (player == null || player.IsNpc) return;
            bool holding = _config.Helicopters.Enabled && IsCodeLock(item);
            if (holding) _lockHolders.Add(player.userID);
            else _lockHolders.Remove(player.userID);
            if (_lockHolders.Count != 0) Subscribe(nameof(OnPlayerInput));
            else Unsubscribe(nameof(OnPlayerInput));
        }

        // Clicking a helicopter with a code lock in hand fits it.
        private void OnPlayerInput(BasePlayer player, InputState input)
        {
            if (!_ready || player == null || input == null || !input.WasJustPressed(BUTTON.FIRE_PRIMARY)) return;
            if (!_lockHolders.Contains(player.userID)) return;
            PlayerHelicopter heli = LookedAtHelicopter(player);
            if (heli != null && LockOf(heli) == null) FitHeliLock(player, heli);
        }

        private static PlayerHelicopter HeliOf(BaseEntity entity)
        {
            for (int depth = 0; entity != null && depth < 4; depth++, entity = entity.GetParentEntity())
                if (entity is PlayerHelicopter heli) return heli;
            return null;
        }

        private static PlayerHelicopter LookedAtHelicopter(BasePlayer player)
        {
            RaycastHit hit;
            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, HeliReach, -5, QueryTriggerInteraction.Ignore)) return null;
            return HeliOf(hit.GetEntity());
        }

        private static CodeLock LockOf(PlayerHelicopter heli)
        {
            if (heli == null || heli.children == null) return null;
            foreach (BaseEntity child in heli.children)
                if (child is CodeLock codeLock && !codeLock.IsDestroyed) return codeLock;
            return null;
        }

        private bool FitHeliLock(BasePlayer player, PlayerHelicopter heli)
        {
            if (!_config.Helicopters.Enabled || _codeLock == null || heli.net == null || !HasUse(player.userID)) return false;
            if (LockOf(heli) != null) { Reply(player, "Heli.HasLock"); return false; }
            if (heli.OwnerID != 0UL && heli.OwnerID != player.userID && !Allied(heli.OwnerID, player.userID)) { Reply(player, "Heli.NotYours"); return false; }
            foreach (BasePlayer other in BasePlayer.activePlayerList)
                if (other != player && other.isMounted && HeliOf(other.GetMounted()) == heli) { Reply(player, "Heli.Occupied"); return false; }
            Item item = FindCodeLock(player);
            if (item == null) { Reply(player, "Lock.NoItem"); return false; }

            PlayerSettings settings = Read(player.userID);
            var record = new HeliLockRecord { Owner = player.userID, Prefab = LockPrefabOf(item.info), Skin = item.skin, Code = IsCode(settings.Code) ? settings.Code : RandomCode() };
            record.Allowed.Add(player.userID);
            if (CreateHeliLock(heli, record) == null) return false;

            item.UseItem(1);
            Save();
            Reply(player, "Heli.Fitted", record.Code);
            return true;
        }

        private CodeLock CreateHeliLock(PlayerHelicopter heli, HeliLockRecord record)
        {
            CodeLock codeLock = GameManager.server.CreateEntity(string.IsNullOrEmpty(record.Prefab) ? CodeLockPrefab : record.Prefab) as CodeLock;
            if (codeLock == null) return null;

            codeLock.SetParent(heli);
            codeLock.transform.localPosition = HeliLockPosition(heli);
            codeLock.transform.localRotation = HeliLockRotation(heli);
            codeLock.OwnerID = record.Owner;
            codeLock.skinID = record.Skin;
            codeLock.code = record.Code;
            codeLock.hasCode = record.Code.Length != 0;
            codeLock.guestCode = record.GuestCode;
            codeLock.hasGuestCode = record.GuestCode.Length != 0;
            codeLock.whitelistPlayers.AddRange(record.Allowed);
            codeLock.guestPlayers.AddRange(record.Guests);
            codeLock.Spawn();
            using (var flags = codeLock.StartSetFlags(BaseEntity.FlagsUpdateMode.SendNetworkUpdate))
                flags.Set(BaseEntity.Flags.Locked, record.Locked && codeLock.hasCode);
            DisableColliders(codeLock);

            record.LockId = codeLock.net.ID.Value;
            _data.HeliLocks[heli.net.ID.Value] = record;
            return codeLock;
        }

        // A solid collider parented to a helicopter would become part of its body and upset how it flies.
        private static void DisableColliders(CodeLock codeLock)
        {
            foreach (Collider collider in codeLock.GetComponentsInChildren<Collider>())
                collider.enabled = false;
        }

        private Vector3 HeliLockPosition(PlayerHelicopter heli)
        {
            float[] position;
            if (_config.Helicopters.Positions.TryGetValue(heli.ShortPrefabName, out position) && position != null && position.Length == 3)
                return new Vector3(position[0], position[1], position[2]);
            return new Vector3(0f, 1f, 0f);
        }

        private Quaternion HeliLockRotation(PlayerHelicopter heli)
        {
            float turn;
            _config.Helicopters.Turns.TryGetValue(heli.ShortPrefabName, out turn);
            return Quaternion.Euler(0f, turn, 0f);
        }

        // A lock that is not where the settings put it is fitted again with the same owner, code and access list, which
        // is the one way every player's game is sure to show it in its new place.
        private void RefitIfMoved(PlayerHelicopter heli, CodeLock codeLock, HeliLockRecord record)
        {
            if ((codeLock.transform.localPosition - HeliLockPosition(heli)).sqrMagnitude < 0.0001f &&
                Quaternion.Angle(codeLock.transform.localRotation, HeliLockRotation(heli)) < 1f) return;

            record.LockId = codeLock.net.ID.Value;
            CaptureHeliLocks();
            codeLock.Kill();
            CodeLock moved = CreateHeliLock(heli, record);
            if (moved != null) _codeLocks.Add(moved);
        }

        // Runs once at start: forgets helicopters that are gone, and puts back any lock that did not come back with its helicopter.
        private void RestoreHeliLocks()
        {
            if (_data.HeliLocks.Count == 0) return;
            int kept = 0, restored = 0;
            foreach (ulong id in new List<ulong>(_data.HeliLocks.Keys))
            {
                PlayerHelicopter heli = BaseNetworkable.serverEntities.Find(new NetworkableId(id)) as PlayerHelicopter;
                if (heli == null || heli.IsDestroyed) { _data.HeliLocks.Remove(id); continue; }

                HeliLockRecord record = _data.HeliLocks[id];
                CodeLock codeLock = LockOf(heli);
                if (codeLock != null)
                {
                    record.LockId = codeLock.net.ID.Value;
                    DisableColliders(codeLock);
                    RefitIfMoved(heli, codeLock, record);
                    kept++;
                }
                else
                {
                    if (record.Allowed == null) record.Allowed = new List<ulong>();
                    if (record.Guests == null) record.Guests = new List<ulong>();
                    record.Code = record.Code ?? string.Empty;
                    record.GuestCode = record.GuestCode ?? string.Empty;
                    codeLock = CreateHeliLock(heli, record);
                    if (codeLock == null) continue;
                    _codeLocks.Add(codeLock);
                    restored++;
                }
            }
            Save();
            LogInformation("Data", "Helicopter locks: " + kept + " kept with their helicopter, " + restored + " put back from saved data.");
        }

        // Players can change the code at the lock itself, so the saved copy is refreshed when the server saves.
        private void CaptureHeliLocks()
        {
            foreach (KeyValuePair<ulong, HeliLockRecord> pair in _data.HeliLocks)
            {
                CodeLock codeLock = BaseNetworkable.serverEntities.Find(new NetworkableId(pair.Value.LockId)) as CodeLock;
                if (codeLock == null || codeLock.IsDestroyed) continue;
                HeliLockRecord record = pair.Value;
                record.Prefab = codeLock.PrefabName;
                record.Skin = codeLock.skinID;
                record.Code = codeLock.hasCode ? codeLock.code : string.Empty;
                record.GuestCode = codeLock.hasGuestCode ? codeLock.guestCode : string.Empty;
                record.Locked = codeLock.IsLocked();
                record.Allowed = new List<ulong>(codeLock.whitelistPlayers);
                record.Guests = new List<ulong>(codeLock.guestPlayers);
                // Team and clan guests are added again by the plugin, so they are not part of the saved copy.
                HashSet<ulong> granted;
                if (_data.Guests.TryGetValue(record.LockId, out granted)) record.Guests.RemoveAll(granted.Contains);
            }
        }

        private void ForgetHeliLock(CodeLock codeLock)
        {
            if (codeLock.net == null || _data == null || _data.HeliLocks.Count == 0) return;
            ulong lockId = codeLock.net.ID.Value;
            foreach (KeyValuePair<ulong, HeliLockRecord> pair in _data.HeliLocks)
            {
                if (pair.Value.LockId != lockId) continue;
                _data.HeliLocks.Remove(pair.Key);
                Save();
                return;
            }
        }

        private bool MayUseHelicopter(BasePlayer player, PlayerHelicopter heli)
        {
            CodeLock codeLock = LockOf(heli);
            if (codeLock == null || !codeLock.IsLocked()) return true;
            if (codeLock.whitelistPlayers.Contains(player.userID) || codeLock.guestPlayers.Contains(player.userID)) return true;
            return _config.Sharing.Locks && Entitled(codeLock.OwnerID, player.userID, codeLock);
        }

        private object RefuseIfLocked(BasePlayer player, BaseEntity entity)
        {
            if (!_ready || !_config.Helicopters.Enabled || player == null || player.IsNpc) return null;
            PlayerHelicopter heli = HeliOf(entity);
            if (heli == null || MayUseHelicopter(player, heli)) return null;
            Reply(player, "Heli.Locked");
            return false;
        }

        private object CanMountEntity(BasePlayer player, BaseMountable mountable)
        {
            return RefuseIfLocked(player, mountable);
        }

        private object CanLootEntity(BasePlayer player, StorageContainer container)
        {
            return RefuseIfLocked(player, container);
        }

        private object OnVehiclePush(BaseVehicle vehicle, BasePlayer player)
        {
            return RefuseIfLocked(player, vehicle);
        }

        // Only the person who fitted it can take a helicopter's lock off.
        private object CanPickupLock(BasePlayer player, BaseLock baseLock)
        {
            if (!_ready || player == null || baseLock == null || HeliOf(baseLock.GetParentEntity()) == null) return null;
            return baseLock.OwnerID == player.userID ? null : (object)false;
        }

        [RogueCommand("helilock", Description = "Fits a code lock to the helicopter you are looking at, or takes yours off.",
            Usage = "/helilock", Category = "Locker", CooldownSeconds = 1, AllowConsole = false)]
        private RogueCommandResult HeliLockCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready || !_config.Helicopters.Enabled || !HasUse(player.userID)) return RogueCommandResult.Fail(Message("Error.NotReady", player));
            PlayerHelicopter heli = LookedAtHelicopter(player);
            if (heli == null) return RogueCommandResult.Fail(_config.Prefix + Message("Heli.LookAt", player));

            if (args != null && (args.Length == 4 || args.Length == 5) && args[0].Equals("move", StringComparison.OrdinalIgnoreCase))
                return MoveHeliLock(player, heli, args);

            CodeLock codeLock = LockOf(heli);
            if (codeLock == null) FitHeliLock(player, heli);
            else if (codeLock.OwnerID != player.userID) Reply(player, "Heli.NotYours");
            else
            {
                // Read before the lock is destroyed, so the player gets back the version that was fitted.
                ItemDefinition fitted = ItemOfLock(codeLock);
                ulong skin = codeLock.skinID;
                codeLock.Kill();
                Item item = fitted != null ? ItemManager.Create(fitted, 1, skin) : null;
                if (item != null) player.GiveItem(item);
                Reply(player, "Heli.Removed");
            }
            return RogueCommandResult.Ok(string.Empty);
        }

        // Admins can place the lock by eye: /helilock move sideways up forward [turn], while looking at that kind of helicopter.
        private RogueCommandResult MoveHeliLock(BasePlayer player, PlayerHelicopter heli, string[] args)
        {
            if (!player.IsAdmin) return RogueCommandResult.Fail("Admins only.");
            var position = new float[3];
            for (int index = 0; index < 3; index++)
                if (!float.TryParse(args[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out position[index]) || Mathf.Abs(position[index]) > 10f)
                    return RogueCommandResult.Fail("Use /helilock move sideways up forward [turn], for example /helilock move -0.3 0.9 0.2 0.");

            float turn = 0f;
            if (args.Length == 5 && !float.TryParse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out turn))
                return RogueCommandResult.Fail("The turn is a number of degrees, for example 0, 90 or 180.");

            _config.Helicopters.Positions[heli.ShortPrefabName] = position;
            if (args.Length == 5) _config.Helicopters.Turns[heli.ShortPrefabName] = turn % 360f;
            SaveConfig();

            // Put this helicopter's lock back at the new spot so the change can be seen at once.
            CodeLock codeLock = LockOf(heli);
            HeliLockRecord record;
            if (codeLock != null && _data.HeliLocks.TryGetValue(heli.net.ID.Value, out record))
            {
                RefitIfMoved(heli, codeLock, record);
                Save();
            }
            return RogueCommandResult.Ok(_config.Prefix + "Lock position for " + heli.ShortPrefabName + " saved.");
        }

        #endregion

        #region Settings panel

        // Blurred backdrop with the settings in the middle, in the /info menu's style. It is
        // built when opened, and only the settings are redrawn after a change.
        private void OpenMenu(BasePlayer player)
        {
            if (player == null || !player.IsConnected || !_ready) return;

            var ui = new CuiElementContainer();
            ui.Add(new CuiElement
            {
                Name = UiRoot,
                Parent = "Overlay",
                DestroyUi = UiRoot,
                Components =
                {
                    new CuiImageComponent { Color = ColourDimming, Material = BlurMaterial },
                    new CuiNeedsCursorComponent(),
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                }
            });
            CuiHelper.AddUi(player, ui);
            DrawSettings(player);
        }

        private void DrawSettings(BasePlayer player)
        {
            PlayerSettings settings = Read(player.userID);

            bool lockOn = _config.AutoLock.Enabled;
            bool closeOn = _config.AutoClose.Enabled;
            bool shareOn = _config.Sharing.Locks || _config.Sharing.Cupboards;

            bool forced = _config.AutoClose.Force;
            int rows = (lockOn ? 2 : 0) + (closeOn ? (forced ? 1 : 2) : 0) + (_config.Sharing.Locks ? 1 : 0) + (_config.Sharing.Cupboards ? 1 : 0);
            float height = 48f + rows * RowHeight + 34f;

            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel
            {
                Image = { Color = ColourPanel },
                RectTransform = { AnchorMin = "0.5 0.5", AnchorMax = "0.5 0.5",
                    OffsetMin = Num(-PanelWidth / 2f) + " " + Num(-height / 2f), OffsetMax = Num(PanelWidth / 2f) + " " + Num(height / 2f) }
            }, UiRoot, UiMenu, UiMenu);
            Label(ui, Message("Menu.Title", player), 14f, 0f, PanelWidth - 60f, 40f, 15, ColourText, TextAnchor.MiddleLeft);
            Button(ui, PanelWidth - 42f, 6f, 28f, "×",
                UiActionCallback(player, "close", () => CuiHelper.DestroyUi(player, UiRoot)), ColourButton, ColourText);

            float y = 48f;
            if (lockOn)
            {
                Toggle(ui, player, "lock", y, Message("Menu.AutoLock", player), settings.AutoLock, () => { Edit(player.userID).AutoLock = !Read(player.userID).AutoLock; });
                y += RowHeight;
                Row(ui, y, Message("Menu.Code", player));
                string codeCallback = UiCallback(player, "code", arg => SetCode(player, UiCallbackArgument(arg, 0)));
                Box(ui, PanelWidth - 260f, y + 4f, 108f, ColourCell, UiMenu + ".code");
                ui.Add(new CuiElement
                {
                    Parent = UiMenu + ".code",
                    Components =
                    {
                        new CuiInputFieldComponent { Text = settings.Code ?? string.Empty, Command = codeCallback, CharsLimit = 4, FontSize = 13, Color = ColourText, Align = TextAnchor.MiddleCenter, NeedsKeyboard = true },
                        new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                    }
                });
                Button(ui, PanelWidth - 142f, y + 4f, 128f, Message("Menu.Random", player),
                    UiActionCallback(player, "code.random", () => SetCode(player, string.Empty)), ColourButton, ColourText);
                y += RowHeight;
            }

            if (closeOn)
            {
                if (!forced) Toggle(ui, player, "close", y, Message("Menu.AutoClose", player), settings.AutoClose, () => { Edit(player.userID).AutoClose = !Read(player.userID).AutoClose; });
                if (!forced) y += RowHeight;
                Row(ui, y, Message("Menu.Delay", player));
                float seconds = CloseSecondsFor(settings);
                float[] steps = { -5f, -1f, 1f, 5f };
                float[] places = { PanelWidth - 290f, PanelWidth - 244f, PanelWidth - 106f, PanelWidth - 60f };
                for (int index = 0; index < steps.Length; index++)
                {
                    float step = steps[index];
                    Button(ui, places[index], y + 4f, 42f, (step > 0f ? "+" : "") + step.ToString("0", CultureInfo.InvariantCulture),
                        UiActionCallback(player, "delay." + index, () => ChangeDelay(player, step)), ColourButton, ColourText);
                }
                Label(ui, seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s", PanelWidth - 198f, y + 4f, 88f, 28f, 13, ColourText, TextAnchor.MiddleCenter);
                y += RowHeight;
            }

            if (_config.Sharing.Locks)
            {
                Toggle(ui, player, "shareLocks", y, Message("Menu.ShareLocks", player), settings.ShareLocks, () => { Edit(player.userID).ShareLocks = !Read(player.userID).ShareLocks; });
                y += RowHeight;
            }
            if (_config.Sharing.Cupboards)
            {
                Toggle(ui, player, "shareCupboards", y, Message("Menu.ShareCupboards", player), settings.ShareCupboards,
                    () => { Edit(player.userID).ShareCupboards = !Read(player.userID).ShareCupboards; QueueOwner(player.userID); });
                y += RowHeight;
            }

            if (shareOn)
                Label(ui, Message("Menu.Note", player), 14f, y + 4f, PanelWidth - 28f, 24f, 11, ColourMuted, TextAnchor.MiddleLeft);
            CuiHelper.AddUi(player, ui);
        }

        private void Row(CuiElementContainer ui, float y, string text)
        {
            Label(ui, text, 14f, y, PanelWidth - 310f, 36f, 13, ColourText, TextAnchor.MiddleLeft);
        }

        // One on/off row. The button changes the setting, saves it and redraws the settings.
        private void Toggle(CuiElementContainer ui, BasePlayer player, string key, float y, string text, bool on, Action change)
        {
            Row(ui, y, text);
            Button(ui, PanelWidth - 142f, y + 4f, 128f, Message(on ? "Menu.On" : "Menu.Off", player),
                UiActionCallback(player, key, () =>
                {
                    if (!HasUse(player.userID)) return;
                    change();
                    Save();
                    DrawSettings(player);
                }), on ? ColourActive : ColourButton, on ? ColourActiveText : ColourText);
        }

        private void SetCode(BasePlayer player, string text)
        {
            string code = (text ?? string.Empty).Trim();
            if (code.Length != 0 && !IsCode(code))
            {
                Reply(player, "Code.Invalid");
                DrawSettings(player);
                return;
            }
            Edit(player.userID).Code = code;
            Save();
            DrawSettings(player);
        }

        private void ChangeDelay(BasePlayer player, float step)
        {
            PlayerSettings settings = Edit(player.userID);
            AutoCloseConfig close = _config.AutoClose;
            settings.CloseSeconds = Mathf.Clamp(CloseSecondsFor(settings) + step, close.MinimumSeconds, close.MaximumSeconds);
            Save();
            DrawSettings(player);
        }

        // Positions are measured in pixels from the panel's top left corner.
        private static CuiRectTransformComponent Px(float x, float y, float width, float height)
        {
            return new CuiRectTransformComponent { AnchorMin = "0 1", AnchorMax = "0 1", OffsetMin = Num(x) + " " + Num(-(y + height)), OffsetMax = Num(x + width) + " " + Num(-y) };
        }

        private static void Box(CuiElementContainer ui, float x, float y, float width, string color, string name)
        {
            ui.Add(new CuiElement { Name = name, Parent = UiMenu, Components = { new CuiImageComponent { Color = color }, Px(x, y, width, 28f) } });
        }

        private static void Label(CuiElementContainer ui, string text, float x, float y, float width, float height, int size, string color, TextAnchor align)
        {
            ui.Add(new CuiElement { Parent = UiMenu, Components = { new CuiTextComponent { Text = text, FontSize = size, Color = color, Align = align }, Px(x, y, width, height) } });
        }

        private static void Button(CuiElementContainer ui, float x, float y, float width, string text, string command, string color, string textColor)
        {
            CuiRectTransformComponent at = Px(x, y, width, 28f);
            ui.Add(new CuiButton
            {
                Button = { Command = command, Color = color },
                Text = { Text = text, FontSize = 12, Color = textColor, Align = TextAnchor.MiddleCenter },
                RectTransform = { AnchorMin = at.AnchorMin, AnchorMax = at.AnchorMax, OffsetMin = at.OffsetMin, OffsetMax = at.OffsetMax }
            }, UiMenu);
        }

        private static string Num(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        #endregion

        #region Commands

        [RogueCommand("locker", Description = "Opens your auto lock, auto close and sharing settings.",
            Usage = "/locker", Category = "Building", Permission = UsePermission, CooldownSeconds = 1.0, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult LockerCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready) return RogueCommandResult.Fail(Message("Error.NotReady", player));
            OpenMenu(player);
            return RogueCommandResult.Ok(string.Empty);
        }

        [RogueCommand("autolock", Description = "Turns auto lock on or off, or sets the code new locks get.",
            Usage = "/autolock [on|off|code 1234]", Category = "Building", Permission = UsePermission, CooldownSeconds = 1.0, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult AutoLockCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready || !_config.AutoLock.Enabled) return RogueCommandResult.Fail(Message("Error.NotReady", player));

            string choice = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            if (choice == "code")
            {
                string code = args.Length > 1 ? args[1] : string.Empty;
                if (code.Length != 0 && !IsCode(code)) return RogueCommandResult.Fail(Message("Code.Invalid", player));
                Edit(player.userID).Code = code;
                Save();
                return RogueCommandResult.Ok(_config.Prefix + Message(code.Length != 0 ? "Code.Set" : "Code.Random", player));
            }

            PlayerSettings settings = Edit(player.userID);
            bool on;
            if (!TryChoice(choice, settings.AutoLock, out on)) return RogueCommandResult.Fail(Message("Usage.Lock", player));
            settings.AutoLock = on;
            Save();
            return RogueCommandResult.Ok(_config.Prefix + Message(on ? "Lock.On" : "Lock.Off", player));
        }

        [RogueCommand("autoclose", Description = "Closes your doors again a few seconds after someone opens them.",
            Usage = "/autoclose [on|off|seconds]", Category = "Building", Permission = UsePermission, CooldownSeconds = 1.0, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult AutoCloseCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready || !_config.AutoClose.Enabled) return RogueCommandResult.Fail(Message("Error.NotReady", player));

            PlayerSettings settings = Edit(player.userID);
            string choice = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            float seconds;
            bool on;
            if (float.TryParse(choice, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
            {
                settings.CloseSeconds = Mathf.Clamp(seconds, _config.AutoClose.MinimumSeconds, _config.AutoClose.MaximumSeconds);
                settings.AutoClose = true;
            }
            else if (!_config.AutoClose.Force && TryChoice(choice, settings.AutoClose, out on)) settings.AutoClose = on;
            else return RogueCommandResult.Fail(Message("Usage.Close", player));

            Save();
            if (!settings.AutoClose) return RogueCommandResult.Ok(_config.Prefix + Message("Close.Off", player));
            return RogueCommandResult.Ok(_config.Prefix + string.Format(CultureInfo.InvariantCulture, Message("Close.On", player), CloseSecondsFor(settings)));
        }

        [RogueCommand("teamaccess", Aliases = new[] { "ta" }, Description = "Turns sharing your locks and cupboards with your team and clan on or off.",
            Usage = "/teamaccess [on|off]", Category = "Building", Permission = UsePermission, CooldownSeconds = 1.0, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult TeamAccessCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready) return RogueCommandResult.Fail(Message("Error.NotReady", player));

            PlayerSettings settings = Edit(player.userID);
            string choice = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            bool on;
            if (!TryChoice(choice, settings.ShareLocks && settings.ShareCupboards, out on)) return RogueCommandResult.Fail(Message("Usage.Share", player));

            settings.ShareLocks = on;
            settings.ShareCupboards = on;
            Save();
            QueueOwner(player.userID);
            return RogueCommandResult.Ok(_config.Prefix + Message(on ? "Share.On" : "Share.Off", player));
        }

        // Admin tool: says why the lock being looked at does or does not open for the admin through team or clan sharing.
        [RogueCommand("lockwhy", Description = "Admin: explains why the lock you are looking at does or does not open for you.",
            Usage = "/lockwhy", Category = "Administration", CooldownSeconds = 1.0, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult LockWhyCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!player.IsAdmin) return RogueCommandResult.Fail("Admins only.");
            if (!_ready) return RogueCommandResult.Fail(Message("Error.NotReady", player));

            RaycastHit hit;
            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 6f, LayerMask.GetMask("Construction", "Deployed")))
                return RogueCommandResult.Fail("Look at a locked door or box, within 6 metres.");
            BaseEntity entity = hit.GetEntity();
            BaseLock baseLock = entity as BaseLock ?? (entity != null ? entity.GetSlot(BaseEntity.Slot.Lock) as BaseLock : null);
            if (baseLock == null) return RogueCommandResult.Fail("That has no lock.");

            ulong ownerId = baseLock.OwnerID;
            string source = "the lock";
            if (ownerId == 0UL)
            {
                BaseEntity parent = baseLock.GetParentEntity();
                if (parent != null) { ownerId = parent.OwnerID; source = "the thing it is fitted to"; }
            }
            var text = new System.Text.StringBuilder();
            text.AppendLine(baseLock.ShortPrefabName + " on " + (baseLock.GetParentEntity() != null ? baseLock.GetParentEntity().ShortPrefabName : "nothing"));
            if (ownerId == 0UL) return RogueCommandResult.Ok(text + "Nobody is recorded as its owner, so team and clan sharing cannot apply. This is why it asks for the code.");

            BasePlayer owner = BasePlayer.FindAwakeOrSleeping(ownerId.ToString(CultureInfo.InvariantCulture));
            text.AppendLine("Owner (from " + source + "): " + (owner != null ? owner.displayName : "unknown") + " " + ownerId + (owner != null && owner.IsConnected ? ", online" : ", offline"));
            if (ownerId == player.userID) return RogueCommandResult.Ok(text + "You are the owner. Team and clan sharing is not used for your own lock; the lock lets you in by its own code list.");

            bool pluginOn = _config.Sharing.Locks;
            bool ownerShares = Read(ownerId).ShareLocks;
            bool team = Locks.AreAllies(player.userID, ownerId, true, false);
            long ownerClan = ClanOf(ownerId);
            bool clan = Locks.AreAllies(player.userID, ownerId, false, true);
            bool ownerUses = HasUse(ownerId);
            text.AppendLine("Sharing locks is on in the config: " + (pluginOn ? "yes" : "NO"));
            text.AppendLine("Owner shares locks (/teamaccess): " + (ownerShares ? "yes" : "NO"));
            text.AppendLine("Config shares with teams: " + (_config.Sharing.Teams ? "yes" : "NO") + ", you are on the owner's team: " + (team ? "yes" : "no"));
            text.AppendLine("Config shares with clans: " + (_config.Sharing.Clans ? "yes" : "NO") + ", your clan " + player.clanId + ", owner's clan " + ownerClan + ": " + (clan ? "same clan" : "not the same clan"));
            text.AppendLine("Owner has roguerustlocker.use: " + (ownerUses ? "yes" : "NO"));
            CodeLock asCode = baseLock as CodeLock;
            if (asCode != null)
                text.AppendLine("On the lock's own lists (stops the keypad prompt): " + (asCode.guestPlayers.Contains(player.userID) || asCode.whitelistPlayers.Contains(player.userID) ? "yes" : "no, it is added within a few seconds of the lock having a code") +
                    (_config.Sharing.CodeGuests ? string.Empty : "; the guest list setting is OFF"));
            bool allied = Locks.AreAllies(player.userID, ownerId, _config.Sharing.Teams, _config.Sharing.Clans);
            bool opens = pluginOn && ownerShares && allied && ownerUses && Interface.CallHook("IsRaidBaseEntity", baseLock) == null;
            text.Append(opens ? "Result: this lock should open for you without the code." : "Result: this lock will ask for the code, for the reason marked above.");
            return RogueCommandResult.Ok(text.ToString());
        }

        // "on", "off", or nothing to flip the current value.
        private static bool TryChoice(string choice, bool current, out bool result)
        {
            result = current;
            if (choice == "on") result = true;
            else if (choice == "off") result = false;
            else if (choice.Length == 0) result = !current;
            else return false;
            return true;
        }

        #endregion

        #region Messages

        private void Reply(BasePlayer player, string key, params object[] arguments)
        {
            if (player == null || !player.IsConnected) return;
            string text = Message(key, player);
            if (arguments != null && arguments.Length != 0) text = string.Format(CultureInfo.InvariantCulture, text, arguments);
            player.ChatMessage(_config.Prefix + text);
        }

        protected override IReadOnlyDictionary<string, string> DefaultMessages
        {
            get
            {
                return new Dictionary<string, string>
                {
                    ["Menu.Title"] = "Locker",
                    ["Menu.AutoLock"] = "Auto lock",
                    ["Menu.Code"] = "Lock code",
                    ["Menu.Random"] = "Random each time",
                    ["Menu.AutoClose"] = "Auto close doors",
                    ["Menu.Delay"] = "Close after",
                    ["Menu.ShareLocks"] = "Team can open my locks",
                    ["Menu.ShareCupboards"] = "Team can use my cupboards, and my turrets hold fire",
                    ["Menu.Note"] = "Team means your Rust team or clan. Anyone you authorise by hand stays authorised.",
                    ["Menu.On"] = "ON",
                    ["Menu.Off"] = "OFF",
                    ["Lock.On"] = "Auto lock is on. Doors and boxes you build get a code lock from your inventory.",
                    ["Lock.Off"] = "Auto lock is off.",
                    ["Lock.Placed"] = "A code lock was fitted. The code is {0}.",
                    ["Lock.NoItem"] = "Auto lock needs a code lock in your inventory.",
                    ["Code.Set"] = "New locks will use that code.",
                    ["Code.Random"] = "New locks will get a random code each time.",
                    ["Code.Invalid"] = "A code is four digits, for example 1234.",
                    ["Close.On"] = "Your doors close {0:0.#} seconds after they are opened.",
                    ["Close.Off"] = "Auto close is off.",
                    ["Share.On"] = "Your team and clan can open your locks and use your tool cupboards, and your turrets will not fire at them.",
                    ["Share.Off"] = "Sharing is off. Only people you authorise yourself have access.",
                    ["Usage.Lock"] = "Use /autolock on, /autolock off or /autolock code 1234.",
                    ["Usage.Close"] = "Use /autoclose on, /autoclose off or /autoclose 10.",
                    ["Usage.Share"] = "Use /teamaccess on or /teamaccess off.",
                    ["Error.NotReady"] = "Locker is not available right now.",
                    ["Heli.Fitted"] = "A code lock was fitted to the helicopter. The code is {0}.",
                    ["Heli.Removed"] = "The helicopter lock was taken off.",
                    ["Heli.Locked"] = "That helicopter is locked.",
                    ["Heli.HasLock"] = "That helicopter already has a lock.",
                    ["Heli.NotYours"] = "That helicopter or its lock belongs to someone else.",
                    ["Heli.Occupied"] = "You cannot lock a helicopter while someone else is in it.",
                    ["Heli.LookAt"] = "Look at a helicopter, within a few metres."
                };
            }
        }

        #endregion
    }
}
