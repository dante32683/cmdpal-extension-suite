<#
.SYNOPSIS
    Builds the extensions as Release MSIX packages and installs them for this user, outside the repo.

.DESCRIPTION
    Each package is built unsigned, extracted to <InstallRoot>\<PackageName>, and registered from
    there with Add-AppxPackage -Register (Developer Mode). Running extensions therefore never load
    from the repo's bin folders, so cleaning or rebuilding the repo cannot stop them.

    Everything is built before anything is stopped, so a failed build leaves the running
    extensions alone. Then Command Palette, the extension COM servers, and the Awake keeper are
    stopped, the packages are replaced and registered, and Command Palette is started again if it
    was running. A registration from another folder (an old Debug registration from bin) is
    removed with -PreserveApplicationData, which keeps the package's settings and data.

.PARAMETER Project
    Project folder names under src to install. Default: every project with a Package.appxmanifest.

.PARAMETER Platform
    x64 or ARM64. Default: this machine's architecture.

.PARAMETER InstallRoot
    Folder that holds one subfolder per installed package.

.EXAMPLE
    .\scripts\Install-Extensions.ps1 -Project DockExtension
#>
[CmdletBinding()]
param(
    [string[]]$Project,
    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = $(if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'ARM64' } else { 'x64' }),
    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'Programs\CmdPalExtensions')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repositoryRoot = Split-Path $PSScriptRoot -Parent
$stagingRoot = Join-Path $repositoryRoot '.artifacts\install'
$commandPaletteApp = 'shell:AppsFolder\Microsoft.CommandPalette_8wekyb3d8bbwe!App'

# Helper processes that run from inside an installed package and lock its files, by package.
$keeperProcessNames = @{ NpuAwakeExtension = 'NpuAwakeKeeper' }

$projects = @(Get-ChildItem -LiteralPath (Join-Path $repositoryRoot 'src') -Directory |
    Where-Object { Test-Path (Join-Path $_.FullName 'Package.appxmanifest') } |
    Where-Object { -not $Project -or $_.Name -in $Project } |
    Sort-Object Name)
if ($Project) {
    $missing = $Project | Where-Object { $_ -notin $projects.Name }
    if ($missing) { throw "No packaged project named: $($missing -join ', ')" }
}

# 1. Build every package first.
$packages = foreach ($projectDir in $projects) {
    [xml]$manifest = Get-Content -Raw -LiteralPath (Join-Path $projectDir.FullName 'Package.appxmanifest')
    $packageName = $manifest.Package.Identity.Name
    $packageDir = Join-Path $stagingRoot $packageName
    if (Test-Path $packageDir) { Remove-Item -LiteralPath $packageDir -Recurse -Force }

    Write-Host "==> Building $packageName ($Platform Release)" -ForegroundColor Cyan
    $csproj = Get-ChildItem -LiteralPath $projectDir.FullName -Filter '*.csproj' | Select-Object -First 1
    # The packages are framework-dependent, and the SDK refuses to trim those
    # (NETSDK1102), so the template's Release trimming is switched off here.
    dotnet build $csproj.FullName -c Release -p:Platform=$Platform --nologo -v q `
        -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never `
        -p:PublishTrimmed=false "-p:AppxPackageDir=$packageDir\" | Out-Host  # keep build output out of $packages
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $packageName." }

    $msix = Get-ChildItem -LiteralPath $packageDir -Filter "${packageName}_*_$Platform.msix" -Recurse |
        Select-Object -First 1
    if (-not $msix) { throw "No $Platform MSIX was produced for $packageName under $packageDir." }
    [pscustomobject]@{ Name = $packageName; Msix = $msix.FullName; Target = Join-Path $InstallRoot $packageName }
}

# 2. Stop Command Palette and everything that may hold the installed files open.
$commandPalette = @(Get-Process Microsoft.CmdPal.UI -ErrorAction SilentlyContinue)
$commandPalette | Stop-Process -Force
Get-CimInstance Win32_Process |
    Where-Object {
        ($_.CommandLine -like '*-RegisterProcessAsComServer*' -and $_.Name -replace '\.exe$' -in $packages.Name) -or
        ($_.Name -replace '\.exe$' -in @($packages.Name | ForEach-Object { $keeperProcessNames[$_] }))
    } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

# 3. Replace and register each package.
foreach ($package in $packages) {
    foreach ($existing in @(Get-AppxPackage -Name $package.Name -ErrorAction SilentlyContinue)) {
        if ($existing.InstallLocation -and $existing.InstallLocation.TrimEnd('\') -ine $package.Target) {
            Write-Host "Removing $($existing.PackageFullName) registered from $($existing.InstallLocation)"
            Remove-AppxPackage -Package $existing.PackageFullName -PreserveApplicationData
        }
    }

    if (Test-Path $package.Target) { Remove-Item -LiteralPath $package.Target -Recurse -Force }
    [System.IO.Compression.ZipFile]::ExtractToDirectory($package.Msix, $package.Target)
    # Packaging metadata that a loose (-Register) install does not use.
    foreach ($file in 'AppxBlockMap.xml', 'AppxSignature.p7x', '[Content_Types].xml') {
        Remove-Item -LiteralPath (Join-Path $package.Target $file) -Force -ErrorAction SilentlyContinue
    }

    Write-Host "Registering $($package.Name) from $($package.Target)"
    Add-AppxPackage -Register (Join-Path $package.Target 'AppxManifest.xml') -ForceApplicationShutdown
}

if ($commandPalette) {
    Start-Process explorer.exe $commandPaletteApp
}

Get-AppxPackage | Where-Object Name -in $packages.Name | Select-Object Name, InstallLocation | Format-Table -AutoSize
