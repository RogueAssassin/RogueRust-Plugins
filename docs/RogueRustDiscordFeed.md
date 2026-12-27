# RogueRustDiscordFeed

> Posts what is happening on your server to a Discord channel.

**Version:** `1.0.0`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.95 or newer

[Plugin source](../plugins/RogueRustDiscordFeed.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.0.0:** First release.

## Features

Messages go one way, from the server to Discord, through a channel webhook. No bot is needed.

| Event | Message | Needs |
|---|---|---|
| Server online | The server has finished starting | |
| Raid base spawned / looted | Difficulty and grid square | RogueRustRaidBases 1.9.2 or newer |
| Heli crash inbound / landed | The grid square is given once it has crashed | RogueRustHeliCrash |
| Cargo Ship arrived | | |
| Airdrop | Grid square | |
| Bradley destroyed | Grid square and who destroyed it | |
| Patrol Helicopter destroyed | Grid square and who shot it down | |

- Events close together are combined into one message.
- Player names are shown as plain text and can never ping a role or `@everyone`.
- The webhook URL is never written to the server log.

## Setup

1. In Discord, open the channel's settings, choose **Integrations**, then **Webhooks**, create one and copy its URL.
2. Paste it into `Webhook URL` in the config file, then reload the plugin.
3. Run `discordfeed test`.

Anyone who has the URL can post in your channel. Keep it out of chat, screenshots and source control. If it gets out, delete the webhook in Discord and make a new one.

If RogueRustHeliCrash also has its own `Discord Webhook URL` set, leave that empty to avoid two messages for one crash.

## Configuration

| Setting | Default | What it does |
|---|---|---|
| Webhook URL | empty | Where messages go. Empty switches the feed off |
| Name Shown On Messages | RogueRust | The sender name in Discord |
| Show The Map Grid Square | true | Turn off to keep locations secret |
| Seconds To Collect Events Into One Message | 5 | From 1 to 300 |
| Events | all on | For each event: on or off, its own webhook URL if it should go to another channel, and its colour |

## Permissions and commands

| Command | Who | What it does |
|---|---|---|
| `/discordfeed` | Admins | Says how many events and webhooks are in use |
| `/discordfeed test` | Admins | Sends a test message to each webhook in use |

Both also work from F1 and the server console without the slash. Permission `roguerustdiscordfeed.admin` allows them for players who are not server admins.

## Installation and updating

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), place `RogueRustDiscordFeed.cs` in the plugin directory and let it load. The config file is created on first load. To update, replace the file and let it reload; your settings are kept.
