#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Builds the plugin website (https://plugins.roguegaming.com.au) into ./_site.

.DESCRIPTION
    The site is generated from what is already in the repository, so it cannot drift from it:
      - plugins/*.cs      -> the catalogue (name and version come from each [Info] attribute)
      - README.md         -> the one-line description beside each plugin
      - docs/*.md         -> one page per plugin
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
    'Information and chat'    = @{ Blurb = 'What players read and see in game.'; Plugins = @('RogueRustCustomPlayerMessages', 'RogueRustDeathNotes', 'RogueRustServerInfo') }
    'Players and progression' = @{ Blurb = 'Skins, blueprints, crafting and where players spawn.'; Plugins = @('RogueRustBlueprintManager', 'RogueRustCraftingController', 'RogueRustRandoSpawns', 'RogueRustSkins') }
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

function New-Page([string]$Title, [string]$Description, [string]$Body, [switch]$Landing, [string]$Script = '') {
    $homeLink = if ($Landing) { '' } else { '<a class="nav-link" href="index.html">All plugins</a>' }
    @"
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="dark">
<title>$(ConvertTo-HtmlText $Title)</title>
<meta name="description" content="$(ConvertTo-HtmlText $Description)">
<link rel="stylesheet" href="style.css">
</head>
<body>
<a class="skip" href="#content">Skip to content</a>
<header class="site-header">
  <a class="brand" href="index.html"><span class="badge">RR</span><span class="brand-text"><strong>RogueRust</strong> Plugins</span></a>
  <nav aria-label="Site">
    $homeLink
    <a class="nav-link" href="$extensionUrl">Get the DLL</a>
    <a class="nav-link" href="$repositoryUrl">GitHub</a>
  </nav>
</header>
<main id="content">
$Body
</main>
<footer class="site-footer">
  <span>RogueRust plugins for Rust servers &middot; Oxide and Carbon &middot; created by RogueAssassin</span>
  <a href="$repositoryUrl/issues">Report a problem</a>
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
    $jump.Add("<a href=`"#$slug`" data-category=`"$slug`">$(ConvertTo-HtmlText $category)<span>$($members.Count)</span></a>")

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
<section class="hero">
  <h1>Plugins for Rust servers</h1>
  <p>$($plugins.Count) plugins for Oxide and Carbon. Each is one <code>.cs</code> file with its own documentation page, and all of them run on the RogueRust extension DLL.</p>
  <div class="hero-actions">
    <a class="button primary" href="$extensionUrl">Get the DLL</a>
    <a class="button" href="#plugins">Browse the plugins</a>
  </div>
</section>

<section class="install" aria-labelledby="install-title">
  <h2 id="install-title">Install in two steps</h2>
  <p>Use $recommendedText for the current plugins, and restart the server after installing or updating the DLL.</p>
  <div class="install-grid">
    <dl>
      <dt>Oxide</dt>
      <dd><span>DLL</span><code>RustDedicated_Data/Managed</code></dd>
      <dd><span>Plugins</span><code>oxide/plugins</code></dd>
    </dl>
    <dl>
      <dt>Carbon</dt>
      <dd><span>DLL</span><code>carbon/extensions</code></dd>
      <dd><span>Plugins</span><code>carbon/plugins</code></dd>
    </dl>
  </div>
</section>

<section id="plugins" class="catalogue">
  <div class="toolbar">
    <input id="filter" class="filter" type="search" placeholder="Filter by name or what it does, for example: heli, skins, lock" aria-label="Filter plugins">
    <p id="count" class="count" aria-live="polite">$($plugins.Count) plugins</p>
  </div>
  <nav class="jump" aria-label="Categories">
$($jump -join "`n")
  </nav>
  <p id="empty" class="note" hidden>No plugin matches that filter.</p>
$($sections -join "`n")
</section>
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
      document.querySelector('.jump [data-category="' + category.id + '"]').hidden = visible === 0;
      shown += visible;
    });
    document.getElementById('empty').hidden = shown !== 0;
    document.getElementById('count').textContent = words.length ? shown + ' of ' + total + ' plugins' : total + ' plugins';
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

New-Page -Landing -Title 'RogueRust Plugins for Rust servers' `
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

New-Page -Title 'Page not found - RogueRust Plugins' -Description 'Page not found.' `
    -Body '<section class="hero"><h1>Page not found</h1><p>That page does not exist. <a href="index.html">Back to the plugin list</a>.</p></section>' |
    Set-Content -Path (Join-Path $OutputDirectory '404.html') -Encoding utf8

Write-Host "Built $($plugins.Count) plugins and $pages documentation pages into $OutputDirectory"
