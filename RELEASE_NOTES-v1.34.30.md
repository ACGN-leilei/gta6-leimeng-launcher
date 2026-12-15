# v1.34.30 — Vodka 手机退出与切换人物键位修复

## 这一批做两件事

- **司机看手机时按 B 退不出来**：Vodka 在载具里会把倾斜键（lean_key，如 Ctrl）从 B 槽过滤掉，只剩 Ctrl 的 B 槽等于空槽。现在 B 槽写成 `B, Ctrl, Backspace`：
  - 物理 B 写进 B 槽，看手机时直接按 B 即可退出；
  - `Ctrl` 来自 LarpCity 的 `reload`，`Backspace` 来自 `cancel`，地面换弹仍可用。
- **切换人物改回 P**：`Y` 槽只保留 `enter_vehicle`，结果为 `Y = E, F`；`interact` 移到 `DpadRight`，结果为 `DpadRight = Right, P`。地面按 P 走方向键右，人物切换恢复。

其余映射不变：`Sprint=Space`、`A=Space, Enter`、`X=X, R`、`LS=Shift`、`RB=C`、`RS=Mouse5`、`LT=Mouse2, Q`、`Menu=Esc, F11`、`Dive=V`、`SwitchShoulder=Z`；`QuickThrow=G` 保持不动。

## 实测

- 启动器版本：1.34.30.0，Windows x64，.NET 8。
- 临时目录核心同步测试全部通过：`B=B, Ctrl, Backspace`、`Y=E, F`、`DpadRight=Right, P`，其余映射与上节一致。
- 真机验证：根目录启动器替换为 v1.34.30 后启动，原有 v1.34.29 的 `E:\Vodka\bindings.ini` 自动同步为 `B = B, Ctrl, Backspace`、`Y = E, F`、`DpadRight = Right, P`，`QuickThrow = G` 未被覆盖；其余键位保持正确。

## 下载

- GTA6LeiMengLauncher-v1.34.30-win-x64-standalone-single.exe — 105,904,593 B（101.0 MB），自包含单文件
- GTA6LeiMengLauncher-v1.34.30-win-x64-standalone.zip — 104,437,120 B（99.6 MB），自带 .NET 的目录形态
- GTA6LeiMengLauncher-v1.34.30-win-x64-fx.zip — 40,126,047 B（38.3 MB），需 .NET 8 Desktop Runtime
- GTA6LeiMengLauncher-v1.34.30-SHA256SUMS.txt

~~~
3e9565b941207628fc89f5ba024b2d6228c1545a55b06326fd0fb5adaa56639a  GTA6LeiMengLauncher-v1.34.30-win-x64-fx.zip
946ba3dde468362c75e67c362378e0616dda88338bba4e715320dea8273bf21b  GTA6LeiMengLauncher-v1.34.30-win-x64-standalone.zip
25f8d4829e8ba0509c22c5f316e6f121e5a83d0f1d24be23ed8f6d9f06fdb927  GTA6LeiMengLauncher-v1.34.30-win-x64-standalone-single.exe
~~~

## 从 v1.34.29 升级

直接替换启动器 exe（或整目录覆盖）即可；启动一次会自动把 Vodka 的 `bindings.ini` 按 LarpCity 的 `controls.ini` 重新同步。
