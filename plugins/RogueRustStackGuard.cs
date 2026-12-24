using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;

namespace Oxide.Plugins
{
    [Info("RogueRustStackGuard", "RogueAssassin", "1.2.0")]
    [Description("Stops items that hold other items from being merged into a stack, which would destroy what is inside them.")]
    public sealed class RogueRustStackGuard : RogueRustPlugin
    {
        private const string PluginVersion = "1.2.0";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 2, 0);
        private const string AdminPermission = "rogueruststackguard.admin";
        [RoguePermission(Default = RoguePermissionLevel.Admin)] private const string AdminPermissionDeclaration = AdminPermission;

        private Configuration _config;
        private int _blocked;
        private readonly HashSet<string> _never = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private sealed class Configuration
        {
            [JsonProperty("Enabled", Order = 10)] public bool Enabled = true;
            [JsonProperty("Do Not Stack Items That Hold Other Items (Hats With Fuel, Guns With Attachments)", Order = 20)] public bool Contents = true;
            [JsonProperty("Do Not Stack Guns With Ammo Loaded", Order = 30)] public bool Ammo = true;
            [JsonProperty("Items That Never Stack (Short Names; Skulls And Heads Are Trophies, And Each One Is Someone)", Order = 40)]
            public List<string> Never = new List<string> { "skull.human", "skull.wolf", "skull", "head.bag" };
            [JsonProperty("Do Not Stack Items Whose Name, Writing Or Stored Data Differ", Order = 50)] public bool Identity = true;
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

            if (_config.Never == null) _config.Never = new Configuration().Never;
            _never.Clear();
            foreach (string name in _config.Never)
                if (!string.IsNullOrWhiteSpace(name)) _never.Add(name.Trim());

            _config.Version = CurrentVersion;
            SaveConfigIfChanged(_config, JsonConvert.SerializeObject(_config, Config.Settings), CurrentVersion);
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        private void Init()
        {
            LogInformation("Lifecycle", Name + " " + PluginVersion + " initialized. Config=" + Name + ".json; Data=None; Lang=None");
        }

        private void OnServerInitialized()
        {
            LogInformation("Lifecycle", "Stack guard is " + Describe() + ".");
        }

        private string Describe()
        {
            if (!_config.Enabled) return "OFF (items that hold other items can be merged and lose what is inside)";
            return "ON (items that hold other items: " + (_config.Contents ? "protected" : "not protected") +
                   "; guns with ammo loaded: " + (_config.Ammo ? "protected" : "not protected") +
                   "; " + _never.Count + " item(s) never stack; named or written items: " + (_config.Identity ? "kept apart" : "not checked") + ")";
        }

        // /stackguard (in chat) or stackguard (server console): shows whether the guard is on, and turns it on or off.
        [RogueCommand("stackguard", Description = "Shows or changes whether items that hold other items are kept from stacking.",
            Usage = "stackguard [on|off|status]", Category = "Administration", Permission = AdminPermission,
            AllowChat = true, AllowConsole = true)]
        private RogueCommandResult StackGuardCommand(RogueCommandContext context, string[] args)
        {
            string choice = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "status";
            if (choice == "on" || choice == "off")
            {
                _config.Enabled = choice == "on";
                SaveConfig();
                LogInformation("Lifecycle", "Stack guard switched " + choice.ToUpperInvariant() + " from a command.");
            }
            else if (choice != "status") return RogueCommandResult.Fail("Use stackguard on, stackguard off or stackguard status.");

            return RogueCommandResult.Ok(Name + " " + PluginVersion + " is loaded. Guard is " + Describe() + ". Merges stopped since it loaded: " + _blocked + ".");
        }

        // The game checks stack size, skin, condition and a few other things when it merges two items, but never what is
        // inside them. Normally that cannot matter, because hats and guns do not stack. With larger stack sizes they do,
        // and the item that is merged away takes its contents with it. Answering false here keeps the two apart.
        private object CanStackItem(Item item, Item targetItem)
        {
            if (!_config.Enabled) return null;
            if (!Apart(item, targetItem)) return null;
            _blocked++;
            return false;
        }

        // Two dropped items on the ground merge the same way.
        private object CanCombineDroppedItem(DroppedItem item, DroppedItem targetItem)
        {
            if (!_config.Enabled) return null;
            if (item == null || targetItem == null || !Apart(item.item, targetItem.item)) return null;
            _blocked++;
            return false;
        }

        private bool Apart(Item item, Item target)
        {
            if (item == null || target == null) return false;
            if (Holds(item) || Holds(target)) return true;
            if (item.info != null && _never.Contains(item.info.shortname)) return true;
            // Merging keeps one item's name, writing and data and throws the other's away.
            return _config.Identity && (!Same(item.name, target.name) || !Same(item.text, target.text) || HasOwnData(item) || HasOwnData(target));
        }

        private static bool Same(string left, string right)
        {
            return string.Equals(left ?? string.Empty, right ?? string.Empty, StringComparison.Ordinal);
        }

        private static bool HasOwnData(Item item)
        {
            return item.instanceData != null && item.instanceData.subEntity.IsValid;
        }

        private bool Holds(Item item)
        {
            if (item == null) return false;
            if (_config.Contents)
            {
                ItemContainer inside = item.contents;
                if (inside != null && inside.itemList != null && inside.itemList.Count != 0) return true;
            }
            if (_config.Ammo)
            {
                BaseProjectile gun = item.GetHeldEntity() as BaseProjectile;
                if (gun != null && gun.primaryMagazine != null && gun.primaryMagazine.contents > 0) return true;
            }
            return false;
        }
    }
}