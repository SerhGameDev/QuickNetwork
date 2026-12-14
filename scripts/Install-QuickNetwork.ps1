[CmdletBinding(SupportsShouldProcess=$true)]
param([switch]$AutoStart,[switch]$Launch)
$ErrorActionPreference='Stop'
try {
    if ([Environment]::OSVersion.Version.Build -lt 22000 -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') { throw 'Windows 11 x64 required.' }
    $target=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs\QuickNetwork'))
    $parent=Split-Path $target
    foreach($check in @($env:LOCALAPPDATA,$parent,$target)){if((Test-Path -LiteralPath $check) -and ((Get-Item -LiteralPath $check).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Reparse-point installation path rejected.'}}
    $manifestPath=Join-Path $PSScriptRoot 'manifest.json'
    $manifest=Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if($manifest.product -ne 'QuickNetwork.Desktop' -or $manifest.architecture -ne 'win-x64'){throw 'Invalid release manifest.'}
    foreach($entry in $manifest.files){
        if($entry.name -notmatch '^[A-Za-z0-9._-]+$'){throw 'Unsafe file name.'}
        $source=Join-Path (Join-Path $PSScriptRoot 'app') $entry.name
        if((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $entry.sha256){throw 'Release checksum mismatch.'}
    }
    if(-not ($manifest.files.name -contains 'QuickNetwork.exe')){throw 'Missing executable.'}
    $marker=Join-Path $target 'installed.json'
    if(Test-Path -LiteralPath $target){
        if(-not (Test-Path -LiteralPath $marker)){throw 'Destination exists without QuickNetwork ownership marker.'}
        $old=Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json
        if($old.product -ne 'QuickNetwork.Desktop'){throw 'Invalid ownership marker.'}
        if([version]$old.version -gt [version]$manifest.version){throw 'Downgrade rejected.'}
        $known=@($old.files.name)+@('installed.json','Uninstall-QuickNetwork.ps1')
        foreach($file in Get-ChildItem -LiteralPath $target -Force){if($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $file.Name -notin $known){throw 'Unknown files in installation directory; preserve them before updating.'}}
    }
    if(-not $PSCmdlet.ShouldProcess($target,'Install/update QuickNetwork')){return}
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    $stage=Join-Path $parent ('QuickNetwork.stage.'+[Guid]::NewGuid().ToString('N'))
    $backup=Join-Path $parent ('QuickNetwork.backup.'+[Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage | Out-Null
    foreach($entry in $manifest.files){Copy-Item -LiteralPath (Join-Path (Join-Path $PSScriptRoot 'app') $entry.name) -Destination (Join-Path $stage $entry.name)}
    Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $stage 'installed.json')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall-QuickNetwork.ps1') -Destination $stage
    foreach($entry in $manifest.files){if((Get-FileHash -LiteralPath (Join-Path $stage $entry.name) -Algorithm SHA256).Hash -ne $entry.sha256){throw 'Staging checksum mismatch.'}}
    $exe=Join-Path $target 'QuickNetwork.exe'
    foreach($process in Get-Process -Name QuickNetwork -ErrorAction SilentlyContinue){if($process.Path -eq $exe){Stop-Process -Id $process.Id; if(-not $process.WaitForExit(5000)){throw 'Unable to stop installed QuickNetwork.'}}}
    $moved=$false
    $newInstalled=$false
    try {
        if(Test-Path -LiteralPath $target){Move-Item -LiteralPath $target -Destination $backup; $moved=$true}
        Move-Item -LiteralPath $stage -Destination $target
        $newInstalled=$true
        $shell=New-Object -ComObject WScript.Shell
        $shortcut=$shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'QuickNetwork.lnk'));$shortcut.TargetPath=$exe;$shortcut.WorkingDirectory=$target;$shortcut.Save()
        if($AutoStart){$shortcut=$shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Startup')) 'QuickNetwork.lnk'));$shortcut.TargetPath=$exe;$shortcut.WorkingDirectory=$target;$shortcut.Save()}
        $reg='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\QuickNetwork'
        New-Item -Path $reg -Force | Out-Null
        New-ItemProperty $reg DisplayName -Value 'QuickNetwork' -Force | Out-Null
        New-ItemProperty $reg DisplayVersion -Value $manifest.version -Force | Out-Null
        New-ItemProperty $reg Publisher -Value 'SerhGameDev' -Force | Out-Null
        New-ItemProperty $reg InstallLocation -Value $target -Force | Out-Null
        New-ItemProperty $reg UninstallString -Value ('powershell.exe -NoProfile -File "'+(Join-Path $target 'Uninstall-QuickNetwork.ps1')+'"') -Force | Out-Null
    } catch {
        if($newInstalled -and (Test-Path -LiteralPath $target)){foreach($file in Get-ChildItem -LiteralPath $target -File){Remove-Item -LiteralPath $file.FullName -Force};Remove-Item -LiteralPath $target}
        if($moved){Move-Item -LiteralPath $backup -Destination $target}
        throw
    }
    if($moved){foreach($file in Get-ChildItem -LiteralPath $backup -File){Remove-Item -LiteralPath $file.FullName -Force};Remove-Item -LiteralPath $backup}
    Write-Output "Installed $($manifest.version): $exe"
    Write-Output 'Settings: %LOCALAPPDATA%\QuickNetwork\settings.json. Public IP is never logged.'
    if($Launch){Start-Process -FilePath $exe -WindowStyle Hidden}
} catch {Write-Error $_; exit 1}
