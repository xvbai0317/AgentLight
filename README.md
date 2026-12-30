<p align="center">
  <img src="docs/images/v1.6.3/mark.png" width="52" height="52" alt="AgentLight 标志">
</p>

<h1 align="center">AgentLight · 任务灯</h1>

<p align="center">在桌面浮条上查看多个 AI 助手的任务进度，及时收到决策和完成提醒。</p>

<p align="center">
  <strong>Windows 10 / 11 x64</strong> · .NET Framework 4.8 · v1.6.3
</p>

<p align="center">
  <a href="https://github.com/xvbai0317/AgentLight/releases/download/v1.6.3/AgentLight-v1.6.3-windows-x64.zip"><strong>下载 Windows x64 便携版</strong></a> ·
  <a href="https://github.com/xvbai0317/AgentLight/releases/tag/v1.6.3">更新说明</a>
</p>

<p align="center">
  <a href="#使用示例">使用示例</a> ·
  <a href="#快速开始">快速开始</a> ·
  <a href="#支持的工具">支持的工具</a> ·
  <a href="#外观与操作">外观与操作</a> ·
  <a href="docs/DEVELOPMENT.md">开发指南</a>
</p>

| 浅色模式 | 深色模式 |
| :---: | :---: |
| <img src="docs/images/v1.6.3/preview.png" width="390" alt="浅色任务面板，顶部为待决定卡片，底部为搜索和工具管理入口"> | <img src="docs/images/v1.6.3/dark.png" width="390" alt="深色任务面板，显示同一组任务与状态计数"> |

<p align="center"><sub>以上界面由任务灯 v1.6.3 使用模拟任务生成。点击图片可查看大图。</sub></p>

## 使用示例

上图中，四个 AI 助手同时工作。浮条上的 **1 / 2 / 1** 表示有 **1 项需关注、2 项执行中、1 项待查看**。展开面板，还可以看到已结束的任务。

| 面板状态 | 示例任务 | 可以做什么 |
| --- | --- | --- |
| **需关注** | TRAE 询问移动端用底部导航还是侧边栏 | 点击置顶卡片的 **去决定**，回到原工具答复。任务灯不会代你批准操作。 |
| **执行中** | Codex 正在修复中文乱码，Claude Code 正在补单元测试 | 点击 **执行中** 只看这两项。再次点击可取消筛选。 |
| **待查看** | Cursor 已整理好本周会议纪要 | 点击任务查看结果。若已读过但仍有提醒，点击蓝色的 **未读** 即可标为已读。 |
| **已结束** | TRAE 已完成接口变更清单核对 | 在展开的面板中回看记录。右键可恢复未读标记。 |

<p align="center">
  <img src="docs/images/v1.6.3/alerts.png" width="420" alt="桌面提醒示例，上图为 TRAE 等待决定，下图为 Cursor 完成未读">
</p>

点击桌面提醒会在面板中定位对应任务。点击 **×** 只关闭提醒，待决定项和未读标记都会保留。

**需关注** 还包括等待授权、出错和长时间没有新进展的待核实任务。将鼠标悬停在任务上可查看判断依据。

## 快速开始

### 1. 启动任务灯

