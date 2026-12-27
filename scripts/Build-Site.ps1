#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Builds the plugin website (https://plugins.roguegaming.com.au) into ./_site.

.DESCRIPTION
    The site is generated from what is already in the repository, so it cannot drift from it:
      - plugins/*.cs      -> the catalogue (name and version come from each [Info] attribute)
      - README.md         -> the one-line description beside each plugin
      - docs/*.md         -> one page per plugin
      - site/raidbase-designs.json -> the raid base designs page (written by the extension's export script)
      - site/style.css    -> the look
    Run it locally with:  pwsh scripts/Build-Site.ps1   then open _site/index.html.
    Requires PowerShell 7 (ConvertFrom-Markdown).
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [string]$Domain = 'plugins.roguegaming.com.au'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root '_site' }

$extensionUrl = 'https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases'
$repositoryUrl = 'https://github.com/RogueAssassin/RogueRust-Plugins'

# Where each plugin sits on the home page. A plugin that is not listed lands in "More".
# Categories and the plugins inside them are both shown A to Z.
$categories = [ordered]@{
    'Administration'          = @{ Blurb = 'Staff tools and the upkeep of the server.'; Plugins = @('RogueRustAdminMenu', 'RogueRustServerRestarter') }
    'Building and base'       = @{ Blurb = 'Build, defend, lock and manage a base.'; Plugins = @('RogueRustBuildingManager', 'RogueRustDeployableItems', 'RogueRustFurnaceSplitter', 'RogueRustLocker', 'RogueRustRemovalTool') }
    'Information and chat'    = @{ Blurb = 'What players read and see in game.'; Plugins = @('RogueRustCustomPlayerMessages', 'RogueRustDeathNotes', 'RogueRustDiscordFeed', 'RogueRustServerInfo') }
    'Players and progression' = @{ Blurb = 'Skins, blueprints, crafting and where players spawn.'; Plugins = @('RogueRustBackpackAmmo', 'RogueRustBlueprintManager', 'RogueRustCraftingController', 'RogueRustRandoSpawns', 'RogueRustSkins') }
    'Server tuning'           = @{ Blurb = 'Limits and optimisations that keep the server steady.'; Plugins = @('RogueRustFuelStackOptimizer', 'RogueRustStackGuard', 'RogueRustTurretLimitOverride') }
    'World'                   = @{ Blurb = 'The day and night cycle and the power grid.'; Plugins = @('RogueRustDayNightScheduler', 'RogueRustGridPower') }
    'World events'            = @{ Blurb = 'Things that happen out on the map.'; Plugins = @('RogueRustEventDirector', 'RogueRustHackableCrateTracker', 'RogueRustHeliCrash', 'RogueRustHeliLeashControl', 'RogueRustRaidBases') }
}

function ConvertTo-HtmlText([string]$Text) { [System.Net.WebUtility]::HtmlEncode($Text) }
function ConvertTo-Slug([string]$Text) { ($Text.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-') }

# ---- Read the repository -------------------------------------------------------------------

$readme = Get-Content (Join-Path $root 'README.md') -Raw
# The DLL version the catalogue recommends, from the line at the top of README.md.
$recommended = if ($readme -match '\((\d+\.\d+\.\d+) recommended\)') { $Matches[1] } else { '' }

$plugins = foreach ($file in Get-ChildItem (Join-Path $root 'plugins') -Filter '*.cs' | Sort-Object Name) {
    $source = Get-Content $file.FullName -Raw
    if ($source -notmatch '\[Info\("([^"]+)",\s*"[^"]+",\s*"([^"]+)"\)\]') { throw "$($file.Name): no [Info] attribute found." }
    $version = $Matches[2]
    $stem = $file.BaseName

    # The catalogue row in README.md holds the short description; fall back to the [Description] attribute.
    $description = ''
    $row = [regex]::Match($readme, '\(docs/' + [regex]::Escape($stem) + '\.md\)\*\* \| `[^`]*` \| ([^|]*)\|')
    if ($row.Success) { $description = $row.Groups[1].Value.Trim() }
    elseif ($source -match '\[Description\("([^"]+)"\)\]') { $description = $Matches[1] }

    # The oldest DLL the plugin runs on is written on its documentation page.
    $needs = ''
    $docPath = Join-Path $root "docs/$stem.md"
    if (Test-Path $docPath) {
        $need = [regex]::Match((Get-Content $docPath -Raw), 'Required extension:\*\*[^\r\n]*?(\d+\.\d+\.\d+)')
        if ($need.Success) { $needs = $need.Groups[1].Value }
    }

    $category = 'More'
    foreach ($entry in $categories.GetEnumerator()) { if ($entry.Value.Plugins -contains $stem) { $category = $entry.Key; break } }

    [pscustomobject]@{
        Stem        = $stem
        Title       = ($stem -replace '^RogueRust', '') -creplace '([a-z])([A-Z])', '$1 $2'
        Version     = $version
        Needs       = $needs
        Description = $description -replace '^Preview\.\s*', ''
        Preview     = $description -match '^Preview\.'
        Category    = $category
        HasDoc      = Test-Path $docPath
        File        = $file
    }
}
if (-not $plugins) { throw 'No plugins found.' }

# ---- Page shell ----------------------------------------------------------------------------

function New-Page([string]$Title, [string]$Description, [string]$Body, [string]$Current = '', [string]$Script = '') {
    $mark = @{ plugins = ''; designs = '' }
    if ($Current) { $mark[$Current] = ' aria-current="page"' }
    @"
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="dark">
<title>$(ConvertTo-HtmlText $Title)</title>
<meta name="description" content="$(ConvertTo-HtmlText $Description)">
<link rel="icon" type="image/svg+xml" href="assets/logo.svg">
<link rel="preload" as="font" type="font/woff2" href="assets/fonts/figtree.woff2" crossorigin>
<link rel="stylesheet" href="style.css">
</head>
<body>
<a class="skip" href="#content">Skip to content</a>
<header class="top">
  <a class="brand" href="index.html"><img class="logo" src="assets/logo.svg" alt="" width="30" height="30"><b>Rogue Rust</b></a>
  <nav class="nav" aria-label="Main">
    <a href="index.html"$($mark.plugins)>Plugins</a>
    <a href="designs.html"$($mark.designs)>Designs</a>
    <a href="$extensionUrl">Get the DLL</a>
    <a href="$repositoryUrl">GitHub</a>
    <a href="https://api.roguegaming.com.au/">Rust reference</a>
  </nav>
</header>
<main id="content">
$Body
</main>
<footer>
  <span>RogueRust plugins for Rust servers &middot; Oxide and Carbon &middot; created by RogueAssassin</span>
  <span class="end"><a href="$repositoryUrl/issues">Report a problem</a></span>
</footer>
$Script
</body>
</html>
"@
}

# ---- Output folder -------------------------------------------------------------------------

if (Test-Path $OutputDirectory) { Remove-Item $OutputDirectory -Recurse -Force }
New-Item -ItemType Directory -Path $OutputDirectory, (Join-Path $OutputDirectory 'plugins') | Out-Null
Copy-Item (Join-Path $root 'site/style.css') (Join-Path $OutputDirectory 'style.css')
# The mark and fonts are the ones the Rogue Rust reference uses, so the two sites look like one.
Copy-Item (Join-Path $root 'site/assets') (Join-Path $OutputDirectory 'assets') -Recurse
foreach ($plugin in $plugins) { Copy-Item $plugin.File.FullName (Join-Path $OutputDirectory "plugins/$($plugin.File.Name)") }
Set-Content -Path (Join-Path $OutputDirectory 'CNAME') -Value $Domain -NoNewline
# Stops GitHub Pages running Jekyll over the generated files.
Set-Content -Path (Join-Path $OutputDirectory '.nojekyll') -Value '' -NoNewline

# ---- Home page -----------------------------------------------------------------------------

# Every list is A to Z: the categories, and the plugins inside each one. "More" always comes last.
$categoryNames = @($categories.Keys | Sort-Object) + 'More'
$jump = New-Object System.Collections.Generic.List[string]
$sections = foreach ($category in $categoryNames) {
    $members = @($plugins | Where-Object Category -eq $category | Sort-Object { $_.Title })
    if ($members.Count -eq 0) { continue }
    $slug = ConvertTo-Slug $category
    $blurb = if ($categories.Contains($category)) { $categories[$category].Blurb } else { 'Everything else.' }
    $jump.Add("<a href=`"#$slug`" data-category=`"$slug`"><b>$($members.Count)</b>$(ConvertTo-HtmlText $category)</a>")

    $cards = foreach ($plugin in $members) {
        $preview = if ($plugin.Preview) { '<span class="tag">Preview</span>' } else { '' }
        $title = if ($plugin.HasDoc) { "<a href=`"$($plugin.Stem).html`">$(ConvertTo-HtmlText $plugin.Title)</a>" } else { ConvertTo-HtmlText $plugin.Title }
        $needs = if ($plugin.Needs) { "Needs RogueRust $($plugin.Needs)+" } else { '' }
        $meta = (@($needs, 'Oxide and Carbon') | Where-Object { $_ }) -join ' &middot; '
        $docLink = if ($plugin.HasDoc) { "<a class=`"button`" href=`"$($plugin.Stem).html`">Documentation</a>" } else { '' }
        @"
      <article class="card" data-search="$(ConvertTo-HtmlText ("$($plugin.Title) $($plugin.Stem) $($plugin.Description)".ToLowerInvariant()))">
        <div class="card-head"><h3>$title</h3><span class="version">v$($plugin.Version)</span>$preview</div>
        <p class="meta">$meta</p>
        <p class="blurb">$(ConvertTo-HtmlText $plugin.Description)</p>
        <div class="card-actions">$docLink<a class="button ghost" href="plugins/$($plugin.File.Name)" download>Download .cs</a></div>
      </article>
"@
    }
    @"
  <section class="category" id="$slug">
    <header class="category-head"><h2>$(ConvertTo-HtmlText $category)</h2><p>$(ConvertTo-HtmlText $blurb)</p></header>
    <div class="grid">
$($cards -join "`n")
    </div>
  </section>
"@
}

$recommendedText = if ($recommended) { "RogueRust $recommended or newer" } else { 'The latest RogueRust DLL' }
$homeBody = @"
<section class="home">
  <img class="logo" src="assets/logo.svg" alt="" width="68" height="68">
  <h1>Plugins for Rust servers</h1>
  <p>$($plugins.Count) plugins for Oxide and Carbon. Each is one <code>.cs</code> file with its own documentation page, and all of them run on the RogueRust extension DLL.</p>
  <p>See them running on <strong>[AU] RogueRust | 10x Gather | 1000x Stacks | Monthly Wipe</strong>.</p>
  <label class="search">
    <svg viewBox="0 0 16 16" aria-hidden="true"><circle cx="7" cy="7" r="4.5"/><path d="M10.5 10.5 14 14"/></svg>
    <input id="filter" type="search" placeholder="Search plugins: heli, skins, lock" aria-label="Search plugins">
    <kbd>/</kbd>
  </label>
  <p id="count" class="count" aria-live="polite"></p>
  <nav class="stats" aria-label="Categories">
$($jump -join "`n")
  </nav>
</section>

<section class="tiles" aria-label="Install">
  <a class="tile" href="$extensionUrl"><small>Start here</small><b>Get the DLL</b><span>Use $recommendedText, and restart the server after installing or updating it.</span></a>
  <div class="tile"><small>Install on</small><b>Oxide</b><dl><dt>DLL</dt><dd><code>RustDedicated_Data/Managed</code></dd><dt>Plugins</dt><dd><code>oxide/plugins</code></dd></dl></div>
  <div class="tile"><small>Install on</small><b>Carbon</b><dl><dt>DLL</dt><dd><code>carbon/extensions</code></dd><dt>Plugins</dt><dd><code>carbon/plugins</code></dd></dl></div>
</section>

<div id="plugins">
  <p id="empty" class="empty" hidden>No plugin matches that search.</p>
$($sections -join "`n")
</div>
"@

$homeScript = @'
<script>
  const filter = document.getElementById('filter');
  const total = document.querySelectorAll('.card').length;
  function apply() {
    const words = filter.value.toLowerCase().split(/\s+/).filter(Boolean);
    let shown = 0;
    document.querySelectorAll('.category').forEach(category => {
      let visible = 0;
      category.querySelectorAll('.card').forEach(card => {
        const match = words.every(word => card.dataset.search.includes(word));
        card.hidden = !match;
        if (match) visible++;
      });
      category.hidden = visible === 0;
      document.querySelector('.stats [data-category="' + category.id + '"]').hidden = visible === 0;
      shown += visible;
    });
    document.getElementById('empty').hidden = shown !== 0;
    document.getElementById('count').textContent = words.length ? shown + ' of ' + total + ' plugins' : '';
  }
  filter.addEventListener('input', apply);
  // "/" jumps to the filter, as on GitHub.
  document.addEventListener('keydown', event => {
    if (event.key === '/' && document.activeElement !== filter && !event.ctrlKey && !event.metaKey) {
      event.preventDefault();
      filter.focus();
    }
  });
</script>
'@

New-Page -Current plugins -Title 'RogueRust Plugins for Rust servers' `
    -Description 'Maintained Rust server plugins built on the RogueRust extension, with documentation and downloads.' `
    -Body $homeBody -Script $homeScript | Set-Content -Path (Join-Path $OutputDirectory 'index.html') -Encoding utf8

# ---- Documentation pages -------------------------------------------------------------------

function Convert-DocLinks([string]$Html) {
    # Links are written for browsing the repository on GitHub; point them at the site's own pages.
    $Html = $Html -replace 'href="\.\./plugins/', 'href="plugins/'
    $Html = $Html -replace 'href="(\.\./)?README\.md"', 'href="index.html"'
    $Html = $Html -replace 'href="([A-Za-z0-9_\-]+)\.md(#[^"]*)?"', 'href="$1.html$2"'
    $Html
}

# Gives every second-level heading an anchor and returns the page's contents list with the new HTML.
function Add-DocNavigation([string]$Html) {
    $items = New-Object System.Collections.Generic.List[string]
    $seen = @{}
    $Html = [regex]::Replace($Html, '<h2(?: id="([^"]*)")?>(.*?)</h2>', {
        param($m)
        $label = [regex]::Replace($m.Groups[2].Value, '<[^>]+>', '')
        $id = if ($m.Groups[1].Success -and $m.Groups[1].Value) { $m.Groups[1].Value } else { ConvertTo-Slug $label }
        if ($seen.ContainsKey($id)) { $id = "$id-2" }
        $seen[$id] = $true
        $items.Add("<li><a href=`"#$id`">$label</a></li>")
        "<h2 id=`"$id`">$($m.Groups[2].Value)<a class=`"anchor`" href=`"#$id`" aria-label=`"Link to this section`">#</a></h2>"
    })
    [pscustomobject]@{ Html = $Html; Contents = $items }
}

$docScript = @'
<script>
  document.querySelectorAll('.doc pre').forEach(block => {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'copy';
    button.textContent = 'Copy';
    button.addEventListener('click', () => {
      navigator.clipboard.writeText(block.innerText).then(() => {
        button.textContent = 'Copied';
        setTimeout(() => { button.textContent = 'Copy'; }, 1500);
      });
    });
    block.appendChild(button);
  });
</script>
'@

$pages = 0
foreach ($doc in Get-ChildItem (Join-Path $root 'docs') -Filter '*.md') {
    if ($doc.Name -eq 'README.md') { continue }   # the home page replaces the documentation index
    $navigation = Add-DocNavigation (Convert-DocLinks (ConvertFrom-Markdown -Path $doc.FullName).Html)
    $plugin = $plugins | Where-Object Stem -eq $doc.BaseName
    $toolbar = ''
    $title = $doc.BaseName
    $summary = 'RogueRust plugin documentation.'
    if ($plugin) {
        $title = "$($plugin.Stem) $($plugin.Version)"
        $summary = $plugin.Description
        $toolbar = "<div class=`"doc-toolbar`"><a class=`"button primary`" href=`"plugins/$($plugin.File.Name)`" download>Download $($plugin.File.Name)</a><span class=`"version`">v$($plugin.Version)</span></div>"
    }
    $contents = if ($navigation.Contents.Count -gt 1) { "<aside class=`"contents`" aria-label=`"On this page`"><h2>On this page</h2><ul>$($navigation.Contents -join '')</ul></aside>" } else { '' }
    $body = "<div class=`"doc-layout`">`n<article class=`"doc`">`n$toolbar`n$($navigation.Html)`n</article>`n$contents`n</div>"
    New-Page -Title "$title - RogueRust Plugins" -Description $summary -Body $body -Script $docScript |
        Set-Content -Path (Join-Path $OutputDirectory "$($doc.BaseName).html") -Encoding utf8
    $pages++
}

# ---- Raid base designs -------------------------------------------------------------------

# One floor plan as a picture: a square for each built cell, the core marked. The words for it are on the figure.
function New-PlanSvg($plan) {
    $size = $plan.size
    $shapes = for ($row = 0; $row -lt $size; $row++) {
        for ($column = 0; $column -lt $size; $column++) {
            $mark = [string]$plan.rows[$row][$column]
            if ($mark -eq '.') { continue }
            $class = if ($mark -eq 'C') { 'core' } else { 'cell' }
            "<rect class=`"$class`" x=`"$($column * 10 + 0.5)`" y=`"$($row * 10 + 0.5)`" width=`"9`" height=`"9`"/>"
        }
    }
    "<figure class=`"plan`"><svg viewBox=`"0 0 $($size * 10) $($size * 10)`" width=`"$($size * 10)`" height=`"$($size * 10)`" role=`"img`" aria-label=`"$size by $size floor plan`">$($shapes -join '')</svg><figcaption>${size}x$size</figcaption></figure>"
}

$designsPath = Join-Path $root 'site/raidbase-designs.json'
$designs = Get-Content $designsPath -Raw | ConvertFrom-Json

$tierRows = foreach ($tier in $designs.tiers) {
    $guaranteed = $tier.guaranteed -join ', '
    "<tr><th scope=`"row`">$(ConvertTo-HtmlText $tier.name)</th><td>$($tier.weight)</td><td>$($tier.size)x$($tier.size)</td><td>$(ConvertTo-HtmlText $tier.walls)</td><td>$(ConvertTo-HtmlText $tier.doors)</td><td>$($tier.turrets)</td><td>$($tier.traps)</td><td>$($tier.guards)</td><td>$($tier.defenders)</td><td>$(ConvertTo-HtmlText ($tier.guardMix -join ', '))</td><td>$($tier.decoys)</td><td>$(ConvertTo-HtmlText $tier.boxes)</td><td>$($tier.refund)%</td><td>$(ConvertTo-HtmlText $guaranteed)</td></tr>"
}

function Format-Change($value, [string]$label) { if ($value -ge 0) { if ($value -eq 1) { "1 $($label -replace 's$')" } else { "$value $label" } } }
$variantRows = foreach ($tier in $designs.tiers) {
    foreach ($variant in $tier.variants) {
        $changes = @(
            (Format-Change $variant.turrets 'turrets'), (Format-Change $variant.traps 'traps'),
            (Format-Change $variant.storeys 'storeys'), (Format-Change $variant.decoys 'decoy doors'),
            (Format-Change $variant.guards 'guards'), (Format-Change $variant.defenders 'defenders')
        ) | Where-Object { $_ }
        $changeText = if ($changes) { $changes -join ', ' } else { 'Tier settings' }
        $sizeText = if ($variant.sizes) { $variant.sizes -join ', ' } else { "$($tier.size)x$($tier.size)" }
        $layoutText = if ($variant.layouts) { $variant.layouts -join ', ' } else { 'Any' }
        "<tr><th scope=`"row`">$(ConvertTo-HtmlText "$($tier.name) $($variant.name)")</th><td>$($variant.weight)</td><td>$(ConvertTo-HtmlText $sizeText)</td><td class=`"wrap short`">$(ConvertTo-HtmlText $changeText)</td><td class=`"wrap`">$(ConvertTo-HtmlText $layoutText)</td></tr>"
    }
}

$layoutCards = foreach ($layout in $designs.layouts) {
    $plans = foreach ($plan in $layout.sizes) { New-PlanSvg $plan }
    "<article class=`"layout`"><h3>$(ConvertTo-HtmlText $layout.name)</h3><div class=`"plans`">$($plans -join '')</div></article>"
}

$designBody = @"
<div class="designs">
<h1>Raid base designs</h1>
<p>What <a href="RogueRustRaidBases.html">RogueRustRaidBases</a> can build with its default settings. Each base picks a tier, then a variant, then a floor plan and size, so two in a row rarely look alike. Server owners can change every number here.</p>

<h2>How a base is put together</h2>
<ul>
  <li><strong>One way in.</strong> A single door leads in from outside, then one door into each room on the way to the core. Every door has a code lock, so the way through is explosives.</li>
  <li><strong>The core</strong> holds the tool cupboard and the best loot. It is in a different room each time, on the ground or any of three floors above. Other rooms off the route are sealed.</li>
  <li><strong>Ladder hatches</strong> lead up to an upstairs core. They are locked and have to be blown open like the doors, and raiders need their own ladders to climb up.</li>
  <li><strong>Decoy doors</strong> lead into side rooms with a shotgun trap and a box.</li>
  <li><strong>Traps.</strong> About half watch a doorway and the rest watch a plain wall, so blowing a way in can meet one.</li>
  <li><strong>Turrets.</strong> Half stand indoors facing a doorway and stay off until the base is first hit. The rest are roof sentries no higher than the second floor, spread apart, one watching the entrance.</li>
  <li><strong>Scientists.</strong> The game's own scientists guard the outside, and on tougher tiers more appear inside when the base is first damaged. They are only there while players are near, and ones you kill stay dead.</li>
  <li><strong>Slopes and storeys.</strong> Bases can step down sloping ground, and stand up to four storeys tall.</li>
  <li><strong>Loot.</strong> The explosives needed to get in are partly or fully put back in the core, and a counter above the hotbar shows how many items are left.</li>
</ul>

<h2>Tiers</h2>
<div class="table-scroll"><table>
<thead><tr><th scope="col">Tier</th><th scope="col">Spawn weight</th><th scope="col">Usual size</th><th scope="col">Walls, outer / core</th><th scope="col">Doors, entrance / middle / core</th><th scope="col">Turrets</th><th scope="col">Traps</th><th scope="col">Guards outside</th><th scope="col">Defenders inside</th><th scope="col">Chance per guard</th><th scope="col">Decoys</th><th scope="col">Boxes</th><th scope="col">Explosives put back</th><th scope="col">Always in the core</th></tr></thead>
<tbody>$($tierRows -join '')</tbody>
</table></div>

<h2>Variants</h2>
<p>Players are not told which variant they are looking at. A change listed here replaces the tier's number; larger bases also get a few extra defences.</p>
<div class="table-scroll"><table>
<thead><tr><th scope="col">Variant</th><th scope="col">Weight</th><th scope="col">Sizes</th><th scope="col">Changes</th><th scope="col">Floor plans</th></tr></thead>
<tbody>$($variantRows -join '')</tbody>
</table></div>

<h2>Floor plans</h2>
<p>All $(@($designs.layouts).Count) plans, seen from above, at each size. <span class="key cell-key"></span> a room <span class="key core-key"></span> the core. Some plans look alike when small.</p>
<div class="layouts">
$($layoutCards -join "`n")
</div>
</div>
"@
New-Page -Current designs -Title 'Raid base designs - RogueRust Plugins' -Description 'The floor plans, tiers and variants RogueRustRaidBases builds.' -Body $designBody |
    Set-Content -Path (Join-Path $OutputDirectory 'designs.html') -Encoding utf8

New-Page -Title 'Page not found - RogueRust Plugins' -Description 'Page not found.' `
    -Body '<section class="hero"><h1>Page not found</h1><p>That page does not exist. <a href="index.html">Back to the plugin list</a>.</p></section>' |
    Set-Content -Path (Join-Path $OutputDirectory '404.html') -Encoding utf8

Write-Host "Built $($plugins.Count) plugins and $pages documentation pages into $OutputDirectory"
