<p align="center"><img src="docs/images/mark.png" width="64" alt="AgentLight 标志"></p>
<h1 align="center">AgentLight · 任务灯</h1>
<p align="center">多智能体任务监控与决策提醒 · Windows x64 · v1.4.3</p>

同时让几个 AI 助手工作时，桌面浮条会显示有多少任务在等你决定、多少还在执行、多少已经完成但尚未查看。点击数字就能筛选任务，打开原应用处理。任务灯不会替你批准操作。

<p align="center">
  <img src="docs/images/preview.png" width="370" alt="任务灯浮条和任务列表，展示待决定、执行中和完成未读的示例">
  <img src="docs/images/tools.png" width="304" alt="管理工具面板，可分别添加刚发现的工具">
</p>

## 开始使用

需要 Windows 10 或 11 的 64 位版本、.NET Framework 4.8 和 PowerShell。获取源码后，在仓库根目录运行以下命令。构建使用系统自带的 C# 编译器，无需下载 NuGet 包。

```powershell
.\build.ps1
.\bin\TaskLight.exe
```

首次启动后，浮条默认在主屏幕右下角。可以拖动到合适的位置，右键设置静音、隐私模式、全屏隐藏或登录时启动。再次运行程序会唤出已有面板。

点击右上角铃铛左侧的图钉即可**固定面板**。图钉变绿后，切换窗口或打开任务时面板会保持显示。再次点击即可恢复自动收起。固定期间仍可点击浮条或右上角的 × 手动收起。

如需在另一台电脑使用，把 `bin` 中的 `TaskLight.exe`、`libzstd.dll` 和 `Zstd-LICENSE.txt` 一起复制过去。项目名为 AgentLight，桌面和托盘中显示为“任务灯”。

使用 Visual Studio 开发时，打开 [AgentLight.sln](AgentLight.sln)，选择 x64 配置。环境要求和测试命令见[开发指南](docs/DEVELOPMENT.md)。

## 支持的工具

| 接入方式 | 工具 |
| --- | --- |
| 默认监测 | Codex、TRAE、DeepSeek Harness（DSH）、WorkBuddy |
| 检测到后由你选择添加 | Antigravity（反重力）、商汤小浣熊、Claude Code、Cursor、Gemini CLI |
| 自定义接入 | 能调用本地命令的其他工具或脚本，可用 `--report` 上报状态 |

自动检测约每分钟执行一次。打开 **管理工具** 可以逐个添加、暂停监测或重新检测。选择“暂不添加”后，同一批工具不会重复询问。

## 提醒与已读

- **需关注** 汇总待授权、待回复、错误和需要核实的状态。鼠标悬停可查看判断依据。
- **执行中** 显示近期有活动的任务。长时间没有新信号时，任务会转为待核实。
- **待查看** 收纳已经完成的未读结果。直接在原应用打开对话时，任务灯会依据应用回执或能唯一确认的前台会话同步已读。也可以单独点击“标为已读”。
- **已结束** 保留已读的完成记录。同一会话再次完成会重新判断。

各工具可提供的信号不同。部分工具只支持切换窗口，SSH、多开、隐藏的控件和没有会话标识的终端可能限制自动跳转或已读同步。普通文字提问也可能缺少可识别的等待事件。

## 本地数据

任务灯读取已接入工具的本地记录和可访问的窗口控件，不截屏，不上传对话内容。设置和已读标记保存在 `%LOCALAPPDATA%\TaskLight`。自定义上报的标题会以明文保存在本地，请避免在标题中放入敏感信息。

## 项目结构

```text
AgentLight/
├── src/AgentLight/       桌面应用和工程文件
│   ├── Core/             任务模型、数据读取、已读记录
│   ├── Monitoring/       工具发现、事件解析、任务状态汇总
│   ├── Windows/          窗口检测、会话跳转、前台已读同步
│   ├── UI/               浮条、任务面板、工具管理
│   ├── Diagnostics/      内置检查
│   └── Resources/        应用图标
├── tests/                适配测试、桌面测试、模拟数据生成器
├── docs/                 使用说明、开发指南和示例图
├── third_party/zstd/     x64 运行库和许可
├── AgentLight.sln        Visual Studio 入口
└── build.ps1             PowerShell 构建入口
```

[使用说明与自定义接入](docs/使用说明.txt) · [构建、测试与源码说明](docs/DEVELOPMENT.md) · [Zstandard 运行库许可](third_party/zstd/Zstd-LICENSE.txt)
