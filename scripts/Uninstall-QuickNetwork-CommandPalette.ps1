[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param()
$ErrorActionPreference='Stop'
try {
    $packages=Get-AppxPackage -Name 'SerhGameDev.QuickNetwork.CommandPalette' | Where-Object Publisher -eq 'CN=SerhGameDev'
    if(-not $packages){Write-Output 'Extension is already uninstalled.';return}
    foreach($package in $packages){if($PSCmdlet.ShouldProcess($package.PackageFullName,'Remove QuickNetwork extension only')){Remove-AppxPackage -Package $package.PackageFullName}}
    if(-not $WhatIfPreference -and (Get-AppxPackage -Name 'SerhGameDev.QuickNetwork.CommandPalette' | Where-Object Publisher -eq 'CN=SerhGameDev')){throw 'Removal not verified.'}
    Write-Output 'Reload Command Palette. Desktop and PowerToys are unchanged. Windows removes isolated MSIX app data; this extension stores no settings there.'
} catch {Write-Error $_;exit 1}
