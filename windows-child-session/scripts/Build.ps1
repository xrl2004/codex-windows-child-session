# Copyright (C) 2027 xrl2004
# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference='Stop'
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
foreach($file in 'ChildWorker.exe','ChildConnect.exe'){
 if(Test-Path -LiteralPath (Join-Path $PSScriptRoot $file)){throw 'Build in a fresh directory only'}
}
Push-Location $PSScriptRoot
try{
 & "$fw\csc.exe" /nologo /target:winexe /out:ChildWorker.exe "/lib:$fw\WPF" /r:WindowsBase.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Worker.cs
 if($LASTEXITCODE){throw 'Worker build failed'}
 & "$fw\csc.exe" /nologo /target:winexe /out:ChildConnect.exe Connect.cs
 if($LASTEXITCODE){throw 'Connection client build failed'}
 $test=Start-Process .\ChildConnect.exe -ArgumentList selftest -Wait -WindowStyle Hidden -PassThru
 if($test.ExitCode){throw 'Client self-test failed'}
 $p=Start-Process .\ChildWorker.exe -ArgumentList test -Wait -WindowStyle Hidden -PassThru
 if($p.ExitCode){throw 'Self tests failed'}
 $sid=(Get-Process -Id $PID).SessionId
 $key=[guid]::NewGuid().ToString('N')
 $dir=Join-Path $env:LOCALAPPDATA "CodexChildSessionShare\$key"
 [void][IO.Directory]::CreateDirectory($dir)
 try {
   [IO.File]::WriteAllText("$dir\request.json",'{"action":"click","state":0}')
   $p=Start-Process .\ChildWorker.exe -ArgumentList "$sid $sid $key" -Wait -WindowStyle Hidden -PassThru
   $result=Get-Content "$dir\result.json" -Raw|ConvertFrom-Json
   if($result.ok -or $result.error -ne 'session blocked'){throw 'Main session guard failed'}
   'Build, isolation, keyboard, missing binding, INPUT layout and console refusal passed'
 } finally {
   foreach($leaf in 'request.json','result.json','done'){[IO.File]::Delete((Join-Path $dir $leaf))}
   [IO.Directory]::Delete($dir)
 }
} finally {Pop-Location}
