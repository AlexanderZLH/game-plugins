# game-plugins

[![简体中文](games/ball-x-pit/PitGuide/docs/lang-zh.svg)](./README.md)  [![English](games/ball-x-pit/PitGuide/docs/lang-en.svg)](./README.en.md)

Personal game mods and plugins, including source, installation guides, and releases.

## BALL x PIT · PitGuide v1.3.0

Highlight a ball or passive item on the level-up screen to see its evolution tree in the right-hand panel. PitGuide shows what you can make next, how to get each ingredient, and which ones you already have. It covers evolutions only. It skips ordinary fusions and leaves your choices, game stats, and saves untouched.

**Compatibility** — The Steam edition of BALL x PIT (App ID `2062430`) on Windows x64 and on SteamOS running the Windows build through Proton. Both platforms use the same files. Version 1.3.0 has passed simulated tests. In-game testing on both platforms is still pending.

## Download

Choose **one** file for your setup. GitHub’s automatic *Source code* archives contain the project files for developers. To play, use one of the downloads below.

| Your setup | Download |
| --- | --- |
| First install, no mod loader | [PitGuide-1.3.0-Full.zip](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/PitGuide-1.3.0-Full.zip) · Includes BepInEx 6 for Unity IL2CPP, Windows x64 |
| Already using that version of BepInEx | [PitGuide-1.3.0-PluginOnly.zip](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/PitGuide-1.3.0-PluginOnly.zip) |
| Upgrading PitGuide v1.0.0 through v1.2.3 | [PitGuide.dll](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/PitGuide.dll) |

