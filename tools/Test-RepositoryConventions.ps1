<#
.SYNOPSIS
    Validates package, COM, provider, and solution identities across the monorepo.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$sourceRoot = Join-Path $repositoryRoot 'src'
$solutionPath = Join-Path $repositoryRoot 'NpuCommandPaletteExtensions.sln'
$failures = [System.Collections.Generic.List[string]]::new()

function Add-DuplicateFailures {
    param(
        [Parameter(Mandatory)][string]$Label,
        [Parameter(Mandatory)][object[]]$Values
    )

    $Values |
        Group-Object Value |
        Where-Object Count -gt 1 |
        ForEach-Object {
            $locations = ($_.Group | ForEach-Object Path) -join ', '
            $failures.Add("Duplicate $Label '$($_.Name)': $locations")
        }
}

$manifests = @(Get-ChildItem -LiteralPath $sourceRoot -Filter 'Package.appxmanifest' -File -Recurse | Sort-Object FullName)
if ($manifests.Count -eq 0) {
    throw 'No extension manifests were found.'
}

$packageNames = @()
$appExtensionIds = @()
$comClassIds = @()
$providerIds = @()
$solutionText = Get-Content -Raw -LiteralPath $solutionPath

$sourceFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Filter '*.cs' -File -Recurse |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' })
$allSourceText = ($sourceFiles | ForEach-Object { Get-Content -Raw -LiteralPath $_.FullName }) -join "`n"

# A package may host several providers (DockExtension hosts four), so every app-extension
# entry and COM class in a manifest is checked, not just the first.
foreach ($manifest in $manifests) {
    $relativeManifest = [System.IO.Path]::GetRelativePath($repositoryRoot, $manifest.FullName)
    $text = Get-Content -Raw -LiteralPath $manifest.FullName
    $packageMatch = [regex]::Match($text, '<Identity\s+[^>]*Name="(?<value>[^"]+)"')
    $extensionMatches = @([regex]::Matches($text, '<uap3:AppExtension\s+[^>]*Id="(?<value>[^"]+)"'))
    $classMatches = @([regex]::Matches($text, '<com:Class\s+[^>]*Id="(?<value>[^"]+)"'))
    $activationIds = @([regex]::Matches($text, '<CreateInstance\s+ClassId="(?<value>[^"]+)"') |
        ForEach-Object { $_.Groups['value'].Value.ToLowerInvariant() })

    if (-not $packageMatch.Success) { $failures.Add("$relativeManifest has no package identity.") }
    if ($extensionMatches.Count -eq 0) { $failures.Add("$relativeManifest has no app-extension ID.") }
    if ($classMatches.Count -eq 0) { $failures.Add("$relativeManifest has no COM class ID.") }

    if ($packageMatch.Success) { $packageNames += @{ Value = $packageMatch.Groups['value'].Value; Path = $relativeManifest } }
    foreach ($match in $extensionMatches) { $appExtensionIds += @{ Value = $match.Groups['value'].Value; Path = $relativeManifest } }
    foreach ($match in $classMatches) {
        $classId = $match.Groups['value'].Value.ToLowerInvariant()
        $comClassIds += @{ Value = $classId; Path = $relativeManifest }
        if ($allSourceText -notmatch ('\[Guid\("' + [regex]::Escape($classId) + '"\)\]')) {
            $failures.Add("$relativeManifest COM class ID $classId does not match an extension [Guid].")
        }
        if ($classId -notin $activationIds) {
            $failures.Add("$relativeManifest COM class ID $classId is not activated by any app extension.")
        }
    }

    $project = Get-ChildItem -LiteralPath $manifest.DirectoryName -Filter '*.csproj' -File | Select-Object -First 1
    if (-not $project) {
        $failures.Add("$relativeManifest has no project file.")
    }
    elseif ($solutionText -notmatch [regex]::Escape([System.IO.Path]::GetRelativePath($repositoryRoot, $project.FullName))) {
        $failures.Add("$([System.IO.Path]::GetRelativePath($repositoryRoot, $project.FullName)) is not included in the solution.")
    }
}

$providers = @($sourceFiles | Where-Object Name -like '*CommandsProvider.cs')
if ($providers.Count -eq 0) {
    $failures.Add('No commands providers were found.')
}

foreach ($provider in $providers) {
    $providerText = Get-Content -Raw -LiteralPath $provider.FullName
    $providerMatch = [regex]::Match($providerText, '(?m)^\s*(?:this\.)?Id\s*=\s*"(?<value>[^"]+)"')
    $relativeProvider = [System.IO.Path]::GetRelativePath($repositoryRoot, $provider.FullName)
    $project = Get-ChildItem -LiteralPath $provider.DirectoryName -Filter '*.csproj' -File | Select-Object -First 1
    if ($project -and $solutionText -notmatch [regex]::Escape([System.IO.Path]::GetRelativePath($repositoryRoot, $project.FullName))) {
        $failures.Add("$([System.IO.Path]::GetRelativePath($repositoryRoot, $project.FullName)) is not included in the solution.")
    }
    if (-not $providerMatch.Success) {
        $failures.Add("$relativeProvider has no non-empty provider ID.")
        continue
    }

    $providerId = $providerMatch.Groups['value'].Value
    $providerIds += @{ Value = $providerId; Path = $relativeProvider }
    $duplicateCommandIds = $sourceFiles |
        Where-Object FullName -ne $provider.FullName |
        Where-Object { (Get-Content -Raw -LiteralPath $_.FullName) -match ('\bId\s*=\s*"' + [regex]::Escape($providerId) + '"') }
    foreach ($duplicate in $duplicateCommandIds) {
        $relativeDuplicate = [System.IO.Path]::GetRelativePath($repositoryRoot, $duplicate.FullName)
        $failures.Add("$relativeDuplicate reuses provider ID '$providerId' as a command or page ID.")
    }
}

Add-DuplicateFailures 'package identity' $packageNames
Add-DuplicateFailures 'app-extension ID' $appExtensionIds
Add-DuplicateFailures 'COM class ID' $comClassIds
Add-DuplicateFailures 'provider ID' $providerIds

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Error $_ -ErrorAction Continue }
    exit 1
}

Write-Host "Repository conventions: PASS ($($manifests.Count) packages, $($providers.Count) providers, all identities unique and wired)." -ForegroundColor Green
