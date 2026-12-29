# Runs from any directory. Close Enigma before replacing the local release.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $dotnet = 'dotnet'
    $localSdk = Join-Path $env:LOCALAPPDATA 'EnigmaDev\dotnet\dotnet.exe'
    if (Test-Path $localSdk) { $dotnet = $localSdk }

    & $dotnet run --project tests/Checks.csproj -c Release
    if ($LASTEXITCODE) { throw 'Checks failed' }

    & $dotnet publish Enigma.csproj -c Release -o release
    if ($LASTEXITCODE) { throw 'Publish failed' }

    # Include the notices from the exact runtime packs selected by restore.
    $assets = Get-Content obj/project.assets.json -Raw | ConvertFrom-Json
    $packs = $assets.project.frameworks.PSObject.Properties.Value.downloadDependencies
    function Get-RuntimePackPath($name) {
        $pack = $packs | Where-Object name -eq $name
        $version = $pack.version.Split(',')[0].TrimStart('[')
        Join-Path $assets.project.restore.packagesPath "$name/$version"
    }
    $core = Get-RuntimePackPath 'Microsoft.NETCore.App.Runtime.win-x64'
    $desktop = Get-RuntimePackPath 'Microsoft.WindowsDesktop.App.Runtime.win-x64'
    $notices = 'release/notices'
    New-Item -ItemType Directory -Force $notices | Out-Null
    Copy-Item LICENSE, NOTICE.md, PRIVACY.md, DISCLAIMER.md, SECURITY.md, CHANGELOG.md, THIRD_PARTY.md, assets/OFL.txt $notices
    Copy-Item "$core/LICENSE.TXT" "$notices/DotNet-LICENSE.txt"
    Copy-Item "$core/THIRD-PARTY-NOTICES.TXT" "$notices/DotNet-ThirdParty.txt"
    Copy-Item "$desktop/LICENSE" "$notices/WindowsDesktop-LICENSE.txt"
    Compress-Archive -Path release/Enigma.exe, $notices -DestinationPath Enigma.zip -Force
} finally {
    Pop-Location
}
