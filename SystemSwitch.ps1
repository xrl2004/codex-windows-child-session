# Copyright (C) 2027 xrl2004
# SPDX-License-Identifier: GPL-3.0-only
param([Parameter(Mandatory=$true)][ValidateSet('enable','disable')][string]$Mode,[switch]$Confirmed)
$ErrorActionPreference='Stop'
if(!$Confirmed){throw 'System-wide change. Review first and explicitly confirm.'}
if(!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Administrator required. No automatic elevation.'}
if(!('ChildSwitch' -as [type])){
 Add-Type -TypeDefinition @"
using System.Runtime.InteropServices;
public static class ChildSwitch {
 [DllImport("wtsapi32.dll")]public static extern bool WTSIsChildSessionsEnabled(out bool enabled);
 [DllImport("wtsapi32.dll")]public static extern bool WTSEnableChildSessions(bool enabled);
 [DllImport("wtsapi32.dll")]public static extern bool WTSGetChildSessionId(out int id);
}
"@
}
$before=$false
if(![ChildSwitch]::WTSIsChildSessionsEnabled([ref]$before)){throw 'Cannot query state'}
$wanted=$Mode -eq 'enable'
if($before -eq $wanted){'Already in requested state';return}
$id=-1
if(!$wanted -and [ChildSwitch]::WTSGetChildSessionId([ref]$id) -and $id -gt 0){throw 'Child still present'}
if(![ChildSwitch]::WTSEnableChildSessions($wanted)){throw 'Change refused'}
$after=$false
if(![ChildSwitch]::WTSIsChildSessionsEnabled([ref]$after) -or $after -ne $wanted){throw 'Verify state manually'}
"Child sessions enabled: $after"
