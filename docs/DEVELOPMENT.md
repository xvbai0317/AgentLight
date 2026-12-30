# AgentLight 任务灯开发指南

## 构建

下列命令都从**仓库根目录**运行。应用使用 .NET Framework 4.8、WPF 和系统自带的 winsqlite3，目标平台为 Windows 10 / 11 x64。

### PowerShell

```powershell
.\build.ps1
.\bin\TaskLight.exe
```

[构建脚本](../build.ps1)直接使用 .NET Framework 自带的 C# 编译器，无需安装 Visual Studio 或还原 NuGet 包。使用 `-Destination` 可指定输出目录。生成便携版时，将 `TaskLight.exe`、`libzstd.dll`、`AgentIcons-NOTICE.txt` 和 `Zstd-LICENSE.txt` 放在同一目录。

### Visual Studio

安装 .NET 桌面开发工作负载和 .NET Framework 4.8 目标包，打开 [AgentLight.sln](../AgentLight.sln)。选择 `Debug | x64` 或 `Release | x64`，构建结果分别在 `bin\Debug` 和 `bin\Release`。

两种构建方式共用 [AgentLight.csproj](../src/AgentLight/AgentLight.csproj)。新增应用源码时，在相应模块下创建文件并加入工程的 `Compile` 清单。测试入口保留在 [tests](../tests) 中，由构建开关单独加入。项目名为 AgentLight，保留 `TaskLight` 命名空间、可执行文件名和用户设置目录。

## 运行检查

### 事件回放与本机检测

```powershell
.\build.ps1 -Check
.\bin\Check.exe
```

检测程序回放状态事件，在本机只读取用户已添加且未暂停的工具，不触发新工具检测。输出状态、时间、标题是否存在、可见窗口数量及审批按钮检测结果。发布版也可使用 `--check` 后接输出文本文件路径。

### 适配器与已读同步

下列命令需要 Python 3 标准库。每次运行都使用新的测试目录，避免已有数据库影响用例。

```powershell
$dir = Join-Path '.\bin\tests' ([guid]::NewGuid().ToString('N'))
.\build.ps1 -Adapters -Destination $dir
python .\tests\fixtures.py $dir
& (Join-Path $dir 'AdapterChecks.exe')
```

[模拟数据生成器](../tests/fixtures.py)在测试程序旁创建独立的 `test-profile`。[适配器测试](../tests/Adapters.cs)验证空配置不读取工具、手动检测九种工具、逐项接入、会话状态和已读判断。

### 桌面交互

```powershell
.\build.ps1 -Smoke
.\bin\Smoke.exe
```

[桌面测试](../tests/Smoke.cs)需要可交互的 Windows 桌面。测试使用模拟检测结果验证勾选、确认、取消、移除和旧配置迁移，还会短暂显示示例窗口并模拟前台切换，结束后自动关闭。测试设置和事件写入输出目录中的 `test-events`。

### 更新界面示例

```powershell
.\build.ps1
.\bin\TaskLight.exe --preview .\preview
```

预览使用模拟任务生成。检查图片后，按版本保存到 [docs/images](images) 下的对应目录，例如 [v1.6.3](images/v1.6.3)。同步更新 README 中的图片路径和下载链接，确保浅色和深色预览来自同一版本，避免提交真实对话截图。

应用图标位于 [Resources/Logos](../src/AgentLight/Resources/Logos)，两种构建方式均将 PNG 嵌入程序。新增图标时请同步维护 [图标来源说明](../third_party/icons/AgentIcons-NOTICE.txt)。

## 源码导航

| 位置 | 职责 |
| --- | --- |
| [Program.cs](../src/AgentLight/Program.cs) | 程序入口、配置、单实例、托盘、定时扫描与窗口生命周期 |
| [Core](../src/AgentLight/Core) | 任务模型、SQLite 只读查询、增量读取、Zstandard 解压和完成回执 |
| [Monitoring](../src/AgentLight/Monitoring) | 工具发现、日志和数据库适配、TRAE 多实例、DSH 选中记录、自定义状态上报 |
| [Windows](../src/AgentLight/Windows) | Windows 窗口枚举、审批按钮检测、对话导航与前台会话匹配 |
| [UI](../src/AgentLight/UI) | 浮条、任务面板、工具管理与示例绘制 |
| [Diagnostics](../src/AgentLight/Diagnostics) | 发布版内置诊断和事件回放检查 |
| [Resources](../src/AgentLight/Resources) | 应用图标 |
| [third_party/zstd](../third_party/zstd) | Zstandard 1.5.7 x64 运行库及 [BSD 许可](../third_party/zstd/Zstd-LICENSE.txt) |

## 数据与隐私

- [Agents.cs](../src/AgentLight/Monitoring/Agents.cs) 只检测可选工具的安装或使用痕迹。[AgentSources.cs](../src/AgentLight/Monitoring/AgentSources.cs) 只读取已添加且未暂停的来源。Antigravity 摘要表的适配参考本机字段与[公开格式说明](https://github.com/tether-org-ai/tether-ai/blob/main/docs/formats/antigravity.md)。
- [TraeInstances.cs](../src/AgentLight/Monitoring/TraeInstances.cs) 使用本地 WMI 查询 TRAE 独立配置目录，在内存中匹配 SSH 工作区，不需要登录远端。
- [DshVisits.cs](../src/AgentLight/Monitoring/DshVisits.cs) 核对 DSH 当前 LevelDB 日志中的会话 ID 和本次写入时间。日志超过 8 MiB 时跳过。
- [LocalViews.cs](../src/AgentLight/Windows/LocalViews.cs) 仅检查前台窗口和会话。程序间隔约 320 毫秒复核，防止切换对话时误清提醒。[Navigation.cs](../src/AgentLight/Windows/Navigation.cs) 只在用户主动跳转时发起导航。

配置、数据范围和自定义上报命令详见[使用说明](使用说明.txt)。
