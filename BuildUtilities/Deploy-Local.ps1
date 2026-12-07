<#
.SYNOPSIS
    Builds ScriptScripter and deploys the desktop app to a local "no install" folder.

.DESCRIPTION
    One-step local build + deploy:
      1. Locates MSBuild via vswhere.
      2. Restores NuGet packages (packages.config style) into src\packages.
      3. Builds src\ScriptScripter.sln.
      4. Mirrors ScriptScripter.DesktopApp\bin\<Configuration> into the destination,
         leaving the Live\ folder (which holds config.json) untouched.
      5. Overlays Processor\smo_libs\v12.0 so the full SMO set is present.
      6. Adds ScriptScripter.Command.exe (the command-line tool) beside the desktop
         app, where DiffNinja expects to find it.
      7. Rewrites the deployed exe.config so ConfigurationSettingsFile points at
         .\Live\config.json instead of %programdata%\ScriptScripter\config.json.

    Your settings live in <Destination>\Live\config.json and are never written,
    deleted, or overwritten by this script.

.PARAMETER Configuration
    Build configuration. Defaults to Release.

.PARAMETER DestinationPath
    Install folder. Defaults to E:\ProgramFilesNoInstall\ScriptScripter.

.PARAMETER SkipBuild
    Deploy whatever is already in bin\<Configuration> without rebuilding.

.PARAMETER SkipRestore
    Skip the NuGet restore step.

.PARAMETER Force
    Stop a running ScriptScripter.DesktopApp.exe instead of aborting.

.EXAMPLE
    .\BuildUtilities\Deploy-Local.ps1

.EXAMPLE
    .\BuildUtilities\Deploy-Local.ps1 -Configuration Debug -Force
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release',

    [string] $DestinationPath = 'E:\ProgramFilesNoInstall\ScriptScripter',

    [switch] $SkipBuild,

    [switch] $SkipRestore,

    [switch] $Force
)

$ErrorActionPreference = 'Stop'

# ---------------------------------------------------------------- paths ------

$repoRoot    = Split-Path -Parent $PSScriptRoot
$solution    = Join-Path $repoRoot 'src\ScriptScripter.sln'
$binPath     = Join-Path $repoRoot "src\ScriptScripter.DesktopApp\bin\$Configuration"
$smoLibsPath = Join-Path $repoRoot 'src\ScriptScripter.Processor\smo_libs\v12.0'
$cmdBinPath  = Join-Path $repoRoot "src\ScriptScripter.Command\bin\$Configuration"
$cmdFileNames = @('ScriptScripter.Command.exe', 'ScriptScripter.Command.exe.config', 'ScriptScripter.Command.pdb')
$liveDirName = 'Live'
$configValue = ".\$liveDirName\config.json"

if (-not (Test-Path -LiteralPath $solution)) {
    throw "Solution not found at $solution. Run this script from inside the ScriptScripter repo."
}

Write-Host "Repo        : $repoRoot"
Write-Host "Destination : $DestinationPath"
Write-Host "Config      : $Configuration"
Write-Host ''

# ------------------------------------------------- app-is-running check ------

$running = @(Get-Process -Name 'ScriptScripter.DesktopApp' -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    if (-not $Force) {
        throw "ScriptScripter.DesktopApp.exe is running (PID $($running.Id -join ', ')). Close it, or re-run with -Force to stop it automatically."
    }

    Write-Host "Stopping running ScriptScripter.DesktopApp.exe (PID $($running.Id -join ', '))..."
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 20
}

# ------------------------------------------------------------- msbuild ------

function Resolve-MSBuildPath {
    $onPath = Get-Command 'msbuild.exe' -ErrorAction SilentlyContinue
    if ($null -ne $onPath) { return $onPath.Source }

    $vsWhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path -LiteralPath $vsWhere)) {
        throw "Could not find msbuild.exe on PATH, and vswhere.exe is missing at $vsWhere. Install Visual Studio or the Build Tools."
    }

    $found = & $vsWhere -latest -prerelease -products * `
                        -requires Microsoft.Component.MSBuild `
                        -find 'MSBuild\**\Bin\MSBuild.exe' |
             Select-Object -First 1

    if ([string]::IsNullOrWhiteSpace($found)) {
        throw 'vswhere.exe could not locate MSBuild. Install the "MSBuild" component in the Visual Studio Installer.'
    }

    return $found
}

if (-not $SkipBuild) {
    $msbuild = Resolve-MSBuildPath
    Write-Host "MSBuild     : $msbuild"
    Write-Host ''

    if (-not $SkipRestore) {
        Write-Host '--- Restoring NuGet packages ---'

        $nuget = Get-Command 'nuget.exe' -ErrorAction SilentlyContinue
        if ($null -ne $nuget) {
            & $nuget.Source restore $solution
        }
        else {
            # No nuget.exe available; MSBuild's integrated restore handles
            # packages.config projects when RestorePackagesConfig is set.
            & $msbuild $solution /t:Restore /p:RestorePackagesConfig=true /v:minimal /nologo
        }

        if ($LASTEXITCODE -ne 0) { throw "NuGet restore failed (exit code $LASTEXITCODE)." }
        Write-Host ''
    }

    Write-Host '--- Building solution ---'
    & $msbuild $solution /p:Configuration=$Configuration /p:Platform='Any CPU' /m /v:minimal /nologo
    if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)." }
    Write-Host ''
}

