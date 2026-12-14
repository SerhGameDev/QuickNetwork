[CmdletBinding(SupportsShouldProcess=$true)]
param([switch]$Development,[string]$SignedPackage)
$ErrorActionPreference='Stop'
try {
    if([Environment]::OSVersion.Version.Build -lt 22000 -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64'){throw 'Windows 11 x64 required.'}
    $identity=Get-Content (Join-Path $PSScriptRoot 'identity.json') -Raw | ConvertFrom-Json
    if($identity.name -ne 'SerhGameDev.QuickNetwork.CommandPalette' -or $identity.publisher -ne 'CN=SerhGameDev'){throw 'Unexpected package identity.'}
    if(-not (Get-AppxPackage -Name Microsoft.CommandPalette)){throw 'Install PowerToys with Command Palette first.'}
    $current=Get-AppxPackage -Name $identity.name | Where-Object Publisher -eq $identity.publisher
    if($current -and [version]$current.Version -gt [version]$identity.version){throw 'Downgrade rejected.'}
    if($current -and [version]$current.Version -eq [version]$identity.version){Write-Output 'Already installed.';return}
    if($Development){
        $developer=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock' -ErrorAction SilentlyContinue).AllowDevelopmentWithoutDevLicense
        if($developer -ne 1){throw 'Developer mode is not enabled. Enable it yourself only if you intend to use development deployment. No settings have been changed.'}
        $manifest=Join-Path $PSScriptRoot 'app\AppxManifest.xml'
        [xml]$xml=Get-Content $manifest
        if($xml.Package.Identity.Name -ne $identity.name -or $xml.Package.Identity.Publisher -ne $identity.publisher){throw 'Manifest identity mismatch.'}
        if($PSCmdlet.ShouldProcess($manifest,'Register development extension (keep this folder)')){Add-AppxPackage -Register $manifest}
    } else {
        if(-not $SignedPackage){throw 'A trusted signed MSIX is required. This preview includes an unsigned package for developers; use -Development only with Developer mode enabled.'}
        $signature=Get-AuthenticodeSignature -FilePath $SignedPackage
        if($signature.Status -ne 'Valid'){throw 'MSIX signature is not trusted.'}
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $SignedPackage))
        try {$reader=New-Object IO.StreamReader($zip.GetEntry('AppxManifest.xml').Open());try{[xml]$xml=$reader.ReadToEnd()}finally{$reader.Dispose()}}finally{$zip.Dispose()}
        if($xml.Package.Identity.Name -ne $identity.name -or $xml.Package.Identity.Publisher -ne $identity.publisher){throw 'Signed package identity mismatch.'}
        if($PSCmdlet.ShouldProcess($SignedPackage,'Install signed QuickNetwork extension')){Add-AppxPackage -Path $SignedPackage}
    }
    if($WhatIfPreference){return}
    $installed=Get-AppxPackage -Name $identity.name | Where-Object Publisher -eq $identity.publisher
    if(-not $installed){throw 'Package registration not verified.'}
    Write-Output "Registered: $($installed.PackageFullName)"
    Write-Output 'Open Command Palette and run Reload. Then search QuickNetwork.'
} catch {Write-Error $_;exit 1}
