# Copyright (C) 2027 xrl2004
# SPDX-License-Identifier: GPL-3.0-only
param([ValidateSet('install','remove','status')][string]$Mode='status',[switch]$Confirmed)
$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'CodexChildSessionShare'
$flag=Join-Path $root 'resident.enabled'
$link=Join-Path ([Environment]::GetFolderPath('Startup')) 'Codex Child Session Share.lnk'
$exe=Join-Path $PSScriptRoot 'ChildConnect.exe'
$sh=New-Object -ComObject WScript.Shell
function Test-ResidentLink {
 if(!(Test-Path -LiteralPath $link)){return $false}
 $l=$sh.CreateShortcut($link)
 return $l.TargetPath -eq $exe -and $l.Arguments -eq 'resident-logon'
}
if((Test-Path -LiteralPath $link) -and !(Test-ResidentLink)){throw 'Unrelated shortcut exists'}
if($Mode -eq 'install'){
 if(!$Confirmed){throw 'Explicit startup consent required'}
 [void][IO.Directory]::CreateDirectory($root)
 $test=Start-Process -FilePath $exe -ArgumentList selftest -Wait -PassThru -WindowStyle Hidden
 if($test.ExitCode -ne 0){throw 'Self-test failed'}
 $l=$sh.CreateShortcut($link)
 $l.TargetPath=$exe
 $l.Arguments='resident-logon'
 $l.WorkingDirectory=$root
 $l.Description='Codex Windows child session - local manual login'
 $l.Save()
 if(!(Test-ResidentLink)){throw 'Startup validation failed'}
 [IO.File]::WriteAllText($flag,'manual verification once per console logon')
}
if($Mode -eq 'remove'){
 if(Test-Path $flag){Remove-Item -LiteralPath $flag}
 if(Test-ResidentLink){Remove-Item -LiteralPath $link}
}
[pscustomobject]@{enabled=((Test-ResidentLink) -and (Test-Path $flag));path=$link} | ConvertTo-Json -Compress