- **使用便携版**　从 [GitHub Releases](https://github.com/xvbai0317/AgentLight/releases/latest) 下载 Windows x64 便携包，完整解压后双击 `TaskLight.exe`。请保留同目录的 DLL 和说明文件。
- **从源码构建**　下载并解压仓库源码，在仓库根目录打开 PowerShell，运行以下命令。构建使用系统自带的 C# 编译器，无需下载 NuGet 包。

```powershell
.\build.ps1
.\bin\TaskLight.exe
```

启动后，浮条出现在主屏幕右下角。按住浮条可拖动到其他位置，右键点击可打开快捷菜单。再次运行程序会唤出已有面板。

### 2. 选择要监测的工具

**首次启动时列表为空。** 任务灯只在你点击检测按钮后查找新工具，不会在后台定时扫描新安装的应用。

1. 点击浮条，在面板中选择 **检测工具**。
2. 在检测结果里勾选需要的工具，可多选。所有候选项默认均未勾选。
3. 点击 **添加所选** 开始监测。直接返回或关闭面板会放弃本次勾选。

<p align="center">
  <img src="docs/images/v1.6.3/tools.png" width="360" alt="手动勾选示例，已选中 TRAE 和 Claude Code，点击添加所选后才开始监测">
</p>

需要增减工具时，打开面板底部的 **管理工具**，可以重新检测、暂停、恢复或移除工具。任务灯会记住你的选择和暂停状态。

### 3. 打开结果或处理决策

点击任务可尝试打开对应对话。若只能切换到应用窗口，在 **管理工具** 中点击工具名可选择具体窗口。直接在原工具查看结果时，任务灯会根据应用回执或可唯一确认的前台会话同步已读。

> 部分工具只支持窗口跳转。SSH、多开、隐藏的控件或缺少会话标识的终端可能影响定位和已读同步。普通文字提问也可能缺少可识别的等待事件。

## 支持的工具

| 接入方式 | 工具 |
| --- | --- |
| 手动检测并选择添加 | Antigravity（反重力）、Claude Code、Codex、Cursor、DeepSeek Harness（DSH）、Gemini CLI、TRAE、WorkBuddy、商汤小浣熊 |
| 自定义上报 | 支持调用本地命令的工具或脚本，可通过 `--report` 提交状态 |

### 管理工具

下图展示添加全部九款工具后的界面。图标随程序提供，显示时无需联网。示例使用模拟数据，实际监测哪些工具由你选择。

| 浅色模式 | 深色模式 |
| :---: | :---: |
| <img src="docs/images/v1.6.3/connected.png" width="390" alt="浅色管理工具页面，显示九款应用的图标和监测状态"> | <img src="docs/images/v1.6.3/connected-dark.png" width="390" alt="深色管理工具页面，显示九款应用的图标和监测状态"> |

检测只检查本机进程名、快捷方式和常见安装或数据路径。确认添加后才会读取该工具的会话状态。若未检测到，请先启动对应工具并创建一次本地会话，再点击 **重新检测**。

<details>
<summary>用 PowerShell 模拟一项任务的执行、等待和完成</summary>

先启动任务灯，在包含 `TaskLight.exe` 的目录打开 PowerShell。逐条运行下列命令，每次等浮条更新后再执行下一条。保持工具名和任务 ID 不变，即可更新同一条记录。

```powershell
.\TaskLight.exe --report MyAgent demo_01 running "整理本周会议纪要"
.\TaskLight.exe --report MyAgent demo_01 waiting "请确认会议纪要版本"
.\TaskLight.exe --report MyAgent demo_01 done "会议纪要已生成"
```

演示结束后，可撤下这条示例任务。

```powershell
.\TaskLight.exe --report MyAgent demo_01 clear "清除示例"
```

</details>

<details>
<summary>从 v1.4.x 升级</summary>

升级会保留曾手动添加的工具。旧版自动接入的 Codex、TRAE、DSH 和 WorkBuddy 需要重新选择添加。

</details>

## 外观与操作

浮条、面板和提醒使用圆角细边框，轮廓外完全透明。关闭系统透明效果后，面板和提醒使用不透明底色。外观默认跟随 Windows 应用主题，点击右上角 **…** 进入 **偏好设置** 即可手动切换。

| 操作 | 使用方法 |
| --- | --- |
| 固定面板 | 点击铃铛左侧的图钉。图钉变蓝后切换窗口仍保持展开，再次点击可取消固定。 |
| 搜索任务 | 按 <kbd>Ctrl</kbd> + <kbd>F</kbd>，输入工具名、任务标题或待决定的问题。 |
| 清空或收起 | 搜索时按 <kbd>Esc</kbd> 清空搜索，再按一次收起面板。也可以直接点击浮条。 |
| 临时静音 | 点击铃铛暂停提醒 30 分钟，浮条数字继续更新。 |
| 共享屏幕 | 开启 **隐藏标题和问题**，清空当前搜索并限制为仅按工具名搜索。 |
| 调整启动方式 | 在 **更多设置** 中管理登录时启动、全屏自动隐藏和全局快捷键。 |

<details>
<summary>查看首次使用界面和偏好设置</summary>

| 首次使用 | 偏好设置 |
| :---: | :---: |
| <img src="docs/images/v1.6.3/welcome.png" width="350" alt="首次启动时没有监测任何工具，面板显示检测工具按钮"> | <img src="docs/images/v1.6.3/settings.png" width="350" alt="偏好设置中的主题、优先状态、隐私、静音和固定开关"> |

</details>

## 本地数据

任务灯在本机读取已添加且未暂停的工具记录和可访问的窗口控件，不截屏，不上传对话内容。设置和已读标记保存在 `%LOCALAPPDATA%\TaskLight`。自定义上报的标题会以明文保存在本地，请避免写入敏感信息。

## 开发与文档

使用 Visual Studio 时，打开 [AgentLight.sln](AgentLight.sln)，选择 x64 配置。构建环境、测试命令和界面预览方法见[开发指南](docs/DEVELOPMENT.md)。

<details>
<summary>项目目录结构</summary>

```text
AgentLight/
├── src/AgentLight/       桌面应用和工程文件
│   ├── Core/             任务模型、数据读取、已读记录
│   ├── Monitoring/       工具发现、事件解析、任务状态汇总
│   ├── Windows/          窗口检测、会话跳转、前台已读同步
│   ├── UI/               浮条、任务面板、工具管理
│   ├── Diagnostics/      内置检查
│   └── Resources/        应用图标和工具标志
├── tests/                适配测试、桌面测试、模拟数据生成器
├── docs/                 使用说明、开发指南和示例图
├── third_party/          x64 运行库、许可和应用图标来源
├── AgentLight.sln        Visual Studio 入口
└── build.ps1             PowerShell 构建入口
```

</details>

[使用说明与自定义接入](docs/使用说明.txt) · [开发指南](docs/DEVELOPMENT.md) · [应用图标来源](third_party/icons/AgentIcons-NOTICE.txt) · [Zstandard 运行库许可](third_party/zstd/Zstd-LICENSE.txt)
