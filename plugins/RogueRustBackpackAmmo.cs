using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;

namespace Oxide.Plugins
{
    [Info("RogueRustBackpackAmmo", "RogueAssassin", "1.0.1")]
    [Description("Moves ammo from the worn backpack into the inventory when the held weapon runs out.")]
    public sealed class RogueRustBackpackAmmo : RogueRustPlugin
    {
        private const string PluginVersion = "1.0.1";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 0, 1);
        private const string PlayerDataKey = "RogueRustBackpackAmmo/player-options";
        private const string UsePermission = "roguerustbackpackammo.use";
        [RoguePermission(Default = RoguePermissionLevel.Player)] private const string UsePermissionDeclaration = UsePermission;

        private Configuration _config;
        private StoredData _data = new StoredData();

        private sealed class Configuration
        {
            [JsonProperty("Enabled", Order = 10)] public bool Enabled = true;
            [JsonProperty("Version (DO NOT CHANGE)", Order = int.MaxValue)] public VersionNumber Version = CurrentVersion;
        }

        private sealed class StoredData
        {
            public HashSet<ulong> TurnedOff = new HashSet<ulong>();
        }

        protected override void LoadDefaultConfig()
        {
            _config = new Configuration();
            SaveConfig();
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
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

            _config.Version = CurrentVersion;
            SaveConfigIfChanged(_config, JsonConvert.SerializeObject(_config, Config.Settings), CurrentVersion);
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        private void Init()
        {
            _data = LoadData(PlayerDataKey, delegate { return new StoredData(); }) ?? new StoredData();
            if (_data.TurnedOff == null) _data.TurnedOff = new HashSet<ulong>();
        }

        [RogueCommand("backpackammo",
            Description = "Turns taking ammo from your backpack on or off.",
            Usage = "/backpackammo [on|off]", Category = "Inventory",
            CooldownSeconds = 0.5, AllowConsole = false)]
        private RogueCommandResult BackpackAmmoCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null) return RogueCommandResult.Fail("This command is player-only.");
            if (!permission.UserHasPermission(player.UserIDString, UsePermission))
                return RogueCommandResult.Fail("You don't have permission to use this.");

            string choice = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "status";
            if (choice == "on" || choice == "off")
            {
                bool changed = choice == "on" ? _data.TurnedOff.Remove(player.userID) : _data.TurnedOff.Add(player.userID);
                if (changed) SaveDataInBackground(PlayerDataKey, _data);
            }
            else if (choice != "status") return RogueCommandResult.Fail("Use /backpackammo on or /backpackammo off.");

            if (!_config.Enabled) return RogueCommandResult.Ok("Backpack ammo is switched off on this server.");
            return RogueCommandResult.Ok("Backpack ammo is " + (_data.TurnedOff.Contains(player.userID) ? "OFF" : "ON") + " for you.");
        }

        // The game only reloads from the main inventory and hotbar, on the server and on the player's screen. So the
        // ammo is moved out of the backpack at the moments a player would need it, rather than read from inside it.
        private void OnWeaponFired(BaseProjectile projectile, BasePlayer player, ItemModProjectile mod, ProtoBuf.ProjectileShoot shoot)
        {
            TopUp(player);
        }

        private void OnRocketLaunched(BasePlayer player, BaseEntity entity)
        {
            TopUp(player);
        }

        private void OnMagazineReload(BaseProjectile projectile, IAmmoContainer source, BasePlayer player)
        {
            // The reload has not taken its ammo yet; look again once it has.
            if (player != null) NextTick(() => TopUp(player));
        }

        private void OnActiveItemChanged(BasePlayer player, Item oldItem, Item newItem)
        {
            if (player != null && newItem != null) NextTick(() => TopUp(player));
        }

        // Catches ammo that was put in the backpack while the weapon was already in hand.
        private void OnPlayerInput(BasePlayer player, InputState input)
        {
            if (input != null && input.WasJustPressed(BUTTON.RELOAD)) TopUp(player);
        }

        // Moves one stack of the loaded ammo type, and only when none of that type is left outside the backpack.
        private void TopUp(BasePlayer player)
        {
            if (_config == null || !_config.Enabled) return;
            if (player == null || player.IsDestroyed || player.IsNpc || !player.userID.IsSteamId()) return;
            if (player.IsDead() || player.IsSleeping() || player.IsWounded()) return;

            BaseProjectile weapon = player.GetHeldEntity() as BaseProjectile;
            ItemDefinition ammo = weapon != null && weapon.primaryMagazine != null ? weapon.primaryMagazine.ammoType : null;
            if (ammo == null) return;

            PlayerInventory inventory = player.inventory;
            if (inventory == null || inventory.FindItemByItemID(ammo.itemid, false) != null) return;

            ItemContainer backpack = inventory.GetContainer(PlayerInventory.Type.BackpackContents);
            if (backpack == null || backpack.IsLocked()) return;
            Item stack = backpack.FindItemByItemID(ammo.itemid);
            if (stack == null) return;

            if (_data.TurnedOff.Contains(player.userID)) return;
            if (!permission.UserHasPermission(player.UserIDString, UsePermission)) return;

            // With a full inventory neither move succeeds and the stack stays where it is.
            if (!stack.MoveToContainer(inventory.containerMain)) stack.MoveToContainer(inventory.containerBelt);
        }
    }
}
