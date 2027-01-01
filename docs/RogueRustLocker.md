# RogueRustLocker

> Auto lock, auto close and team or clan access for locks and tool cupboards, with a settings panel.

**Version:** `1.6.1`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.85 or newer

[Plugin source](../plugins/RogueRustLocker.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.6.1:** Close is on the settings window itself, not in a bar across the screen.
- **1.6.0:** The settings window is redrawn in the same style as the `/info` menu.
- **1.5.2:** Lighter on busy servers. Events that arrive together (joins after a restart, team changes, a base full of locks) now share one pass instead of starting one each, and that pass only redoes the locks and cupboards of the players involved. The regular full check is unchanged.
- **1.5.1:** Auto lock and helicopter locks work with every code lock, including the Cobalt Codelock and Flight Control Codelock. The lock you are holding is used first, then one from your hotbar or inventory, and the same version and skin is fitted and given back.
- **1.5.0:** Code locks can be fitted to minicopters, scrap helicopters and attack helicopters. They are saved over restarts. New command `/helilock` and new settings under `Helicopter Locks`.
- **1.4.1:** The regular check of guest lists asks the team and clan question once per owner and player instead of once per lock, so it stays light on servers with thousands of code locks.
- **1.4.0:** Team and clan members are put on a code lock's guest list as soon as the lock has a code, wherever they are standing, instead of only when they came near it. Newly placed locks, changed codes, team changes and `/teamaccess` are picked up within a few seconds.
- **1.3.1:** The guest list scan asks the team and clan question once per owner and player in each pass instead of once per lock, which matters when a player stands in a large base of strangers.
- **1.3.0:** Team and clan members no longer get the code keypad. The game client decides to show the keypad from the lock's own lists before the server is asked, so the open check alone could not remove it. Allies who come within 8 metres of a code lock are now added to its guest list (this opens the lock but does not let them change the code) and are taken off again when they leave the team or clan, or the owner turns sharing off. New setting `Code Locks Stop Asking Team And Clan Members For The Code`. Only entries added by this plugin are ever removed.
- **1.2.1:** New admin command `/lockwhy`: look at a lock and it says in chat who owns it, whether they are online, whether they share, and whether you count as their team or clan, so a lock that still asks for the code can be explained.
- **1.2.0:** Auto turrets no longer fire at your team or clan. A turret asks the plugin before it picks a player, and holds fire on the owner's allies when the owner shares cupboards (the same choice as tool cupboard sharing, so `/teamaccess off` turns it off). It does not change the turret's own authorised list. New setting: `Turrets Hold Fire On Team And Clan Members`.
- **1.1.1:** Locker now asks RaidBases before opening a lock for an ally, so a raid base can never be opened through team or clan sharing, even if one were given an owner. No change for normal bases.
- **1.1.0:** Auto close is now off until an admin turns it on (`Auto Close` > `Enabled`), and a new `Force Auto Close For Every Player` option closes every owned door whatever the player chose. Existing configs keep their current setting.
- **1.0.0:** First release.

## Features

- **Helicopter code locks:** hold a code lock, look at a helicopter and click (or type `/helilock`). It takes your Locker code, or a random one, and is locked at once. People without access cannot take a seat, push it, or open its fuel or storage. You, your team and clan, and anyone who enters the code get in. It does not stop the helicopter being shot down. The lock is lost with the helicopter. It is saved over restarts, and a copy of its code and access list is kept in the plugin's data in case it has to be put back.
- **Settings panel:** `/locker` opens a panel with a button for each setting. It is built when opened and redrawn after each change, so it costs nothing while closed.
- **Auto lock:** a door, hatch, gate or storage box you place gets a code lock from your inventory. Pick your own four-digit code, or get a random one each time. The owner is let in without typing it.
- **Anything with a lock slot:** the plugin asks the game whether the entity takes a lock rather than keeping its own table of positions, so it uses the game's own placement. The metal shop front and tool cupboards are left alone.
- **Auto close:** doors you own close themselves a few seconds after someone opens them. Players pick the delay within your limits. One shared timer in the DLL handles every waiting door, and it only runs while a door is waiting.
- **Team and clan locks:** anyone on the owner's Rust team or in their clan can open the owner's locked doors and boxes without the code. It is checked only when someone uses a locked entity.
- **Team and clan cupboards:** allies are authorised on the owner's tool cupboards. When someone leaves or is kicked, only the entries this plugin added are removed, so anyone you authorised by hand stays.
- **Turrets hold fire on allies:** your auto turrets do not shoot your team or clan members. The answer is kept for five seconds per player and turret owner, so a busy base costs little. Raid base turrets are not affected.
- **Each player chooses:** every setting is per player, and players who never open the panel use your defaults.
- **Light on the server:** it listens for placing a deployable, opening or closing a door, using a lock and a turret choosing a target (answers cached for five seconds), never every entity spawn or every tick. The cupboards are scanned once at start, then kept current by spawn and kill hooks, with a full check about once a minute and straight after team changes.

## Permissions

| Permission | Default | Allows |
|---|---|---|
| `roguerustlocker.use` | Players | Using the panel and commands, and having your locks, cupboards and doors handled by the plugin |

## Commands

| Command | Who | What it does |
|---|---|---|
| `/locker` | Players | Opens the settings panel |
| `/autolock [on\|off]` | Players | Turns auto lock on or off (no argument toggles it) |
| `/autolock code 1234` | Players | Sets the code new locks get. `/autolock code` alone goes back to a random code |
| `/autoclose [on\|off\|seconds]` | Players | Turns auto close on or off, or sets the delay in seconds |
| `/teamaccess [on\|off]` (or `/ta`) | Players | Turns sharing locks and cupboards with your team and clan on or off |
| `/helilock` | Players | Fits a code lock to the helicopter you are looking at, or takes yours off |
| `/helilock move x y z [turn]` | Admins | Moves where the lock sits on that kind of helicopter (sideways, up, forward in metres, and optionally its turn in degrees) |
| `/lockwhy` | Admins | Explains why the lock you are looking at does or does not open for you |

## Configuration

**Auto Lock**

| Option | Default | Notes |
|---|---|---|
| `Enabled` | `true` | |
| `Lock Doors, Hatches And Gates` | `true` | |
| `Lock Storage Boxes` | `true` | |
| `Lock Anything Else That Has A Lock Slot` | `true` | |
| `Use A Code Lock From The Player's Inventory` | `true` | When off, locks are free |
| `Auto Lock Is On For New Players` | `false` | |

**Auto Close**

| Option | Default | Notes |
|---|---|---|
| `Enabled` | `false` | Turn on to offer auto close |
| `Force Auto Close For Every Player` | `false` | Closes every owned door, ignoring player choices. Players can still pick the delay |
| `Auto Close Is On For New Players` | `false` | |
| `Default Close Delay Seconds` | `10` | Kept between the minimum and maximum |
| `Minimum Close Delay Seconds` | `3` | |
| `Maximum Close Delay Seconds` | `60` | |

**Helicopter Locks**

| Option | Default | Notes |
|---|---|---|
| `Enabled` | `true` | |
| `Lock Position On Each Helicopter (Sideways, Up, Forward In Metres)` | one per helicopter | Change it here or with `/helilock move` |
| `Lock Turn On Each Helicopter (Degrees; 0 Faces The Keypad Out Of The Left Side)` | none (0) | Change it here or with `/helilock move` |

**Team And Clan Sharing**

| Option | Default | Notes |
|---|---|---|
| `Share With Rust Team Members` | `true` | |
| `Share With Rust Clan Members` | `true` | |
| `Share Code Locks And Key Locks` | `true` | |
| `Share Tool Cupboard Authorisation` | `true` | |
| `Locks Are Shared For New Players` | `true` | |
| `Cupboards Are Shared For New Players` | `true` | |
| `Seconds Between Full Cupboard Checks (15-600)` | `60` | |

`Chat Prefix` sets the text in front of chat replies. A setting you turn off in the config also disappears from the panel.

## Localization

Messages, including the panel text, are in the plugin's lang file and can be edited.

## Installation

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), then place `RogueRustLocker.cs` in the plugin directory.

## Updating

Replace the `.cs` file. Your configuration and each player's settings are kept.
