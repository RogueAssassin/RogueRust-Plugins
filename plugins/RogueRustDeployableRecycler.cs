using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Ext.RogueRust;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("RogueRustDeployableRecycler", "RogueAssassin", "1.0.0")]
    [Description("Recyclers that players buy from merchants, place in their base and customise.")]
    public sealed class RogueRustDeployableRecycler : RogueRustPlugin
    {
        private const string PluginVersion = "1.0.0";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 0, 0);
        private static readonly VersionNumber MinimumExtension = new VersionNumber(4, 4, 83);

        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UsePermission = "roguerustdeployablerecycler.use";
        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UpgradePermission = "roguerustdeployablerecycler.upgrade";
        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string LinkPermission = "roguerustdeployablerecycler.link";
        [RoguePermission] private const string NoCostPermission = "roguerustdeployablerecycler.nocost";
        [RoguePermission(Default = RoguePermissionLevel.Admin)] private const string AdminPermission = "roguerustdeployablerecycler.admin";

        private const string DataKey = "RogueRustDeployableRecycler/recyclers";
        private const string RecyclerPrefab = "assets/bundled/prefabs/static/recycler_static.prefab";
        private const string Marker = "rrdr";
        private const string UiMenu = "RogueRustDeployableRecycler.Menu";
        private const string UiShop = "RogueRustDeployableRecycler.Shop";
        private const string UiButton = "RogueRustDeployableRecycler.Button";
        private const int InputSlots = 6;

        private const int AccessOwner = 0;
        private const int AccessTeam = 1;
        private const int AccessBuilding = 2;

        private const string ColourWindow = "0.008 0.020 0.028 0.96";
        private const string ColourHeader = "0.012 0.035 0.045 0.97";
        private const string ColourButtonOff = "0.025 0.060 0.072 0.98";
        private const string ColourActive = "0.10 0.68 0.82 1";
        private const string ColourBrand = "0.95 0.42 0.12 1";
        private const string ColourDanger = "0.70 0.15 0.13 1";
        private const string ColourText = "0.92 0.95 0.96 1";
        private const string ColourMuted = "0.58 0.68 0.72 1";

        // The item categories a player can tell their recycler to leave alone.
        private static readonly ItemCategory[] KeepChoices =
        {
            ItemCategory.Weapon, ItemCategory.Tool, ItemCategory.Attire, ItemCategory.Component,
            ItemCategory.Ammunition, ItemCategory.Medical, ItemCategory.Electrical, ItemCategory.Construction
        };

        private Configuration _config;
        private RecyclerData _data = new RecyclerData();
        // Only spawned recyclers that belong to this plugin, so every hot hook is one dictionary lookup.
        private readonly Dictionary<ulong, Recycler> _live = new Dictionary<ulong, Recycler>();
        private readonly Dictionary<ulong, BoxLink> _inputLinks = new Dictionary<ulong, BoxLink>();
        // What each player is doing: the recycler their menu is for, or the link they are about to make.
        private readonly Dictionary<ulong, ulong> _menuFor = new Dictionary<ulong, ulong>();
        private readonly Dictionary<ulong, PendingLink> _linking = new Dictionary<ulong, PendingLink>();
        private readonly Dictionary<ulong, Action<Item, bool, BasePlayer>> _recyclerHandlers = new Dictionary<ulong, Action<Item, bool, BasePlayer>>();
        private readonly HashSet<ulong> _feeding = new HashSet<ulong>();
        private bool _ready;

        private sealed class BoxLink
        {
            public StorageContainer Box;
            public Action<Item, bool, BasePlayer> Handler;
        }

        private sealed class PendingLink
        {
            public ulong Recycler;
            public bool Input;
            public float Expires;
        }

        #region Configuration

        private sealed class Configuration
        {
            [JsonProperty("General", Order = 10)] public GeneralSettings General = new GeneralSettings();
            [JsonProperty("Recycler Item", Order = 20)] public ItemSettings Item = new ItemSettings();
            [JsonProperty("Merchants", Order = 30)] public MerchantSettings Merchants = new MerchantSettings();
            [JsonProperty("Placement", Order = 40)] public PlacementSettings Placement = new PlacementSettings();
            [JsonProperty("Speed Upgrades (First Entry Is The Starting Speed)", Order = 50)]
            public List<UpgradeTier> Speed = new List<UpgradeTier>
            {
                new UpgradeTier { Name = "Standard", Value = 1f },
                new UpgradeTier { Name = "Fast", Value = 2f, Cost = new Dictionary<string, int> { ["scrap"] = 250 } },
                new UpgradeTier { Name = "Turbo", Value = 4f, Cost = new Dictionary<string, int> { ["scrap"] = 750 } }
            };
            [JsonProperty("Efficiency Upgrades (First Entry Is The Starting Efficiency, 0.6 = Rad Town)", Order = 60)]
            public List<UpgradeTier> Efficiency = new List<UpgradeTier>
            {
                new UpgradeTier { Name = "Standard", Value = 0.5f },
                new UpgradeTier { Name = "Rad Town", Value = 0.6f, Cost = new Dictionary<string, int> { ["scrap"] = 500 } },
                new UpgradeTier { Name = "Refined", Value = 0.7f, Cost = new Dictionary<string, int> { ["scrap"] = 1500 } }
            };
            [JsonProperty("Items No Deployed Recycler Will Recycle (Shortnames)", Order = 70)]
            public List<string> Blacklist = new List<string>();

            [JsonProperty("Version (DO NOT CHANGE)", Order = int.MaxValue)]
            public VersionNumber Version = CurrentVersion;
        }

        private sealed class GeneralSettings
        {
            [JsonProperty("Chat Prefix")] public string Prefix = "<color=#1AADD1>[Recycler]</color> ";
            [JsonProperty("Most Recyclers Each Player May Have Placed (0 = No Limit)")] public int Limit = 1;
            [JsonProperty("Higher Limits By Permission (Permission Name To Limit)")]
            public Dictionary<string, int> Limits = new Dictionary<string, int> { ["roguerustdeployablerecycler.vip"] = 3 };
            [JsonProperty("Furthest Distance A Box Can Be Linked From (Metres)")] public float LinkRange = 6f;
        }

        private sealed class ItemSettings
        {
            [JsonProperty("Deployable Item Shortname")] public string Shortname = "box.wooden.large";
            [JsonProperty("Name Shown On The Item")] public string Name = "Deployable Recycler";
            [JsonProperty("Item Skin Id (Sets The Inventory Picture, 0 = Plain Box)")] public ulong SkinId = 2406283172UL;
            [JsonProperty("Price (Item Shortname To Amount)")]
            public Dictionary<string, int> Price = new Dictionary<string, int> { ["scrap"] = 750, ["metal.refined"] = 15 };
        }

        private sealed class MerchantSettings
        {
            [JsonProperty("Sell At These NPC Shops (Part Of The Shop Name, /recycler here Shows It)")]
            public List<string> Shops = new List<string> { "Tools" };
            [JsonProperty("Sell At Every NPC Vending Machine")] public bool Everywhere = false;
        }

        private sealed class PlacementSettings
        {
            [JsonProperty("Must Be Placed On A Building Block")] public bool RequireBuildingBlock = true;
            [JsonProperty("Turn Round 180 Degrees When Placed")] public bool TurnRound = false;
        }

        private sealed class UpgradeTier
        {
            [JsonProperty("Name")] public string Name = string.Empty;
            [JsonProperty("Value")] public float Value = 1f;
            [JsonProperty("Price To Upgrade To This (Item Shortname To Amount)")] public Dictionary<string, int> Cost = new Dictionary<string, int>();
        }

        private sealed class RecyclerData
        {
            public Dictionary<ulong, Record> Recyclers = new Dictionary<ulong, Record>();
        }

        private sealed class Record
        {
            public ulong Owner;
            public int Access = AccessTeam;
            public bool AutoStart = true;
            public bool Notify = true;
            public int Speed;
            public int Efficiency;
            public ulong InputBox;
            public ulong OutputBox;
            public HashSet<int> Keep = new HashSet<int>();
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
                // Keep the file that could not be read, so one typo does not cost the owner their settings.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".invalid", true); } catch { }
                LogError("Configuration", "Invalid configuration: " + exception.Message);
                _config = new Configuration();
            }

            Configuration fallback = new Configuration();
            if (_config == null) _config = new Configuration();
            if (_config.General == null) _config.General = fallback.General;
            if (_config.Item == null) _config.Item = fallback.Item;
            if (_config.Merchants == null) _config.Merchants = fallback.Merchants;
            if (_config.Placement == null) _config.Placement = fallback.Placement;
            if (_config.Speed == null || _config.Speed.Count == 0) _config.Speed = fallback.Speed;
            if (_config.Efficiency == null || _config.Efficiency.Count == 0) _config.Efficiency = fallback.Efficiency;
            if (_config.Blacklist == null) _config.Blacklist = fallback.Blacklist;
            if (_config.General.Limits == null) _config.General.Limits = fallback.General.Limits;
            if (_config.Item.Price == null) _config.Item.Price = fallback.Item.Price;
            if (_config.Merchants.Shops == null) _config.Merchants.Shops = fallback.Merchants.Shops;
            _config.General.Limit = Mathf.Clamp(_config.General.Limit, 0, 100);
            _config.General.LinkRange = Mathf.Clamp(_config.General.LinkRange, 1f, 20f);
            foreach (UpgradeTier tier in _config.Speed) tier.Value = Mathf.Clamp(Mathf.Round(tier.Value), 1f, 20f);
            foreach (UpgradeTier tier in _config.Efficiency) tier.Value = Mathf.Clamp(tier.Value, 0.05f, 1.5f);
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
            _data = LoadData(DataKey, () => new RecyclerData()) ?? new RecyclerData();
            if (_data.Recyclers == null) _data.Recyclers = new Dictionary<ulong, Record>();
            foreach (string name in _config.General.Limits.Keys)
                if (name.StartsWith("roguerustdeployablerecycler.", StringComparison.OrdinalIgnoreCase) && !permission.PermissionExists(name))
                    permission.RegisterPermission(name, this);
            cmd.AddConsoleCommand("rrdr.give", this, nameof(GiveConsoleCommand));
            LogInformation("Lifecycle", Name + " " + PluginVersion + " initialized.");
        }

        private void OnServerInitialized()
        {
            if (RogueRustExtension.CurrentVersion < MinimumExtension)
            {
                LogError("Lifecycle", "RogueRust " + MinimumExtension + " or newer is required; this server has " +
                    RogueRustExtension.CurrentVersion + ". The plugin stays idle until the DLL is updated.");
                return;
            }

            var missing = new List<ulong>();
            foreach (KeyValuePair<ulong, Record> pair in _data.Recyclers)
            {
                Recycler recycler = Find<Recycler>(pair.Key);
                if (recycler == null) { missing.Add(pair.Key); continue; }
                _live[pair.Key] = recycler;
                AttachRecycler(pair.Key, pair.Value, recycler);
                AttachInput(pair.Key, pair.Value);
            }
            foreach (ulong id in missing) _data.Recyclers.Remove(id);
            if (missing.Count != 0) Save();
            _ready = true;
        }

        private void OnNewSave(string filename)
        {
            // Entity ids start again on a new map, so old records would point at unrelated entities.
            _data.Recyclers.Clear();
            Save();
        }

        private void Unload()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList) CloseAll(player);
            foreach (ulong id in _inputLinks.Keys.ToArray()) DetachInput(id);
            foreach (ulong id in _recyclerHandlers.Keys.ToArray()) DetachRecycler(id);
            SaveData(DataKey, _data);
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            if (player == null) return;
            _menuFor.Remove(player.userID);
            _linking.Remove(player.userID);
        }

        private void OnPlayerDeath(BasePlayer player, HitInfo info)
        {
            if (player == null || (!_menuFor.ContainsKey(player.userID) && !_linking.ContainsKey(player.userID))) return;
            _linking.Remove(player.userID);
            CloseAll(player);
        }

        private void Save()
        {
            SaveDataDebounced(DataKey, _data, TimeSpan.FromSeconds(3));
        }

        private static T Find<T>(ulong id) where T : BaseNetworkable
        {
            return id == 0UL ? null : BaseNetworkable.serverEntities.Find(new NetworkableId(id)) as T;
        }

        private bool TryGet(Recycler recycler, out ulong id, out Record record)
        {
            id = recycler != null && recycler.net != null ? recycler.net.ID.Value : 0UL;
            record = null;
            return id != 0UL && _live.ContainsKey(id) && _data.Recyclers.TryGetValue(id, out record);
        }

        #endregion

        #region Buying and placing

        private void OnVendingShopOpened(VendingMachine machine, BasePlayer player)
        {
            if (!_ready || player == null || !(machine is NPCVendingMachine) || !HasPermission(player, UsePermission)) return;
            string shop = machine.shopName ?? string.Empty;
            if (!_config.Merchants.Everywhere &&
                !_config.Merchants.Shops.Any(part => !string.IsNullOrEmpty(part) && shop.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0))
                return;
            ShowShop(player);
        }

        private void ShowShop(BasePlayer player)
        {
            RogueUiDocument ui = CreateUi(UiShop);
            // Sits on top of the game's vending window and is the same width. That window is placed from the
            // bottom centre of the screen, so anchoring the same way keeps the two lined up at any size.
            ui.Panel(UiShop, "Overlay", new RogueUiRect("0.5 0", "0.5 0", "192.7 586", "572.7 662"), ColourWindow, true);
            ItemDefinition box = ItemManager.FindItemDefinition(_config.Item.Shortname);
            if (box != null) ui.ItemIcon("rrdr.shop.icon", UiShop, Rect(0.02f, 0.07f, 0.18f, 0.93f), box.itemid, _config.Item.SkinId);
            ui.Label("rrdr.shop.title", UiShop, Rect(0.20f, 0.52f, 0.68f, 0.92f), _config.Item.Name, 13, ColourText, "MiddleLeft");
            ui.Label("rrdr.shop.price", UiShop, Rect(0.20f, 0.08f, 0.68f, 0.50f),
                Message("Shop.Price", player) + " " + Describe(_config.Item.Price), 10, ColourMuted, "MiddleLeft");
            ui.Button("rrdr.shop.buy", UiShop, Rect(0.70f, 0.12f, 0.975f, 0.58f), Message("Shop.Buy", player),
                UiActionCallback(player, "shop.buy", () => Buy(player)), ColourBrand, 12);
            ui.Button("rrdr.shop.close", UiShop, Rect(0.925f, 0.66f, 0.975f, 0.92f), "×",
                UiActionCallback(player, "shop.close", () => DestroyUi(player, UiShop)), ColourDanger, 13);
            ShowUi(player, ui);
        }

        private void Buy(BasePlayer player)
        {
            if (!_ready || player == null || !player.IsConnected || !HasPermission(player, UsePermission)) return;
            if (!TryPay(player, _config.Item.Price)) return;
            Item item = CreateRecyclerItem(0, 0);
            if (item == null)
            {
                LogError("Shop", "'" + _config.Item.Shortname + "' is not an item. Check the Recycler Item settings.");
                return;
            }
            player.GiveItem(item);
            Reply(player, "Shop.Bought");
        }

        private Item CreateRecyclerItem(int speed, int efficiency)
        {
            Item item = ItemManager.CreateByName(_config.Item.Shortname, 1, _config.Item.SkinId);
            if (item == null) return null;
            item.name = _config.Item.Name;
            // Carries the upgrades, so picking a recycler up and placing it again keeps them.
            item.text = Marker + ":" + speed.ToString(CultureInfo.InvariantCulture) + ":" + efficiency.ToString(CultureInfo.InvariantCulture);
            item.MarkDirty();
            return item;
        }

        private void OnEntityBuilt(Planner planner, GameObject gameObject)
        {
            if (!_ready || planner == null || gameObject == null) return;
            Item item = planner.GetItem();
            if (item?.text == null || !item.text.StartsWith(Marker + ":", StringComparison.Ordinal)) return;
            BasePlayer player = planner.GetOwnerPlayer();
            BaseEntity box = gameObject.ToBaseEntity();
            if (player == null || box == null) return;

            string[] parts = item.text.Split(':');
            int speed = 0, efficiency = 0;
            if (parts.Length == 3) { int.TryParse(parts[1], out speed); int.TryParse(parts[2], out efficiency); }
            speed = Mathf.Clamp(speed, 0, _config.Speed.Count - 1);
            efficiency = Mathf.Clamp(efficiency, 0, _config.Efficiency.Count - 1);

            NextTick(() =>
            {
                if (box == null || box.IsDestroyed || player == null) return;
                Vector3 position = box.transform.position;
                Quaternion rotation = box.transform.rotation;
                string problem = PlacementProblem(player, position);
                box.Kill();
                if (problem != null)
                {
                    Item refund = CreateRecyclerItem(speed, efficiency);
                    if (refund != null) player.GiveItem(refund);
                    Reply(player, problem);
                    return;
                }
                Place(player, position, _config.Placement.TurnRound ? rotation * Quaternion.Euler(0f, 180f, 0f) : rotation, speed, efficiency);
            });
        }

        private string PlacementProblem(BasePlayer player, Vector3 position)
        {
            if (!HasPermission(player, UsePermission)) return "Error.NoPermission";
            int limit = LimitFor(player);
            if (limit != 0 && _data.Recyclers.Values.Count(record => record.Owner == player.userID) >= limit) return "Error.Limit";
            if (player.IsBuildingBlocked()) return "Error.BuildingBlocked";
            if (!_config.Placement.RequireBuildingBlock) return null;
            return HasFloor(position) ? null : "Error.NeedsFloor";
        }

        private static bool HasFloor(Vector3 position)
        {
            RaycastHit hit;
            return Physics.Raycast(position + new Vector3(0f, 0.15f, 0f), Vector3.down, out hit, 1f, LayerMask.GetMask("Construction")) &&
                   hit.GetEntity() is BuildingBlock;
        }

        private int LimitFor(BasePlayer player)
        {
            int limit = _config.General.Limit;
            if (limit == 0) return 0;
            foreach (KeyValuePair<string, int> entry in _config.General.Limits)
            {
                if (!HasPermission(player, entry.Key)) continue;
                if (entry.Value == 0) return 0;
                limit = Math.Max(limit, entry.Value);
            }
            return limit;
        }

        private void Place(BasePlayer player, Vector3 position, Quaternion rotation, int speed, int efficiency)
        {
            Recycler recycler = GameManager.server.CreateEntity(RecyclerPrefab, position, rotation) as Recycler;
            if (recycler == null) { LogError("Placement", "The game no longer has the recycler prefab: " + RecyclerPrefab); return; }
            recycler.OwnerID = player.userID;
            recycler.enableSaving = true;
            recycler.Spawn();
            ulong id = recycler.net.ID.Value;
            _live[id] = recycler;
            _data.Recyclers[id] = new Record { Owner = player.userID, Speed = speed, Efficiency = efficiency };
            AttachRecycler(id, _data.Recyclers[id], recycler);
            Save();
            Reply(player, "Placed");
        }

        // Only building blocks: losing the floor turns the recycler back into its item.
        private void OnEntityKill(BuildingBlock block)
        {
            if (!_ready || _live.Count == 0 || block == null || !_config.Placement.RequireBuildingBlock) return;
            Vector3 position = block.transform.position;
            foreach (KeyValuePair<ulong, Recycler> pair in _live)
            {
                Recycler recycler = pair.Value;
                if (recycler == null || recycler.IsDestroyed || (recycler.transform.position - position).sqrMagnitude > 25f) continue;
                ulong id = pair.Key;
                NextTick(() =>
                {
                    Recycler current;
                    if (_live.TryGetValue(id, out current) && current != null && !current.IsDestroyed && !HasFloor(current.transform.position))
                        Remove(id, null);
                });
            }
        }

        private void OnEntityKill(Recycler recycler)
        {
            ulong id;
            Record record;
            if (!TryGet(recycler, out id, out record)) return;
            // Removed by something other than this plugin, for example an admin command.
            Forget(id);
        }

        private void Forget(ulong id)
        {
            DetachInput(id);
            DetachRecycler(id);
            _live.Remove(id);
            _data.Recyclers.Remove(id);
            Save();
        }

        // Takes a recycler out of the world and hands back its item: to the player, or dropped where it stood.
        private void Remove(ulong id, BasePlayer receiver)
        {
            Recycler recycler;
            Record record;
            if (!_live.TryGetValue(id, out recycler) || !_data.Recyclers.TryGetValue(id, out record)) return;
            Forget(id);
            if (recycler == null || recycler.IsDestroyed) return;
            Vector3 position = recycler.transform.position + Vector3.up;
            foreach (Item inside in recycler.inventory.itemList.ToArray()) inside.Drop(position, Vector3.up);
            Item item = CreateRecyclerItem(record.Speed, record.Efficiency);
            if (item != null)
            {
                if (receiver != null) receiver.GiveItem(item);
                else item.Drop(position, Vector3.up);
            }
            recycler.Kill();
        }

        #endregion

        #region Access

        private bool CanUse(BasePlayer player, Recycler recycler, Record record)
        {
            if (player.userID == record.Owner || HasPermission(player, AdminPermission)) return true;
            if (record.Access == AccessTeam)
                return player.Team != null && player.Team.members.Contains(record.Owner);
            return record.Access == AccessBuilding && player.IsBuildingAuthed(recycler.WorldSpaceBounds());
        }

        private bool Manages(BasePlayer player, Record record)
        {
            return player.userID == record.Owner || HasPermission(player, AdminPermission);
        }

        private object CanLootEntity(BasePlayer player, StorageContainer container)
        {
            Recycler recycler = container as Recycler;
            ulong id;
            Record record;
            if (player == null || !TryGet(recycler, out id, out record) || CanUse(player, recycler, record)) return null;
            Reply(player, "Error.NoAccess");
            return false;
        }

        private object OnRecyclerToggle(Recycler recycler, BasePlayer player)
        {
            ulong id;
            Record record;
            if (player == null || !TryGet(recycler, out id, out record) || CanUse(player, recycler, record)) return null;
            return false;
        }

        private void OnLootEntity(BasePlayer player, Recycler recycler)
        {
            ulong id;
            Record record;
            if (player == null || !TryGet(recycler, out id, out record) || !Manages(player, record)) return;
            RogueUiDocument ui = CreateUi(UiButton);
            // Placed like the game's own loot panels (from the bottom centre), so it stays beside the
            // RECYCLER heading at any resolution, shape or UI scale.
            ui.Button(UiButton, "Overlay", new RogueUiRect("0.5 0", "0.5 0", "430 400", "572 423"), Message("Menu.Settings", player),
                UiActionCallback(player, "open", () => OpenMenu(player, id)), ColourBrand, 12);
            ShowUi(player, ui);
        }

        private void OnLootEntityEnd(BasePlayer player, BaseCombatEntity entity)
        {
            if (player == null || !(entity is Recycler || entity is VendingMachine)) return;
            CloseAll(player);
        }

        private void CloseAll(BasePlayer player)
        {
            _menuFor.Remove(player.userID);
            DestroyUi(player, UiMenu);
            DestroyUi(player, UiShop);
            DestroyUi(player, UiButton);
        }

        private void OnHammerHit(BasePlayer player, HitInfo info)
        {
            ulong id;
            Record record;
            if (!_ready || player == null || !TryGet(info?.HitEntity as Recycler, out id, out record) || !Manages(player, record)) return;
            OpenMenu(player, id);
        }

        #endregion

        // Placed recyclers are only taken up through their own menu. These stop the Removal Tool in
        // every mode, including admin and bulk removal, and other removal plugins.
        private object CanRogueRustRemove(BasePlayer player, BaseEntity entity, string mode)
        {
            return RemovalBlock(player, entity);
        }

        private object canRemove(BasePlayer player, BaseEntity entity)
        {
            return RemovalBlock(player, entity);
        }

        private string RemovalBlock(BasePlayer player, BaseEntity entity)
        {
            ulong id;
            Record record;
            return TryGet(entity as Recycler, out id, out record) ? Message("Error.NoRemove", player) : null;
        }

        #region Recycling

        private object CanBeRecycled(Item item, Recycler recycler)
        {
            ulong id;
            Record record;
            if (item?.info == null || !TryGet(recycler, out id, out record)) return null;
            return Skipped(record, item.info) ? (object)false : null;
        }

        private bool Skipped(Record record, ItemDefinition definition)
        {
            return record.Keep.Contains((int)definition.category) || _config.Blacklist.Contains(definition.shortname);
        }

        // Replaces the game's processing step for deployed recyclers only, to apply the upgrades.
        // It follows the game's own arithmetic for what each item yields.
        private object OnItemRecycle(Item item, Recycler recycler)
        {
            ulong id;
            Record record;
            if (item?.info?.Blueprint == null || !TryGet(recycler, out id, out record)) return null;

            // A speed of x4 does four of the game's steps in one cycle. Weapons and clothing do not
            // stack, so processing a bigger batch of one item would not speed those up at all.
            int steps = Mathf.RoundToInt(_config.Speed[Mathf.Clamp(record.Speed, 0, _config.Speed.Count - 1)].Value);
            bool full = !ProcessStep(item, record, recycler);
            for (int step = 1; step < steps && !full; step++)
            {
                Item next = NextInput(record, recycler);
                if (next == null) break;
                full = !ProcessStep(next, record, recycler);
            }

            SendToOutputBox(record, recycler);
            // Refill from the linked box before deciding it has finished.
            FeedFromBox(id);
            if (full || !recycler.HasRecyclable())
            {
                recycler.StopRecycling();
                Finished(record, full);
            }
            return true;
        }

        // The same test the game applies (it never recycles food), plus this recycler's own filters.
        private bool Recyclable(Record record, Item item)
        {
            return item?.info?.Blueprint != null && item.info.category != ItemCategory.Food && !Skipped(record, item.info);
        }

        private Item NextInput(Record record, Recycler recycler)
        {
            for (int slot = 0; slot < InputSlots; slot++)
            {
                Item item = recycler.inventory.GetSlot(slot);
                if (Recyclable(record, item)) return item;
            }
            return null;
        }

        // One of the game's processing steps on one stack. False when the output had no room.
        private bool ProcessStep(Item item, Record record, Recycler recycler)
        {
            ItemBlueprint blueprint = item.info.Blueprint;
            float efficiency = _config.Efficiency[Mathf.Clamp(record.Efficiency, 0, _config.Efficiency.Count - 1)].Value;
            if (item.hasCondition)
                efficiency *= Mathf.Clamp(item.conditionNormalized * item.maxConditionNormalized, 0.1f, 1f);

            int batch = item.amount > 1 ? Mathf.CeilToInt(Mathf.Min(item.amount, item.MaxStackable() * 0.1f)) : 1;

            float scrap = 0f;
            if (blueprint.scrapFromRecycle > 0)
            {
                scrap = blueprint.scrapFromRecycle * batch;
                if (item.MaxStackable() == 1 && item.hasCondition) scrap *= item.conditionNormalized;
                scrap *= efficiency / 0.5f;
            }

            item.UseItem(batch);
            bool full = false;

            if (scrap > 0f)
            {
                int whole = Mathf.FloorToInt(scrap);
                recycler.scrapRemainder += scrap - whole;
                int carried = Mathf.FloorToInt(recycler.scrapRemainder);
                recycler.scrapRemainder -= carried;
                full |= !Produce(recycler, ItemManager.FindItemDefinition("scrap"), whole + carried);
            }

            foreach (ItemAmount ingredient in blueprint.GetIngredients())
            {
                if (ingredient.itemDef.shortname == "scrap") continue;
                float exact = ingredient.amount / blueprint.amountToCreate * efficiency * batch;
                int amount = Mathf.FloorToInt(exact);
                if (exact - amount > 0f && UnityEngine.Random.Range(0f, 1f) <= exact - amount) amount++;
                full |= !Produce(recycler, ingredient.itemDef, amount);
            }
            return !full;
        }

        private static bool Produce(Recycler recycler, ItemDefinition definition, int amount)
        {
            if (definition == null) return true;
            bool fitted = true;
            while (amount > 0)
            {
                int stack = Math.Min(amount, Math.Max(1, definition.stackable));
                Item output = ItemManager.Create(definition, stack);
                if (output == null) break;
                if (!recycler.MoveItemToOutput(output)) fitted = false;
                amount -= stack;
            }
            return fitted;
        }

        private void Finished(Record record, bool full)
        {
            if (!record.Notify) return;
            BasePlayer owner = BasePlayer.FindByID(record.Owner);
            if (owner != null) Reply(owner, full ? "Done.Full" : "Done");
        }

        private static void SendToOutputBox(Record record, Recycler recycler)
        {
            StorageContainer box = Find<StorageContainer>(record.OutputBox);
            if (box == null || box.inventory == null) return;
            for (int slot = InputSlots; slot < recycler.inventory.capacity; slot++)
            {
                Item output = recycler.inventory.GetSlot(slot);
                if (output != null) output.MoveToContainer(box.inventory);
            }
        }

        // Moves recyclable stacks from the linked input box into free input slots, then starts if allowed.
        private void FeedFromBox(ulong id)
        {
            Recycler recycler;
            Record record;
            BoxLink link;
            if (!_live.TryGetValue(id, out recycler) || recycler == null || recycler.IsDestroyed ||
                !_data.Recyclers.TryGetValue(id, out record) || !_inputLinks.TryGetValue(id, out link) ||
                link.Box == null || link.Box.IsDestroyed || !_feeding.Add(id))
                return;

            try
            {
                int slot = 0;
                Item[] waiting = link.Box.inventory.itemList.ToArray();
                for (int i = 0; i < waiting.Length && slot < InputSlots; i++)
                {
                    Item item = waiting[i];
                    if (!Recyclable(record, item)) continue;
                    while (slot < InputSlots && recycler.inventory.GetSlot(slot) != null) slot++;
                    if (slot >= InputSlots) break;
                    if (item.MoveToContainer(recycler.inventory, slot, false)) slot++;
                }
            }
            finally
            {
                _feeding.Remove(id);
            }
            AutoStart(record, recycler);
        }

        private static void AutoStart(Record record, Recycler recycler)
        {
            if (record.AutoStart && !recycler.IsOn() && recycler.HasRecyclable()) recycler.StartRecycling();
        }

        // Watches the recycler itself, rather than every item move on the server.
        private void AttachRecycler(ulong id, Record record, Recycler recycler)
        {
            Action<Item, bool, BasePlayer> handler = (item, added, mover) =>
            {
                if (!added || !record.AutoStart) return;
                // The stack is still being moved this tick; start on the next one.
                // Only items put in the input count. Results landing in the output must not restart a
                // recycler that has just stopped because the output is full.
                NextTick(() =>
                {
                    if (recycler != null && !recycler.IsDestroyed && item.parent == recycler.inventory && item.position < InputSlots)
                        AutoStart(record, recycler);
                });
            };
            recycler.inventory.onItemAddedRemoved += handler;
            _recyclerHandlers[id] = handler;
        }

        private void DetachRecycler(ulong id)
        {
            Action<Item, bool, BasePlayer> handler;
            Recycler recycler;
            if (_recyclerHandlers.TryGetValue(id, out handler) && _live.TryGetValue(id, out recycler) && recycler != null && recycler.inventory != null)
                recycler.inventory.onItemAddedRemoved -= handler;
            _recyclerHandlers.Remove(id);
        }

        private void AttachInput(ulong id, Record record)
        {
            DetachInput(id);
            StorageContainer box = Find<StorageContainer>(record.InputBox);
            if (box == null || box.inventory == null) return;
            var link = new BoxLink { Box = box };
            link.Handler = (item, added, mover) =>
            {
                if (added && !_feeding.Contains(id)) NextTick(() => FeedFromBox(id));
            };
            box.inventory.onItemAddedRemoved += link.Handler;
            _inputLinks[id] = link;
        }

        private void DetachInput(ulong id)
        {
            BoxLink link;
            if (!_inputLinks.TryGetValue(id, out link)) return;
            if (link.Box != null && link.Box.inventory != null) link.Box.inventory.onItemAddedRemoved -= link.Handler;
            _inputLinks.Remove(id);
        }

        #endregion

        #region Linking boxes

        private void StartLink(BasePlayer player, ulong id, bool input)
        {
            if (!HasPermission(player, LinkPermission)) { Reply(player, "Error.NoPermission"); return; }
            CloseAll(player);
            player.EndLooting();
            _linking[player.userID] = new PendingLink { Recycler = id, Input = input, Expires = Time.realtimeSinceStartup + 30f };
            Reply(player, input ? "Link.Input" : "Link.Output");
        }

        private void CompleteLink(BasePlayer player, StorageContainer box)
        {
            PendingLink pending;
            Recycler recycler;
            Record record;
            if (!_linking.TryGetValue(player.userID, out pending) || box is Recycler) return;
            _linking.Remove(player.userID);
            if (Time.realtimeSinceStartup > pending.Expires || !_live.TryGetValue(pending.Recycler, out recycler) || recycler == null ||
                !_data.Recyclers.TryGetValue(pending.Recycler, out record) || !Manages(player, record))
                return;

            BaseLock boxLock = box.GetSlot(BaseEntity.Slot.Lock) as BaseLock;
            if (player.IsBuildingBlocked(box.WorldSpaceBounds()) || (boxLock != null && boxLock.IsLocked() && !boxLock.OnTryToOpen(player)))
            {
                Reply(player, "Error.NoAccess");
                return;
            }
            if (Vector3.Distance(box.transform.position, recycler.transform.position) > _config.General.LinkRange)
            {
                Reply(player, "Error.TooFar", _config.General.LinkRange);
                return;
            }

            ulong boxId = box.net.ID.Value;
            // One box cannot be both ends, or items would go round for ever.
            if (pending.Input) { record.InputBox = boxId; if (record.OutputBox == boxId) record.OutputBox = 0UL; }
            else { record.OutputBox = boxId; if (record.InputBox == boxId) record.InputBox = 0UL; }
            AttachInput(pending.Recycler, record);
            Save();
            Reply(player, "Link.Done");
            FeedFromBox(pending.Recycler);
        }

        private void OnLootEntity(BasePlayer player, StorageContainer box)
        {
            if (player != null && box != null && _linking.ContainsKey(player.userID)) CompleteLink(player, box);
        }

        #endregion

        #region Menu

        private void OpenMenu(BasePlayer player, ulong id)
        {
            Recycler recycler;
            Record record;
            if (player == null || !player.IsConnected || !_live.TryGetValue(id, out recycler) || recycler == null ||
                !_data.Recyclers.TryGetValue(id, out record) || !Manages(player, record))
                return;
            _menuFor[player.userID] = id;

            RogueUiDocument ui = CreateUi(UiMenu);
            ui.Panel(UiMenu, "Overlay", new RogueUiRect("0.5 0.5", "0.5 0.5", "-282 -230", "282 245"), ColourWindow, true);
            ui.Panel("rrdr.header", UiMenu, Rect(0f, 0.90f, 1f, 1f), ColourHeader);
            ui.Label("rrdr.title", "rrdr.header", Rect(0.03f, 0f, 0.85f, 1f), _config.Item.Name, 16, ColourText, "MiddleLeft");
            ui.Button("rrdr.close", "rrdr.header", Rect(0.93f, 0.18f, 0.98f, 0.82f), "×",
                UiActionCallback(player, "close", () => { _menuFor.Remove(player.userID); DestroyUi(player, UiMenu); }), ColourDanger, 15);

            string[] access = { Message("Access.Owner", player), Message("Access.Team", player), Message("Access.Building", player) };
            Label(ui, "access", Message("Menu.Access", player), 0.80f);
            for (int i = 0; i < access.Length; i++)
            {
                int mode = i;
                MenuButton(ui, player, "access." + i, Rect(0.25f + i * 0.24f, 0.80f, 0.48f + i * 0.24f, 0.87f), access[i],
                    record.Access == mode ? ColourActive : ColourButtonOff, id, r => r.Access = mode);
            }

            Label(ui, "options", Message("Menu.Options", player), 0.71f);
            MenuButton(ui, player, "auto", Rect(0.25f, 0.71f, 0.60f, 0.78f), Message("Menu.AutoStart", player),
                record.AutoStart ? ColourActive : ColourButtonOff, id, r => r.AutoStart = !r.AutoStart);
            MenuButton(ui, player, "notify", Rect(0.61f, 0.71f, 0.96f, 0.78f), Message("Menu.Notify", player),
                record.Notify ? ColourActive : ColourButtonOff, id, r => r.Notify = !r.Notify);

            Label(ui, "keep", Message("Menu.Keep", player), 0.62f);
            for (int i = 0; i < KeepChoices.Length; i++)
            {
                int category = (int)KeepChoices[i];
                float x = 0.25f + (i % 4) * 0.18f;
                float y = 0.62f - (i / 4) * 0.08f;
                MenuButton(ui, player, "keep." + category, Rect(x, y, x + 0.17f, y + 0.07f), KeepChoices[i].ToString(),
                    record.Keep.Contains(category) ? ColourBrand : ColourButtonOff, id,
                    r => { if (!r.Keep.Remove(category)) r.Keep.Add(category); });
            }

            UpgradeRow(ui, player, id, record, true, 0.43f);
            UpgradeRow(ui, player, id, record, false, 0.34f);

            Label(ui, "boxes", Message("Menu.Boxes", player), 0.23f);
            Button(ui, player, "in", Rect(0.25f, 0.23f, 0.48f, 0.30f), Message(record.InputBox != 0UL ? "Menu.InputSet" : "Menu.Input", player),
                record.InputBox != 0UL ? ColourActive : ColourButtonOff, () => StartLink(player, id, true));
            Button(ui, player, "out", Rect(0.49f, 0.23f, 0.72f, 0.30f), Message(record.OutputBox != 0UL ? "Menu.OutputSet" : "Menu.Output", player),
                record.OutputBox != 0UL ? ColourActive : ColourButtonOff, () => StartLink(player, id, false));
            MenuButton(ui, player, "unlink", Rect(0.73f, 0.23f, 0.96f, 0.30f), Message("Menu.Unlink", player), ColourButtonOff, id,
                r => { r.InputBox = 0UL; r.OutputBox = 0UL; DetachInput(id); });

            Button(ui, player, "rotate", Rect(0.25f, 0.05f, 0.58f, 0.13f), Message("Menu.Rotate", player), ColourButtonOff, () => Rotate(player, id));
            Button(ui, player, "pickup", Rect(0.62f, 0.05f, 0.96f, 0.13f), Message("Menu.Pickup", player), ColourDanger, () => Pickup(player, id));
            ShowUi(player, ui);
        }

        private void Label(RogueUiDocument ui, string key, string text, float y)
        {
            ui.Label("rrdr.label." + key, UiMenu, Rect(0.04f, y, 0.24f, y + 0.07f), text, 11, ColourMuted, "MiddleLeft");
        }

        private void Button(RogueUiDocument ui, BasePlayer player, string key, RogueUiRect rect, string text, string colour, Action action)
        {
            ui.Button("rrdr." + key, UiMenu, rect, text, UiActionCallback(player, key, action), colour, 11);
        }

        // A button that changes one setting, saves it and redraws the menu.
        private void MenuButton(RogueUiDocument ui, BasePlayer player, string key, RogueUiRect rect, string text, string colour, ulong id, Action<Record> change)
        {
            Button(ui, player, key, rect, text, colour, () =>
            {
                Record record;
                Recycler recycler;
                if (!_data.Recyclers.TryGetValue(id, out record) || !_live.TryGetValue(id, out recycler) || !Manages(player, record)) return;
                change(record);
                Save();
                FeedFromBox(id);
                OpenMenu(player, id);
            });
        }

        private void UpgradeRow(RogueUiDocument ui, BasePlayer player, ulong id, Record record, bool speed, float y)
        {
            List<UpgradeTier> tiers = speed ? _config.Speed : _config.Efficiency;
            int level = Mathf.Clamp(speed ? record.Speed : record.Efficiency, 0, tiers.Count - 1);
            string key = speed ? "speed" : "efficiency";
            Label(ui, key, Message(speed ? "Menu.Speed" : "Menu.Efficiency", player), y);
            ui.Label("rrdr." + key + ".now", UiMenu, Rect(0.25f, y, 0.48f, y + 0.07f),
                tiers[level].Name + "  (" + Format(tiers[level].Value, speed) + ")", 11, ColourText, "MiddleLeft");
            if (level + 1 >= tiers.Count) return;
            UpgradeTier next = tiers[level + 1];
            Button(ui, player, key + ".buy", Rect(0.49f, y, 0.96f, y + 0.07f),
                next.Name + " " + Format(next.Value, speed) + " - " + Describe(next.Cost), ColourBrand, () => Upgrade(player, id, speed, level));
        }

        private static string Format(float value, bool speed)
        {
            return speed ? "x" + value.ToString("0.##", CultureInfo.InvariantCulture)
                         : (value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        private void Upgrade(BasePlayer player, ulong id, bool speed, int from)
        {
            Record record;
            if (!_data.Recyclers.TryGetValue(id, out record) || !Manages(player, record)) return;
            if (!HasPermission(player, UpgradePermission)) { Reply(player, "Error.NoPermission"); return; }
            List<UpgradeTier> tiers = speed ? _config.Speed : _config.Efficiency;
            // A second click on an old button must not charge twice.
            if ((speed ? record.Speed : record.Efficiency) != from || from + 1 >= tiers.Count || !TryPay(player, tiers[from + 1].Cost)) return;
            if (speed) record.Speed = from + 1; else record.Efficiency = from + 1;
            Save();
            Reply(player, "Upgraded", tiers[from + 1].Name);
            OpenMenu(player, id);
        }

        private void Rotate(BasePlayer player, ulong id)
        {
            Recycler recycler;
            Record record;
            if (!_live.TryGetValue(id, out recycler) || recycler == null || !_data.Recyclers.TryGetValue(id, out record) ||
                !Manages(player, record) || player.IsBuildingBlocked(recycler.WorldSpaceBounds()))
                return;
            recycler.transform.rotation *= Quaternion.Euler(0f, 90f, 0f);
            recycler.SendNetworkUpdate_Position();
            recycler.SendNetworkUpdateImmediate();
        }

        private void Pickup(BasePlayer player, ulong id)
        {
            Recycler recycler;
            Record record;
            if (!_live.TryGetValue(id, out recycler) || recycler == null || !_data.Recyclers.TryGetValue(id, out record) || !Manages(player, record))
                return;
            if (player.IsBuildingBlocked(recycler.WorldSpaceBounds())) { Reply(player, "Error.BuildingBlocked"); return; }
            if (recycler.inventory.itemList.Count != 0) { Reply(player, "Error.NotEmpty"); return; }
            CloseAll(player);
            player.EndLooting();
            Remove(id, player);
            Reply(player, "PickedUp");
        }

        #endregion

        #region Commands

        [RogueCommand("recycler", Aliases = new[] { "rec" }, Description = "Opens the settings of the recycler you are looking at.",
            Usage = "/recycler", Category = "Recycling", Permission = UsePermission, CooldownSeconds = 0.5, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult RecyclerCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command can only be used in game.");
            if (!_ready) return RogueCommandResult.Fail(Message("Error.NotReady", player));

            string action = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            if (action == "shop" && HasPermission(player, AdminPermission))
            {
                ShowShop(player);
                return RogueCommandResult.Ok(string.Empty);
            }

            RaycastHit hit;
            BaseEntity looking = Physics.Raycast(player.eyes.HeadRay(), out hit, 6f) ? hit.GetEntity() : null;
            if (action == "here" && HasPermission(player, AdminPermission))
            {
                VendingMachine machine = looking as VendingMachine;
                return machine == null
                    ? RogueCommandResult.Fail(Message("Error.LookAtShop", player))
                    : RogueCommandResult.Ok("Shop name: " + machine.shopName);
            }

            ulong id;
            Record record;
            if (!TryGet(looking as Recycler, out id, out record) || !Manages(player, record))
                return RogueCommandResult.Fail(Message("Error.LookAtRecycler", player));
            OpenMenu(player, id);
            return RogueCommandResult.Ok(string.Empty);
        }

        // For web stores and admins: rrdr.give <steam id> [amount]
        private void GiveConsoleCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer caller = arg.Player();
            if (caller != null && !HasPermission(caller, AdminPermission)) return;
            ulong userId;
            if (arg.Args == null || arg.Args.Length == 0 || !ulong.TryParse(arg.Args[0].ToString(), out userId))
            {
                arg.ReplyWith("Usage: rrdr.give <steam id> [amount]");
                return;
            }
            BasePlayer target = BasePlayer.FindByID(userId);
            if (target == null) { arg.ReplyWith("That player is not online."); return; }
            int amount = 1;
            if (arg.Args.Length > 1) int.TryParse(arg.Args[1].ToString(), out amount);
            amount = Mathf.Clamp(amount, 1, 20);
            for (int i = 0; i < amount; i++)
            {
                Item item = CreateRecyclerItem(0, 0);
                if (item != null) target.GiveItem(item);
            }
            arg.ReplyWith("Gave " + amount + " recycler(s) to " + target.displayName + ".");
        }

        #endregion

        #region Helpers and messages

        private bool TryPay(BasePlayer player, Dictionary<string, int> price)
        {
            if (price == null || price.Count == 0 || HasPermission(player, NoCostPermission)) return true;
            var cost = new Dictionary<int, float>();
            foreach (KeyValuePair<string, int> entry in price)
            {
                ItemDefinition definition = ItemManager.FindItemDefinition(entry.Key);
                if (definition == null) { LogError("Configuration", "'" + entry.Key + "' in a price is not an item."); return false; }
                if (entry.Value > 0) cost[definition.itemid] = entry.Value;
            }
            var missing = new Dictionary<int, int>();
            if (Buildings.TryTake(player, cost, missing)) return true;
            Reply(player, "Error.CannotAfford", string.Join(", ", missing.Select(entry =>
                entry.Value + " " + (ItemManager.FindItemDefinition(entry.Key)?.displayName.english ?? "?"))));
            return false;
        }

        private static string Describe(Dictionary<string, int> price)
        {
            if (price == null || price.Count == 0) return "Free";
            return string.Join(", ", price.Select(entry =>
                entry.Value + " " + (ItemManager.FindItemDefinition(entry.Key)?.displayName.english ?? entry.Key)));
        }

        private static RogueUiRect Rect(float minX, float minY, float maxX, float maxY)
        {
            return new RogueUiRect(
                minX.ToString("0.####", CultureInfo.InvariantCulture) + " " + minY.ToString("0.####", CultureInfo.InvariantCulture),
                maxX.ToString("0.####", CultureInfo.InvariantCulture) + " " + maxY.ToString("0.####", CultureInfo.InvariantCulture));
        }

        private void Reply(BasePlayer player, string key, params object[] arguments)
        {
            if (player == null || !player.IsConnected) return;
            string text = Message(key, player);
            if (arguments != null && arguments.Length != 0) text = string.Format(CultureInfo.InvariantCulture, text, arguments);
            player.ChatMessage(_config.General.Prefix + text);
        }

        protected override IReadOnlyDictionary<string, string> DefaultMessages
        {
            get
            {
                return new Dictionary<string, string>
                {
                    ["Shop.Price"] = "Price:",
                    ["Shop.Buy"] = "Buy recycler",
                    ["Shop.Bought"] = "You bought a recycler. Place it on a floor in your base.",
                    ["Placed"] = "Recycler placed. Hit it with a hammer, or look at it and type /recycler, to set it up.",
                    ["PickedUp"] = "Recycler picked up. Its upgrades are kept.",
                    ["Upgraded"] = "Upgraded to {0}.",
                    ["Done"] = "Your recycler has finished.",
                    ["Done.Full"] = "Your recycler stopped because its output is full.",
                    ["Link.Input"] = "Now open the box your recycler should take items from (30 seconds).",
                    ["Link.Output"] = "Now open the box your recycler should put results into (30 seconds).",
                    ["Link.Done"] = "Box linked.",
                    ["Menu.Settings"] = "Recycler settings",
                    ["Menu.Access"] = "Who can use it",
                    ["Menu.Options"] = "Options",
                    ["Menu.AutoStart"] = "Start when items go in",
                    ["Menu.Notify"] = "Tell me when done",
                    ["Menu.Keep"] = "Do not recycle",
                    ["Menu.Speed"] = "Speed",
                    ["Menu.Efficiency"] = "Efficiency",
                    ["Menu.Boxes"] = "Linked boxes",
                    ["Menu.Input"] = "Link input",
                    ["Menu.InputSet"] = "Input linked",
                    ["Menu.Output"] = "Link output",
                    ["Menu.OutputSet"] = "Output linked",
                    ["Menu.Unlink"] = "Unlink boxes",
                    ["Menu.Rotate"] = "Rotate",
                    ["Menu.Pickup"] = "Pick up",
                    ["Access.Owner"] = "Only me",
                    ["Access.Team"] = "My team",
                    ["Access.Building"] = "Cupboard",
                    ["Error.NoPermission"] = "You do not have permission to do that.",
                    ["Error.NotReady"] = "Recyclers are not available right now.",
                    ["Error.NoAccess"] = "You cannot use that.",
                    ["Error.Limit"] = "You already have as many recyclers as you are allowed.",
                    ["Error.BuildingBlocked"] = "You need building privilege here.",
                    ["Error.NeedsFloor"] = "Place the recycler on a floor or foundation.",
                    ["Error.NoRemove"] = "Placed recyclers cannot be removed. Use Pick up in the recycler settings.",
                    ["Error.NotEmpty"] = "Empty the recycler before picking it up.",
                    ["Error.TooFar"] = "That box is too far away (limit {0} metres).",
                    ["Error.CannotAfford"] = "You are short of: {0}.",
                    ["Error.LookAtRecycler"] = "Look at one of your own recyclers and try again.",
                    ["Error.LookAtShop"] = "Look at a vending machine and try again."
                };
            }
        }

        #endregion
    }
}
