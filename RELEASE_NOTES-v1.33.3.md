# v1.33.3 · 2026-12-10

模组管理器多出「修改器」「联机工具」两页：Kerosene 与 Menyoo 按兼容层逐个开关、与开源兼容层同款的四个更新按钮。顺带修掉两个一直骗人的地方 —— 兼容层的「装蕾萌修改器」开关原来根本没接上，Menyoo 卡片上写的热键也不是配置里的真值。

## 下载

| 文件 | 大小 | 说明 |
|---|---|---|
| `GTA6LeiMengLauncher-v1.33.3-win-x64-standalone.zip` | 64.6 MB | **推荐**，自带 .NET 运行时，解压双击即用 |
| `GTA6LeiMengLauncher-v1.33.3-win-x64-fx.zip` | 3.7 MB | 精简版，需先装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |

```
fx          3,876,199 B  sha256 e0c32a40f7f9638e4c33fcba4c2f404eb7829d91ed66e261212cc6363a9df6ab
standalone 67,756,517 B  sha256 629e5ed319331614fcc015a1ef9ef218280ba8456ed895b9cb8883d363b6c23b
```

## 这一版做了什么

### 模组管理器：新增「修改器」「联机工具」两页

- 分类页签从 4 个扩到 6 个：男主角 / 女主角 / 双主角 / 车辆载具 / **修改器** / **联机工具**。
- **修改器**页：Kerosene（[ACDevkit/Kerosene](https://github.com/ACDevkit/Kerosene)）。**联机工具**页：Menyoo DX12（[joeplenty/menyoo-dx12](https://github.com/joeplenty/menyoo-dx12)）。
- 每页一张工具卡：名字、仓库、当前版本、已装 N/4 层，下面是四个兼容层各一行 —— 装没装、热键是多少、右边一个开关按钮。
- 更新条与开源兼容层同款四个按钮：**检查更新 / 立即更新 / 历史版本 / 还原上个版本**。历史版本直接列该仓库的 release，点一个就下下来装上；还原上个版本回到更新前自动留的那份快照。
- 装的位置：Kerosene 进各层的 `mods` 目录（larp 另拷一份 `bin\xinput1_4.dll` 转发手柄输入）；Menyoo 的 `dxgi.dll` 放在 runner 的 exe 目录（`larp\bin`、`Darner`、`Foxhound`、`ReVIctory\target\release`）。
- 状态记在启动器目录的 `tools.json`，重装 / 升级时保留你自己的配置（Kerosene 的 `settings.ini`、Menyoo 的 `menyooConfig.ini`）。

### 兼容层：蕾萌修改器开关真正生效

- 以前把「装蕾萌修改器（游戏内 F5）」关掉，进游戏按 F5 照样出菜单 —— 因为这个开关只写进了配置，没有任何代码去读它，磁盘上的 `mods\gta6-mod-sdk.dll` 一直留在那儿。
- 现在启动 larp 前会按开关决定装载还是撤走（撤走时改名成 `.off` 暂存，不删你的文件）；两条启动路径都设了这道闸门，「保存参数」也会立刻同步。

### 修改器：卡片上的热键改成读配置里的真值

- Menyoo 在 larp 里按 F8 没反应，是因为这一层的 `menyooConfig.ini` 里 `open_key = 118`，也就是 **F7**；卡片却把四层一律写成 F8。
- 现在卡片读各层 `menyooStuff\menyooConfig.ini` 的 `open_key`（VK 数字自动翻成 F1–F12 / Insert），Kerosene 读 `mods\Kerosene\settings.ini` 的 `menu_key`（`auto` 时按各层默认）。你在游戏里改了热键，卡片跟着变。
- 安装包里的默认配置是 F7，以前每次点「开启」都会把它盖回来 —— 现在安装时保留已有配置，只有首次安装才统一写成 F8。
- 顺带把 larp 与 ReVIctory 的 `open_key` 统一成 119（F8），四层一致。

### 画面与性能

- 兼容层 larp 页的「抗锯齿（taa）」默认值改成 **2**，贴图档位与 `max_tex_upgrades_per_frame` 的推荐值写进说明 —— 建筑一帧亮一帧暗的黑闪是 TAA 被关掉造成的。

## 主要功能

- **启动游戏吧** —— 硬件检测与性能评级、自动选层、全屏 / 开场、按键方案一键同步、启动后自动缩到任务栏
- **开源兼容层** —— 四层（larp / Darner / Foxhound / ReVIctory）+ 自定义层，每层独立配置页与更新源，检查更新只比对版本、一键还原上个版本、更新前自动备份
- **内置修改器** —— 功能开关写入 `trainer.json`、作弊码批量解锁、注入到当前运行层（游戏内 F5 呼出）
- **存档管理器** —— 扫描各层 Xbox 存档容器、备份 / 导出 / 导入 / 复制到别的层
- **模组管理器** —— 文件级覆盖 + 自动备份、RPF 打包与贴图替换，外加「修改器」「联机工具」两页按层开关 Kerosene 与 Menyoo
- **关于启动器** —— 版本一览、界面语言切换、启动器自更新（版本还原 / 历史版本 / 检查更新 / 立即更新）

界面中英双语，词典 **2281 条**，系统是中文就显示中文，其它语言显示英文。

## 已知限制

- Kerosene 的菜单语言在游戏内 Settings 里选，改完要**重开游戏**才生效（简体中文翻译覆盖约七成，其余回落英文）。
- larp 的 controls.ini 只认语义键，**地图 / 收枪 / 开枪 / 环顾四周没有独立项**，这几项改不到 larp 里。
- Menyoo 的 P2P 联机要求双方 UDP 7788 / 27016 / 27019 可达，NAT 后面可能要自己转发端口。
- 英文界面在 1000 px 宽窗口下左侧文字会省略，需要至少 1120 px 才完整。
- 未装 .NET 8 的机器请下 standalone 包。

## 许可

[MIT](LICENSE)