if (-not (Test-Path -LiteralPath $binPath)) {
    throw "Build output not found at $binPath."
}

if (-not (Test-Path -LiteralPath (Join-Path $cmdBinPath 'ScriptScripter.Command.exe'))) {
    throw "Command-line tool build output not found at $cmdBinPath."
}

# -------------------------------------------------------------- deploy ------

$liveDir = Join-Path $DestinationPath $liveDirName
$isFirstDeploy = -not (Test-Path -LiteralPath $DestinationPath)

if ($isFirstDeploy) {
    Write-Host "Creating destination folder $DestinationPath"
    New-Item -ItemType Directory -Path $DestinationPath -Force | Out-Null
}

Write-Host '--- Mirroring build output ---'

# The SMO set is owned by the overlay pass below, not by bin\, so exclude those
# names here. Otherwise /MIR would prune the ones bin\ doesn't carry
# (SmoExtended, BatchParserClient, ...) on every single run.
$smoFileNames = @(Get-ChildItem -LiteralPath $smoLibsPath -Filter '*.dll' -File |
                  Select-Object -ExpandProperty Name)

# /MIR prunes files removed from the build, so the install folder never
# accumulates stale assemblies. /XD on the Live folder keeps config.json safe --
# robocopy will neither copy into nor delete an excluded directory.
& robocopy.exe $binPath $DestinationPath /MIR /XD $liveDir /XF $smoFileNames /NFL /NDL /NJH /NJS /NP /R:3 /W:2
$robocopyExit = $LASTEXITCODE
if ($robocopyExit -ge 8) { throw "robocopy failed copying build output (exit code $robocopyExit)." }

Write-Host '--- Overlaying SMO v12 libraries ---'
& robocopy.exe $smoLibsPath $DestinationPath *.dll /NFL /NDL /NJH /NJS /NP /R:3 /W:2
$robocopyExit = $LASTEXITCODE
if ($robocopyExit -ge 8) { throw "robocopy failed copying smo_libs (exit code $robocopyExit)." }

Write-Host '--- Adding the command-line tool ---'

# ScriptScripter.Command shares every assembly with the desktop app, so only its
# own exe, config and pdb are added. Its NLog.config is left out on purpose: the
# desktop app's copy stays. The /MIR pass above removes these three files on
# every run (they aren't in the desktop app's bin), and this pass puts them back.
& robocopy.exe $cmdBinPath $DestinationPath $cmdFileNames /NFL /NDL /NJH /NJS /NP /R:3 /W:2
$robocopyExit = $LASTEXITCODE
if ($robocopyExit -ge 8) { throw "robocopy failed copying the command-line tool (exit code $robocopyExit)." }

foreach ($name in $cmdFileNames) {
    if (-not (Test-Path -LiteralPath (Join-Path $DestinationPath $name))) {
        throw "Expected $name in $DestinationPath after deploy, but it is missing."
    }
}

Write-Host ''

# -------------------------------------------- patch deployed exe.config ------

$deployedConfig = Join-Path $DestinationPath 'ScriptScripter.DesktopApp.exe.config'
if (-not (Test-Path -LiteralPath $deployedConfig)) {
    throw "Expected $deployedConfig after deploy, but it is missing."
}

Write-Host '--- Pointing ConfigurationSettingsFile at the Live folder ---'

$xml = New-Object System.Xml.XmlDocument
$xml.PreserveWhitespace = $true
$xml.Load($deployedConfig)

$setting = $xml.SelectSingleNode(
    "/configuration/applicationSettings/ScriptScripter.Processor.Properties.Settings/setting[@name='ConfigurationSettingsFile']/value")

if ($null -eq $setting) {
    throw "Could not find the ConfigurationSettingsFile setting in $deployedConfig. The config layout may have changed -- update Deploy-Local.ps1."
}

if ($setting.InnerText -ne $configValue) {
    Write-Host "  $($setting.InnerText)  ->  $configValue"
    $setting.InnerText = $configValue
    $xml.Save($deployedConfig)
}
else {
    Write-Host "  already $configValue"
}

Write-Host ''

# ----------------------------------------------------- settings sanity ------

if (-not (Test-Path -LiteralPath $liveDir)) {
    New-Item -ItemType Directory -Path $liveDir -Force | Out-Null
}

$liveConfig = Join-Path $liveDir 'config.json'
if (Test-Path -LiteralPath $liveConfig) {
    Write-Host "Settings preserved: $liveConfig"
}
else {
    Write-Warning "No settings file at $liveConfig yet -- ScriptScripter will create one on first run."
}

$exe = Join-Path $DestinationPath 'ScriptScripter.DesktopApp.exe'
$version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion

Write-Host ''
Write-Host "Deployed ScriptScripter $version to $DestinationPath" -ForegroundColor Green

# robocopy leaves a non-zero $LASTEXITCODE even on success, so be explicit.
exit 0
