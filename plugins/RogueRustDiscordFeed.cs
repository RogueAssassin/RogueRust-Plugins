using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("RogueRustDiscordFeed", "RogueAssassin", "1.0.2")]
    [Description("Posts server events, such as raid bases, heli crashes and Bradley kills, to Discord through webhooks.")]
    public sealed class RogueRustDiscordFeed : RogueRustPlugin
    {
        private const string PluginVersion = "1.0.2";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 0, 2);
        private const string AdminPermission = "roguerustdiscordfeed.admin";
        [RoguePermission(Default = RoguePermissionLevel.Admin)] private const string AdminPermissionDeclaration = AdminPermission;

        private const string ServerOnline = "Server online";
        private const string RaidSpawned = "Raid base spawned";
        private const string RaidLooted = "Raid base looted";
        private const string HeliInbound = "Heli crash inbound";
        private const string HeliCrashed = "Heli crash landed";
        private const string CargoShipArrived = "Cargo Ship arrived";
        private const string Airdrop = "Airdrop";
        private const string BradleyDestroyed = "Bradley destroyed";
        private const string PatrolDestroyed = "Patrol Helicopter destroyed";

        private const int MaximumQueued = 30;
        private const int MaximumPerMessage = 10;

        private Configuration _config;
        private bool _ready;
        private bool _failureReported;
        private BaseEntity _crashingHelicopter;
        private readonly Dictionary<string, List<RogueDiscordEmbed>> _queued = new Dictionary<string, List<RogueDiscordEmbed>>(StringComparer.Ordinal);

        #region Configuration

        private sealed class Configuration
        {
            // A webhook URL lets anyone who has it post in the channel. It is never written to the log.
            [JsonProperty("Webhook URL (Empty = Off)", Order = 10)] public string Webhook = string.Empty;
            [JsonProperty("Name Shown On Messages", Order = 20)] public string Username = "RogueRust";
            [JsonProperty("Show The Map Grid Square", Order = 30)] public bool ShowGrid = true;
            [JsonProperty("Seconds To Collect Events Into One Message", Order = 40)] public float CollectSeconds = 5f;
            [JsonProperty("Events", Order = 50)] public Dictionary<string, EventSettings> Events = new Dictionary<string, EventSettings>();

            [JsonProperty("Version (DO NOT CHANGE)", Order = int.MaxValue)] public VersionNumber Version = CurrentVersion;
        }

        private sealed class EventSettings
        {
            [JsonProperty("Enabled")] public bool Enabled = true;
            // Null only in a configuration from before 1.0.1, which gets the default icon; empty means no icon.
            [JsonProperty("Icon (Emoji Or Discord Emoji Code, Empty = None)")] public string Icon;
            [JsonProperty("Webhook URL For This Event (Empty = Use The Main One)")] public string Webhook = string.Empty;
            [JsonProperty("Colour (Hex)")] public string Colour = "#607D8B";
        }

        private static Dictionary<string, EventSettings> DefaultEvents()
        {
            return new Dictionary<string, EventSettings>
            {
                { ServerOnline, new EventSettings { Icon = "\u2705", Colour = "#4CAF50" } },
                { RaidSpawned, new EventSettings { Icon = "\U0001F3F0", Colour = "#FF9100" } },
                { RaidLooted, new EventSettings { Icon = "\U0001F4B0", Colour = "#795548" } },
                { HeliInbound, new EventSettings { Icon = "\U0001F525", Colour = "#90A4AE" } },
                { HeliCrashed, new EventSettings { Icon = "\U0001F525", Colour = "#ECEFF1" } },
                { CargoShipArrived, new EventSettings { Icon = "\U0001F6A2", Colour = "#009688" } },
                { Airdrop, new EventSettings { Icon = "\U0001F4E6", Colour = "#33B2FF" } },
                { BradleyDestroyed, new EventSettings { Icon = "\U0001F6E1\uFE0F", Colour = "#9C27B0" } },
                { PatrolDestroyed, new EventSettings { Icon = "\U0001F681", Colour = "#D32F2F" } }
            };
        }

        protected override void LoadDefaultConfig()
        {
            _config = new Configuration { Events = DefaultEvents() };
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
            if (_config.Webhook == null) _config.Webhook = string.Empty;
            if (_config.Events == null) _config.Events = new Dictionary<string, EventSettings>();
            foreach (KeyValuePair<string, EventSettings> pair in DefaultEvents())
            {
                EventSettings existing;
                if (!_config.Events.TryGetValue(pair.Key, out existing) || existing == null) _config.Events[pair.Key] = pair.Value;
                else if (existing.Icon == null) existing.Icon = pair.Value.Icon;
            }
            _config.CollectSeconds = Mathf.Clamp(_config.CollectSeconds, 1f, 300f);

            _config.Version = CurrentVersion;
            SaveConfigIfChanged(_config, JsonConvert.SerializeObject(_config, Config.Settings), CurrentVersion);
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        #endregion

        #region Language

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                ["Server.Online"] = "The server is online.",
                ["Raid.Appeared"] = "{2} {0} raid base has appeared{1}.",
                ["Raid.Looted"] = "The {0} raid base{1} has been looted.",
                ["Heli.Inbound"] = "A damaged helicopter is on its way to crash.",
                ["Heli.Crashed"] = "A helicopter has crashed{0}.",
                ["Cargo.Arrived"] = "The Cargo Ship has arrived.",
                ["Airdrop"] = "An airdrop is on its way down{0}.",
                ["Bradley.Destroyed"] = "Bradley APC destroyed{0}{1}.",
                ["Patrol.Destroyed"] = "Patrol Helicopter shot down{0}{1}.",
                ["At"] = " at {0}",
                ["By"] = " by {0}",
                ["Test"] = "Test message from the server."
            }, this);
        }

        private string Text(string key, params object[] arguments)
        {
            return string.Format(CultureInfo.InvariantCulture, lang.GetMessage(key, this), arguments);
        }

        #endregion

        #region Game events

        // Cargo ships and crates restored from the save spawn during boot; nothing is posted until the server is up.
        private void OnServerInitialized(bool initial)
        {
            _ready = true;
            if (initial) Post(ServerOnline, Text("Server.Online"));
        }

        private void OnEntitySpawned(CargoShip ship)
        {
            if (_ready && ship != null) Post(CargoShipArrived, Text("Cargo.Arrived"));
        }

        private void OnEntitySpawned(SupplyDrop drop)
        {
            if (_ready && drop != null) Post(Airdrop, Text("Airdrop", At(drop.transform.position)));
        }

        private void OnEntityDeath(BradleyAPC bradley, HitInfo info)
        {
            if (bradley == null) return;
            Post(BradleyDestroyed, Text("Bradley.Destroyed", At(bradley.transform.position), By(bradley, info)));
        }

        private void OnEntityDeath(PatrolHelicopter helicopter, HitInfo info)
        {
            // The heli crash event's own helicopter has its own messages.
            if (helicopter == null || helicopter == _crashingHelicopter) return;
            Post(PatrolDestroyed, Text("Patrol.Destroyed", At(helicopter.transform.position), By(helicopter, info)));
        }

        private void OnRogueRaidBaseSpawned(string tier, Vector3 position)
        {
            Post(RaidSpawned, Text("Raid.Appeared", Safe(tier), At(position), Article(tier)));
        }

        private static string Article(string word)
        {
            return !string.IsNullOrEmpty(word) && "AEIOUaeiou".IndexOf(word[0]) >= 0 ? "An" : "A";
        }

        private void OnRogueRaidBaseLooted(string tier, Vector3 position)
        {
            Post(RaidLooted, Text("Raid.Looted", Safe(tier), At(position)));
        }

        private void OnHeliCrashStarted(BaseEntity helicopter, Vector3 site)
        {
            _crashingHelicopter = helicopter;
            // Where it will come down is not given away before it does.
            Post(HeliInbound, Text("Heli.Inbound"));
        }

        private void OnHeliCrashLanded(Vector3 site, string grid)
        {
            Post(HeliCrashed, Text("Heli.Crashed", At(site)));
        }

        #endregion

        #region Sending

        private string At(Vector3 position)
        {
            return _config.ShowGrid ? Text("At", GridReference(position)) : string.Empty;
        }

        private string By(BaseCombatEntity target, HitInfo info)
        {
            BasePlayer player = info != null ? info.InitiatorPlayer : null;
            if (player == null) player = target.lastAttacker as BasePlayer;
            return player == null || !player.userID.IsSteamId() ? string.Empty : Text("By", Safe(player.displayName));
        }

        private static readonly Regex Markdown = new Regex(@"([\\*_~`|>\[\]()#-])", RegexOptions.Compiled);

        // Player names are shown as plain text: no formatting, and no clickable links.
        private static string Safe(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return Markdown.Replace(text, @"\$1").Replace("://", ":\u200B//");
        }

        private static bool IsValidWebhook(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps &&
                (uri.Host == "discord.com" || uri.Host == "discordapp.com") &&
                uri.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.Ordinal);
        }

        private string WebhookFor(EventSettings settings)
        {
            string url = string.IsNullOrWhiteSpace(settings.Webhook) ? _config.Webhook : settings.Webhook;
            return (url ?? string.Empty).Trim();
        }

        private bool Post(string eventName, string text)
        {
            EventSettings settings;
            if (_config == null || !_config.Events.TryGetValue(eventName, out settings) || !settings.Enabled) return false;
            string url = WebhookFor(settings);
            if (!IsValidWebhook(url)) return false;

            List<RogueDiscordEmbed> embeds;
            if (!_queued.TryGetValue(url, out embeds))
            {
                _queued[url] = embeds = new List<RogueDiscordEmbed>();
                timer.Once(_config.CollectSeconds, () => Flush(url));
            }
            if (embeds.Count >= MaximumQueued) return false;
            embeds.Add(new RogueDiscordEmbed { Description = WithIcon(settings, text), Color = Colour(settings.Colour) });
            return true;
        }

        private static string WithIcon(EventSettings settings, string text)
        {
            return string.IsNullOrWhiteSpace(settings.Icon) ? text : settings.Icon.Trim() + " " + text;
        }

        private static int Colour(string hex)
        {
            int colour;
            return int.TryParse((hex ?? string.Empty).TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out colour)
                ? colour & 0xFFFFFF : 0x607D8B;
        }

        // Discord takes ten embeds in a message; the rest follow after another wait, which also keeps under its rate limit.
        private void Flush(string url)
        {
            List<RogueDiscordEmbed> embeds;
            if (!_queued.TryGetValue(url, out embeds)) return;
            int count = Math.Min(embeds.Count, MaximumPerMessage);
            Send(url, embeds.GetRange(0, count));
            embeds.RemoveRange(0, count);
            if (embeds.Count == 0) _queued.Remove(url);
            else timer.Once(_config.CollectSeconds, () => Flush(url));
        }

        private void Send(string url, List<RogueDiscordEmbed> embeds)
        {
            // An event's own webhook keeps the name and picture it was given in Discord.
            bool main = string.Equals(url, (_config.Webhook ?? string.Empty).Trim(), StringComparison.Ordinal);
            RogueDiscordWebhook message = new RogueDiscordWebhook
            {
                Username = !main || string.IsNullOrWhiteSpace(_config.Username) ? null : _config.Username,
                Embeds = embeds
            };
            Rogue.Discord.SendAsync(url, message, Name).ContinueWith(task =>
            {
                bool failed = task.IsFaulted || task.IsCanceled || !task.Result.Success;
                MainThread(() => Report(failed));
            });
        }

        // One warning when messages start failing, rather than one for every event.
        private void Report(bool failed)
        {
            if (failed && !_failureReported)
                LogWarning("Discord", "Discord did not accept a message. Check the webhook URL in the configuration.");
            _failureReported = failed;
        }

        #endregion

        #region Commands

        [RogueCommand("discordfeed",
            Description = "Shows the Discord feed's settings, or sends a test message.",
            Usage = "/discordfeed [test]", Category = "Administration",
            CooldownSeconds = 5, AllowChat = true, AllowConsole = true)]
        private RogueCommandResult DiscordFeedCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (!context.IsServer && player != null && !permission.UserHasPermission(player.UserIDString, AdminPermission) &&
                (player.net == null || player.net.connection == null || player.net.connection.authLevel < 2))
                return RogueCommandResult.Fail("You don't have permission to use this.");

            // Each webhook in use gets one test message.
            string[] urls = _config.Events.Values.Where(settings => settings.Enabled).Select(WebhookFor)
                .Where(IsValidWebhook).Distinct().ToArray();
            if (args != null && args.Length > 0 && args[0].ToLowerInvariant() == "test")
            {
                if (urls.Length == 0) return RogueCommandResult.Fail("No webhook URL is set.");
                foreach (string url in urls)
                {
                    // Lists what posts there, so a URL pasted against the wrong event shows up.
                    string carried = string.Join("\n", _config.Events.Where(pair => pair.Value.Enabled && WebhookFor(pair.Value) == url)
                        .Select(pair => WithIcon(pair.Value, pair.Key)).ToArray());
                    Send(url, new List<RogueDiscordEmbed> { new RogueDiscordEmbed { Description = Text("Test") + "\n" + carried, Color = 0x607D8B } });
                }
                return RogueCommandResult.Ok("Test sent to " + urls.Length + " webhook(s). Check Discord; a failure is written to the server log.");
            }

            int enabled = _config.Events.Values.Count(settings => settings.Enabled);
            return RogueCommandResult.Ok(urls.Length == 0
                ? "Discord feed is off: no webhook URL is set."
                : "Discord feed: " + enabled + " event(s) on, " + urls.Length + " webhook(s).");
        }

        #endregion

        private void Unload()
        {
            _queued.Clear();
        }
    }
}
