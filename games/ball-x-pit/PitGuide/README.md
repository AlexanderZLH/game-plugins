# 球比伦战记 · PitGuide 进化助手

[![简体中文](docs/lang-zh.svg)](../../../README.md)  [![English](docs/lang-en.svg)](../../../README.en.md)

在升级界面高亮球体或被动装备，右侧就会展开进化树。可以提前看结果还能进化成什么，以及另一件材料怎么获得。仅显示进化路线，不列普通融合。插件不改存档、不调整数值，也不会自动选牌。

[下载 v1.3.0](https://github.com/AlexanderZLH/game-plugins/releases/tag/pitguide-v1.3.0) · [详细使用说明](deploy/使用说明.txt) · [构建与验证](BUILD.txt)

## v1.3.0 显示变化

同一个 DLL 跟随游戏语言切换。首层配方从当前选中项开始，加号只放在两件材料之间。两种模式都隐藏等级数字、等级格和等级提示。

**中文界面**　简体和繁体设置均显示图标和简体名称。绿色名称表示本局已持有，橙色「另需」提醒你再准备一份材料。蓝色「来源」和「也可用」列出搭档的合成方法。

![中文模式模拟布局，燃烧与时间合成炼狱](docs/chinese.png)

**英文及其他已识别的非中文界面**　只显示图标、运算符和树状连线。绿色底色表示已持有，整行绿色表示搭档已齐。橙色短线提示重复材料，蓝色竖线标出搭档来源，紫色角标表示该路线涉及 DLC。

![纯图标模式模拟布局，展示后续进化和两种搭档来源](docs/icons.png)

两张图均为模拟布局，彩色圆球是占位图。实际运行时使用游戏内图标。

## 选择下载文件

适用于 Steam 版 BALL x PIT（应用 ID 2062430）。Windows x64 和 SteamOS 上通过 Proton 启动的 Windows 版共用安装包。v1.3.0 已通过 69,692 项模拟检查，作者也已在游戏中完成实机测试。

- **首次安装**　下载 `PitGuide-1.3.0-Full.zip`，已含 BepInEx 6 Unity IL2CPP Windows x64 和插件。
- **已经安装对应的 BepInEx 6**　下载 `PitGuide-1.3.0-PluginOnly.zip`。把压缩包内的 `BepInEx/plugins/PitGuide` 文件夹放到游戏目录的相同位置，保留其他模组和配置。
- **从 v1.0.0 至 v1.2.3 更新**　完全退出游戏，用 `PitGuide.dll` 替换 `BepInEx/plugins/PitGuide/PitGuide.dll`。只留一份，启动选项保持原样。

若目录中已有其他加载器或来历不明的 `winhttp.dll`，请先确认兼容性，避免直接覆盖。GitHub 自动生成的 Source code 不含可运行插件。

## 首次安装

### 两个平台都要做

1. 完全退出游戏。SteamOS 先切换到桌面模式。
2. 在 Steam 库中右键《球比伦战记》，选择 **管理 → 浏览本地文件**，找到 `Balls.exe`。
3. 将完整版 ZIP **里面的所有文件和文件夹** 解压到这里。对照以下关键路径，确保外面没有多套一层目录。

```text
BALLxPIT/
├── Balls.exe                         游戏原有
├── Balls_Data/                       游戏原有
├── winhttp.dll
├── doorstop_config.ini
├── dotnet/
├── BepInEx/
│   └── plugins/PitGuide/PitGuide.dll
├── PitGuide.html
├── PitGuide-README-zh.txt
└── PitGuide-LaunchOptions.txt
```

### Windows x64

直接从 Steam 启动游戏。Windows 无需填写下面的 Proton 命令。

### SteamOS 掌机

在 Steam 游戏 **属性 → 通用 → 启动选项** 填入下面这一行。也可从包内的 `PitGuide-LaunchOptions.txt` 复制。

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

若原来已有启动参数，请先备份并合并设置，保留一个 `%command%`。继续使用原本能运行游戏的 Proton 版本。可切回游戏模式启动。

两平台首次启动或游戏更新后建议联网，等待 BepInEx 完成初始化。参考 [BepInEx 的 IL2CPP 安装说明](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html) 和 [Proton 设置](https://docs.bepinex.dev/master/articles/advanced/steam_interop.html#protonwine)。

## 在游戏中查看路线

用方向键或左摇杆高亮物品，右摇杆上下滚动。绿色表示本局已持有相应材料。能否进化以游戏判定为准。

例如，想合成「天劫」时，可以从「燃烧」一路看下去。

```text
燃烧 + 时间 → 炼狱
  └─ 炼狱 + 风暴 → 天劫
       ├─ 风暴来源　闪电 + 疾风
       └─ 也可用　　闪电 + 流水（DLC）
```

被动装备也能反查搭档。例如「靶眼十字架 + 优雅刺枪 → 靶眼刺针」，其中优雅刺枪来自突刺之矛和靶眼护符。

插件优先读取游戏配方。内置离线表含 114 种球体、118 条球体配方和 116 种被动装备、39 条装备配方。用浏览器打开压缩包中的 `PitGuide.html` 即可离线搜索。DLC 标记只说明配方涉及扩展内容。

## 验证与停用

- 打开升级页，高亮有进化路线的物品。若没有提示，在 `BepInEx/LogOutput.log` 中搜索 `PitGuide 1.3.0 loaded` 和 `Choice panel attached`。
- 若没有日志，检查解压层级。SteamOS 还需检查启动选项。若中文异常，确认只保留新版 DLL，再查看日志中最新的 `font mode`。中文优先使用游戏原生字体，缺字时尝试内置字形。
- 日志中的 `Game language source` 记录语言识别来源。`font mode = icons` 表示纯图标模式。中文无法渲染时也会切到该模式。若某条配方缺少图标，纯图标模式会跳过它，可用 `PitGuide.html` 查询。
- 需要停用时，退出游戏，将 `BepInEx/plugins/PitGuide` 整个移到游戏目录外。保留其他模组依赖的加载器和启动参数。

开发资料见 [BUILD.txt](BUILD.txt)。第三方组件、字体和配方的出处见 [SOURCES.txt](deploy/third-party/SOURCES.txt)，相应许可随包附带。

## 许可

本仓库的原创代码和文档采用 [MIT + NO CLAUDE（MITNC-1.0）](../../../LICENSE)。除第 2 条规定的 Anthropic、关联方及代表其利益行事的相关主体和系统外，其他人可按条款免费使用、修改、分发和商用。独立用户可以为自己的非 Anthropic 用途选择工具。分发时请保留版权声明、许可和排除条款。

这是带有特定主体限制的源码可用许可，不符合 [OSI 开源定义](https://opensource.org/osd)第 5 条。第三方组件、字体及相关素材仍按[各自许可](deploy/third-party/)使用。
