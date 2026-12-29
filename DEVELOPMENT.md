# AgentLight 任务灯开发指南

适用于 Windows 10 / 11 x64，使用 .NET Framework 4.8、WPF 及系统自带的 winsqlite3。随附 Zstandard 1.5.7 x64 运行库与 [BSD 许可](Zstd-LICENSE.txt)，用于读取 DSH 的压缩会话事件。编译不需要下载 NuGet 包。

在本目录的 PowerShell 中构建并启动

    .\build.ps1
    .\bin\TaskLight.exe

生成不带真实任务内容的界面示例

    .\bin\TaskLight.exe --preview .\preview

构建和运行检测程序

    .\build.ps1 -Check
    .\bin\Check.exe

检测程序做事件回放测试，列出可选工具的检测结果，并对原有四个来源执行只读本地扫描。输出状态、时间、是否有标题、可见窗口数量和审批按钮检测结果。不会输出任务名称或聊天正文。

运行独立界面测试。示例窗口会短暂显示，并在测试后退出。

    .\build.ps1 -Smoke
    .\bin\Smoke.exe

验证五个可选来源和 DSH 的已读判断。下列命令在独立目录生成模拟数据，需要 Python 3 标准库。测试版使用独立的用户目录。

    $dir = ".\test-" + [guid]::NewGuid().ToString("N")
    .\build.ps1 -Adapters -Destination $dir
    python .\tests\fixtures.py $dir
    & (Join-Path $dir 'AdapterChecks.exe')

## 主要模块

- Core.cs 提供只读 SQLite 查询、增量行读取和 zstd 流处理。
- Sources.cs 根据各工具的本地格式归并事件。私有日志格式可能随版本变化。
- Agents.cs 提供五种可选工具的发现规则和状态解析。Manage.cs 负责确认、暂停和移除。自动检测只判断是否存在安装或使用痕迹。
- AgentSources.cs 只读取已添加且未暂停的来源。Antigravity 的摘要表适配参考本机字段与 [公开格式说明](https://github.com/tether-org-ai/tether-ai/blob/main/docs/formats/antigravity.md)。
- TraeInstances.cs 使用本地 WMI 查询有窗口的 TRAE 进程，提取独立配置目录。只在内存中匹配已有的 SSH 工作区标题和文件引用，不需要登录远端。
- Desktop.cs 负责枚举目标应用的窗口、识别审批按钮和用户主动发起的窗口切换。
- Navigation.cs 负责构造指定应用的对话链接、核对 Codex 页面路由，并在 DSH 侧栏中选择唯一匹配的任务。只在用户点击任务时发起导航。
- ReadState.cs 处理完成结果的已读回执，按会话及完成时间区分不同轮次，并将手动已读或未读标记保存在本机。
- DshVisits.cs 从 DSH 桌面端当前 LevelDB 日志中匹配完整会话 ID 和同一次写入的时间。时间晚于本轮完成时才作为查看依据。只从最近的日志读取，超过 8 MiB 则跳过。
- LocalViews.cs 在存在未读结果时检查前台窗口、侧栏选中项或会话 ID。TRAE 和 Cursor 结合聊天面板与工作区状态匹配。Program.cs 在约 320 毫秒后再次核对，排除换窗、切换会话、开始新轮次和手动操作引起的过期结果。这一路径只读，无需触发任务跳转。测试中的示例窗口模拟直接查看、路过其他会话、单条已读和下一轮提醒。
- Extra.cs 支持外部工具使用命令行汇报状态。
- Program.cs、Views.cs 负责窗口行为、任务列表、托盘和设置。
- Checks.cs 包含测试入口。发布版也可使用 --check 后接输出文本文件路径。

配置、数据范围和命令行用法详见使用说明.txt。
