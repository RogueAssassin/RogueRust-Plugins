# RogueRustServerInfo

> In-game server information and command reference panel. Players see the commands available to them; admins also get the admin list.

**Version:** `1.8.2`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.69 or newer

[Plugin source](../plugins/RogueRustServerInfo.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.8.2:** Lists the sign picture commands from RogueRust 4.4.97: `/sign url` for players, `/sign file` and `/sign list` for admins.
- **1.8.1:** Commands written in a feature description, such as `/skin`, are shown in a faint yellow on the Features tab.
- **1.8.0:** Adds Website, Forums, Discord and RogueRust Atlas links. Brings back the subtitle, the command count and the category on each command. Tabs redraw in one step. `Commands Per Page` is removed, as the lists scroll, and so is the upgrade code for settings older than 1.6.0.
- **1.7.0:** The panel is redrawn in the style of the game's F1 menu: full screen with a blurred background, tabs along the top, category buttons for commands and lists that scroll instead of pages. The panel is see-through, and each player can set its size. The old colour settings are replaced by new ones, so custom colours need setting again.
- **1.6.0:** The wake-up tip is centred and has a staff notice under it, set by `Staff Notice` under `Game Tip`. Leave it empty to hide it.
- **1.5.0:** Adds links, such as a Discord invite, to the Information tab for players to copy.
- **1.4.1:** Follows the recycler plugin's new name, RogueRustDeployableItems.
- **1.4.0:** Adds Locker to the Features tab, and `/locker`, `/autolock`, `/autoclose` and `/teamaccess` to the command list. The Features tab and both command lists are now sorted A to Z (commands by name, features by title).
- **1.3.0:** Adds Raid Bases to the Features tab and `/raidbase` to the command list.
- **1.2.0:** New **Features** tab describing each mod on the server, listing only the loaded ones. The default information page now introduces the custom RogueRust server DLL; a page you have edited is left as it is. Adds `/recycler` to the command list.

- **1.1.8:** Requires RogueRust 4.4.75. Permissions are granted automatically the first time the plugin loads: the admin group gets `roguerustserverinfo.admin`. Each is granted once, so a permission you revoke stays revoked, and a permission you had already granted to a group is left as you set it.
- **1.1.7:** The config file is updated in place: settings already in your file keep their values, and only settings new in this release are added. A default command entry you deleted from `Commands` is no longer added back when the plugin updates; only defaults introduced after your config's version are added. With RogueRust 4.4.71 or later no `.bak` copy is made.
- **1.1.6:** The config file is rewritten only when something in it changes, instead of on every load. When the plugin version changes, the previous file is kept as `RogueRustServerInfo.json.v<old version>.bak` before the update is saved. Requires RogueRust 4.4.69 or later. From RogueRust 4.4.71 no `.bak` copy is made: the file is updated in place, your settings are kept, and only new settings are added.
- **1.1.5:** The plugin's internal version now matches its published version, so the config file records the right version (the previous release still wrote the version before it).
- **1.1.4:** No code changes were needed. Checked against the 10 November 2026 Rust build and Oxide.Rust 2.0.7900.
- A config file that cannot be read is copied to `<name>.json.invalid` before the defaults are written, so a typo no longer costs every setting.

## Features

- `/info` opens a full-screen panel styled like the game's F1 menu, starting on an information page you write yourself.
- The **SIZE** button switches between large (full screen), medium and small. Each player's choice is kept until the plugin reloads.
- A **Features** tab names each mod the server runs and says what it does.
- A **Commands** tab lists player commands. An **Admin Commands** tab appears only for admins.
- Commands registered through RogueRust are collected automatically and written into the config, where they can be edited, re-filed or hidden.
- Each entry can name its plugin and is hidden while that plugin is not loaded, so the list always matches what is installed.
- Player commands that need a permission the player lacks are hidden.
- A game tip on first wake-up tells players to type `/info`.
- The blurred background is sent once; tab and category changes resend only the bars and the content, and the cursor is held separately so it does not flicker.

## Permissions

- `roguerustserverinfo.admin` — shows the Admin Commands tab. Auth level 2 (owner) also counts as admin unless that is turned off in the config. Default: admins (admin group).

## Commands

| Command | Description |
| --- | --- |
| `/info` | Opens the panel on the information page. Alias: `/serverinfo`. |
| `/info features` | Opens the panel on the feature list. |
| `/commands` | Opens the panel on the command list. |
| `/info admin` | Opens the panel on the admin list (admins only). |

## Configuration

Configuration file: `config/RogueRustServerInfo.json`

### General Settings

| Setting | Default |
| --- | --- |
| Panel Title | `{server.name}` |
| Panel Subtitle | `SERVER INFORMATION  •  COMMANDS` |
| Panel Footer | `Type /info at any time to open this panel.` |
| Treat Auth Level 2 (Owner) As Admin | `true` |
| Hide Player Commands The Player Lacks Permission For | `true` |
| Add Newly Registered RogueRust Commands To The Commands List Automatically | `true` |
| Open Panel When A Player Connects | `false` |

### Game Tip

| Setting | Default |
| --- | --- |
| Enabled | `true` |
| Message | `Type /info to open the server menu and see what {server.name} offers.` |
| Delay After Waking Up (Seconds) | `4` |
| Display Seconds | `12` |
| Show Again Every (Minutes, 0 = Once Per Connection) | `0` |

### Colours

Top bar, button, selected button, panel, cell, text and scroll bar colours in Rust CUI format (`red green blue alpha`, each 0–1), plus how dark the world behind the menu is.

### Links

Up to four links, each with a `Name` and an `Address`, shown at the bottom of the Information tab. The game cannot open a web page, so players copy the address from its box. An entry with an empty address is hidden. `Website`, `Forums`, `Discord` and `RogueRust Atlas` entries are provided:

```json
"Links (shown at the bottom of the Information tab; an empty address hides one)": [
  { "Name": "Discord", "Address": "discord.roguegaming.com.au" }
]
```

### Information Lines

A list of up to 16 lines. Start a line with `#` for a heading. Placeholders: `{server.name}`, `{player.name}`, `{players.online}`, `{players.max}`.

### Server Features

Each entry has a **Name**, a **Description** and an optional **Plugin**; an entry with a plugin is hidden while that plugin is not loaded. Edit, reorder or delete them as you like.

### Commands

Each entry has:

| Field | Meaning |
| --- | --- |
| Command | Name without the slash. |
| Description | Shown beside the command. |
| Usage | Shown under the description. |
| Category | Shown on the right; the list itself is sorted A to Z by command. |
| Audience (Default or Admin) | Which tab the entry appears on. |
| Required Permission (optional) | A player without it does not see the entry. |
| Plugin (optional) | The entry is hidden while this plugin is not loaded. |
| Show In Panel | Set to `false` to hide the entry. |

The defaults cover every chat command in the RogueRust plugin collection.

### Automatic command collection

Commands registered through RogueRust carry their own name, usage, description, category and permission. At startup, and whenever a plugin loads, any that are not already listed are added to the config.

- A new command goes on the player list only when RogueRust enforces a non-admin permission for it. Otherwise it starts on the admin list, because its handler may restrict access internally. Change `Audience` to move it.
- To hide a collected command, set `Show In Panel` to `false`. Deleting the entry does not work: it is added again at the next load. Built-in default entries are different: delete one and it stays deleted across updates.
- Commands registered directly with Oxide (including RogueRustSkins and most third-party plugins) expose only a name, so add those by hand.

## Localization

Tab titles and list text are in `lang/<language>/RogueRustServerInfo.json`.

## Installation

1. Install the latest [Oxide.Ext.RogueRust release](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases).
2. Place `RogueRustServerInfo.cs` in the plugin directory.
3. Edit `Information Lines` in the config with your server's rules and details.

## Updating

Replace the `.cs` file and keep the config. On a plugin update, default commands the config does not have yet are appended; existing entries are not changed.
