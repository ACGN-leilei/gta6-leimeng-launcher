# GTA6 蕾萌启动器 · LeiMeng Launcher

> 给 GTA6 Xbox Series 版在 PC 上跑的开源兼容层做一个统一启动器：**一层一套参数、一条更新源、一个存档入口**。
> 纯 WinForms 自绘暗色界面，单文件发布，全功能离线可用。当前版本 **v1.34.28**。

![主界面](docs/layers-zh.png)

---

## 它解决什么问题

larp / Darner / Foxhound / ReVIctory 这几个开源兼容层各有各的启动参数、各有各的配置文件、各有各的存档目录。手动切来切去很容易把 `--stream-budget` 写成 3977 又忘了改回来，或者一升级就把配色改崩。

这个启动器把它们收进一个界面：

- **启动游戏吧** —— 硬件检测与性能评级、自动选层、全屏 / 开场（跳过开场动画）、按键方案一键同步、启动后自动缩到任务栏
- **开源兼容层** —— 每层独立配置页、检查更新只比对版本（不自动下载）、还原上个版本、历史版本回滚、更新前自动备份、装完给优化与已知问题报告
- **内置修改器** —— 功能开关写入 `trainer.json`、作弊码批量解锁、注入到当前运行层（游戏内 F5 呼出）；宿主与雷萌桥两支 DLL 已嵌进 exe，启动时自动释放到 `plugins\mod-sdk`，不用另外下载
- **存档管理器** —— 扫描各层 Xbox 存档容器、游戏内删除/新增存档自动刷新列表、一键备份、导出/导入支持全部或单个存档槽、一键还原与删除
- **模组管理器** —— 文件级覆盖 + 自动备份，男主角 / 女主角 / 双主角 / 车辆载具一键替换与还原，修改器（Kerosene）与联机工具（Menyoo）按兼容层开关 + 一键更新，内置 RPF 打包工具与贴图替换；forge9 引擎、Kerosene 与 Menyoo 的安装包、vodka 的官方包、Foxhound / ReVIctory 的 runner（`victory.exe`）也都嵌进了 exe，首次用到自动释放到 `plugins\offline`，断网也能装齐
- **关于启动器** —— 游戏本体 / 各层版本一览、界面语言切换、启动器自更新（版本还原 / 历史版本 / 检查更新 / 立即更新）

## 支持的兼容层

