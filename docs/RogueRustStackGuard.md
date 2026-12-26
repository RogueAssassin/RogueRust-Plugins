# RogueRustStackGuard

> Stops items that hold other items from being merged into a stack, so nothing inside them is destroyed.

**Version:** `1.2.1`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.75 or newer

[Plugin source](../plugins/RogueRustStackGuard.cs) Â· [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.2.0:** Skulls and heads never stack, so each stays the trophy it is. Items with different names, writing or stored data are also kept apart. Both are configurable. Stacks already merged cannot be split back into who they were.
- **1.1.1:** Fixed the permission name, which had a typo (`roguerauststackguard.admin`) and was refused by the game's permission system. It is now `rogueruststackguard.admin`.
- **1.1.0:** New admin command `stackguard` (chat or server console) to see whether the guard is loaded and on, and to switch it on or off without editing the file. The log shows the state at startup, and the status counts the merges it has stopped.
- **1.0.0:** First release.

## Features

When two stackable items are merged, the game keeps one and destroys the other. It never looks at what is inside the item that goes. On a normal server that cannot matter, because hats and guns do not stack. On a server with larger stack sizes they can, and a Miner's Hat holding low grade fuel, or a gun with attachments or ammo loaded, loses everything inside when it is merged onto another one.

This plugin answers the game's "can these stack" question with no when either item holds something. The two items stay in separate slots and nothing is moved, unloaded or deleted. Empty hats and guns stack as they did before.

It covers stacking in inventories and storage boxes, and two dropped items merging on the ground.

## Configuration

| Setting | Default | What it does |
|---|---|---|
| Enabled | true | Switches the plugin on or off |
| Do Not Stack Items That Hold Other Items | true | Hats with fuel, guns with attachments, anything with an item inside it |
| Do Not Stack Guns With Ammo Loaded | true | A gun with rounds in its magazine |
| Items That Never Stack | `skull.human`, `skull.wolf`, `skull`, `head.bag` | Trophy items: each one records who or what it came from |
| Do Not Stack Items Whose Name, Writing Or Stored Data Differ | true | Renamed items, written notes and anything carrying its own data |

## Permissions and commands

| Command | Who | What it does |
|---|---|---|
| `stackguard` or `stackguard status` | Admins, server console | Says the plugin is loaded, whether the guard is on, and how many merges it has stopped since it loaded |
| `stackguard on` / `stackguard off` | Admins, server console | Switches the guard on or off at once and saves the choice to the config |

Permission `rogueruststackguard.admin` is granted to admins by default. Players need nothing: the guard works for everyone.

## Installation and updating

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), place `RogueRustStackGuard.cs` in the plugin directory and let it load. The config file is created on first load. To update, replace the file and let it reload; your settings are kept.

## Notes

- Items already merged and lost before this plugin was installed cannot be recovered by it.
- It runs only when the game is deciding whether two items can merge, so it adds no load while players are just playing.