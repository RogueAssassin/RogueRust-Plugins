# RogueRustBackpackAmmo

> Moves ammo from the backpack you are wearing into your inventory when the weapon in your hands runs out.

**Version:** `1.0.1`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.75 or newer

[Plugin source](../plugins/RogueRustBackpackAmmo.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.0.1:** Saving `/backpackammo` choices no longer waits for the disk on the server's main thread.
- **1.0.0:** First release.

## Features

The game reloads only from your main inventory and hotbar, never from the backpack. When you have none left of the ammo your held weapon is loaded with, this plugin moves one stack of it out of your backpack, and you reload as normal.

It checks when you fire, reload, switch to a weapon, or press the reload key. It works with guns, bows, crossbows and rocket launchers.

- Only the type already loaded is moved, so High-Velocity Rockets are not swapped for Incendiary.
- It needs one free inventory or hotbar slot. With none, nothing moves.
- Nothing moves while you are wounded, asleep or dead, or while the backpack is locked.

## Configuration

| Setting | Default | What it does |
|---|---|---|
| Enabled | true | Switches the plugin on or off for everyone |

## Permissions and commands

| Command | Who | What it does |
|---|---|---|
| `/backpackammo` | Players with permission | Says whether it is on for you |
| `/backpackammo on` / `/backpackammo off` | Players with permission | Turns it on or off for yourself; the choice is saved |

Permission `roguerustbackpackammo.use` is granted to every player by default. Revoke it from the `default` group to limit it to the groups you choose.

## Installation and updating

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), place `RogueRustBackpackAmmo.cs` in the plugin directory and let it load. The config file is created on first load. To update, replace the file and let it reload; your settings are kept.
