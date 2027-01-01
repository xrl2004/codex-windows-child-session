# Copyright (C) 2027 xrl2004
# SPDX-License-Identifier: GPL-3.0-only
[CmdletBinding()]
param(
 [Parameter(Position=0)][ValidateSet('status','connect','disconnect','stop','resume','windows','launch','inspect','invoke','shot','focus','move','click','drag','scroll','text','key')][string]$Action='status',
 [string]$Target='', [string]$App='', [string]$Name='', [string]$AutomationId='', [string]$Value='',
 [int]$X=-1,[int]$Y=-1,[int]$ToX=-1,[int]$ToY=-1,[int]$Width=0,[int]$Height=0,[int]$Steps=1,
 [switch]$Screen,[switch]$Confirmed)
$ErrorActionPreference='Stop'
if(!('ShareChildStatus' -as [type])){
 Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ShareChildStatus {
 [DllImport("wtsapi32.dll")] public static extern bool WTSGetChildSessionId(out int id);
 [DllImport("kernel32.dll")] public static extern int WTSGetActiveConsoleSessionId();
 [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr s,int id,int info,out IntPtr p,out int n);
 [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
 public static bool Escape(){return GetAsyncKeyState(27)<0;}
 public static int State(int id){IntPtr p;int n;if(id<=0 || !WTSQuerySessionInformationW(IntPtr.Zero,id,8,out p,out n))return -1;
 try{return n==4?Marshal.ReadInt32(p):-1;}finally{WTSFreeMemory(p);}}
}
"@
}
$root=Join-Path $env:LOCALAPPDATA 'CodexChildSessionShare'
if($Action -ne 'status'){[void][IO.Directory]::CreateDirectory($root)}
$halt=Join-Path $root 'STOP'
$main=(Get-Process -Id $PID).SessionId
$childId=-1
$found=[ShareChildStatus]::WTSGetChildSessionId([ref]$childId)
$state=[ShareChildStatus]::State($childId)
$client=Join-Path $PSScriptRoot 'ChildConnect.exe'
$clients=@(Get-Process -Name ChildConnect -ErrorAction SilentlyContinue|Where-Object {$_.Path -eq $client -and $_.SessionId -eq $main})
$clientRunning=$clients.Count -gt 0
function Test-ShareBinding {
 if($clients.Count -ne 1 -or $clients[0].HasExited){return $false}
 $stamp='{0}-{1}-{2}' -f $clients[0].Id,$clients[0].StartTime.ToUniversalTime().Ticks,$childId
 $path=Join-Path $root 'online'
 return [IO.File]::Exists($path) -and [IO.File]::ReadAllText($path) -ceq $stamp
}
$ownedStop=Join-Path $root 'disconnect'
if($Action -eq 'status'){
 [pscustomobject]@{main=$main;child=$childId;state=$state;connected=($found -and $state -eq 0);managed=$clientRunning;bound=(Test-ShareBinding);resident=(Test-Path (Join-Path $root "resident.enabled"));stopped=(Test-Path $halt)} | ConvertTo-Json -Compress
 return
}
if($Action -eq 'stop'){[IO.File]::WriteAllText($halt,'halt');return}
if($Action -eq 'disconnect'){if(!$Confirmed){throw 'Confirm disconnect'};if($clientRunning){[IO.File]::WriteAllText($ownedStop,'disconnect')};return}
if($Action -eq 'resume'){
 if(!$Confirmed){throw 'Explicit user reauthorization required'}
 if(Test-Path $halt){Remove-Item -LiteralPath $halt}
 return
}
if($main -le 0 -or $main -ne [ShareChildStatus]::WTSGetActiveConsoleSessionId()){throw 'Not the console controller'}
if((Test-Path $halt) -or [ShareChildStatus]::Escape()){[IO.File]::WriteAllText($halt,'halt');throw 'Stopped'}
$policy=Join-Path (Split-Path -Parent $PSScriptRoot) 'consent.txt'
$reuse=(Test-Path -LiteralPath $policy) -and ([IO.File]::ReadAllText($policy).Trim() -ceq 'scoped')
if(!$Confirmed -and !$reuse){throw 'Explicit user approval required'}
if($Action -eq 'connect'){
 if($state -eq 0 -and $found -and !$clientRunning){throw 'Existing connection belongs to another client'}
 if($state -eq 0 -and $found){'Reusing connected session';return}
 if($clientRunning){'Client already started';return}
 if(!$Confirmed){throw 'Main desktop authentication requires explicit approval'}
 if(Test-Path $ownedStop){Remove-Item -LiteralPath $ownedStop}
 Start-Process -FilePath $client -ArgumentList manual-approved -WorkingDirectory $root -WindowStyle Normal
 return
}
if(!$found -or $childId -le 0 -or $childId -eq $main -or $state -notin 0,4){throw 'No verified child session'}
if(!(Test-ShareBinding) -or $state -ne 0){throw 'Require active child managed by this installation'}
if(!$Target -and $Action -notin 'windows','launch'){throw 'Missing target token'}
if($Action -eq 'windows' -and !$App){throw 'Specify the target process name'}
$exe=Join-Path $PSScriptRoot 'ChildWorker.exe'
if(!(Test-Path $exe)){throw 'Run Build.ps1 first'}
$tag=[guid]::NewGuid().ToString('N')
$job=Join-Path $root $tag
$lock=$null
$registered=$false
try {
 $lock=[IO.File]::Open((Join-Path $root 'busy'), 'OpenOrCreate','ReadWrite','None')
 [void][IO.Directory]::CreateDirectory($job)
 $stamp=[IO.File]::ReadAllText((Join-Path $root 'online'))
 $request=@{binding=$stamp;action=$Action.ToLowerInvariant();target=$Target;app=$App;name=$Name;automationId=$AutomationId;value=$Value;x=$X;y=$Y;toX=$ToX;toY=$ToY;width=$Width;height=$Height;steps=$Steps;screen=[bool]$Screen;state=$state;expires=[DateTime]::UtcNow.AddSeconds(35).Ticks.ToString()}
 [IO.File]::WriteAllText("$job\request.json",($request|ConvertTo-Json -Compress))
 $ts=New-Object -ComObject Schedule.Service
 $ts.Connect()
 $folder=$ts.GetFolder('\')
 $def=$ts.NewTask(0)
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
 $def.Principal.UserId=$sid
 $def.Principal.LogonType=3
 $def.Principal.RunLevel=0
 $def.Settings.DisallowStartIfOnBatteries=$false
 $def.Settings.StopIfGoingOnBatteries=$false
 $def.Settings.ExecutionTimeLimit='PT45S'
 $act=$def.Actions.Create(0)
 $act.Path=$exe
 $act.WorkingDirectory=$root
 $act.Arguments="$childId $main $tag"
 $taskName='CodexChildShare-'+$tag
 $task=$folder.RegisterTaskDefinition($taskName,$def,2,$sid,$null,3,$null)
 $registered=$true
 $idNow=-1
 if(![ShareChildStatus]::WTSGetChildSessionId([ref]$idNow) -or $idNow -ne $childId){throw 'Child changed'}
 if(!(Test-ShareBinding) -or (Test-Path $halt)){throw 'Binding changed or stopped'}
 $run=$task.RunEx($null,4,$childId,$null)
 $until=[datetime]::UtcNow.AddSeconds(40)
 while(!(Test-Path "$job\done")){
   if([ShareChildStatus]::Escape() -and !(Test-Path $halt)){[IO.File]::WriteAllText($halt,'Esc')}
   if([datetime]::UtcNow -gt $until){throw 'Timeout, outcome unknown. Reinspect before any retry.'}
   Start-Sleep -Milliseconds 45
 }
 $result=[IO.File]::ReadAllText("$job\result.json")
 $result
 if(!($result|ConvertFrom-Json).ok){throw 'Child action stopped'}
} finally {
 if($lock){
   try{
     if($registered){$folder.DeleteTask($taskName,0)}
   } finally {
     $lock.Dispose()
     foreach($item in 'request.json','result.json','done'){
       $p=Join-Path $job $item
       if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p -Force}
     }
     if((Test-Path $job) -and ![IO.Directory]::GetFileSystemEntries($job).Length){[IO.Directory]::Delete($job)}
   }
 }
}
