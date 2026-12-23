param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') { throw 'Invalid release version.' }
$root = Split-Path $PSScriptRoot -Parent
[xml]$project = Get-Content "$root/TwitchCraft_SOURCE/TwitchCraft.csproj" -Raw
$expected = if (($Version.Split('.')).Count -eq 3) { "$Version.0" } else { $Version }
if ($project.Project.PropertyGroup.Version -ne $expected -or $project.Project.PropertyGroup.FileVersion -ne $expected) { throw 'Release version does not match application metadata.' }
$changelog = Get-Content "$root/CHANGELOG.md" -Raw
$escaped = [regex]::Escape($Version)
$entry = [regex]::Match($changelog, "(?ms)^## \[$escaped\][^\r\n]*\r?\n(.*?)(?=^## |\z)")
if (-not $entry.Success -or -not $entry.Groups[1].Value.Trim()) { throw 'Missing changelog entry.' }
$catalog = Get-Content "$root/TwitchCraft_SOURCE/Setup/MinecraftVersionSupport.cs" -Raw
$versions = @([regex]::Matches($catalog, '(?m)^\s*new\("([\d.]+)", "([\d.]*)", (\d+),') | ForEach-Object {
    [pscustomobject]@{ ID = $_.Groups[1].Value; Display = if ($_.Groups[2].Value) { $_.Groups[2].Value } else { $_.Groups[1].Value }; JDK = $_.Groups[3].Value }
})
$setup = Get-Content "$root/TwitchCraft_SOURCE/Frames/Setup.xaml.cs" -Raw
$preferred = [regex]::Match($setup, 'DefaultMinecraftVersion\s*=\s*"([\d.]+)"').Groups[1].Value
if (-not $versions.Count -or -not $preferred -or $preferred -notin $versions.Display) { throw 'Unable to determine Minecraft compatibility.' }
$ranges = @($versions | Group-Object JDK | ForEach-Object { if ($_.Count -eq 1) { $_.Group[0].Display } else { "$($_.Group[0].Display)–$($_.Group[-1].Display)" } })
$jdks = ($versions.JDK | Sort-Object -Unique) -join '/'
$notes = @"
STREAMING ON TWITCH JUST GOT A WHOLE LOT BETTER...

And playing Minecraft just got a whole lot harder (or easier, depending on how nice your Twitch viewers are...)

This mod allows your Twitch chat to directly affect your Minecraft game, with many commands and countless features!

**WHAT'S INCLUDED:**
- Live Twitch chat interaction with viewers directly affecting the Minecraft world
- Many different commands, such as !explode, !mob, !effect, !lightning
- Advanced command system with targeting (player / all players / random), validation, and dynamic multiplayer cost scaling
- A complex token system that awards viewers tokens which can be used for commands
- Various commands for tokens, such as !givetokens, !removetokens, !tradetokens, !gambletokens
- Passive token rewards for viewers
- Twitch chat minigames
- MULTIPLAYER and VERSION selection
- Automatic viewer AND statistics tracking
- Integrated Minecraft server control (start / pause / restart / reset)
- Detailed interface with Twitch and Minecraft logs
- Automatic configuration and Java detection
- Bits to tokens converter

**REQUIREMENTS:**
- Windows 10 or 11
- Minecraft Java Edition
- JDK-$jdks

A command list for the bot can be found at https://antnygamer.github.io/TwitchCraft/commands/

The bot can ONLY be played on Minecraft versions $($ranges -join ' and ') ($preferred preferred). Earlier or later versions of Minecraft may work but can be unpredictable and/or crash!

**CHANGELOG:**
$($entry.Groups[1].Value.Trim())

Enjoy!
"@
Set-Content -LiteralPath $OutputPath -Value $notes -Encoding utf8
