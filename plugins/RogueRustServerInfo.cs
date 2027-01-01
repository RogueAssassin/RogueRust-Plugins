using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Ext.RogueRust.Plugins;
using Oxide.Ext.RogueRust.SDK;
using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("RogueRustServerInfo", "RogueAssassin", "1.7.0")]
    [Description("In-game server information and command reference panel. Players see player commands; admins also see the admin list.")]
    public sealed class RogueRustServerInfo : RogueRustPlugin
    {
        [RoguePermission(Default = RoguePermissionLevel.Admin)]
        private const string AdminPermission = "roguerustserverinfo.admin";
        private const string PluginVersion = "1.7.0";
        private static readonly VersionNumber CurrentVersion = new VersionNumber(1, 7, 0);

        // The menu is three layers so that only the part that changed is resent: the backdrop is drawn once
        // when the menu opens, the bars on a tab or category change, and the content with them.
        private const string UiRoot = "RogueRustServerInfo.Main";
        private const string UiNav = "RogueRustServerInfo.Nav";
        private const string UiContent = "RogueRustServerInfo.Content";
        private const string UiCursor = "RogueRustServerInfo.Cursor";
        private const string BlurMaterial = "assets/content/ui/uibackgroundblur-ingamemenu.mat";
        private const string BoldFont = "robotocondensed-bold.ttf";
        private const string TextFont = "robotocondensed-regular.ttf";
        private const string Transparent = "0 0 0 0";

        private const string AudienceDefault = "Default";
        private const string AudienceAdmin = "Admin";
        private const int TabInfo = 0;
        private const int TabCommands = 1;
        private const int TabAdmin = 2;
        private const int TabFeatures = 3;
        private const int MaximumInfoLines = 16;
        private const int MaximumLinks = 3;

        private Configuration _config;
        private readonly Dictionary<ulong, ViewState> _views = new Dictionary<ulong, ViewState>();
        private readonly List<CommandEntry> _defaultCommands = new List<CommandEntry>();
        private readonly List<CommandEntry> _adminCommands = new List<CommandEntry>();
        private readonly List<FeatureEntry> _features = new List<FeatureEntry>();
        private readonly HashSet<string> _listedCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<ulong> _tipShown = new HashSet<ulong>();
        private readonly HashSet<ulong> _tipVisible = new HashSet<ulong>();

        #region Configuration

        private sealed class Configuration
        {
            [JsonProperty("General Settings", Order = 10)]
            public GeneralSettings General = new GeneralSettings();

            [JsonProperty("Game Tip", Order = 15)]
            public GameTipSettings GameTip = new GameTipSettings();

            [JsonProperty("Colours (F1 menu style; red green blue alpha, each 0-1)", Order = 18)]
            public ThemeSettings Theme = new ThemeSettings();

            [JsonProperty("Information Lines (start a line with # for a heading)", Order = 20)]
            public List<string> InfoLines = DefaultInfoLines();

            [JsonProperty("Links (shown at the bottom of the Information tab; an empty address hides one)", Order = 22)]
            public List<LinkEntry> Links = DefaultLinks();

            [JsonProperty("Server Features (shown on the Features tab)", Order = 25)]
            public List<FeatureEntry> Features = DefaultFeatures();

            [JsonProperty("Commands", Order = 30)]
            public List<CommandEntry> Commands = DefaultCommands();

            [JsonProperty("Version (DO NOT CHANGE)", Order = int.MaxValue)]
            public VersionNumber Version = CurrentVersion;
        }

        private sealed class LinkEntry
        {
            [JsonProperty("Name")]
            public string Name = string.Empty;

            [JsonProperty("Address")]
            public string Address = string.Empty;
        }

        private static List<LinkEntry> DefaultLinks()
        {
            return new List<LinkEntry> { new LinkEntry { Name = "Discord" } };
        }

        private sealed class GeneralSettings
        {
            [JsonProperty("Panel Title")]
            public string Title = "{server.name}";

            [JsonProperty("Panel Subtitle")]
            public string Subtitle = "SERVER INFORMATION  •  COMMANDS";

            [JsonProperty("Panel Footer")]
            public string Footer = "Type /info at any time to open this panel.";

            [JsonProperty("Commands Per Page")]
            public int CommandsPerPage = 10;

            [JsonProperty("Treat Auth Level 2 (Owner) As Admin")]
            public bool AuthLevelIsAdmin = true;

            [JsonProperty("Hide Player Commands The Player Lacks Permission For")]
            public bool HideWithoutPermission = true;

            [JsonProperty("Add Newly Registered RogueRust Commands To The Commands List Automatically")]
            public bool AutoAddCommands = true;

            [JsonProperty("Open Panel When A Player Connects")]
            public bool OpenOnConnect = false;
        }

        private sealed class GameTipSettings
        {
            [JsonProperty("Enabled")]
            public bool Enabled = true;

            [JsonProperty("Message")]
            public string Message = "Type <color=#C4FF00>/info</color> to open the server menu and see what {server.name} offers.";

            [JsonProperty("Staff Notice (under the message, \\n starts a new line; empty = off)")]
            public string StaffNotice = "Our server staff load in with default player permissions.\nThey must log in via RCON to grant themselves their powers\nas everything is logged for any issues or enquiries.";

            [JsonProperty("Delay After Waking Up (Seconds)")]
            public float DelaySeconds = 4f;

            [JsonProperty("Display Seconds")]
            public float DisplaySeconds = 12f;

            [JsonProperty("Show Again Every (Minutes, 0 = Once Per Connection)")]
            public float RepeatMinutes = 0f;
        }

        // Defaults match the RogueRust administration menu.
        private sealed class ThemeSettings
        {
            [JsonProperty("World Dimming Behind The Menu (0-1)")]
            public float WorldDimming = 0.45f;

            [JsonProperty("Top Bar")] public string Bar = "0 0 0 0.75";
            [JsonProperty("Button")] public string Button = "0.12 0.12 0.114 0.85";
            [JsonProperty("Selected Button")] public string Selected = "0.365 0.447 0.224 0.9";
            [JsonProperty("Selected Button Text")] public string SelectedText = "0.89 0.94 0.79 1";
            [JsonProperty("Panel")] public string Panel = "0.035 0.035 0.031 0.6";
            [JsonProperty("Cell")] public string Cell = "0.095 0.095 0.09 0.7";
            [JsonProperty("Text")] public string Text = "0.89 0.86 0.81 1";
            [JsonProperty("Muted Text")] public string MutedText = "0.55 0.53 0.49 1";
            [JsonProperty("Scroll Bar")] public string ScrollBar = "0.69 0.24 0.18 1";
        }

        private sealed class FeatureEntry
        {
            [JsonProperty("Name")]
            public string Name = string.Empty;

            [JsonProperty("Description")]
            public string Description = string.Empty;

            [JsonProperty("Plugin (optional, the entry is hidden while this plugin is not loaded)")]
            public string Plugin = string.Empty;
        }

        private static FeatureEntry Feature(string plugin, string name, string description)
        {
            return new FeatureEntry { Plugin = plugin, Name = name, Description = description };
        }

        private static List<FeatureEntry> DefaultFeatures()
        {
            return new List<FeatureEntry>
            {
                Feature("", "Custom Server DLL", "Built in-house for RogueRust, tuned for performance and optimisation."),
                Feature("RogueRustAdminMenu", "Admin Menu", "Staff tools to look after the server and help players."),
                Feature("RogueRustBlueprintManager", "Blueprint Manager", "Lets staff unlock, remove and reset blueprints."),
                Feature("RogueRustBuildingManager", "Building Manager", "Upgrade, downgrade, skin and wallpaper a whole base. /bm"),
                Feature("RogueRustCraftingController", "Crafting Controller", "Server-set crafting speed, workbench levels and blocked items."),
                Feature("RogueRustCustomPlayerMessages", "Player Messages", "Join and leave messages, and who is online. /players"),
                Feature("RogueRustDayNightScheduler", "Day and Night", "Set lengths for daytime and night-time."),
                Feature("RogueRustDeathNotes", "Death Notes", "On-screen kill feed you can adjust or hide. /dn"),
                Feature("RogueRustDeployableItems", "Base Recycler", "Buy a recycler from a merchant and place it at home. /recycler"),
                Feature("RogueRustEventDirector", "Event Director", "Scheduled airdrops, heli, Bradley, Chinook and cargo ship."),
                Feature("RogueRustFuelStackOptimizer", "Fuel Stacks", "Optimised fuel stacks in fuel containers."),
                Feature("RogueRustFurnaceSplitter", "Furnace Splitter", "Splits ore and fuel evenly and shows the time left. /fs"),
                Feature("RogueRustGridPower", "Grid Power", "Working streetlights and power from the grid."),
                Feature("RogueRustHackableCrateTracker", "Crate Tracker", "Announces who hacks and loots locked crates."),
                Feature("RogueRustHeliCrash", "Heli Crash", "A crippled helicopter crashes; fight for the loot. /helicrash"),
                Feature("RogueRustHeliLeashControl", "Heli Leash", "A damaged patrol helicopter stays near whoever is attacking it."),
                Feature("RogueRustRaidBases", "Raid Bases", "Defended bases appear around the map; raid them for loot. /raidbase"),
                Feature("RogueRustLocker", "Locker", "Auto lock and auto close for your doors and boxes, and team and clan access to your locks and cupboards. /locker"),
                Feature("RogueRustRandoSpawns", "Random Spawns", "Respawn at varied, safe places around the map."),
                Feature("RogueRustRemovalTool", "Removal Tool", "Remove your own building parts and deployables. /remove"),
                Feature("RogueRustServerInfo", "Server Info", "This panel: server details, features and commands. /info"),
                Feature("RogueRustServerRestarter", "Scheduled Restarts", "Planned restarts with clear warnings. /serverrestart"),
                Feature("RogueRustSkins", "Skins", "Pick skins for items, deployables and your base. /skin"),
                Feature("RogueRustTurretLimitOverride", "Turret Limits", "Server-set limit on auto turrets placed close together.")
            };
        }

        private sealed class CommandEntry
        {
            [JsonProperty("Command")]
            public string Command = string.Empty;

            [JsonProperty("Description")]
            public string Description = string.Empty;

            [JsonProperty("Usage")]
            public string Usage = string.Empty;

            [JsonProperty("Category")]
            public string Category = "General";

            [JsonProperty("Audience (Default or Admin)")]
            public string Audience = AudienceDefault;

            [JsonProperty("Required Permission (optional)")]
            public string Permission = string.Empty;

            [JsonProperty("Plugin (optional, the entry is hidden while this plugin is not loaded)")]
            public string Plugin = string.Empty;

            [JsonProperty("Show In Panel")]
            public bool Show = true;
        }

        private static CommandEntry Entry(string plugin, string audience, string category, string command, string usage, string description, string permission = "", bool show = true)
        {
            return new CommandEntry
            {
                Command = command,
                Description = description,
                Usage = usage,
                Category = category,
                Audience = audience,
                Permission = permission,
                Plugin = plugin,
                Show = show
            };
        }

        // The information page shipped before 1.2.0. A config still holding it is moved to the new page.
        private static List<string> OldInfoLines()
        {
            return new List<string>
            {
                "# Welcome, {player.name}", "You are playing on {server.name}.",
                "Players online: {players.online} / {players.max}", "", "# Getting started",
                "Open the Commands tab to see every command available to you.",
                "Type /info at any time to open this panel again.", "", "# Rules",
                "Edit these lines in oxide/config/RogueRustServerInfo.json."
            };
        }

        private static List<string> DefaultInfoLines()
        {
            return new List<string>
            {
                "# Welcome, {player.name}",
                "You are playing on {server.name}.",
                "Players online: {players.online} / {players.max}",
                "",
                "# Powered by RogueRust",
                "A custom-built server-side DLL, tuned for performance and optimisation,",
                "with our own mods built on top of it. Nothing to download: just play.",
                "",
                "# Getting started",
                "Open the Features tab to see what this server offers.",
                "Open the Commands tab to see every command available to you.",
                "Type /info at any time to open this panel again.",
                "",
                "# Rules",
                "Play fair and respect other players."
            };
        }

        private static List<CommandEntry> DefaultCommands()
        {
            const string D = AudienceDefault;
            const string A = AudienceAdmin;
            const string Info = "RogueRustServerInfo";
            const string Restart = "RogueRustServerRestarter";
            const string Messages = "RogueRustCustomPlayerMessages";
            const string Notes = "RogueRustDeathNotes";
            const string Removal = "RogueRustRemovalTool";
            const string Furnace = "RogueRustFurnaceSplitter";
            const string Skins = "RogueRustSkins";
            const string Menu = "RogueRustAdminMenu";
            const string Blueprints = "RogueRustBlueprintManager";
            const string Crafting = "RogueRustCraftingController";
            const string DayNight = "RogueRustDayNightScheduler";
            const string Spawns = "RogueRustRandoSpawns";
            const string Events = "RogueRustEventDirector";
            const string Fuel = "RogueRustFuelStackOptimizer";
            const string Grid = "RogueRustGridPower";
            const string Turrets = "RogueRustTurretLimitOverride";
            const string Crash = "RogueRustHeliCrash";
            const string Building = "RogueRustBuildingManager";
            const string Recycler = "RogueRustDeployableItems";
            return new List<CommandEntry>
            {
                // Player commands
                Entry(Info, D, "Server", "info", "/info", "Opens this server information panel."),
                Entry(Info, D, "Server", "commands", "/commands", "Opens this panel on the command list."),
                Entry(Restart, D, "Server", "serverrestart", "/serverrestart", "Shows the next scheduled server restart.", "roguerustserverrestarter.use"),
                Entry(Crash, D, "Events", "helicrash", "/helicrash", "Shows the active helicopter crash site, how far it is and how long it has left."),
                Entry("RogueRustRaidBases", D, "Events", "raidbase", "/raidbase", "Lists the raid bases that are up and where they are.", "roguerustraidbases.use"),
                Entry("RogueRustLocker", D, "Building", "teamaccess", "/teamaccess [on|off]", "Turns sharing your locks and cupboards with your team and clan on or off.", "roguerustteamaccess.use"),
                Entry("RogueRustLocker", D, "Building", "locker", "/locker", "Opens your auto lock, auto close and sharing settings.", "roguerustlocker.use"),
                Entry("RogueRustLocker", D, "Building", "autolock", "/autolock [on|off|code 1234]", "Fits a code lock to doors and boxes as you build them.", "roguerustlocker.use"),
                Entry("RogueRustLocker", D, "Building", "autoclose", "/autoclose [on|off|seconds]", "Closes your doors again a few seconds after they are opened.", "roguerustlocker.use"),
                Entry(Messages, D, "Players", "online", "/online", "Shows the number of online players."),
                Entry(Messages, D, "Players", "players", "/players", "Lists online players."),
                Entry(Notes, D, "Combat", "dn", "/dn [on|off|toggle|teamonly|teamoff|meters|feet|yards]", "Controls Death Notes visibility, team mode and distance units."),
                Entry(Removal, D, "Building", "remove", "/remove [seconds|off]", "Enables or disables the removal tool.", "roguerustremovaltool.normal"),
                Entry(Recycler, D, "Recycling", "recycler", "/recycler", "Opens the settings of the recycler you are looking at.", "roguerustdeployableitems.use"),
                Entry(Building, D, "Building", "bm", "/bm", "Opens the building manager: target grade, auto grade, hammer grading, skins and wallpaper.", "roguerustbuildingmanager.use"),
                Entry(Building, D, "Building", "up", "/up [wood|stone|metal|hqm]", "Upgrades the whole building you are looking at or standing in.", "roguerustbuildingmanager.bulk"),
                Entry(Building, D, "Building", "down", "/down [twig|wood|stone|metal]", "Downgrades the whole building you are looking at or standing in.", "roguerustbuildingmanager.bulk"),
                Entry(Furnace, D, "Furnace", "fs", "/fs [on|off]", "Shows or toggles Furnace Splitter for you.", "roguerustfurnacesplitter.use"),
                Entry(Skins, D, "Skins", "skin", "/skin", "Opens the skin browser.", "roguerustskins.use"),
                Entry(Skins, D, "Skins", "skins", "/skins", "Opens the skin menu.", "roguerustskins.use"),
                Entry(Skins, D, "Skins", "skinitem", "/skinitem", "Skins the item you are holding or looking at.", "roguerustskins.items"),
                Entry(Skins, D, "Skins", "skincraft", "/skincraft", "Toggles applying your skin set to crafted items.", "roguerustskins.craft"),
                Entry(Skins, D, "Skins", "skininv", "/skininv", "Applies your skin set to your inventory.", "roguerustskins.inventory"),
                Entry(Skins, D, "Skins", "skincon", "/skincon", "Applies your skin set to the container you are looting.", "roguerustskins.container"),
                Entry(Skins, D, "Skins", "skinset", "/skinset", "Selects or edits one of your skin sets.", "roguerustskins.use"),
                Entry(Skins, D, "Skins", "skinsets", "/skinsets", "Lists your skin sets.", "roguerustskins.use"),
                Entry(Skins, D, "Skins", "skinsetname", "/skinsetname <set> <name>", "Renames one of your skin sets.", "roguerustskins.use"),
                Entry(Skins, D, "Skins", "skinauto", "/skinauto", "Toggles automatic skinning of items you pick up.", "roguerustskins.auto"),
                Entry(Skins, D, "Skins", "skinteam", "/skinteam", "Shares your skin set with your team.", "roguerustskins.team"),
                Entry(Skins, D, "Skins", "skinbase", "/skinbase", "Applies your skin set to your base.", "roguerustskins.base"),
                Entry(Skins, D, "Skins", "skinall", "/skinall", "Applies your skin set to everything you own nearby.", "roguerustskins.all"),
                Entry(Skins, D, "Skins", "skinsearch", "/skinsearch <text>", "Searches the skin catalogue."),
                Entry(Skins, D, "Skins", "skinrecent", "/skinrecent", "Shows your recently used skins."),
                Entry(Skins, D, "Skins", "skinfav", "/skinfav", "Shows or edits your favourite skins."),
                Entry(Skins, D, "Skins", "skinrequest", "/skinrequest <workshopID>", "Requests a workshop skin to be added.", "roguerustskins.request"),
                Entry(Skins, D, "Skins", "skincollection", "/skincollection <collectionID>", "Imports a workshop collection.", "roguerustskins.collection"),

                // Console plumbing used by the Furnace Splitter panel. Listed hidden so it is not added automatically.
                Entry(Furnace, D, "Furnace", "furnacesplitter.enabled", "furnacesplitter.enabled [true|false]", "Gets or sets Furnace Splitter for you.", "", false),
                Entry(Furnace, D, "Furnace", "furnacesplitter.totalstacks", "furnacesplitter.totalstacks [count]", "Gets or sets input stacks for the furnace you are looting.", "", false),
                Entry(Furnace, D, "Furnace", "furnacesplitter.trim", "furnacesplitter.trim", "Returns excess fuel from the furnace you are looting.", "", false),

                // Admin commands
                Entry(Menu, A, "Administration", "admin", "/admin", "Opens the RogueRust administration menu."),
                Entry(Menu, A, "Administration", "vanish", "/vanish", "Toggles admin vanish."),
                Entry(Removal, A, "Building", "remove", "/remove [admin|structure|all|external]", "Removal tool admin modes."),
                Entry(Blueprints, A, "Blueprints", "bpreset", "/bpreset <player>", "Resets a player's blueprints."),
                Entry(Blueprints, A, "Blueprints", "bpunlockall", "/bpunlockall <player>", "Unlocks all available blueprints for a player."),
                Entry(Blueprints, A, "Blueprints", "bpunlock", "/bpunlock <player> <item.shortname> [...]", "Unlocks one or more blueprints for a player."),
                Entry(Blueprints, A, "Blueprints", "bpremove", "/bpremove <player> <item.shortname> [...]", "Removes unlocked blueprints from a player."),
                Entry(Blueprints, A, "Blueprints", "bpwipeall", "/bpwipeall", "Resets blueprints for all known players."),
                Entry(Crafting, A, "Crafting", "craftrate", "/craftrate [multiplier]", "View or set the global crafting rate."),
                Entry(Crafting, A, "Crafting", "crafttime", "/crafttime <item> [seconds|default]", "View or set an item's craft time."),
                Entry(Crafting, A, "Crafting", "blockitem", "/blockitem <item>", "Blocks an item from crafting and research."),
                Entry(Crafting, A, "Crafting", "unblockitem", "/unblockitem <item>", "Unblocks an item for crafting and research."),
                Entry(Crafting, A, "Crafting", "benchlvl", "/benchlvl <item> <0-3>", "Sets an item's workbench requirement."),
                Entry(Crafting, A, "Crafting", "setcraftskin", "/setcraftskin <item> <skinId>", "Sets the default crafting skin for an item."),
                Entry(DayNight, A, "World", "tod", "/tod [0-24|HH:MM|freeze|unfreeze]", "Shows or sets world time and freezes or unfreezes it."),
                Entry(DayNight, A, "World", "tod.freeze", "/tod.freeze", "Freezes world time at the current hour."),
                Entry(DayNight, A, "World", "tod.unfreeze", "/tod.unfreeze", "Resumes normal world time progression."),
                Entry(DayNight, A, "World", "daynight.daylength", "/daynight.daylength <1-1440>", "Sets the real-time day duration in minutes."),
                Entry(DayNight, A, "World", "daynight.nightlength", "/daynight.nightlength <1-1440>", "Sets the real-time night duration in minutes."),
                Entry(Spawns, A, "World", "showspawns", "/showspawns", "Displays generated random spawn points for 30 seconds.", "roguerustrandospawns.admin"),
                Entry(Spawns, A, "World", "randospawns.regenerate", "/randospawns.regenerate", "Regenerates random spawn points.", "roguerustrandospawns.admin"),
                Entry(Events, A, "Events", "rred.status", "/rred.status", "Shows event tracking and next-run status.", "roguerusteventdirector.admin"),
                Entry(Events, A, "Events", "rred.next", "/rred.next <plane|patrol|bradley|chinook|ship>", "Shows when an event is next scheduled.", "roguerusteventdirector.admin"),
                Entry(Events, A, "Events", "rred.spawn", "/rred.spawn <plane|patrol|bradley|chinook|ship>", "Immediately spawns a managed world event.", "roguerusteventdirector.admin"),
                Entry(Events, A, "Events", "rred.trigger", "/rred.trigger <plane|patrol|bradley|chinook|ship>", "Immediately triggers a managed world event.", "roguerusteventdirector.admin"),
                Entry(Events, A, "Events", "rred.delay", "/rred.delay <event> <minutes>", "Delays the next managed event.", "roguerusteventdirector.admin"),
                Entry(Events, A, "Events", "rred.reschedule", "/rred.reschedule [event|all]", "Generates a fresh timer for one or all managed events.", "roguerusteventdirector.admin"),
                Entry(Crash, A, "Events", "helicrash", "/helicrash start | here | at <x> <z> | stop | next [minutes]", "Starts, places, stops or reschedules the helicopter crash event.", "roguerusthelicrash.admin"),
                Entry(Fuel, A, "Fuel", "fuelstack.status", "/fuelstack.status", "Shows Fuel Stack Optimizer runtime status.", "roguerustfuelstackoptimizer.admin"),
                Entry(Fuel, A, "Fuel", "fuelstack.audit", "/fuelstack.audit", "Creates the grouped fuel-container audit.", "roguerustfuelstackoptimizer.admin"),
                Entry(Fuel, A, "Fuel", "fuelstack.fuels", "/fuelstack.fuels", "Lists recognised fuel item short names.", "roguerustfuelstackoptimizer.admin"),
                Entry(Fuel, A, "Fuel", "fuelstack.rescan", "/fuelstack.rescan", "Starts a background fuel-container rescan."),
                Entry(Fuel, A, "Fuel", "fuelstackaudit", "/fuelstackaudit", "Writes the grouped fuel audit to your F1 console.", "roguerustfuelstackoptimizer.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.help", "/rrgrid.help", "Shows GridPower administration and diagnostic commands.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.status", "/rrgrid.status", "Shows streetlight and native grid status.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.apply", "/rrgrid.apply", "Reapplies GridPower configuration.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.refresh", "/rrgrid.refresh", "Rebuilds streetlight references and reapplies state.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.grid", "/rrgrid.grid", "Shows the public-grid state and your grid cell.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.native", "/rrgrid.native", "Shows native power-grid access points and output policy.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.native.refresh", "/rrgrid.native.refresh", "Re-indexes native access points.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.native.inspect", "/rrgrid.native.inspect", "Inspects the nearest native access point.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.native.poles", "/rrgrid.native.poles [apply]", "Shows or re-runs pole transformer fitting.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.debug", "/rrgrid.debug", "Draws temporary markers for access points and streetlights.", "roguerustgridpower.admin"),
                Entry(Grid, A, "GridPower", "rrgrid.target", "/rrgrid.target", "Inspects the world object under your cursor.", "roguerustgridpower.admin"),
                Entry(Restart, A, "Server", "serverrestart.reload", "/serverrestart.reload", "Reloads restart configuration and reschedules.", "roguerustserverrestarter.admin"),
                Entry(Restart, A, "Server", "serverrestart.test", "/serverrestart.test", "Runs a 30-second restart countdown test.", "roguerustserverrestarter.admin"),
                Entry(Turrets, A, "Server", "turretlimit", "/turretlimit status | enabled <true|false> | radius <n> | max <n>", "Shows or changes turret interference limits."),
                Entry(Skins, A, "Skins", "skinrequests", "/skinrequests", "Reviews pending skin requests.", "roguerustskins.admin"),
                Entry(Skins, A, "Skins", "skinimport", "/skinimport <workshopID>", "Imports a workshop skin.", "roguerustskins.import"),
                Entry(Skins, A, "Skins", "skinremove", "/skinremove <skinID>", "Removes a skin from the catalogue.", "roguerustskins.import")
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
                // Keep the file that could not be read. The defaults are saved over the config below, and
                // without this copy one typo would cost the owner every setting they had made.
                try { System.IO.File.Copy(Config.Filename, Config.Filename + ".invalid", true); } catch { }
                LogError("Configuration", "Invalid configuration: " + exception.Message);
                _config = new Configuration();
            }

            if (_config == null) _config = new Configuration();
            if (_config.General == null) _config.General = new GeneralSettings();
            if (_config.GameTip == null) _config.GameTip = new GameTipSettings();
            if (_config.Theme == null) _config.Theme = new ThemeSettings();
            _config.Theme.WorldDimming = Math.Max(0f, Math.Min(_config.Theme.WorldDimming, 1f));
            _config.GameTip.DelaySeconds = Math.Max(0f, Math.Min(_config.GameTip.DelaySeconds, 120f));
            _config.GameTip.DisplaySeconds = Math.Max(2f, Math.Min(_config.GameTip.DisplaySeconds, 60f));
            _config.GameTip.RepeatMinutes = Math.Max(0f, _config.GameTip.RepeatMinutes);
            if (_config.InfoLines == null) _config.InfoLines = DefaultInfoLines();
            if (_config.Links == null) _config.Links = DefaultLinks();
            if (_config.Commands == null) _config.Commands = DefaultCommands();
            if (_config.Features == null) _config.Features = DefaultFeatures();
            _config.General.CommandsPerPage = Math.Max(4, Math.Min(_config.General.CommandsPerPage, 14));
            if (_config.Version < new VersionNumber(1, 1, 0)) UpgradeTo110();
            if (_config.Version < CurrentVersion)
            {
                if (_config.Version < new VersionNumber(1, 2, 0) && System.Linq.Enumerable.SequenceEqual(_config.InfoLines, OldInfoLines()))
                    _config.InfoLines = DefaultInfoLines();
                if (_config.Version < new VersionNumber(1, 3, 0) && !_config.Features.Exists(entry => entry != null && entry.Plugin == "RogueRustRaidBases"))
                    _config.Features.Add(DefaultFeatures().Find(entry => entry.Plugin == "RogueRustRaidBases"));
                if (_config.Version < new VersionNumber(1, 4, 0) && !_config.Features.Exists(entry => entry != null && entry.Plugin == "RogueRustLocker"))
                    _config.Features.Add(DefaultFeatures().Find(entry => entry.Plugin == "RogueRustLocker"));
                AddNewDefaultCommands(_config.Version);
                _config.Version = CurrentVersion;
            }

            SaveConfigIfChanged(_config, JsonConvert.SerializeObject(_config, Config.Settings), CurrentVersion);
            BuildCommandIndex();
        }

        // 1.1.0: the panel opens with /info instead of /help, and entries know which plugin they belong to.
        private void UpgradeTo110()
        {
            if (_config.GameTip.Message != null)
                _config.GameTip.Message = _config.GameTip.Message.Replace("/help", "/info");

            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CommandEntry entry in DefaultCommands())
                owners[NormalizeCommand(entry.Command)] = entry.Plugin;

            foreach (CommandEntry entry in _config.Commands)
            {
                string owner;
                if (entry != null && string.IsNullOrWhiteSpace(entry.Plugin) &&
                    owners.TryGetValue(NormalizeCommand(entry.Command), out owner))
                    entry.Plugin = owner;
            }
        }

        // Default entries added after the first release, keyed by EntryKey, with the version that added them.
        // Add a line here whenever DefaultCommands gains an entry.
        private static readonly Dictionary<string, VersionNumber> DefaultCommandsAddedIn = new Dictionary<string, VersionNumber>(StringComparer.OrdinalIgnoreCase)
        {
            ["default:bm"] = new VersionNumber(1, 1, 2),
            ["default:up"] = new VersionNumber(1, 1, 2),
            ["default:down"] = new VersionNumber(1, 1, 2),
            ["default:recycler"] = new VersionNumber(1, 2, 0),
            ["default:raidbase"] = new VersionNumber(1, 3, 0),
            ["default:locker"] = new VersionNumber(1, 4, 0),
            ["default:teamaccess"] = new VersionNumber(1, 4, 0),
            ["default:autolock"] = new VersionNumber(1, 4, 0),
            ["default:autoclose"] = new VersionNumber(1, 4, 0)
        };

        // Runs once per plugin update: appends only the defaults introduced after the config's version, so an
        // entry the owner deleted stays deleted across updates.
        private void AddNewDefaultCommands(VersionNumber storedVersion)
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CommandEntry entry in _config.Commands)
                if (entry != null) existing.Add(EntryKey(entry));

            foreach (CommandEntry entry in DefaultCommands())
            {
                string key = EntryKey(entry);
                VersionNumber addedIn;
                if (DefaultCommandsAddedIn.TryGetValue(key, out addedIn) && addedIn > storedVersion && existing.Add(key))
                    _config.Commands.Add(entry);
            }
        }

        private static string EntryKey(CommandEntry entry)
        {
            bool admin = string.Equals(entry.Audience, AudienceAdmin, StringComparison.OrdinalIgnoreCase);
            return (admin ? "admin:" : "default:") + NormalizeCommand(entry.Command);
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        private void BuildCommandIndex()
        {
            _defaultCommands.Clear();
            _adminCommands.Clear();
            _listedCommands.Clear();

            foreach (CommandEntry entry in _config.Commands)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Command)) continue;
                entry.Command = NormalizeCommand(entry.Command);
                entry.Description = entry.Description ?? string.Empty;
                entry.Usage = entry.Usage ?? string.Empty;
                entry.Category = string.IsNullOrWhiteSpace(entry.Category) ? "General" : entry.Category.Trim();
                entry.Permission = string.IsNullOrWhiteSpace(entry.Permission) ? string.Empty : entry.Permission.Trim();
                entry.Plugin = string.IsNullOrWhiteSpace(entry.Plugin) ? string.Empty : entry.Plugin.Trim();

                // Hidden entries still count as listed, so a command an owner switched off is not added again.
                _listedCommands.Add(entry.Command);
                if (!entry.Show || !IsPluginLoaded(entry.Plugin)) continue;

                if (string.Equals(entry.Audience, AudienceAdmin, StringComparison.OrdinalIgnoreCase)) _adminCommands.Add(entry);
                else _defaultCommands.Add(entry);
            }

            _defaultCommands.Sort(CompareEntries);
            _adminCommands.Sort(CompareEntries);
        }

        private bool IsPluginLoaded(string pluginName)
        {
            // The plugin manager is not available yet while the config is first read; the list is
            // rebuilt in OnServerInitialized.
            if (pluginName.Length == 0 || plugins == null) return true;
            Plugin plugin = plugins.Find(pluginName);
            return plugin != null && plugin.IsLoaded;
        }

        // Commands registered through RogueRust describe themselves, so they are written into the
        // config where an owner can edit, re-file or hide them. A command only goes on the player list
        // when RogueRust enforces a non-admin permission for it; without one its handler may still
        // restrict access internally, so it starts on the admin list until an owner moves it.
        private bool AddRegisteredCommands()
        {
            bool added = false;
            foreach (RogueCommandDescriptor descriptor in Rogue.Commands.GetHelp(null, RogueCommandSource.Chat))
            {
                bool listed = false;
                foreach (string name in descriptor.Names)
                {
                    if (!_listedCommands.Contains(NormalizeCommand(name))) continue;
                    listed = true;
                    break;
                }
                if (listed) continue;

                RogueCommandAttribute metadata = descriptor.Metadata;
                string command = NormalizeCommand(descriptor.Name);
                string required = (metadata.Permission ?? string.Empty).Trim();
                bool adminOnly = metadata.AdminOnly || required.Length == 0 ||
                                 required.IndexOf("admin", StringComparison.OrdinalIgnoreCase) >= 0;

                _config.Commands.Add(new CommandEntry
                {
                    Command = command,
                    Description = metadata.Description ?? string.Empty,
                    Usage = string.IsNullOrWhiteSpace(metadata.Usage) ? "/" + command : metadata.Usage,
                    Category = string.IsNullOrWhiteSpace(metadata.Category) ? "General" : metadata.Category,
                    Audience = adminOnly ? AudienceAdmin : AudienceDefault,
                    Permission = required,
                    Plugin = descriptor.OwnerName ?? string.Empty
                });
                _listedCommands.Add(command);
                added = true;
            }
            return added;
        }

        private void RefreshCommands()
        {
            if (_config.General.AutoAddCommands && AddRegisteredCommands()) SaveConfig();
            BuildCommandIndex();
            BuildFeatureList();
        }

        // Features follow which plugins are loaded, like the command list.
        private void BuildFeatureList()
        {
            _features.Clear();
            foreach (FeatureEntry entry in _config.Features)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Name)) continue;
                if (!IsPluginLoaded(entry.Plugin)) continue;
                _features.Add(entry);
            }
            _features.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static int CompareEntries(CommandEntry left, CommandEntry right)
        {
            // One list from A to Z by command. The category is still shown beside each row.
            int order = string.Compare(left.Command, right.Command, StringComparison.OrdinalIgnoreCase);
            return order != 0 ? order : string.Compare(left.Category, right.Category, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeCommand(string command)
        {
            return (command ?? string.Empty).Trim().TrimStart('/');
        }

        #endregion

        #region Lifecycle

        // How much of the screen the menu covers for each size a player can pick. Kept until the plugin reloads.
        private static readonly float[] SizeShare = { 0.68f, 0.84f, 1f };
        private static readonly string[] SizeNames = { "SMALL", "MEDIUM", "LARGE" };
        private const int SizeLarge = 2;
        private readonly Dictionary<ulong, int> _sizes = new Dictionary<ulong, int>();

        private sealed class ViewState
        {
            public bool Open;
            public int Tab = TabInfo;
            public string Category = string.Empty;
        }

        private void Init()
        {
        }

        private void OnServerInitialized()
        {
            RefreshCommands();
            LogInformation("Commands",
                "Listing " + _defaultCommands.Count + " player and " + _adminCommands.Count + " admin commands for the loaded plugins.");

            bool tips = _config.GameTip.Enabled && !string.IsNullOrWhiteSpace(_config.GameTip.Message);
            // The wake-up hook fires on every respawn; only stay subscribed while tips are in use.
            if (!tips) Unsubscribe(nameof(OnPlayerSleepEnded));
            else if (_config.GameTip.RepeatMinutes > 0f)
                Repeat(TimeSpan.FromMinutes(_config.GameTip.RepeatMinutes), ShowGameTipToAll, "serverinfo-gametip");
        }

        // Which commands exist follows which plugins are loaded. Loads arrive in bursts at startup
        // and on reloads, so the list is rebuilt once things settle.
        private void OnPluginLoaded(Plugin plugin) => QueueCommandRefresh();

        private void OnPluginUnloaded(Plugin plugin) => QueueCommandRefresh();

        private void QueueCommandRefresh()
        {
            Debounce("serverinfo-commands", TimeSpan.FromSeconds(2), RefreshCommands);
        }

        private void Unload()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                Close(player);
                if (_tipVisible.Contains(player.userID)) player.SendConsoleCommand("gametip.hidegametip");
            }
            _views.Clear();
            _tipShown.Clear();
            _tipVisible.Clear();
        }

        // Fires once the client has finished loading and the player is in the world, which is the
        // first moment a game tip is actually visible to them.
        private void OnPlayerSleepEnded(BasePlayer player)
        {
            if (player == null || !player.IsConnected || !_tipShown.Add(player.userID)) return;
            timer.Once(_config.GameTip.DelaySeconds, () => ShowGameTip(player));
        }

        private void ShowGameTipToAll()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                ShowGameTip(player);
        }

        private void ShowGameTip(BasePlayer player)
        {
            if (player == null || !player.IsConnected || !_config.GameTip.Enabled) return;
            ulong id = player.userID;
            if (!_tipVisible.Add(id)) return;

            string tip = Format(_config.GameTip.Message, player);
            if (!string.IsNullOrWhiteSpace(_config.GameTip.StaffNotice))
                tip += "\n<size=12>" + Format(_config.GameTip.StaffNotice, player) + "</size>";
            player.SendConsoleCommand("gametip.showgametip", "<align=center>" + tip + "</align>");
            timer.Once(_config.GameTip.DisplaySeconds, () =>
            {
                if (!_tipVisible.Remove(id)) return;
                if (player != null && player.IsConnected) player.SendConsoleCommand("gametip.hidegametip");
            });
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (player == null || !_config.General.OpenOnConnect) return;
            timer.Once(3f, () =>
            {
                if (player != null && player.IsConnected) Render(player);
            });
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            if (player == null) return;
            _views.Remove(player.userID);
            _tipShown.Remove(player.userID);
            _tipVisible.Remove(player.userID);
        }

        #endregion

        #region Commands

        [RogueCommand("info",
            Aliases = new[] { "serverinfo", "commands" },
            Description = "Opens the server information and command panel.",
            Usage = "/info [features|commands|admin]",
            Category = "Server", CooldownSeconds = 0.5, AllowChat = true, AllowConsole = false)]
        private RogueCommandResult InfoCommand(RogueCommandContext context, string[] args)
        {
            BasePlayer player = context.NativePlayer;
            if (player == null)
                return RogueCommandResult.Fail("This command can only be used in game.");

            // /info and /serverinfo open on the information page; /commands goes straight to the list.
            ViewState view = GetView(player);
            view.Category = string.Empty;
            view.Tab = TabInfo;
            if (args != null && args.Length > 0)
            {
                if (args[0].Equals("features", StringComparison.OrdinalIgnoreCase)) view.Tab = TabFeatures;
                else if (args[0].Equals("commands", StringComparison.OrdinalIgnoreCase)) view.Tab = TabCommands;
                else if (args[0].Equals("admin", StringComparison.OrdinalIgnoreCase)) view.Tab = TabAdmin;
            }
            else if (context.Command.TrimStart('/').Equals("commands", StringComparison.OrdinalIgnoreCase))
                view.Tab = TabCommands;

            Render(player);
            return RogueCommandResult.Ok(string.Empty);
        }

        #endregion

        #region Access

        private bool IsAdmin(BasePlayer player)
        {
            if (player == null) return false;
            if (_config.General.AuthLevelIsAdmin && player.net != null && player.net.connection != null &&
                player.net.connection.authLevel >= 2)
                return true;
            return permission.UserHasPermission(player.UserIDString, AdminPermission);
        }

        private List<CommandEntry> GetVisibleCommands(BasePlayer player, int tab, bool admin)
        {
            // The admin tab is only reachable by admins and always shows the complete admin list.
            if (tab == TabAdmin) return admin ? _adminCommands : new List<CommandEntry>();

            var visible = new List<CommandEntry>(_defaultCommands.Count);
            foreach (CommandEntry entry in _defaultCommands)
            {
                if (!admin && _config.General.HideWithoutPermission && entry.Permission.Length != 0 &&
                    !permission.UserHasPermission(player.UserIDString, entry.Permission))
                    continue;
                visible.Add(entry);
            }
            return visible;
        }

        #endregion

        #region UI

        private ViewState GetView(BasePlayer player)
        {
            ViewState view;
            if (!_views.TryGetValue(player.userID, out view))
                _views[player.userID] = view = new ViewState();
            return view;
        }

        private void SelectTab(BasePlayer player, int tab)
        {
            if (player == null || !player.IsConnected) return;
            ViewState view = GetView(player);
            view.Tab = tab;
            view.Category = string.Empty;
            Render(player);
        }

        private void SelectCategory(BasePlayer player, string category)
        {
            if (player == null || !player.IsConnected) return;
            GetView(player).Category = category;
            Render(player);
        }

        private int GetSize(BasePlayer player)
        {
            int size;
            return _sizes.TryGetValue(player.userID, out size) ? size : SizeLarge;
        }

        private void CycleSize(BasePlayer player)
        {
            if (player == null || !player.IsConnected) return;
            _sizes[player.userID] = (GetSize(player) + 1) % SizeShare.Length;
            Render(player);
        }

        // Anchors for a window of the player's chosen size in the middle of the screen.
        private CuiRectTransformComponent Window(BasePlayer player)
        {
            float edge = (1f - SizeShare[GetSize(player)]) / 2f;
            return new CuiRectTransformComponent { AnchorMin = Offset3(edge, edge), AnchorMax = Offset3(1f - edge, 1f - edge) };
        }

        private static string Offset3(float x, float y) =>
            x.ToString("0.###", CultureInfo.InvariantCulture) + " " + y.ToString("0.###", CultureInfo.InvariantCulture);

        private void Close(BasePlayer player)
        {
            if (player == null) return;
            ViewState view;
            if (!_views.TryGetValue(player.userID, out view) || !view.Open) return;
            view.Open = false;
            CuiHelper.DestroyUi(player, UiContent);
            CuiHelper.DestroyUi(player, UiNav);
            CuiHelper.DestroyUi(player, UiRoot);
            CuiHelper.DestroyUi(player, UiCursor);
        }

        private void Render(BasePlayer player)
        {
            if (player == null || !player.IsConnected) return;

            ViewState view = GetView(player);
            bool admin = IsAdmin(player);
            // Access is re-checked on every render, so losing admin while the menu is open drops the tab.
            if (view.Tab == TabAdmin && !admin) view.Tab = TabCommands;
            if (view.Tab < TabInfo || view.Tab > TabFeatures) view.Tab = TabInfo;

            if (!view.Open)
            {
                // The backdrop and cursor never change while the menu is open, so they are sent once.
                // Redrawing them would make the client release and re-capture the mouse on every click.
                EnsureCursor(player);
                DrawBackdrop(player);
                view.Open = true;
            }

            float below = DrawBars(player, view, admin);
            DrawContent(player, view, admin, below);
        }

        private void EnsureCursor(BasePlayer player)
        {
            CuiHelper.DestroyUi(player, UiCursor);
            var cursor = new CuiElementContainer();
            cursor.Add(new CuiElement
            {
                Name = UiCursor,
                Parent = "Overlay",
                Components =
                {
                    new CuiNeedsCursorComponent(),
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                }
            });
            CuiHelper.AddUi(player, cursor);
        }

        private void DrawBackdrop(BasePlayer player)
        {
            var ui = new CuiElementContainer();
            string dimming = "0 0 0 " + _config.Theme.WorldDimming.ToString("0.##", CultureInfo.InvariantCulture);
            ui.Add(new CuiElement
            {
                Name = UiRoot,
                Parent = "Overlay",
                Components =
                {
                    new CuiImageComponent { Color = dimming, Material = BlurMaterial },
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                }
            });
            CuiHelper.DestroyUi(player, UiRoot);
            CuiHelper.AddUi(player, ui);
        }

        // Tab bar along the top, category buttons under it.
        private float DrawBars(BasePlayer player, ViewState view, bool admin)
        {
            ThemeSettings theme = _config.Theme;
            var ui = new CuiElementContainer();
            CuiRectTransformComponent window = Window(player);
            ui.Add(new CuiPanel { Image = { Color = Transparent }, RectTransform = { AnchorMin = window.AnchorMin, AnchorMax = window.AnchorMax } }, "Overlay", UiNav);
            Box(ui, UiNav, theme.Bar, "0 1", "1 1", "0 -44", "0 0", UiNav + ".top");

            float x = 16f;
            x = TabButton(ui, player, view, x, TabInfo, "tab.info", Message("Tab.Info", player));
            x = TabButton(ui, player, view, x, TabFeatures, "tab.features", Message("Tab.Features", player));
            x = TabButton(ui, player, view, x, TabCommands, "tab.commands", Message("Tab.Commands", player));
            if (admin) TabButton(ui, player, view, x, TabAdmin, "tab.admin", Message("Tab.Admin", player));

            Button(ui, UiNav + ".top", UiActionCallback(player, "close", () => Close(player)), "×  CLOSE",
                theme.Button, theme.Text, "1 0.5", "-104 -15", "-16 15");
            Button(ui, UiNav + ".top", UiActionCallback(player, "size", () => CycleSize(player)), "SIZE: " + SizeNames[GetSize(player)],
                theme.Button, theme.Text, "1 0.5", "-230 -15", "-110 15");

            // How far down from the top of the screen the content can start.
            float below = 56f;
            if (view.Tab == TabCommands || view.Tab == TabAdmin)
            {
                List<string> categories = GetVisibleCommands(player, view.Tab, admin)
                    .Select(entry => entry.Category).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
                categories.Insert(0, string.Empty);

                float left = 16f, top = -52f;
                foreach (string category in categories)
                {
                    string label = category.Length == 0 ? "ALL" : category.ToUpperInvariant();
                    float width = 24f + label.Length * 7f;
                    if (left + width > 1280f * SizeShare[GetSize(player)] - 32f) { left = 16f; top -= 30f; }
                    bool active = string.Equals(view.Category, category, StringComparison.OrdinalIgnoreCase);
                    string picked = category;
                    Button(ui, UiNav,
                        UiActionCallback(player, "category." + picked, () => SelectCategory(player, picked)), label,
                        active ? theme.Selected : theme.Button, active ? theme.SelectedText : theme.Text,
                        "0 1", Offset(left, top - 26f), Offset(left + width, top));
                    left += width + 4f;
                }
                below = -top + 36f;
            }

            // A full-screen menu keeps clear of the hotbar; a smaller window has no need to.
            float footer = GetSize(player) == SizeLarge ? 64f : 4f;
            Label(ui, UiNav, Format(_config.General.Footer, player), 11, theme.MutedText, TextAnchor.MiddleLeft,
                "0 0", "0.7 0", Offset(20f, footer), Offset(0f, footer + 20f));
            Label(ui, UiNav, "RogueRust ServerInfo " + PluginVersion, 11, theme.MutedText, TextAnchor.MiddleRight,
                "0.7 0", "1 0", Offset(0f, footer), Offset(-20f, footer + 20f));

            CuiHelper.DestroyUi(player, UiNav);
            CuiHelper.AddUi(player, ui);
            return below;
        }

        private float TabButton(CuiElementContainer ui, BasePlayer player, ViewState view, float x, int tab, string key, string text)
        {
            ThemeSettings theme = _config.Theme;
            bool active = view.Tab == tab;
            float width = 40f + text.Length * 8f;
            Button(ui, UiNav + ".top", UiActionCallback(player, key, () => SelectTab(player, tab)), text.ToUpperInvariant(),
                active ? theme.Selected : theme.Button, active ? theme.SelectedText : theme.Text,
                "0 0.5", Offset(x, -15f), Offset(x + width, 15f));
            return x + width + 6f;
        }

        private void DrawContent(BasePlayer player, ViewState view, bool admin, float below)
        {
            var ui = new CuiElementContainer();
            CuiRectTransformComponent window = Window(player);
            float bottom = GetSize(player) == SizeLarge ? 90f : 30f;
            ui.Add(new CuiPanel
            {
                Image = { Color = Transparent },
                RectTransform = { AnchorMin = window.AnchorMin, AnchorMax = window.AnchorMax, OffsetMin = Offset(16f, bottom), OffsetMax = Offset(-16f, -below) }
            }, "Overlay", UiContent);

            if (view.Tab == TabInfo) RenderInfo(ui, player);
            else if (view.Tab == TabFeatures) RenderFeatures(ui);
            else RenderCommands(ui, player, view, admin);

            CuiHelper.DestroyUi(player, UiContent);
            CuiHelper.AddUi(player, ui);
        }

        // Two columns, as on the game's Server page: facts and links on the left, the message on the right.
        private void RenderInfo(CuiElementContainer ui, BasePlayer player)
        {
            ThemeSettings theme = _config.Theme;
            string left = Column(ui, player, Message("Info.Server", player), "0 0", "0.36 1", UiContent + ".left");

            var facts = new[]
            {
                new[] { Message("Info.Name", player), ConVar.Server.hostname ?? string.Empty },
                new[] { Message("Info.Players", player), BasePlayer.activePlayerList.Count.ToString(CultureInfo.InvariantCulture) + " / " + ConVar.Server.maxplayers.ToString(CultureInfo.InvariantCulture) },
                new[] { Message("Info.You", player), player.displayName ?? string.Empty }
            };
            float y = 10f;
            foreach (string[] fact in facts)
            {
                Box(ui, left, theme.Cell, "0 1", "0.34 1", Offset(10f, -y - 36f), Offset(0f, -y), null);
                Label(ui, left, fact[0], 12, theme.MutedText, TextAnchor.MiddleRight, "0 1", "0.34 1", Offset(10f, -y - 36f), Offset(-8f, -y));
                Label(ui, left, fact[1], 12, theme.Text, TextAnchor.MiddleLeft, "0.34 1", "1 1", Offset(10f, -y - 36f), Offset(-10f, -y));
                y += 40f;
            }

            // The game cannot open a web page, so each address sits in a box the player can copy it from.
            List<LinkEntry> links = _config.Links.FindAll(link => link != null && !string.IsNullOrWhiteSpace(link.Address));
            for (int i = 0; i < links.Count && i < MaximumLinks; i++)
            {
                y += 10f;
                Label(ui, left, Format(links[i].Name, player).ToUpperInvariant(), 12, theme.Text, TextAnchor.MiddleLeft,
                    "0 1", "1 1", Offset(10f, -y - 18f), Offset(-10f, -y));
                y += 20f;
                string box = left + ".link" + i.ToString(CultureInfo.InvariantCulture);
                Box(ui, left, theme.Cell, "0 1", "1 1", Offset(10f, -y - 28f), Offset(-10f, -y), box);
                ui.Add(new CuiElement
                {
                    Parent = box,
                    Components =
                    {
                        new CuiInputFieldComponent { Text = links[i].Address.Trim(), ReadOnly = true, FontSize = 12, Font = TextFont, Color = theme.Text, Align = TextAnchor.MiddleLeft },
                        new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1", OffsetMin = "8 0", OffsetMax = "-8 0" }
                    }
                });
                y += 30f;
            }

            string right = Column(ui, player, Format(_config.General.Title, player), "0.375 0", "1 1", UiContent + ".right");
            float height = 10f;
            foreach (string line in _config.InfoLines) height += LineHeight(line);
            string list = Scroll(ui, right, height);

            float at = 8f;
            foreach (string raw in _config.InfoLines)
            {
                string line = raw ?? string.Empty;
                float tall = LineHeight(line);
                if (line.Trim().Length != 0)
                {
                    bool heading = line.StartsWith("#", StringComparison.Ordinal);
                    string text = Format(heading ? line.TrimStart('#').Trim() : line, player);
                    Label(ui, list, heading ? text.ToUpperInvariant() : text, heading ? 15 : 13, theme.Text,
                        heading ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft,
                        "0 1", "1 1", Offset(12f, -at - tall), Offset(-20f, -at), heading ? BoldFont : TextFont);
                }
                at += tall;
            }
        }

        private static float LineHeight(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return 12f;
            return line.StartsWith("#", StringComparison.Ordinal) ? 28f : 22f;
        }

        // Cards in two columns.
        private void RenderFeatures(CuiElementContainer ui)
        {
            ThemeSettings theme = _config.Theme;
            Box(ui, UiContent, theme.Panel, "0 0", "1 1", "0 0", "0 0", UiContent + ".panel");
            const float card = 58f;
            string list = Scroll(ui, UiContent + ".panel", (_features.Count + 1) / 2 * card + 8f);
            for (int i = 0; i < _features.Count; i++)
            {
                FeatureEntry entry = _features[i];
                float top = 8f + i / 2 * card;
                string box = UiContent + ".feature" + i.ToString(CultureInfo.InvariantCulture);
                Box(ui, list, theme.Cell, i % 2 == 0 ? "0 1" : "0.5 1", i % 2 == 0 ? "0.5 1" : "1 1",
                    Offset(8f, -top - card + 6f), Offset(i % 2 == 0 ? -4f : -18f, -top), box);
                Label(ui, box, entry.Name.ToUpperInvariant(), 13, theme.Text, TextAnchor.MiddleLeft, "0 0.55", "1 1", "10 0", "-10 -2");
                Label(ui, box, entry.Description, 11, theme.MutedText, TextAnchor.MiddleLeft, "0 0", "1 0.55", "10 2", "-10 0", TextFont);
            }
        }

        private void RenderCommands(CuiElementContainer ui, BasePlayer player, ViewState view, bool admin)
        {
            ThemeSettings theme = _config.Theme;
            List<CommandEntry> commands = GetVisibleCommands(player, view.Tab, admin);
            if (view.Category.Length != 0)
                commands = commands.FindAll(entry => string.Equals(entry.Category, view.Category, StringComparison.OrdinalIgnoreCase));

            Box(ui, UiContent, theme.Panel, "0 0", "1 1", "0 0", "0 0", UiContent + ".panel");
            if (commands.Count == 0)
            {
                Label(ui, UiContent + ".panel", Message("Commands.None", player), 13, theme.MutedText, TextAnchor.MiddleCenter, "0 0", "1 1", "0 0", "0 0");
                return;
            }

            const float rowHeight = 38f;
            string list = Scroll(ui, UiContent + ".panel", commands.Count * rowHeight + 8f);
            for (int i = 0; i < commands.Count; i++)
            {
                CommandEntry entry = commands[i];
                float top = 6f + i * rowHeight;
                string low = Offset(8f, -top - rowHeight + 4f);
                Box(ui, list, theme.Cell, "0 1", "0.2 1", low, Offset(0f, -top), null);
                Label(ui, list, "/" + entry.Command, 13, theme.Text, TextAnchor.MiddleRight, "0 1", "0.2 1", low, Offset(-10f, -top));
                Label(ui, list, entry.Description, 12, theme.Text, TextAnchor.MiddleLeft, "0.2 1", "0.66 1", Offset(10f, -top - rowHeight + 4f), Offset(0f, -top), TextFont);
                Label(ui, list, entry.Usage.Length == 0 ? "/" + entry.Command : entry.Usage, 11, theme.MutedText, TextAnchor.MiddleLeft,
                    "0.66 1", "1 1", Offset(6f, -top - rowHeight + 4f), Offset(-20f, -top), TextFont);
            }
        }

        private string Column(CuiElementContainer ui, BasePlayer player, string title, string anchorMin, string anchorMax, string name)
        {
            ui.Add(new CuiPanel { Image = { Color = Transparent }, RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax } }, UiContent, name);
            Label(ui, name, title.ToUpperInvariant(), 14, _config.Theme.Text, TextAnchor.MiddleLeft, "0 1", "1 1", "0 -26", "0 0");
            Box(ui, name, _config.Theme.Panel, "0 0", "1 1", "0 0", "0 -32", name + ".body");
            return name + ".body";
        }

        // A list that scrolls with the mouse wheel; its children are placed from its top edge.
        private string Scroll(CuiElementContainer ui, string parent, float height)
        {
            string name = parent + ".scroll";
            ui.Add(new CuiElement
            {
                Name = name,
                Parent = parent,
                Components =
                {
                    new CuiImageComponent { Color = Transparent },
                    new CuiScrollViewComponent
                    {
                        Vertical = true,
                        Horizontal = false,
                        MovementType = UnityEngine.UI.ScrollRect.MovementType.Clamped,
                        ScrollSensitivity = 30f,
                        ContentTransform = new CuiRectTransform { AnchorMin = "0 1", AnchorMax = "1 1", Pivot = "0.5 1", OffsetMin = Offset(0f, -height), OffsetMax = "0 0" },
                        VerticalScrollbar = new CuiScrollbar { Size = 8f, HandleColor = _config.Theme.ScrollBar, TrackColor = _config.Theme.Cell, AutoHide = true }
                    },
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
                }
            });
            return name;
        }

        private static string Offset(float x, float y) =>
            x.ToString("0.#", CultureInfo.InvariantCulture) + " " + y.ToString("0.#", CultureInfo.InvariantCulture);

        private static void Box(CuiElementContainer ui, string parent, string color, string anchorMin, string anchorMax, string offsetMin, string offsetMax, string name)
        {
            ui.Add(new CuiPanel
            {
                Image = { Color = color },
                RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax, OffsetMin = offsetMin, OffsetMax = offsetMax }
            }, parent, name ?? CuiHelper.GetGuid());
        }

        private static void Label(CuiElementContainer ui, string parent, string text, int size, string color, TextAnchor align,
            string anchorMin, string anchorMax, string offsetMin, string offsetMax, string font = BoldFont)
        {
            ui.Add(new CuiLabel
            {
                Text = { Text = text, FontSize = size, Color = color, Align = align, Font = font },
                RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax, OffsetMin = offsetMin, OffsetMax = offsetMax }
            }, parent);
        }

        private static void Button(CuiElementContainer ui, string parent, string command, string text, string color, string textColor,
            string anchor, string offsetMin, string offsetMax)
        {
            ui.Add(new CuiButton
            {
                Button = { Command = command, Color = color },
                Text = { Text = text, FontSize = 12, Color = textColor, Align = TextAnchor.MiddleCenter, Font = BoldFont },
                RectTransform = { AnchorMin = anchor, AnchorMax = anchor, OffsetMin = offsetMin, OffsetMax = offsetMax }
            }, parent);
        }

        private static string Format(string template, BasePlayer player)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) return template ?? string.Empty;
            return template
                .Replace("{server.name}", ConVar.Server.hostname ?? string.Empty)
                .Replace("{players.online}", BasePlayer.activePlayerList.Count.ToString(CultureInfo.InvariantCulture))
                .Replace("{players.max}", ConVar.Server.maxplayers.ToString(CultureInfo.InvariantCulture))
                .Replace("{player.name}", player != null ? player.displayName ?? string.Empty : string.Empty);
        }

        #endregion

        #region Messages

        protected override IReadOnlyDictionary<string, string> DefaultMessages
        {
            get
            {
                return new Dictionary<string, string>
                {
                    ["Error.NoPermission"] = "You do not have permission to use this command.",
                    ["Info.Server"] = "Server information",
                    ["Info.Name"] = "Server",
                    ["Info.Players"] = "Players",
                    ["Info.You"] = "You",
                    ["Tab.Info"] = "Information",
                    ["Tab.Features"] = "Features",
                    ["Tab.Commands"] = "Commands",
                    ["Tab.Admin"] = "Admin Commands",
                    ["Commands.None"] = "No commands are available to you.",
                    ["Commands.Count"] = "{0} commands"
                };
            }
        }

        #endregion
    }
}
