# GTA6 蕾萌启动器 v1.33.7

这一版只动按键：载具加速、喇叭、上下车、互动四处的默认值与写回逻辑。

## 这一版修了什么

| 你遇到的情况 | 现在 |
|---|---|
| 编辑按键里「加速」是鼠标左键 | 载具加速 = **Shift**（鼠标左键仍然也能加速，开枪没丢） |
| 喇叭键不对 | 载具喇叭 = **B** |
| 长按 E 扛起 和 换角色 冲突 | 上下车/劫车改成 **F**，E 只留给互动与扛起（换角色本来就是 ↓ 键） |
| X 键触发不了任务、没法互动 | 互动同时挂了 **E 与 X**，按 X 也能互动、接任务 |

## 为什么这么改（larp 侧的事实）

- larp 的 `controls.ini` 里，载具油门就是 RT（shoot_key），RT 同时是开枪。所以「加速改 Shift」不能只写 Shift，否则开枪丢键 —— 现在写的是 `shoot_key = SHIFT, LMB`，两个键都能用。
- 喇叭（horn）与大灯（headlights）属于 larp 的 «keyboard driving» 附加项，只有 `keyboard_driving = 1` 时才会列进 F10 面板并生效。启动器现在会自动打开这个开关。
- 一个动作可以挂多个键，逗号分隔。`interact = E, X` 就是「互动=E、X 都能按」。
- larp 里没有「换角色」这一项，换角色是虚拟手柄的 D-pad Down（默认 ↓ 键）。把 enter_vehicle 从 E 挪到 F，E 就空出来给扛起了。

## 游戏内怎么核对

进游戏按 F10 → 右方向键切到 **Controls** 页 → 往下翻，应看到：

- Enter / Hijack (Y) = **F**
- Interact (D-pad Right) = **E, X**
- Shoot fallback (RT) = **Shift, Mouse1**
- Horn (in vehicle) = **B**
- Headlights (in vehicle) = **Ctrl**

## 下载

| 文件 | 大小 | SHA-256 |
|---|---|---|
| GTA6LeiMengLauncher-v1.33.7-win-x64-standalone.zip | 82.8 MB | 3b72a3fbf6ca718ddcc05188697728771e922ce38d592ebb2bb2ea0c955da1b8 |
| GTA6LeiMengLauncher-v1.33.7-win-x64-fx.zip | 21.9 MB | 7bde240adbacae096ce11105b4f214e7809ce1343f9aba126fe6712181392b89 |

- **standalone** 自带 .NET 运行时，解压双击即用，推荐。
- **fx** 需要机器上已装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)。

## 升级注意

- 从 1.33.6 及更早版本升级：建议直接下 standalone 包整目录覆盖（网页附件下载慢时可用镜像 `https://ghfast.top/https://github.com/ACGN-leilei/gta6-leimeng-launcher/releases`）。
- 按键设置里的旧值不会被无条件覆盖：启动器只在首次生成默认值时用新默认，已有方案保留你自己的键。想恢复官方默认点「恢复默认」。
- 改完键要重新进游戏才生效（larp 在启动时读一次 controls.ini）。

## 已知限制

- 只对 larp 层做键位写回；Darner / Foxhound / ReVIctory 用自己的配置。
- 手柄与键鼠是两套映射，写回只影响键盘。
- 喇叭与大灯依赖 keyboard_driving，关掉它两个会一起失效。
- Shift 在载具里同时是「侧倾」，这是 larp 的固定绑定，无法解耦。