[SHA-256 checksums](https://github.com/AlexanderZLH/game-plugins/releases/download/pitguide-v1.3.0/SHA256SUMS.txt) · [Release notes and all files](https://github.com/AlexanderZLH/game-plugins/releases/tag/pitguide-v1.3.0)

## Install or update

### Find the game folder

1. Exit BALL x PIT completely. On SteamOS, switch to **Desktop Mode**.
2. In your Steam Library, right-click **BALL x PIT** and select **Manage → Browse local files**.
3. Look for `Balls.exe` and the `Balls_Data` folder. Keep this window open.

### Copy the files

**Upgrading PitGuide?** Replace `BepInEx/plugins/PitGuide/PitGuide.dll` with the downloaded DLL. Keep only one copy of the plugin under `BepInEx/plugins`. Leave your loader, configuration, and Steam launch options as they are. You can now start the game.

**Already running BepInEx 6 for Unity IL2CPP, Windows x64?** Open the plugin-only ZIP and copy its `BepInEx/plugins/PitGuide` folder into the game’s `BepInEx/plugins` directory. Keep your existing mods and settings.

**First install?** Extract everything **inside** the full ZIP directly into the folder containing `Balls.exe`. If another loader or an unfamiliar `winhttp.dll` is already there, check compatibility before replacing anything.

Here are the key files after a full install. Make sure `winhttp.dll` sits beside `Balls.exe` without an extra folder in between.

```text
Game folder/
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

### Windows x64

Launch the game from Steam. Leave your launch options unchanged. The command below is for SteamOS only.

### SteamOS with Proton

Open **BALL x PIT → Properties → General → Launch Options** in Steam. Paste this line exactly as shown, or copy it from `PitGuide-LaunchOptions.txt`.

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

If you already have launch options, save a copy first. Merge the `winhttp.dll` override into your existing settings and keep just one `%command%`. Use the Proton version that already works for the game. You can switch back to **Gaming Mode** to play.

On either platform, stay online for the first launch and after game updates. Give BepInEx time to finish setting up before you start a run.

## Read the evolution tree

Use the **D-pad or left stick** to highlight a ball or passive item. Scroll with the **right stick**. The first icon in each top-level row is the item you highlighted. Follow the branches to see later evolutions and the recipes for their ingredients. Both display modes omit level indicators. Green marks what you own. The game still decides when you can evolve it.

For example, highlight **Burn** to plan a route to **Armageddon**.

```text
Burn + Time → Inferno
  └─ Inferno + Storm → Armageddon
       ├─ Storm = Lightning + Wind
       └─ Storm = Lightning + Water (DLC)
```

Passive items work the same way. **Deadeye’s Cross + Gracious Impaler** makes **Deadeye’s Impaler**. The tree also shows how to make Gracious Impaler from Reacher’s Spear and Deadeye’s Amulet.

### English and other recognized non-Chinese languages

PitGuide automatically uses icons, operators, and connecting lines. A green background marks an ingredient you own. A green row means you have all the other ingredients for that step. An orange underline means you need another copy. A blue vertical line groups recipes for a required ingredient. A purple corner on the result marks a DLC recipe.

![Simulated icon-only layout showing a second evolution and two ways to make one of its ingredients](games/ball-x-pit/PitGuide/docs/icons.png)

### Simplified and Traditional Chinese

Both settings show Simplified Chinese names alongside the icons. Green names mark items you own. Orange **另需** means you need another copy. Blue **来源** and **也可用** show how to make an ingredient and which alternatives are available.

![Simulated Chinese layout showing Burn and Time evolving into Inferno, followed by Armageddon](games/ball-x-pit/PitGuide/docs/chinese.png)

*Both previews are simulations. The colored balls are placeholders. PitGuide uses the game’s own icons during play.*

### Offline lookup

PitGuide reads recipes from the running game first. If it cannot read a whole category, it falls back to a built-in catalog of 114 balls with 118 recipes and 116 passive items with 39 recipes. Open `PitGuide.html` from either ZIP in a browser to search offline by English or Chinese name. The guide’s interface is in Chinese. A DLC marker identifies expansion content regardless of whether you own it.

## Troubleshooting

- **No panel appears.** Highlight an item with a known evolution, such as Burn. Check `BepInEx/LogOutput.log` for `PitGuide 1.3.0 loaded` and `Choice panel attached`. If the log is missing, check the folder layout and, on SteamOS, the launch options.
- **Unexpected display mode.** Check `Game language source` and the latest `font mode` entry in the log. PitGuide checks the game’s language setting, then its interface text. If neither is available, it keeps the last recognized mode or defaults to Chinese on first use.
- **Missing Chinese characters or icons.** Check for duplicate or outdated copies of `PitGuide.dll`. PitGuide tries the game’s Chinese font, then its own embedded glyphs. If both fail, it switches to `font mode = icons`. Icon-only mode skips recipes with missing icons. Look them up in `PitGuide.html`.

## Disable or uninstall

Exit the game and move the entire `BepInEx/plugins/PitGuide` folder outside the game directory. To reinstall, move it back. Leave the loader and launch options in place if other mods use them.

If you installed the loader exclusively for PitGuide and want to disable it too, rename the `winhttp.dll` you added to `winhttp.dll.off`. On SteamOS, restore your previous launch options.

[Plugin source](games/ball-x-pit/PitGuide/src/) · [Build and test notes in Chinese](games/ball-x-pit/PitGuide/BUILD.txt) · [Third-party components and data sources](games/ball-x-pit/PitGuide/deploy/third-party/SOURCES.txt)

## License

Original code and documentation are licensed under the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE). Anyone outside the excluded parties in Section 2 may use, modify, redistribute, and sell the work under its terms. The exclusion covers Anthropic, its affiliates, and specified representatives and systems acting for their benefit. Independent users may choose their own tools for their own non-Anthropic purposes. Preserve the copyright notice, permission notice, and exclusion when redistributing.

This source-available license restricts specific parties and does not meet [Section 5 of the Open Source Definition](https://opensource.org/osd). [Third-party components and fonts](games/ball-x-pit/PitGuide/deploy/third-party/) retain their own licenses.
