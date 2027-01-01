# Windows 子会话助手 · 0.1.1 预览版

让 Codex 在本机 Windows 子会话中操作应用。适合一边在主桌面工作，一边让助手验证窗口、控件、截图、键盘、鼠标、拖动和滚动。使用 Windows 原生子会话、RDP ActiveX、UI Automation 和本地临时计划任务。安装包只含源代码和文档，编译时不下载依赖。

## 复制给 AI 自动安装

### 方式一 · 一句话安装（推荐）

打开 Codex 或其他能在本机运行 PowerShell 的 AI 助手，复制这句话发给它。

```text
帮我安装这个 skill：https://github.com/xrl2004/codex-windows-child-session
```

### 方式二 · 通用 CLI

已安装 Node.js 的用户可以在目标项目目录运行 [Vercel Skills CLI](https://github.com/vercel-labs/skills)。

```bash
npx skills add xrl2004/codex-windows-child-session
```

按提示选择目标助手，指定 Codex 可在末尾加 `-a codex`。若已安装同名技能，请先确认版本和位置，避免覆盖。CLI 只安装技能文件。首次使用前，请让助手在技能目录运行 `.\scripts\Build.ps1` 完成本地编译和自测。通过 CLI 安装的副本由 CLI 管理。

> **适用环境**　Windows x64、普通权限 PowerShell 7。其他助手的兼容性尚未实测。安装不包括启用系统功能、登录或设置自启。

**给安装助手**　用户只提供仓库链接时，请按下方「详细安装指令」完成校验、安装和验证。目标为当前用户的 Codex。若用户指定其他助手，先确认它的技能目录和脚本支持。两种方式选一种即可。

<details>
<summary>详细安装指令（固定版本与 SHA-256 校验）</summary>

```text
请在这台 Windows 电脑上帮我安装 Codex 技能 windows-child-session v0.1.1。
请直接执行下载、校验、安装和验证，最后用中文报告结果。仅授权安装技能，不授权操作桌面或登录。

请使用普通权限的 64 位 PowerShell 7，遵守本机规则。先确认是 Windows x64，检查当前用户的 CODEX_HOME（未设置时取 $HOME\.codex）。检查用户级和当前项目的 .agents/skills 及 Codex 技能目录。若同名技能已存在，保留原样并停止。不要更改 CODEX_HOME。

在新建的唯一临时目录下载此官方发行包：
https://github.com/xrl2004/codex-windows-child-session/releases/download/v0.1.1/codex-windows-child-session-0.1.1.zip
用 Get-FileHash -Algorithm SHA256 核对，忽略大小写。期望值为
1524e01f7509d846b36963ae867aeecaa5897af201e868e86237a3060e1c46b8
不匹配就停止。校验通过后用 Expand-Archive 解压，进入 codex-windows-child-session 目录。审阅 README.md、Setup.ps1 和构建脚本，确认与上述安装范围一致。

运行 .\Setup.ps1 check 并解析 JSON。只有 readyForBuild 为 true 且 targetExists 为 false 才运行 .\Setup.ps1 install -Consent ask。
检查 destination 下的 SKILL.md、LICENSE、scripts\ChildConnect.exe 和 scripts\ChildWorker.exe，确认 consent.txt 为 ask，再运行安装目录内的 .\scripts\Child.ps1 status，只读检查状态。安装成功与连接在线要分开报告。若 childEnabled 为 false，请说明还需要用户决定是否启用系统功能。

遇到权限、策略、网络或环境问题时停止并说明原因。不要提权、绕过策略、改系统开关、设自启、连接子会话、索取密码或改全局规则。仅清理本次创建的下载临时目录。成功后告诉我如何在新 Codex 对话中使用 $windows-child-session。
```

</details>

<details>
<summary>想自己执行？展开复制 PowerShell 7 安装代码</summary>

以下脚本固定使用 [v0.1.1](https://github.com/xrl2004/codex-windows-child-session/releases/tag/v0.1.1)。请先审阅[安装器](https://github.com/xrl2004/codex-windows-child-session/blob/v0.1.1/Setup.ps1)和[构建步骤](https://github.com/xrl2004/codex-windows-child-session/blob/v0.1.1/windows-child-session/scripts/Build.ps1)。成功或失败时下载文件会保留在输出的临时目录中，方便核查。

```powershell
& {
    $ErrorActionPreference = 'Stop'
    if ($PSVersionTable.PSVersion.Major -lt 7 -or !$IsWindows -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') {
        throw 'Use Windows x64 and 64-bit PowerShell 7.'
    }
    if (([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Use a non-elevated shell.'
    }
    $homeDir = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
    if (Test-Path -LiteralPath (Join-Path $homeDir 'skills\windows-child-session')) { throw 'Already installed. No changes made.' }
    $tmpDir = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N')))
    Write-Host "Download folder: $($tmpDir.FullName)"
    $file = Join-Path $tmpDir.FullName 'package.zip'
    $url = 'https://github.com/xrl2004/codex-windows-child-session/releases/download/v0.1.1/codex-windows-child-session-0.1.1.zip'
    Invoke-WebRequest -Uri $url -OutFile $file
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne '1524e01f7509d846b36963ae867aeecaa5897af201e868e86237a3060e1c46b8') {
        throw 'SHA-256 mismatch. Stopped.'
    }
    Expand-Archive -LiteralPath $file -DestinationPath $tmpDir.FullName
    $setup = Join-Path $tmpDir.FullName 'codex-windows-child-session\Setup.ps1'
    $check = & $setup check | ConvertFrom-Json
    if (!$check.readyForBuild -or $check.targetExists) { $check.checks; throw 'Check prerequisites and destination.' }
    & $setup install -Consent ask
    foreach ($item in 'SKILL.md','LICENSE','scripts\ChildWorker.exe','scripts\ChildConnect.exe') {
        if (!(Test-Path -LiteralPath (Join-Path $check.destination $item) -PathType Leaf)) { throw "Missing $item" }
    }
    if ((Get-Content -Raw -LiteralPath (Join-Path $check.destination 'consent.txt')).Trim() -ne 'ask') { throw 'Check consent mode.' }
    & (Join-Path $check.destination 'scripts\Child.ps1') status
}
```

</details>

安装完成后，新建 Codex 对话，试着发送「请用 $windows-child-session 只检查子会话状态，暂时不要连接或操作桌面。」

**先了解边界。** 子会话有自己的桌面，仍使用真实账户，文件、应用配置和部分服务可能共享。某些应用会在其他会话激活已有窗口，某些自启项会再运行一次。首次连接可能显示 Windows 验证框。不要把它当作安全沙箱，不要同时运行多套客户端。一次只让一个任务控制桌面。启动器只内置记事本、画图、计算器，已在子会话打开的其他应用可以按进程名定位。游戏、管理员窗口、挂起应用和受保护内容没有兼容保证。

## 1　手动检查和安装（Codex）

目标为 x64 Windows 本地交互桌面。需 64 位 PowerShell、系统 .NET Framework 编译器、UI Automation、RDP ActiveX 和任务计划程序。先解压到独立目录，审阅源码，在该目录打开**普通权限 PowerShell 7**。不要在现用技能目录中解压或构建。

```powershell
.\Setup.ps1 check
.\Setup.ps1 install
```

- check 只做预检。readyForBuild 为真表示可尝试编译，不代表验证和图形输入一定成功。targetExists 为真时安装会拒绝覆盖，保留已有版本。默认目录为当前用户的 ~/.codex/skills/windows-child-session，优先遵循本地绝对路径 CODEX_HOME。
- install 先在临时目录编译并做离线测试，成功后移入技能目录。不会改全局 AGENTS.md、切换桌面、开始连接或注册登录启动项。失败可能留下 stage-wcs- 开头的构建目录。安装后新建 Codex 会话，使用 $windows-child-session。
- 默认 ask 每次界面动作先确认。若本人选择让助手在当前请求内直接执行已核验的子会话非敏感操作，首次安装改用 `.\Setup.ps1 install -Consent scoped`。也可由本人将安装目录 consent.txt 的内容改成 ask 或 scoped。手动连接、恢复、登录自启和敏感操作始终单独同意。-Confirmed 表示调用方已获授权，不能代替人的判断。宿主规则仍然有效。
- 若系统阻止未签名脚本，先停止并按所在环境的软件审核流程处理。不要降低执行策略。Windows PowerShell 5.1 在测试环境中受策略限制，未验证。

## 2　系统开关与首次连接

childEnabled 为真时直接跳过系统设置。若为假，需先了解 [Microsoft 子会话说明](https://learn.microsoft.com/en-us/windows/win32/termserv/child-sessions)。这是整台电脑的功能开关，可能影响其他用户。仅在设备所有者授权且符合组织政策时，由管理员审阅并在独立管理员 PowerShell 中执行 `.\SystemSwitch.ps1 enable -Confirmed`，随后关闭管理员窗口。它仅调用 [WTSEnableChildSessions](https://learn.microsoft.com/en-us/windows/win32/api/wtsapi32/nf-wtsapi32-wtsenablechildsessions)，不修改 PIN、防火墙或远程登录策略。若受限，停止并请管理员处理。

回到普通 PowerShell，先准备路径，以下示例均在同一个终端中使用。

```powershell
$base = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
$bin = Join-Path $base 'skills\windows-child-session\scripts'
$c = Join-Path $bin 'Child.ps1'
& $c status
```

仅在本人方便验证、没有其他客户端占用时运行一次 `& $c connect -Confirmed`。Windows 需要密码时请本人在系统窗口输入，不要发到聊天里。成功后客户端隐藏。再次运行 `& $c status`，确认 connected、managed、bound 都为 true，state 为 0 且 stopped 为 false。其他客户端已连接时不要接管。应用操作和排错见[操作手册](windows-child-session/references/commands.md)。

可以向助手提出以下小测试。

> 使用 $windows-child-session，先检查连接。如果子会话中已经打开计算器，只查它的窗口。不要启动新应用，也不要操作主桌面。

## 3　常驻、停止和卸载

- 默认不随登录启动。本人愿意每次本机交互登录时接受一次连接尝试，才执行 `& "$bin\Resident.ps1" install -Confirmed`。用户启动文件夹会出现 Codex Child Session Share.lnk。取消或断开后不自动重试。查询用 `& "$bin\Resident.ps1" status`。
- 紧急停止用 `& $c stop`。会留下停止标志，直到用户重新授权恢复。Esc 只在部分操作期间轮询。不要依靠一次短按保证中止。
- 卸载前先结束工作并保存文档。如已启用登录启动项，用 `& "$bin\Resident.ps1" remove` 取消。如正在运行且不再需要连接，由本人执行 `& $c disconnect -Confirmed`，等待 managed 为 false。断开不会注销子会话。
- 回到解压目录执行 `.\Setup.ps1 uninstall`。它仅将本发行版移出技能目录到输出所示的 removed-wcs- 备份目录。不会删除用户数据。系统开关不自动回滚。只有原本为关闭、所有使用方同意、已注销子会话且没有其他依赖时，管理员才考虑 `.\SystemSwitch.ps1 disable -Confirmed`。
- 本地运行目录为 %LOCALAPPDATA%\CodexChildSessionShare。截图、运行状态和异常中断留下的请求可能包含隐私。自行核对后处理。分享时只发送原始发行包，不发送安装目录、备份、截图、终端输出或运行目录。

## 4　可选的重复自启优化

默认不改任何第三方启动项。extras/ConsoleOnly.cs 是给高级用户的独立示例。它只在当前物理控制台启动指定本地快捷方式，其他会话（包括普通远程桌面）会跳过。仅适合用户自己管理的非关键应用。不要用于系统服务、安全软件、驱动或公共启动项。

在解压目录中运行以下命令进行本地构建。保持生成的文件路径稳定。

```powershell
Push-Location .\extras
try {
  & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /out:ConsoleOnly.exe ConsoleOnly.cs
} finally { Pop-Location }
```

先备份受信任的用户级启动快捷方式，将原快捷方式保存在启动目录以外的固定位置。只对确认需要过滤的快捷方式，在用户启动目录放置指向 ConsoleOnly.exe 的新快捷方式，唯一参数为用双引号括住的原 .lnk 完整本地路径。保持原参数和工作目录存于原 .lnk。若主桌面启动异常，移除包装入口并放回原快捷方式。卸载技能前也要手动撤销这项自选配置。

## 验证范围

预览版在一台 Windows 11 x64 电脑上用 PowerShell 7 做了本地编译、离线自测、拒绝覆盖、拒绝接管现有客户端及两种模式的安装和卸载验证。可选启动过滤器仅测试判断逻辑。没有在其他电脑上测试，未以此发行包切换系统开关、实际登录、注册自启或重测完整键鼠流程。

## 许可证

Copyright (C) 2027 xrl2004

本项目的代码和文档以 [GNU 通用公共许可证第 3 版](LICENSE)（仅限第 3 版，SPDX 标识为 `GPL-3.0-only`）发布。允许商业使用。分发本项目或受该许可证约束的修改版时，请保留版权与许可声明，遵守相应的源码提供要求。本项目不提供担保，具体条款见许可证全文。

[反馈问题](https://github.com/xrl2004/codex-windows-child-session/issues)前请移除用户名、路径、账号信息与截图中的隐私内容。
