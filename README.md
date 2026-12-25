# game-plugins

[![简体中文](games/ball-x-pit/PitGuide/docs/lang-zh.svg)](./README.md)  [![English](games/ball-x-pit/PitGuide/docs/lang-en.svg)](./README.en.md)

个人游戏插件与模组仓库，收录源码、安装说明和版本发布。

## 球比伦战记 · BALL x PIT

**[PitGuide 进化助手](games/ball-x-pit/PitGuide/) · [v1.3.0 发布页](https://github.com/AlexanderZLH/game-plugins/releases/tag/pitguide-v1.3.0)**

升级时选中球体或被动装备，右侧就能看到它能和什么搭配、进化后还能合成什么，以及搭档怎么获得。比如选中「燃烧」，可以一路看到「燃烧 + 时间 = 炼狱」和「炼狱 + 风暴 = 天劫」，再往下看风暴的两种来源。插件只提示进化路线，不显示普通融合，也不会修改存档或替你选牌。

### 下载哪个文件？

Steam 版的 **Windows x64** 和 **SteamOS 掌机（Proton）** 共用安装包。按当前情况选择一项。

| 你的游戏目录 | 下载 | 安装方式 |
|---|---|---|
| 第一次装模组 | [完整版 · 35.3 MB](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/PitGuide-1.3.0-Full.zip) | 已含加载器，按下方步骤安装 |
| 已有 BepInEx 6 Unity IL2CPP Windows x64 | [纯插件包](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/PitGuide-1.3.0-PluginOnly.zip) | 只复制包里的 `BepInEx/plugins/PitGuide` 文件夹，保留原配置 |
| 已装 PitGuide v1.0.0 至 v1.2.3 | [新版 PitGuide.dll](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/PitGuide.dll) | 退出游戏，替换 `BepInEx/plugins/PitGuide/PitGuide.dll`，无需重设启动选项 |

[SHA-256 校验值](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/SHA256SUMS.txt) · [全部版本](https://github.com/AlexanderZLH/game-plugins/releases)

发布页的 **Source code** 用于开发。若已有其他加载器，或不确定现有 `winhttp.dll` 的来源，请先确认兼容性，避免直接覆盖。

### 第一步 · 打开游戏目录

1. 完全退出游戏。**SteamOS 掌机**先从电源菜单切换到桌面模式，**Windows** 直接打开 Steam。
2. 在 Steam 库中右键《球比伦战记》，或点击游戏页面的齿轮，选择 **管理 → 浏览本地文件**。
3. 确认打开的文件夹内有 `Balls.exe` 和 `Balls_Data`。

### 第二步 · 解压安装

首次安装请打开 `PitGuide-1.3.0-Full.zip`，把**压缩包内的全部内容**解压到刚才的游戏目录。解压后，`winhttp.dll` 应和 `Balls.exe` 在同一层。若多出一层名为 `PitGuide-1.3.0-Full` 的文件夹，请把其中的内容移出来。

```text
BALLxPIT/
├── Balls.exe
├── Balls_Data/
├── winhttp.dll
├── doorstop_config.ini
├── dotnet/
├── BepInEx/
│   └── plugins/PitGuide/PitGuide.dll
├── PitGuide.html
├── PitGuide-README-zh.txt
└── PitGuide-LaunchOptions.txt
```

已装对应加载器的玩家只需把纯插件包内的 `PitGuide` 文件夹放入游戏的 `BepInEx/plugins/`。更新时确认插件目录内只保留一份 `PitGuide.dll`。

### 第三步 · 按系统启动

#### Windows x64

从 Steam 正常启动游戏，**无需填写下方命令**。首次运行或游戏更新后建议联网，等待加载器完成初始化。

#### SteamOS 掌机

1. 回到 Steam 库，打开游戏 **属性 → 通用 → 启动选项**。
2. 将下面一整行复制进去，也可从包内的 `PitGuide-LaunchOptions.txt` 复制。若已有参数，请先备份并合并设置，只保留一个 `%command%`。

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

沿用原本能运行游戏的 Proton 版本。可切回游戏模式，联网启动游戏，等首次初始化完成。

### 第四步 · 在升级界面确认效果

用方向键或左摇杆高亮有进化路线的物品，右摇杆上下滚动。v1.3.0 首层配方从选中项开始，加号只出现在材料之间。两种模式都隐藏等级提示，绿色表示本局已持有，能否进化以游戏判定为准。

**同一个 DLL 会跟随游戏语言切换。** 下图为模拟布局，彩色圆球用于占位，实机使用游戏图标。

| 简体或繁体中文 | 英文及其他已识别的非中文语言 |
|---|---|
| ![图标和简体物品名称](games/ball-x-pit/PitGuide/docs/chinese.png) | ![纯图标配方和进化树](games/ball-x-pit/PitGuide/docs/icons.png) |
| 显示简体名称和图标。「另需」提醒你再备一份材料，蓝字列出搭档来源。 | 显示图标、加号、等号和树线。橙色短线表示需要额外材料，蓝线标出来源，紫色角标表示 DLC。 |

### 排错和停用

- **没有提示**　先检查目录层级，SteamOS 再检查启动选项。在 `BepInEx/LogOutput.log` 搜索 `PitGuide 1.3.0 loaded`，进入升级页后应出现 `Choice panel attached`。
- **只有图标或少了一条配方**　日志中的 `font mode = icons` 表示纯图标模式。中文无法渲染时也会切换到此模式。若游戏未提供完整图标，该配方会跳过。可用浏览器打开包内 `PitGuide.html`，按中英文名称离线查找。
- **停用插件**　先退出游戏，把 `BepInEx/plugins/PitGuide` 整个移出游戏目录。其他模组可能仍依赖加载器，请保留其配置。

若只为 PitGuide 安装过加载器，确认没有其他模组使用它后，可将本次添加的 `winhttp.dll` 改名为 `winhttp.dll.off`。SteamOS 还需恢复原启动选项。

v1.3.0 已通过 69,692 项模拟检查，尚未在 SteamOS 或 Windows 实机验证。

[详细说明](games/ball-x-pit/PitGuide/deploy/使用说明.txt) · [构建与验证](games/ball-x-pit/PitGuide/BUILD.txt) · [第三方来源](games/ball-x-pit/PitGuide/deploy/third-party/SOURCES.txt)

## 仓库约定

插件按 `games/<游戏名>/<插件名>/` 存放。安装包和校验值随 Releases 发布，标签按插件区分，例如 `pitguide-v1.3.0`。

## 许可

本仓库的原创代码和文档采用 [MIT + NO CLAUDE（MITNC-1.0）](LICENSE)。除第 2 条规定的 Anthropic、关联方及代表其利益行事的相关主体和系统外，其他人可按条款免费使用、修改、分发和商用。独立用户可以为自己的非 Anthropic 用途选择工具。分发时请保留版权声明、许可和排除条款。

这是带有特定主体限制的源码可用许可，不符合 [OSI 开源定义](https://opensource.org/osd)第 5 条。第三方组件、字体及相关素材仍按[各自许可](games/ball-x-pit/PitGuide/deploy/third-party/)使用。
