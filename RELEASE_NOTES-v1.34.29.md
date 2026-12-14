# v1.34.29 — Vodka 键位恢复 v1.34.20 同步

## 这一批做一件事

**把 Vodka 的键位同步还原到 v1.34.20 的实现**，修复 v1.34.27 改成语义拆槽后导致的 Vodka 按键错乱。

- 换算规则回到 v1.34.20：larp 的 controls.ini 项名表示「它发出的虚拟手柄按钮」，Vodka 按虚拟按钮槽取值，不再按 GTA 语义拆槽。
  - `Sprint ← sprint`、`A ← sprint + confirm`、`B ← reload`、`X ← jump`、`Y ← enter_vehicle + interact`、`LS ← crouch`、`RB ← cover`、`RS ← right_stick_drag`、`LB ← weapon_wheel`
  - `LT ← Mouse2 + aim_key`（固定把鼠标右键放最前）、`RT ← shoot_key`、`Menu ← menu + pause`，以及 `View`、`Headlights`、`Focus`、`Dpad*`、`Move*`
  - `Dive` 固定为 `V`、`SwitchShoulder` 固定为 `Z`，避免抢走虚拟 B 的 Ctrl 与虚拟 X 的 X
- `look_behind`、`quick_throw`、`map`、`horn`、`cancel` 等 Vodka 这版没有对应槽的项保持原值，仅列在注释里；例如当前 `QuickThrow = G` 不会被改掉。
- 启动时、打开 Vodka 页签时、启动 Vodka 前继续自动从 LarpCity 的 `controls.ini` 同步；写入前备份 `bindings.ini.bak`，生成内容若含非法行会回滚。
- LarpCity 的 `controls.ini` 未改动，仍是：`sprint = SPACE`、`jump = X, R`、`reload = CTRL`、`enter_vehicle = E, F`、`interact = P`、`cover = C`、`crouch = SHIFT`、`look_behind = H, G`、`dpad_down = DOWN`。

## 实测

- 启动器版本：1.34.29.0，Windows x64，.NET 8。
- 核心同步测试（临时目录）：Sprint=Space、A=Space, Enter、B=Ctrl、X=X, R、Y=E, F, P、LS=Shift、RB=C、RS=Mouse5、DpadDown=Down、DpadRight=Right、LT=Mouse2, Q、Menu=Esc, F11、Dive=V、SwitchShoulder=Z，全部通过。
- 真机验证：把 `E:\Vodka\bindings.ini` 的 `B = Ctrl` 临时改成 `B = Z`，启动 v1.34.29 后自动恢复为 `B = Ctrl`，其余键位保持上述映射，原有 `QuickThrow = G` 未被覆盖；旧文件已备份到 `bindings.ini.before-v13429`。

## 下载

- GTA6LeiMengLauncher-v1.34.29-win-x64-standalone-single.exe — 105,904,600 B（101.0 MB），自包含单文件
- GTA6LeiMengLauncher-v1.34.29-win-x64-standalone.zip — 104,437,148 B（99.6 MB），自带 .NET 的目录形态
- GTA6LeiMengLauncher-v1.34.29-win-x64-fx.zip — 40,126,070 B（38.3 MB），需 .NET 8 Desktop Runtime
- GTA6LeiMengLauncher-v1.34.29-SHA256SUMS.txt

~~~
466d86df98516bbf7316875c5ffb8fdf73d70f00cb30826879767ee9c1d8156f  GTA6LeiMengLauncher-v1.34.29-win-x64-fx.zip
4bcc13e44b3bb10dbd416cbbbf7d2cde77dfffec7704026dd640d4f7f3340b1c  GTA6LeiMengLauncher-v1.34.29-win-x64-standalone.zip
0a829e873ef93ac02c0138e886b2f7d70ce3b88a13b41d95b960a4d694412919  GTA6LeiMengLauncher-v1.34.29-win-x64-standalone-single.exe
~~~

## 从 v1.34.28 升级

直接替换启动器 exe（或整目录覆盖）即可；启动一次会自动把 Vodka 的 `bindings.ini` 按 LarpCity 的 `controls.ini` 重新同步。
