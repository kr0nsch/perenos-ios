<# Offline fixtures for the release gate. All files are created in a new private test folder. #>
$ErrorActionPreference = 'Stop'
$validator = Join-Path $PSScriptRoot '../build/Test-Release.ps1'
$root = [IO.Directory]::CreateTempSubdirectory('PerenosReleaseTests-').FullName
$version = '1.12.1'
$parts = @('Perenos.exe', 'Perenos.dll', 'Perenos.Core.dll', 'Perenos.Presentation.dll',
    'Perenos.runtimeconfig.json', 'Perenos.deps.json', 'portable.txt', 'tools/ipatool.exe',
    'ru/Perenos.Presentation.resources.dll', 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt',
    'Licenses/RussianServiceCatalog.GPL-3.0.txt')
$packages = @('setup-x64.exe', 'portable-x64.zip', 'linux-x64.deb', 'linux-x64.tar.gz',
    'linux-arm64.deb', 'linux-arm64.tar.gz', 'macos-arm64-test.dmg', 'macos-x64-test.dmg')

function Test-ReleaseFixture([string] $Case, [string] $ExpectedError = '') {
    $directory = (New-Item -ItemType Directory -Path (Join-Path $root $Case)).FullName
    $sums = foreach ($part in $packages) {
        if ($Case -eq 'partial' -and $part -eq 'linux-arm64.deb') { continue }
        if ($Case -eq 'mixed' -and $part -eq 'macos-arm64-test.dmg') { $part = 'macos-arm64.dmg' }
        if ($Case -eq 'stable') { $part = $part.Replace('-test.dmg', '.dmg') }
        $name = "Perenos-$version-$part"
        $path = Join-Path $directory $name
        if ($name.EndsWith('.zip')) {
            $entries = $parts
            switch ($Case) {
                'missing' { $entries = $parts | Where-Object { $_ -ne 'tools/ipatool.exe' } }
                'private' { $entries += 'Data/settings.json' }
                'package' { $entries += 'Saved.ipa' }
                'traversal' { $entries += '../extra' }
                'duplicate' { $entries += 'TOOLS/IPATOOL.exe' }
            }
            $zip = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
            try {
                foreach ($entry in $entries) {
                    $stream = $zip.CreateEntry("Perenos/$entry").Open()
                    try {
                        if ($entry -eq 'Perenos.runtimeconfig.json') {
                            $runtime = if ($Case -eq 'outdated') { '10.0.0' } else { '10.0.99' }
                            $json = '{"runtimeOptions":{"includedFrameworks":[{"name":"Microsoft.NETCore.App","version":"' + $runtime + '"}]}}'
                            $stream.Write([Text.Encoding]::UTF8.GetBytes($json))
                        }
                        else { $stream.WriteByte(1) }
                    }
                    finally { $stream.Dispose() }
                }
            }
            finally { $zip.Dispose() }
        }
        else { [IO.File]::WriteAllText($path, 'fixture') }
        "$((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash)  $name"
    }
    if ($Case -eq 'twice') { $sums += $sums[0] }
    if ($Case -eq 'hash') { [IO.File]::AppendAllText((Join-Path $directory "Perenos-$version-setup-x64.exe"), 'changed') }
    if ($Case -eq 'extra') { [IO.File]::WriteAllText((Join-Path $directory 'local.log'), 'fixture') }
    [IO.File]::WriteAllLines((Join-Path $directory 'SHA256SUMS.txt'), [string[]]$sums)
    try { & $validator -Directory $directory -Version $version -Complete }
    catch {
        if ($ExpectedError -and $_.Exception.Message.Contains($ExpectedError)) { return }
        throw
    }
    if ($ExpectedError) { throw "The validator accepted invalid fixture '$Case'." }
}

try {
    Test-ReleaseFixture 'development'
    Test-ReleaseFixture 'stable'
    Test-ReleaseFixture 'partial' 'Missing release package'
    Test-ReleaseFixture 'mixed' 'Missing release package'
    Test-ReleaseFixture 'missing' 'tools/ipatool.exe is missing'
    foreach ($case in @('private', 'package', 'traversal', 'duplicate')) {
        Test-ReleaseFixture $case 'Unexpected entry'
    }
    Test-ReleaseFixture 'twice' 'Unexpected or duplicate package'
    Test-ReleaseFixture 'hash' 'Checksum mismatch'
    Test-ReleaseFixture 'extra' 'Unlisted file'
    Test-ReleaseFixture 'outdated' 'Missing or outdated .NET runtime'
    Write-Host 'Passed 13 release validation cases.'
}
finally {
    Remove-Item -LiteralPath $root -Recurse -Force
}
