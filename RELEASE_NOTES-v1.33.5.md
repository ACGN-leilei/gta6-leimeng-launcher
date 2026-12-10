# GTA6 蕾萌启动器 v1.33.5

> 这一版主要改下载器：**先直连 GitHub 试 20 秒**（网络好的环境最快），下不动再自动换镜像，带断点续传与单源 45 秒换源；升级失败时的提示里也直接给了手动安装地址。另外修了「从旧版升上来提示要装 .NET」：自更新现在跟本机装法选包，自带运行时的玩家不会再被换成需要 .NET 的那份。

## ⚠️ 从 1.33.3 及更早版本升级：请手动装这一版

老版本的「立即更新」用的还是旧的下载器（直连 + 20 秒总超时），而这一版的包从 3.9 MB 变成了 21.9 MB，20 秒内下不完，所以会报「下载失败」。这不是包坏了，是旧版本自己下载不动。

手动装一次就好，之后每次自更新都会走新的下载器（ghfast.top / gh-proxy.com 镜像 + 断点续传 + 单源 45 秒自动换源）：

1. 下 `GTA6LeiMengLauncher-v1.33.5-win-x64-fx.zip`（21.9 MB）
2. 解压，把里面的 `GTA6蕾萌启动器.exe` 覆盖到你现在放启动器的目录
3. 打开看一眼右下角是不是 `v1.33.5`，然后进「关于启动器」点「检查更新」——这次会显示「已是最新版本」

不想覆盖也行：直接解压 `standalone` 包（86 MB，自带运行时）到新目录，再把老的 `launcher.config.json`、`layers.json`、`saves-backup`、`layer-backup` 拷过去。

## 下载

| 版本 | 文件 | 大小 | SHA-256 |
|---|---|---|---|
| **推荐** | `GTA6LeiMengLauncher-v1.33.5-win-x64-standalone.zip` | 82.8 MB / 86,831,790 B | `5142989dad3bbc337207d1c658db2b37c850da01439832456b26311d674ea0a2` |
| 精简 | `GTA6LeiMengLauncher-v1.33.5-win-x64-fx.zip` | 21.9 MB / 22,951,421 B | `317eb28bdf8bf58351681111161b028d6d129e198e7b1c8331e90c4658334a04` |

- standalone 自带 .NET 8 运行时，解压双击即用
- fx 需要先装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)；装完仍提示要 .NET 的，直接换用 standalone 包（解压后整目录覆盖，配置和存档都不用动）

## 这一版改了什么：下载器

之前所有下载都先套镜像再下，网络好、能直连的环境反而多绕一跳。现在分两段：

1. **先直连** `github.com`，总超时 20 秒 —— 能直连的环境最快，也不占用镜像。
2. 20 秒没下完就**自动换镜像**（你配的 `GitHubMirror` → 内置 `ghfast.top` / `gh-proxy.com`），并且接着已下的一半继续（`.part` + `Range` 断点续传），**单源 45 秒没进展就换下一个**，最多三轮。

日志里能看到这两步：

```
[15:58:32] · 直连 GitHub 20 秒没下完，换镜像续传
[16:02:11] · 下载完成：ghfast.top · 21.9 MB
```

四个下载入口都走这条路：开源兼容层每层的「立即更新」、RPF 打包工具的「更新引擎」、Kerosene / Menyoo 的「立即更新」、启动器自己的「立即更新」。

### 升级失败不再只是一句「下载失败」

「关于启动器」点「立即更新」失败时，弹框里直接给 release 页面地址（GitHub 打不开时给 `ghfast.top` 镜像地址），以及手动装的三步：下 `win-x64-fx.zip`、解压、把 exe 覆盖到当前启动器所在目录 —— 配置和存档都不用动。

## 这一版修了什么（二）：从旧版升上来提示要装 .NET

有玩家用 v1.33.3 的自更新升到 v1.33.4 后，双击会弹「需要安装 .NET」，装了 .NET 8.0 Desktop Runtime 也照样打不开。原因在自更新这条链上：

- 旧版装的是 **standalone 包**（整目录，自带运行时），但 `PickAsset` 永远优先挑 **fx 包**（免运行时、体积小）。
- fx 包换成新 exe 后是「框架依赖」形态，运行要机器上装 .NET 8 Desktop Runtime；原来那份自带运行时的目录就这么被换成了要 .NET 的。
- 更麻烦的是玩家**没法自己救**：起不来就点不了更新，只能手动换包。

现在的规则：

| 本机装法（怎么判断） | 自更新拿哪个包 | 替换方式 |
|---|---|---|
| **整目录**：启动器目录里有 `GTA6蕾萌启动器.dll` 或 `coreclr.dll` | `win-x64-standalone.zip`（自带运行时，不用装 .NET） | 整包一起换（`xcopy /e`，那堆 dll 一起覆盖） |
| **单文件**：目录里只有一个 exe | `win-x64-fx.zip` | 只换 exe，配置和存档不动 |

