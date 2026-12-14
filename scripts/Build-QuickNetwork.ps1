[CmdletBinding()]
param([string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Push-Location $root
try {
    & $Dotnet run --project tests/QuickNetwork.Tests -c Release
    if($LASTEXITCODE){throw 'Tests failed'}
    & $Dotnet publish src/QuickNetwork.Desktop -c Release -r win-x64 --self-contained true -o artifacts/desktop/app -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
    if($LASTEXITCODE){throw 'Publish failed'}
    $out=Join-Path $root 'artifacts\desktop'
    Get-ChildItem (Join-Path $out 'app') -Filter *.pdb | Remove-Item
    Copy-Item scripts/Install-QuickNetwork.ps1,scripts/Uninstall-QuickNetwork.ps1,scripts/Install-QuickNetwork.cmd,scripts/Uninstall-QuickNetwork.cmd,README.md -Destination $out
    Copy-Item docs -Destination $out -Recurse -Force
    Copy-Item LICENSE,THIRD-PARTY-NOTICES.md -Destination $out
    $files=@(Get-ChildItem (Join-Path $out 'app') -File | ForEach-Object {@{name=$_.Name;sha256=(Get-FileHash $_.FullName -Algorithm SHA256).Hash}})
    @{product='QuickNetwork.Desktop';architecture='win-x64';version='0.1.0';files=$files} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $out 'manifest.json') -Encoding utf8
    Compress-Archive -Path "$out\*" -DestinationPath artifacts/QuickNetwork-Desktop-win-x64.zip -Force
    Get-FileHash artifacts/QuickNetwork-Desktop-win-x64.zip -Algorithm SHA256
    & $Dotnet publish src/QuickNetwork.Setup -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o artifacts/setup
    if($LASTEXITCODE){throw 'Setup publish failed'}
} finally {Pop-Location}