| 层 | 仓库 | 说明 |
|---|---|---|
| larp | [gamingwithhomie/larp](https://github.com/gamingwithhomie/larp) | 主力层，参数最全（Series S 模式、帧生成、显存预算）|
| Darner | [tyr0nsur/Darner](https://github.com/tyr0nsur/Darner) | 同一引擎改名新版，设置项与存档兼容 |
| Foxhound | [readmet3xt-lab/foxhound](https://github.com/readmet3xt-lab/foxhound) | title profile 方式 |
| ReVIctory | [ReTerryDavis/ReVIctory](https://github.com/ReTerryDavis/ReVIctory) | 早期实验层 |
| 自定义层 | 任意 GitHub 仓库 | 「添加层」粘链接即可；也可「本地添加」识别本机已装好的目录，按该层原生配置文件自动生成设置页 |

## 界面语言

启动时自动识别本机语言：系统是中文就显示中文，其它语言显示英文。词典内置 **2351 条**，除写进文件的 README 模板与本机 PowerShell 脚本外，界面、日志、弹窗、右键菜单全部覆盖。

也可以在「关于启动器 → 界面语言」里手动锁定，或用环境变量强制指定（方便测试）：

```bat
set LEIMENG_UI_LANG=en
GTA6蕾萌启动器.exe
```

| 中文 | English |
|---|---|
| ![中文](docs/layers-zh.png) | ![English](docs/layers-en.png) |

| Trainer（英文） | Save Manager（英文） |
|---|---|
| ![Trainer](docs/trainer-en.png) | ![Save Manager](docs/saves-en.png) |

| 关于（中文） | About（英文） |
|---|---|
| ![关于](docs/about-zh.png) | ![About](docs/about-en.png) |

| Trainer（中文） | Online tools（英文） |
|---|---|
| ![修改器](docs/tools-zh.png) | ![联机工具](docs/tools-en.png) |

## 下载与运行

到 [Releases](../../releases) 下最新版，按需挑一个：

- `GTA6LeiMengLauncher-v1.34.28-win-x64-standalone-single.exe` —— **最省事**，自包含单文件，双击直接跑（不用装 .NET、不用解压，101.0 MB）
- `GTA6LeiMengLauncher-v1.34.28-win-x64-standalone.zip` —— 目录形态，自带 .NET 运行时，解压双击即用（99.6 MB）；**想长期免 .NET 就用这份**，自更新会跟着这个形态走
- `GTA6LeiMengLauncher-v1.34.28-win-x64-fx.zip` —— 精简版，需先装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)（38.3 MB）
- `GTA6LeiMengLauncher-v1.34.28-SHA256SUMS.txt` —— 三个包的 SHA-256 清单，下完可校验

> 自更新会跟你**本机的装法**选包：整目录（目录里有 `GTA6蕾萌启动器.dll`）拿 standalone 整包铺开；自包含单文件（100 MB 左右那份）拿 standalone-single.exe 只换 exe；框架依赖单文件拿 fx。所以用 standalone 或 single 的玩家升级后依旧免 .NET；如果已经卡在提示要 .NET，下 standalone 包整目录覆盖即可。

启动器会在自己所在目录生成配置与数据（`launcher.config.json`、`layers.json`、`logs`、`saves-backup`、`layer-backup` …），**建议放在一个固定目录，不要放在游戏目录里**。

首次运行点「检测游戏目录」指向你的 GTA6 Xbox 版解压目录（含 `game_scarlett_master.exe` 的那一层），之后启动器会自动识别各兼容层是否就绪。

### 离线文件

下面这些原本要联网去上游 release 拉的东西，已经直接嵌在 exe 里，第一次用到时释放到启动器目录的 `plugins\offline`（已经存在就跳过，不覆盖你正在用的版本）：

| 文件 | 大小 | 用途 |
|---|---|---|
| `forge9.exe` | 3.8 MB | 模组管理器的 RPF 打包引擎 |
| `victory.exe` | 16.0 MB | Foxhound / ReVIctory 的 runner |
| `kerosene-larp.zip` | 2.6 MB | Kerosene 修改器的 larp 包 |
| `kerosene-victory-darner.zip` | 2.5 MB | Kerosene 修改器的 victory / Darner 包 |
| `menyoo-core.zip` | 4.5 MB | Menyoo 联机修改器（`dxgi.dll` + `menyooStuff`） |
| `vodka-win64.zip` | 16.4 MB | vodka 层（skuza-oss/vodka）的官方包，停网也能把「本地构建」换成正式版 |

所以程序本体是 36 MB 而不是 5 MB —— 换来的是断网环境下「更新引擎」「立即更新」照样能装齐，不用再翻 GitHub。

## 从源码构建

需要 .NET 8 SDK（Windows）。

```bat
git clone https://github.com/<you>/<repo>.git
cd <repo>\src\GTA6LeiMeng
dotnet build -c Release -r win-x64 -t:Rebuild
dotnet publish -c Release -r win-x64 -o ..\..\dist
```

要打成自带运行时的单文件：

```bat
dotnet publish -c Release -r win-x64 --self-contained true -o ..\..\dist-standalone
```

> 注意：`dotnet build` 报「0 个错误」不代表 dll 真的更新了 —— 本项目踩过 publish 打包旧代码的坑，改完代码请用 `-t:Rebuild`，或比对 `bin\Release\net8.0-windows\win-x64\*.dll` 的时间戳。

## 目录结构

```
src/GTA6LeiMeng/
  Core/        配置、各层启动与自检、存档、模组、RPF、i18n、更新服务
  Controls/    自绘暗色控件（UiButton / UiCombo / 开关 / 列表）
  Pages/       六个页面 + 各种对话框
  Assets/      图标与启动画面
dist/          编译好的单文件 exe（不进版本库 —— 成品只通过 Releases 附件分发）
docs/          截图
```

## 说明与免责

- 本项目只是一个**启动器 / 管理器**：不含游戏本体、不含任何兼容层的二进制、不含游戏资源。
- 各兼容层按各自的许可分发，请到上表对应仓库下载；启动器的「检查更新」只是调用 GitHub Releases API。
- 与 Rockstar Games / Take-Two Interactive 无关。使用前请自行确认你拥有游戏本体的合法副本。

## 许可

[MIT](LICENSE)
