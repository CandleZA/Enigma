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

    Compress-Archive -Path release/Enigma.exe -DestinationPath Enigma.zip -Force
} finally {
    Pop-Location
}

