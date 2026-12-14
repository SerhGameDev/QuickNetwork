[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param([switch]$RemoveUserData)
$ErrorActionPreference='Stop'
try {
    $target=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs\QuickNetwork'))
    foreach($check in @($env:LOCALAPPDATA,(Split-Path $target),$target)){if((Test-Path -LiteralPath $check) -and ((Get-Item -LiteralPath $check).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Reparse-point path rejected.'}}
    if(Test-Path -LiteralPath $target){
        $manifest=Get-Content -LiteralPath (Join-Path $target 'installed.json') -Raw | ConvertFrom-Json
        if($manifest.product -ne 'QuickNetwork.Desktop'){throw 'Invalid ownership marker.'}
        $names=@($manifest.files.name)+@('installed.json','Uninstall-QuickNetwork.ps1')
        foreach($name in $names){if($name -notmatch '^[A-Za-z0-9._-]+$'){throw 'Unsafe manifest.'}}
        foreach($file in Get-ChildItem -LiteralPath $target -Force){if($file.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Reparse point rejected.'}}
        if(-not $PSCmdlet.ShouldProcess($target,'Uninstall QuickNetwork (keep settings)')){return}
        $exe=Join-Path $target 'QuickNetwork.exe'
        foreach($process in Get-Process -Name QuickNetwork -ErrorAction SilentlyContinue){if($process.Path -eq $exe){Stop-Process -Id $process.Id; if(-not $process.WaitForExit(5000)){throw 'Unable to stop QuickNetwork.'}}}
        foreach($name in $names){$file=Join-Path $target $name;if(Test-Path -LiteralPath $file -PathType Leaf){Remove-Item -LiteralPath $file -Force}}
        if(-not (Get-ChildItem -LiteralPath $target -Force)){Remove-Item -LiteralPath $target}
        foreach($folder in @([Environment]::GetFolderPath('Programs'),[Environment]::GetFolderPath('Startup'))){$link=Join-Path $folder 'QuickNetwork.lnk';if(Test-Path -LiteralPath $link){$shell=New-Object -ComObject WScript.Shell;if($shell.CreateShortcut($link).TargetPath -eq $exe){Remove-Item -LiteralPath $link}}}
        $reg='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\QuickNetwork'
        if((Test-Path $reg) -and (Get-ItemProperty $reg).InstallLocation -eq $target){Remove-Item -LiteralPath $reg}
    } else {Write-Output 'QuickNetwork is already uninstalled.'}
    if($RemoveUserData){
        $data=Join-Path $env:LOCALAPPDATA 'QuickNetwork'
        if((Test-Path -LiteralPath $data) -and ((Get-Item -LiteralPath $data).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Data reparse point rejected.'}
        if($PSCmdlet.ShouldProcess($data,'Delete QuickNetwork settings')){foreach($name in @('settings.json','settings.json.tmp')){$file=Join-Path $data $name;if(Test-Path -LiteralPath $file){if((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'File reparse point rejected.'};Remove-Item -LiteralPath $file}}}
    }
    Write-Output 'QuickNetwork removed. PowerToys and Command Palette extension are unchanged.'
} catch {Write-Error $_; exit 1}
