# 操作手册

从本技能安装目录执行下列 PowerShell 命令。示例中的 -Confirmed 仅在用户已明确同意相应步骤后使用。scoped 模式在普通子会话动作中省略它。脚本不会判断任务是否敏感。

```powershell
$c = (Resolve-Path .\scripts\Child.ps1).Path
& $c status
```

## 连接与停止

- main 是控制器会话，child 由 WTS 给出。connected 只代表系统在线，managed 代表本安装的客户端正在运行，bound 核对实例与子会话。已有其他客户端时停止，不接管。断开状态 4 禁止派发。
- 用户单独同意后可执行 `& $c connect -Confirmed` 一次。仅连接 localhost，凭据、证书提示由本人处理。禁止代输、保存或索取密码及修改安全策略。等待本人验证后重新查 status。失败不自动重试。连接窗口成功后隐藏，初次连接等待上限约三分钟。
- `& $c stop` 写入 STOP，通知此客户端退出。只有用户再次授权才可 `& $c resume -Confirmed`，这只解除停止标记。Esc 只在脚本派发期间轮询，可能漏掉短按，无法撤回已排队的动作。需要立即叫停时使用 stop。系统验证对话框可能需要本人取消。
- 任务共享连接。用户明确要求断开时执行 `& $c disconnect -Confirmed`，不注销。resident 仅指常驻标记。登录启动项的安装必须另外获得授权，命令为 `& .\scripts\Resident.ps1 install -Confirmed`，查询用 status，移除用 remove。
- 每个动作借普通权限临时计划任务执行，35 秒请求有效期，45 秒任务上限。失败时停止，检查现场。请求、响应及截图存放在 %LOCALAPPDATA%\CodexChildSessionShare 下，正常结束时清理请求与响应。异常中断可能残留任务或文件。

## 定位与操作

```powershell
& $c windows -Confirmed -App mspaint
# 使用上一步返回的唯一、已核实的目标标识填入 $t。
& $c inspect -Confirmed -Target $t -AutomationId ZoomSliderControl
& $c inspect -Confirmed -Target $t -Name 放大
& $c invoke -Confirmed -Target $t -Name 放大
& $c inspect -Confirmed -Target $t -AutomationId ZoomSliderControl
```

- windows 接受准确进程名（不含 .exe）。target 包含窗口、进程号和进程启动时间。多窗口时用小范围截图核对，不根据首个结果猜。窗口尺寸或状态改变后重新定位。部分系统应用可能由 ApplicationFrameHost 托管。
- launch 只内置 `-App notepad`、`-App paint`、`-App calc`。发现其他会话同名进程时拒绝启动。已在子会话中打开的其他应用可按进程名定位。启动请求成功后再查窗口，避免重复启动。
- inspect 可按精确 Name 或 AutomationId 筛选，最多返回 25 行，按名称或编号查询滑块可读 range。invoke 要求唯一匹配和可调用控件。UIA 文本可能包含隐私，只查必要区域，避免直接输出长文档或隐私数据。
- shot 默认使用 PrintWindow，`-X 20 -Y 85 -Width 500 -Height 90` 指定裁切区域，默认整窗。返回 data.path，使用图片查看工具检查 PNG。在线且目标在前台时可选 -Screen 读取屏幕区域，其他窗口或浮层有可能覆盖，注意隐私。图像坐标加上裁切偏移后才是窗口坐标。截图可能为空或过期，先核实。
- 在线真实输入需要明确选择 `& $c focus -Confirmed -Target $t` 将目标置于子会话前台。再次检查应用与焦点。所有坐标以窗口外框左上角为原点，单位为物理像素，限子会话主屏。move / click 使用 -X、-Y；drag 另加 -ToX、-ToY；scroll 使用 -X、-Y 和 -Steps（正数向上，负数向下，绝对值 1 至 10）。每一步验证窗口、焦点和命中位置。
- text 使用 -Value 发送单行 Unicode 文本（最多 256 个 UTF-16 单元）。key 使用 -Value 提交单个按键或组合键，支持字母、数字、Tab、Enter、Space、Backspace、Delete、方向、Home、End、PgUp、PgDn 和 Ctrl、Shift 修饰。禁用 Win、Alt、Esc 及常见剪贴板快捷键。输入前核对目标编辑位置，不提交敏感数据。切勿自动使用共享剪贴板。
- UIA Invoke 和 SendInput 只报告调用结果。操作后必须重新检查显示值、控件或截图。在线时可用独立的测试文档验证。不同软件的 IME、焦点、绘制方式及应用挂起状态会影响结果。
