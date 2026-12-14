# v1.34.27 — LarpCity 键位修正、Vodka 只读同步、保存不覆盖

## 这一批修什么

1. **LarpCity 键位按 GTA6 手柄语义重新落位**
   - 空格 = 跳跃、Shift = 疾跑、Ctrl = 蹲下 / 潜行、R = 换弹、X = 近战、C = 找掩护、H = 显示投掷弧线、P = 切换人物、E = 互动 / 上下车。
   - 根因：larp 的 INI 项名指的是虚拟手柄按钮。interact 驱动 D-pad Right（角色切换是按住右 + RB），所以角色切换必须放在 interact 这个槽（P）；jump 是虚拟 X（近战 / 换弹），R 要放在这里；reload 是虚拟 B（蹲下 / 潜行），只留 Ctrl；sprint 是虚拟 A（跳跃），放空格；crouch 是虚拟 L3（疾跑），放 Shift；enter_vehicle 是虚拟 Y（互动 / 上下车），放 E, F；look_behind 是虚拟 RS（向后看 / 显示投掷弧线），H 放这里而不是 cover（RB）；cover 只留 C。
   - 启动迁移、LarpDefaults、控制方案默认值与界面「手柄按钮 · 当前层」列已一致；按键设置里 LarpCity 的角色切换显示在 DpadRight 行上并正确读取 interact 的 P。

2. **Vodka 键位按自身语义从 LarpCity 自动换算**
   - Vodka 的按钮语义和 larp 的 INI 项名不同：A=疾跑/确认、B=换弹/取消、X=跳跃/近战、Y=互动/上下车、LS=蹲下/潜行、RB=掩护、RS=向后看/投掷弧线、D-pad Right=切换人物。
   - VodkaKeys 按这套语义重写映射；QuickThrow 固定写 none（投掷弧线走 RS，不重复吃 H），Dive=V、SwitchShoulder=Z 保留。
   - Vodka 层在按键设置中改为**只读显示**（「由 larp controls.ini 自动换算」），保存不会误写 bindings.ini；要改键请切到 LarpCity 层，启动时自动同步。实测打开并点击保存前后 E:/Larp/controls.ini 与 E:/Vodka/bindings.ini 的 SHA-256 均不变。

3. **修复在 LarpCity 层点「保存」把未改项覆盖坏**
   - 之前 BuildLarpOverrides 会全量导出默认值，导致 enter_vehicle=E, F 变 F、headlights=J 变 CTRL、aim_key=Q 变 RMB、flight_throttle_down=Q 变 RMB。
   - 现在按键设置打开时记录基线，保存时只导出本窗口真正改过的动作；没有待写入的改动会提示「当前层 larp 没有待写入的键位改动」并直接返回。enter_vehicle 合并而不是覆盖。

4. **关于「近战 X 多出格斗擒抱」**
   - 徒步方案里 近战 现在只绑定 X（没有附带 R 或其他键）。larp 的 jump 是虚拟 X 槽，长按 X 的擒抱 / 情境动作是 GTA6 游戏原生的上下文行为，不在启动器键位层额外绑定。单独的「近战」控制方案页（挥拳 / 踢击 X、擒抱 C、格挡 J）是另一套可切换方案，不影响徒步方案的 X。

## 实测

- 启动器运行环境：Windows x64，.NET 8，E:/GTA6LeiMengLauncher/GTA6蕾萌启动器.exe（1.34.27.0）。
- 首次启动迁移后 E:/Larp/controls.ini：sprint=SPACE、crouch=SHIFT、jump=X, R、reload=CTRL、cover=C、look_behind=H, G、interact=P、enter_vehicle=E, F、dpad_down=DOWN。
- 同步后 E:/Vodka/bindings.ini：A=Shift, Enter、B=R, Backspace、X=Space, X、Y=E, F、LS=Ctrl、RB=C、RS=H, G、DpadRight=P, Right、Sprint=Shift、QuickThrow=none。
- LarpCity 层和 Vodka 层分别打开按键设置并点保存：界面显示正确，两个层文件 SHA-256 前后一致；控制文件原值备份为 .leimeng.bak。

## 下载

- GTA6LeiMengLauncher-v1.34.27-win-x64-standalone-single.exe — 105,900,460 B（101.0 MB），自包含单文件
- GTA6LeiMengLauncher-v1.34.27-win-x64-standalone.zip — 104,433,034 B（99.6 MB），自带 .NET 的目录形态
- GTA6LeiMengLauncher-v1.34.27-win-x64-fx.zip — 40,120,413 B（38.3 MB），需 .NET 8 Desktop Runtime
- GTA6LeiMengLauncher-v1.34.27-SHA256SUMS.txt

~~~
36869f21e84e63cec5d8fd9a1c920b99060c9ad1e2ac6174a02da21929fac449  GTA6LeiMengLauncher-v1.34.27-win-x64-fx.zip
d700d6d870a390370261d545d3a4ece3358026932d0a1cb2dfd3f98b8b10d0a9  GTA6LeiMengLauncher-v1.34.27-win-x64-standalone.zip
6447c42b273f8e24f23bd2b5d955453976ace8b5e6e58dee6250acb245831a50  GTA6LeiMengLauncher-v1.34.27-win-x64-standalone-single.exe
~~~

## 从 v1.34.26 升级

直接替换启动器 exe（或整目录覆盖）即可。首次启动会自动迁移 controls.ini 并同步 Vodka，旧文件保留 .bak / .leimeng.bak。
