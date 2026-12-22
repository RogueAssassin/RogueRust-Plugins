<#
.SYNOPSIS
    Fails when a plugin could open a raid base for players.

.DESCRIPTION
    Raid bases are meant to be opened with explosives only. Any plugin that answers the CanUseLockedEntity hook
    can open a lock, so every such plugin has to ask RaidBases first (the IsRaidBaseEntity hook), or be named in
    the allow-list below with the reason it is allowed. The script also checks that RaidBases itself still
    carries the hooks that keep players from removing, picking up, upgrading or demolishing its parts.
#>
[CmdletBinding()]
param([string]$Root = (Split-Path -Parent $PSScriptRoot))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Plugins that may open locks without asking RaidBases, and why.
$allowed = @{
    'RogueRustAdminMenu' = 'a vanished admin opens any lock (admin feature, needs roguerustadminmenu.vanish.unlock)'
}

$problems = New-Object System.Collections.Generic.List[string]
$plugins = Join-Path $Root 'plugins'

foreach ($file in Get-ChildItem $plugins -Filter '*.cs' | Sort-Object Name) {
    $name = $file.BaseName
    if ($name -eq 'RogueRustRaidBases') { continue }
    $source = Get-Content $file.FullName -Raw
    # A method that answers the hook, not a mention of the name in a comment or a list of hooks.
    if ($source -notmatch '(?m)^\s*(?:private|public|protected|internal)?\s*object\??\s+(?:CanUseLockedEntity|CanUseLock)\s*\(') { continue }
    if ($allowed.ContainsKey($name)) { continue }
    if ($source -notmatch 'IsRaidBaseEntity') {
        $problems.Add("$name answers CanUseLockedEntity but never asks IsRaidBaseEntity, so it could open a raid base.")
    }
}

$raid = Get-Content (Join-Path $plugins 'RogueRustRaidBases.cs') -Raw
$required = [ordered]@{
    'IsRaidBaseEntity'       = 'object\s+IsRaidBaseEntity\s*\('
    'canRemove'              = 'object\s+canRemove\s*\('
    'CanPickupEntity'        = 'object\s+CanPickupEntity\s*\('
    'OnStructureUpgrade (3)' = 'object\s+OnStructureUpgrade\s*\(\s*BaseCombatEntity\s+\w+\s*,\s*BasePlayer\s+\w+\s*,\s*BuildingGrade\.Enum\s+\w+\s*\)'
    'OnStructureUpgrade (4)' = 'object\s+OnStructureUpgrade\s*\(\s*BuildingBlock\s+\w+\s*,\s*BasePlayer\s+\w+\s*,\s*BuildingGrade\.Enum\s+\w+\s*,\s*ulong\s+\w+\s*\)'
    'OnStructureDemolish'    = 'object\s+OnStructureDemolish\s*\('
}
foreach ($entry in $required.GetEnumerator()) {
    if ($raid -notmatch $entry.Value) { $problems.Add("RogueRustRaidBases no longer has the $($entry.Key) hook that keeps players out of raid bases.") }
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "RAID BASE SAFETY: $_" -ForegroundColor Red }
    exit 1
}

Write-Host "Raid base safety check passed: every lock hook defers to RaidBases (allowed without asking: $($allowed.Keys -join ', '))."
