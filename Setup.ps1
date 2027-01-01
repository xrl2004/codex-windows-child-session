# Copyright (C) 2027 xrl2004
# SPDX-License-Identifier: GPL-3.0-only
[CmdletBinding()]
param([Parameter(Position=0)][ValidateSet('check','install','uninstall')][string]$Action='check',
      [ValidateSet('ask','scoped')][string]$Consent='ask')
$ErrorActionPreference='Stop'
if($env:OS -ne 'Windows_NT'){throw 'Windows required'}
$base=if($env:CODEX_HOME){$env:CODEX_HOME}else{Join-Path $HOME '.codex'}
if($base -notmatch '^[A-Za-z]:[\\/]'){throw 'Use a local absolute CODEX_HOME'}
$base=[IO.Path]::GetFullPath($base)
$skills=Join-Path $base 'skills'
$dest=Join-Path $skills 'windows-child-session'
$marker='codex-child-share-v1'
$src=Join-Path $PSScriptRoot 'windows-child-session'
$admin=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if($Action -eq 'uninstall'){
 if($admin){throw 'Use a standard user shell'}
 if(!(Test-Path -LiteralPath $dest)){throw 'Nothing installed'}
 foreach($path in $dest,"$dest\scripts","$dest\.package-id"){
  if((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link'}
 }
 if([IO.File]::ReadAllText("$dest\.package-id") -cne $marker){throw 'Not this distribution'}
 $active=Get-Process -Name ChildConnect,ChildWorker -ErrorAction SilentlyContinue | Where-Object {$_.Path -in @("$dest\scripts\ChildConnect.exe","$dest\scripts\ChildWorker.exe")}
 if($active){throw 'In use. Finish jobs and disconnect this client first.'}
 $link=Join-Path ([Environment]::GetFolderPath('Startup')) 'Codex Child Session Share.lnk'
 if(Test-Path -LiteralPath $link){throw 'Run the installed scripts\Resident.ps1 remove first'}
 $backup=Join-Path $base ('removed-wcs-'+[guid]::NewGuid().ToString('N'))
 [IO.Directory]::Move($dest,$backup)
 "Uninstalled. Files retained at $backup"
 return
}
if(!('ShareProbe' -as [type])){
 Add-Type -TypeDefinition @"
using System.Runtime.InteropServices;
public static class ShareProbe {
 [DllImport("wtsapi32.dll")]public static extern bool WTSIsChildSessionsEnabled(out bool enabled);
 [DllImport("kernel32.dll")]public static extern int WTSGetActiveConsoleSessionId();
}
"@
}
$enabled=$false
$api=[ShareProbe]::WTSIsChildSessionsEnabled([ref]$enabled)
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$checks=[ordered]@{
 x64=([Environment]::Is64BitProcess -and $env:PROCESSOR_ARCHITECTURE -eq 'AMD64')
 standardUser=(!$admin)
 console=((Get-Process -Id $PID).SessionId -eq [ShareProbe]::WTSGetActiveConsoleSessionId())
 compiler=(Test-Path "$fw\csc.exe")
 automation=(Test-Path "$fw\WPF\UIAutomationClient.dll")
 activeX=(Test-Path 'Registry::HKEY_CLASSES_ROOT\CLSID\{A0C63C30-F08D-4AB4-907C-34905D770C7D}')
 scheduler=((Get-Service Schedule).Status -eq 'Running')
 childApi=$api
}
$ok=$checks.Values -notcontains $false
[pscustomobject]@{checks=$checks;readyForBuild=$ok;childEnabled=$enabled;targetExists=(Test-Path -LiteralPath $dest);destination=$dest}|ConvertTo-Json -Depth 4
if($Action -eq 'check'){return}
if(!$ok){throw 'Prerequisite failed'}
if(Test-Path -LiteralPath $dest){throw 'Refusing to overwrite an existing skill'}
$stage=Join-Path $base ('stage-wcs-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($skills)
[void][IO.Directory]::CreateDirectory($stage)
foreach($rel in 'SKILL.md','agents\openai.yaml','references\commands.md','scripts\Build.ps1','scripts\Child.ps1','scripts\Resident.ps1','scripts\Connect.cs','scripts\Worker.cs'){
 $file=Join-Path $stage $rel
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
 Copy-Item -LiteralPath (Join-Path $src $rel) -Destination $file
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $stage 'LICENSE')
& "$stage\scripts\Build.ps1"
[IO.File]::WriteAllText("$stage\consent.txt",$Consent)
[IO.File]::WriteAllText("$stage\.package-id",$marker)
[IO.Directory]::Move($stage,$dest)
"Installed at $dest. No connection or startup requested."
if(!$enabled){Write-Warning 'Child sessions disabled. See README before connecting.'}
