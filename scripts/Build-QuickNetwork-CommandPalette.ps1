[CmdletBinding()]
param([string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Push-Location $root
try {
    & $Dotnet publish src/QuickNetwork.CommandPalette -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/commandpalette/app -p:PublishReadyToRun=false
    if($LASTEXITCODE){throw 'Extension publish failed.'}
    $out=Join-Path $root 'artifacts\commandpalette'
    $app=Join-Path $out 'app'
    Copy-Item src/QuickNetwork.CommandPalette/Assets -Destination $app -Recurse -Force
    New-Item -ItemType Directory -Force (Join-Path $app 'Public') | Out-Null
    $manifest=Get-Content src/QuickNetwork.CommandPalette/Package.appxmanifest -Raw
    $manifest=$manifest.Replace('$targetnametoken$.exe','QuickNetwork.CommandPalette.exe').Replace('$targetentrypoint$','Windows.FullTrustApplication').Replace('Executable="QuickNetworkExtension.exe"','Executable="QuickNetwork.CommandPalette.exe"').Replace('Language="x-generate"','Language="ru-RU"').Replace('Name="QuickNetworkExtension"','Name="SerhGameDev.QuickNetwork.CommandPalette" ProcessorArchitecture="x64"').Replace('Version="0.0.1.0"','Version="0.1.0.0"').Replace('Id="ID"','Id="QuickNetwork"')
    foreach($name in @('Square150x150Logo','Square44x44Logo','Wide310x150Logo','SplashScreen')){$manifest=$manifest.Replace("Assets\$name.png","Assets\$name.scale-200.png")}
    $manifest | Set-Content (Join-Path $app 'AppxManifest.xml') -Encoding utf8
    $tools=Join-Path $env:USERPROFILE '.nuget\packages\microsoft.windows.sdk.buildtools\10.0.26100.4188\bin\10.0.26100.0\x64'
    & (Join-Path $tools 'makeappx.exe') pack /d $app /p (Join-Path $out 'QuickNetwork.CommandPalette.unsigned.msix') /o
    if($LASTEXITCODE){throw 'MSIX packaging failed.'}
    Copy-Item scripts/Install-QuickNetwork-CommandPalette.ps1,scripts/Uninstall-QuickNetwork-CommandPalette.ps1,docs/CommandPalette.md -Destination $out
    Copy-Item docs/CommandPalette.md -Destination (Join-Path $out 'README_RU.md')
    Copy-Item LICENSE,THIRD-PARTY-NOTICES.md -Destination $out
    [xml]$xml=$manifest
    @{name=$xml.Package.Identity.Name;publisher=$xml.Package.Identity.Publisher;version=$xml.Package.Identity.Version;msixSha256=(Get-FileHash (Join-Path $out 'QuickNetwork.CommandPalette.unsigned.msix')).Hash} | ConvertTo-Json | Set-Content (Join-Path $out 'identity.json') -Encoding utf8
    Compress-Archive -Path "$out\*" -DestinationPath artifacts/QuickNetwork-CommandPalette-Dev-win-x64.zip -Force
} finally {Pop-Location}
