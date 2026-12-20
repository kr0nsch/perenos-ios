<# Verify a complete release folder or the output of the Windows packaging script. #>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Directory,
    [Parameter(Mandatory)][ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')][string] $Version,
    [switch] $Complete
)

$ErrorActionPreference = 'Stop'
$folder = (Get-Item -LiteralPath $Directory).FullName
$checksums = Join-Path $folder 'SHA256SUMS.txt'
$properties = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Directory.Build.props') -Raw)
$minimumRuntime = [version]$properties.Project.PropertyGroup.PerenosMinimumRuntime
$names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$allowed = '^Perenos-' + [regex]::Escape($Version) + '-(portable-(x64|arm64)\.zip|setup-(x64|arm64)\.exe|linux-(x64|arm64)\.(deb|tar\.gz)|macos-(x64|arm64)(-test)?\.dmg)$'
foreach ($line in Get-Content -LiteralPath $checksums -Encoding utf8) {
    if ($line -cnotmatch '^([0-9a-fA-F]{64}) [ *](Perenos-[a-zA-Z0-9.-]+)$') {
        throw 'Invalid release checksum format.'
    }
    $expected = $Matches[1]
    $name = $Matches[2]
    if ($name -cnotmatch $allowed -or -not $names.Add($name)) {
        throw "Unexpected or duplicate package: $name"
    }
    $file = Get-Item -LiteralPath (Join-Path $folder $name)
    if ($file.PSIsContainer -or $file.LinkType -or $file.Length -le 0 -or (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne $expected) {
        throw "Checksum mismatch or empty package: $name"
    }
    if ($file.Extension -ne '.zip') { continue }

    $zip = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($entry in $zip.Entries) {
            $path = $entry.FullName.Replace('\', '/')
            if (-not $path.StartsWith('Perenos/', [StringComparison]::Ordinal) -or $path -match ':|//' -or
                $path -match '(^|/)(\.\.?|Data|settings\.json|keychain\.key|\.ipatool|PairRecords|Logs|\.perenos-downloads[^/]*)(/|$)|\.(ipa(\.tmp)?|pdb|pfx|log)$' -or
                -not $paths.Add($path)) {
                throw "Unexpected entry in $name"
            }
        }
        foreach ($part in @('Perenos.exe', 'Perenos.dll', 'Perenos.Core.dll', 'Perenos.Presentation.dll',
                'Perenos.runtimeconfig.json', 'Perenos.deps.json', 'portable.txt', 'tools/ipatool.exe',
                'ru/Perenos.Presentation.resources.dll', 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt',
                'Licenses/RussianServiceCatalog.GPL-3.0.txt')) {
            if (-not $paths.Contains("Perenos/$part")) { throw "$part is missing from $name" }
        }
        $config = $zip.Entries | Where-Object { $_.FullName.Replace('\', '/') -ceq 'Perenos/Perenos.runtimeconfig.json' }
        if ($config.Length -gt 65536) { throw "Unexpected runtime configuration size in $name" }
        $reader = [IO.StreamReader]::new($config.Open())
        try { $options = ($reader.ReadToEnd() | ConvertFrom-Json).runtimeOptions }
        finally { $reader.Dispose() }
        $runtime = @($options.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App')
        if ($runtime.Count -ne 1 -or [version]$runtime[0].version -lt $minimumRuntime) {
            throw "Missing or outdated .NET runtime in $name. Expected $minimumRuntime or later."
        }
    }
    finally { $zip.Dispose() }
}
if ($names.Count -eq 0) { throw 'No packages to verify.' }
if ($Complete) {
    # Keep this set aligned with the release workflow's runner matrix.
    $required = @('setup-x64.exe', 'portable-x64.zip', 'linux-x64.deb', 'linux-x64.tar.gz',
        'linux-arm64.deb', 'linux-arm64.tar.gz')
    $macSuffix = if ($names.Contains("Perenos-$Version-macos-x64-test.dmg")) { '-test.dmg' } else { '.dmg' }
    $required += @("macos-x64$macSuffix", "macos-arm64$macSuffix")
    foreach ($part in $required) {
        if (-not $names.Contains("Perenos-$Version-$part")) { throw "Missing release package: $part" }
    }
    if ($names.Count -ne $required.Count) { throw 'Unexpected packages for the release matrix.' }
}
foreach ($file in Get-ChildItem -LiteralPath $folder -Force) {
    if ($file.Name -cne 'SHA256SUMS.txt' -and -not $names.Contains($file.Name)) {
        throw "Unlisted file in the release directory: $($file.Name)"
    }
}
Write-Host "Verified $($names.Count) release package(s) for $Version."
