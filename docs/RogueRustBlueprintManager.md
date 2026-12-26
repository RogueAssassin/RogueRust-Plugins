# RogueRustBlueprintManager

> RogueRust-powered blueprint management with legacy permission and command compatibility.

**Version:** `2.1.10`  
**Author:** RogueAssassin  
**Game:** Rust  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.69 or newer

[Plugin source](../plugins/RogueRustBlueprintManager.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **2.1.9:** Requires RogueRust 4.4.75. Permissions are granted automatically the first time the plugin loads: the admin group gets `roguerustblueprintmanager.all`, `roguerustblueprintmanager.admin`. Each is granted once, so a permission you revoke stays revoked, and a permission you had already granted to a group is left as you set it.
- **2.1.8:** The config file is updated in place: settings already in your file keep their values, and only settings new in this release are added. With RogueRust 4.4.71 or later no `.bak` copy is made, and the log lists the settings that were added. Lists in the file now always replace the built-in defaults when the config loads, so an entry you removed stays removed.
- **2.1.7:** The config upgrade is logged once, by RogueRust, instead of twice.
- **2.1.6:** The config file is rewritten only when something in it changes, instead of on every load. When the plugin version changes, the previous file is kept as `RogueRustBlueprintManager.json.v<old version>.bak` before the update is saved. Requires RogueRust 4.4.69 or later.
- **2.1.5:** The plugin's internal version now matches its published version, so the config file records the right version (the previous release still wrote the version before it).
- **2.1.4:** No code changes were needed. Checked against the 10 November 2026 Rust build and Oxide.Rust 2.0.7900.
- **2.1.3:** blueprints locked after wipe can no longer be unlocked through the tech tree. The lock answered `CanUnlockTechTreeNode`, which Oxide never calls; it now answers `OnTechTreeNodeUnlock`, which the workbench calls before every tech-tree unlock.
- A config file that cannot be read is copied to `<name>.json.invalid` before the defaults are written, so a typo no longer costs every setting.

## Features

- Default and blacklisted blueprint sets.
- Permission-driven blueprint unlocks by custom set, workbench level, item category and DLC.
- `all` permission for all eligible blueprints.
- Optional automatic player blueprint refresh when permissions/groups change.
- Advanced per-blueprint researchability, scrap cost and default-blueprint control.
- Per-blueprint delayed unlock after wipe.
- Optional automatic unlock after the configured wipe delay.
- Map-wipe blueprint reset support.
- Batched player update queue to avoid updating every player in one frame.
- Legacy BlueprintManager config and language migration.

## Permissions

- `roguerustblueprintmanager.admin` — administrative blueprint commands. Default: admins (admin group).
- `roguerustblueprintmanager.all` — unlock all eligible blueprints. Default: admins (admin group).
- Runtime permissions are generated for `WorkbenchLvL*`, item categories, DLC and each configured custom permission set.

Custom permission keys under `Assign Custom Blueprint Unlocks To Permissions` become `roguerustblueprintmanager.<suffix>`.

## Commands

Administrative commands in the current source include `bpremove`, `bpreset`, `bpunlock`, `bpunlockall` and `bpwipeall`. Access is controlled by the plugin's admin permission/command metadata.

## Configuration

Configuration file: `config/RogueRustBlueprintManager.json`

### General Settings

| Setting | Default | Purpose |
| --- | --- | --- |
| Simple Mode (disables advanced blueprint management options) | `true` | Uses permission/default blueprint management without mutating every blueprint definition. |
| Wipe Blueprints With Map Wipe | `false` | Resets player blueprint state with a map wipe. |

### Permission Settings

| Setting | Default |
| --- | --- |
| Update Players On Permission Change | `true` |
| Assign Custom Blueprint Unlocks To Permissions | `customperm1: [rock]`, `customperm2: [torch]` |

### Blueprint Settings

- `Blacklist (items excluded from automatic learning)` — default empty.
- `Default Blueprints (automatically learned)` — default empty.

Use Rust item shortnames.

### Advanced Blueprint Settings

`Blueprint Management Options` is keyed by item shortname. Each entry supports:

| Setting | Default |
| --- | --- |
| Default Blueprint | blueprint's Rust default |
| Can Research | `true` / Rust default |
| Scrap Required | Rust blueprint value |
| Unlock Minutes After Wipe (-1 = disabled) | `-1` |
| Automatically Unlock After Wipe Delay | `false` |

When advanced mode is enabled, missing item entries are generated from current Rust blueprint definitions.

### Representative default configuration

```json
{
  "General Settings": {
    "Simple Mode (disables advanced blueprint management options)": true,
    "Wipe Blueprints With Map Wipe": false
  },
  "Permission Settings": {
    "Update Players On Permission Change": true,
    "Assign Custom Blueprint Unlocks To Permissions": {
      "customperm1": ["rock"],
      "customperm2": ["torch"]
    }
  },
  "Blueprint Settings": {
    "Blacklist (items excluded from automatic learning)": [],
    "Default Blueprints (automatically learned)": []
  },
  "Advanced Blueprint Settings": {
    "Blueprint Management Options": {}
  },
  "Version (DO NOT CHANGE)": {
    "Major": 2,
    "Minor": 1,
    "Patch": 8
  }
}
```

## Data and localization

Runtime lifecycle identifies the family data location as `RogueRust/RogueRustBlueprintManager/`. Language files use:

`lang/<language>/RogueRust/RogueRustBlueprintManager/messages.json`

The plugin primarily derives blueprint state from config, permissions and Rust player blueprint state rather than maintaining a separate custom player database.

## Migration

- `BlueprintManager.json` and `Blueprint Manager.json` are recognized as legacy config filenames.
- The old flat configuration is migrated into General, Permission, Blueprint and Advanced groups.
- Existing administrator values are preserved where possible.

## Performance notes

Blueprint updates are queued and processed cooperatively instead of updating all connected players in one synchronous burst. Internal blacklist/default/permission blueprint sets use cached item IDs for runtime checks.

## Installation

1. Install the latest [Oxide.Ext.RogueRust release](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases).
2. Place `RogueRustBlueprintManager.cs` in the plugin directory.
3. Review the generated config before disabling Simple Mode.
4. Grant the desired blueprint/admin permissions.

## Updating

Replace the `.cs` file and retain the configuration. Supported legacy config shapes and filenames are migrated automatically.