- 起不来那一刻就能看出装法：`关于启动器` 的日志里会写一行「本机装法：整目录（自带运行时） · 取更新包：...standalone.zip」。
- 整包替换时会先备份旧的 exe 到 `updates\backup\`，再 `xcopy /y /e` 覆盖，用户自己的配置（`launcher.config.json`、`layers.json`、`saves-backup`、`layer-backup`）都不在包里，不会被碰到。
- 已经卡在「要装 .NET」的玩家：下 standalone 包解压到原目录全覆盖即可，启动器会自动按整目录形态继续更新。

## 这一版修了什么
- **内置修改器随启动器自带**。`gta6-mod-sdk.dll`（宿主，663 KB）与 `LeimengBridge.dll`（雷萌桥，191 KB）以前只放在开发机的 `plugins\mod-sdk` 里，仓库和发布包都没带 —— 玩家下载后修改器页是灰的、游戏里按 F5 也不出菜单。
  现在两支 DLL 作为嵌入资源打进 exe：启动器启动时检查 `plugins\mod-sdk`，缺了或大小不对就自动释放，日志写「内置修改器已随启动器释放：2 个文件」。
- 两个发布包额外也带一份 `plugins\mod-sdk\*.dll`（解压即用）。exe 里那套是兜底：就算把 `plugins` 目录删掉，下次启动也会补回来。
- 覆盖旧文件时先改名成 `.old` 再写新的，游戏正开着（DLL 被映射住）也不会因为文件占用而失败。

## 这一版还加了：离线文件全部内嵌

- 以前这几样都要联网去上游 release 拉，国内网络经常拉不动，玩家就卡在「缺文件」：

| 文件 | 大小 | 用途 |
|---|---|---|
| `forge9.exe` | 3,994,112 B | RPF 打包引擎 |
| `victory.exe` | 16,770,560 B | Foxhound / ReVIctory 的 runner |
| `kerosene-larp.zip` | 2,694,540 B | Kerosene 的 larp 包 |
| `kerosene-victory-darner.zip` | 2,603,280 B | Kerosene 的 victory / Darner 包 |
| `menyoo-core.zip` | 4,709,386 B | Menyoo（`dxgi.dll` + `menyooStuff`） |

- 全部作为嵌入资源打进 exe，启动时后台释放到 `plugins\offline`（已存在且大小一致就跳过，不覆盖你正在用的版本）；zip 按 marker 文件判断是否已解压，缺了才重解。
- 程序本体因此从 5.4 MB 变成 36.2 MB（多出来的 30.8 MB 就是它们）。换来的是断网也能「更新引擎」「立即更新」装齐。
- 实测：删掉 `plugins\offline` 重启 → 9 秒释放完 5 个文件；删掉 `tools\forge9\forge9.exe` → 打开 RPF 工具直接「引擎已用内置离线文件就位」，载入 common.rpf 418 条目；把 Kerosene 版本退回 v0.10.0-alpha 再点「立即更新」→ 日志两条「用内置离线文件补齐 victory-darner / larp」，全程零下载，四层 `Kerosene.asi` 全变 2,716,672 B。

## 主要功能（一览）

- 六个页面：启动游戏吧 / 开源兼容层 / 内置修改器 / 存档管理器 / 模组管理器 / 关于启动器
- 开源兼容层：larp / Darner / Foxhound / ReVIctory 四层 + 自定义层，每层一套参数、一条更新源
- 检查更新只做版本比对（不自动下载）；历史版本回滚、还原上个版本、更新前自动备份
- 内置修改器：功能开关写入 `trainer.json`、作弊码批量解锁、注入到当前运行层（游戏内 F5）
- 模组管理器：文件级覆盖 + 自动备份；修改器（Kerosene）与联机工具（Menyoo）按层开关 + 一键更新；RPF 引擎、Kerosene / Menyoo 安装包、victory.exe 全部随 exe 自带
- 按键设置：Xbox 按钮与键鼠多键位互转，写回 `controls.ini`（larp 需 `profile = custom`）
- 启动器自更新：检查更新 / 立即更新 / 历史版本 / 版本还原
- 界面语言中英双语，词典 2304 条

## 已知限制

- larp 的 `controls.ini` 必须带 `profile = custom` 才会被整份采用，否则 larp 用内置布局补齐并覆盖文件里的值（启动器已自动加这一行）
- larp 里建筑大面积黑闪与 `taa = 0` 有关：启动器把抗锯齿设成 2×、`max_tex_upgrades_per_frame = 10`、`texture_streaming_quality = medium`
- Kerosene 的简体中文只覆盖约七成词条，其余回落英文；改语言要重开游戏
- 界面英文在 1000 逻辑像素宽窗口下左侧文字会被省略，1130 以上才完整
- GitHub 匿名接口每小时 60 次，用完后启动器会显示恢复时间；填 `GitHubToken` 可提到 5000 次/小时
