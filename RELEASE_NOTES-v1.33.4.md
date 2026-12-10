# GTA6 蕾萌启动器 v1.33.4

> 只修一件事：开源后玩家反馈「内置修改器缺少文件无法使用」。

## 下载

| 版本 | 文件 | 大小 | SHA-256 |
|---|---|---|---|
| **推荐** | `GTA6LeiMengLauncher-v1.33.4-win-x64-standalone.zip` | 65.5 MB / 68,665,909 B | `d4710465bdeca73095cdb49a58d7251260a68e9c7705336cfb4350b439f8bd21` |
| 精简 | `GTA6LeiMengLauncher-v1.33.4-win-x64-fx.zip` | 4.6 MB / 4,785,812 B | `bce542a4157b458b95f846403a341e731aec8b045920326ec6527bddb9a59494` |

- standalone 自带 .NET 8 运行时，解压双击即用
- fx 需要先装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

## 这一版修了什么

- **内置修改器随启动器自带**。`gta6-mod-sdk.dll`（宿主，663 KB）与 `LeimengBridge.dll`（雷萌桥，191 KB）以前只放在开发机的 `plugins\mod-sdk` 里，仓库和发布包都没带 —— 玩家下载后修改器页是灰的、游戏里按 F5 也不出菜单。
  现在两支 DLL 作为嵌入资源打进 exe：启动器启动时检查 `plugins\mod-sdk`，缺了或大小不对就自动释放，日志写「内置修改器已随启动器释放：2 个文件」。
- 两个发布包额外也带一份 `plugins\mod-sdk\*.dll`（解压即用）。exe 里那套是兜底：就算把 `plugins` 目录删掉，下次启动也会补回来。
- 覆盖旧文件时先改名成 `.old` 再写新的，游戏正开着（DLL 被映射住）也不会因为文件占用而失败。

## 主要功能（一览）

- 六个页面：启动游戏吧 / 开源兼容层 / 内置修改器 / 存档管理器 / 模组管理器 / 关于启动器
- 开源兼容层：larp / Darner / Foxhound / ReVIctory 四层 + 自定义层，每层一套参数、一条更新源
- 检查更新只做版本比对（不自动下载）；历史版本回滚、还原上个版本、更新前自动备份
- 内置修改器：功能开关写入 `trainer.json`、作弊码批量解锁、注入到当前运行层（游戏内 F5）
- 模组管理器：文件级覆盖 + 自动备份；修改器（Kerosene）与联机工具（Menyoo）按层开关 + 一键更新
- 按键设置：Xbox 按钮与键鼠多键位互转，写回 `controls.ini`（larp 需 `profile = custom`）
- 启动器自更新：检查更新 / 立即更新 / 历史版本 / 版本还原
- 界面语言中英双语，词典 2285 条

## 已知限制

- larp 的 `controls.ini` 必须带 `profile = custom` 才会被整份采用，否则 larp 用内置布局补齐并覆盖文件里的值（启动器已自动加这一行）
- larp 里建筑大面积黑闪与 `taa = 0` 有关：启动器把抗锯齿设成 2×、`max_tex_upgrades_per_frame = 10`、`texture_streaming_quality = medium`
- Kerosene 的简体中文只覆盖约七成词条，其余回落英文；改语言要重开游戏
- 界面英文在 1000 逻辑像素宽窗口下左侧文字会被省略，1130 以上才完整
- GitHub 匿名接口每小时 60 次，用完后启动器会显示恢复时间；填 `GitHubToken` 可提到 5000 次/小时
