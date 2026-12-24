using System;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;

namespace Oxide.Plugins
{
    [Info("RogueRustStackGuard", "RogueAssassin", "1.0.0")]
    [Description("Stops items that hold other items from being merged into a stack, which would destroy what is inside them.")]
    public sealed class RogueRustStackGuard : RogueRustPlugin
    {
        private const string PluginVersion = "1.0.0";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 0, 0);
        private Configuration _config;

        private sealed class Configuration
        {
            [JsonProperty("Enabled", Order = 10)] public bool Enabled = true;
            [JsonProperty("Do Not Stack Items That Hold Other Items (Hats With Fuel, Guns With Attachments)", Order = 20)] public bool Contents = true;
            [JsonProperty("Do Not Stack Guns With Ammo Loaded", Order = 30)] public bool Ammo = true;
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

        // The game checks stack size, skin, condition and a few other things when it merges two items, but never what is
        // inside them. Normally that cannot matter, because hats and guns do not stack. With larger stack sizes they do,
        // and the item that is merged away takes its contents with it. Answering false here keeps the two apart.
        private object CanStackItem(Item item, Item targetItem)
        {
            if (!_config.Enabled) return null;
            return Holds(item) || Holds(targetItem) ? (object)false : null;
        }

        // Two dropped items on the ground merge the same way.
        private object CanCombineDroppedItem(DroppedItem item, DroppedItem targetItem)
        {
            if (!_config.Enabled) return null;
            return (item != null && Holds(item.item)) || (targetItem != null && Holds(targetItem.item)) ? (object)false : null;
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