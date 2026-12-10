# v1.33.8 —— 一个键只做一件事（修「按键被绑了多个功能」）

> 这一版没有新功能，只修键位：玩家在「编辑按键」里调过的配置被历史版本弄乱，同一个键挂着两三个动作 —— Shift 同时是快速射击 / 跳跃 / 对话选择，空格是潜行，E 是掩护，W 同时疾跑与掩护。
> 现在全部改成一个键一个动作，并且**直接把结果写进 larp 的 controls.ini**，装好就能进游戏玩，不用再自己点。

## 为什么会乱

启动器的按键界面显示的是本机 \`input.schemes.json\`（动作级键位），而游戏真正读的是 \`%larp目录%\controls.ini\`（语义项级）。
玩家的那份 json 在多个版本之间被改花过：奔跑 = F、跳跃/攀爬 = LShift、蹲下 = Space、互动 = F、近战 = F、找掩护 = E、瞄准 = Q，载具里大灯 = Space、手刹 = LShift。
于是 Shift / 空格 / E / F 各自压了两个以上动作。以前只改程序的默认值，对已经存在的玩家配置没有任何作用。

## 以前 → 现在

| 动作 | 以前（乱） | 现在 |
|---|---|---|
| 疾跑 | F / Shift 混着用 | **Shift** |
| 跳跃 | Shift | **空格** |
| 潜行 | 空格 | **Ctrl** |
| 掩护 | E | **C** |
| 互动（含对话选择） | F | **E** |
| 近战 | F | **X** |
| 射击 | 鼠标左键 | **鼠标左键**（不变） |
| 瞄准 | Q | **鼠标右键** |
| 载具加速 | 鼠标左键 | **Shift**（鼠标左键同时仍是油门/开枪） |
| 载具手刹 | Shift | **空格** |
| 载具喇叭 | — | **B** |
| 载具大灯 | 空格 | **J** |
| 上下车 / 劫车 | E | **F** |

larp 内部对应（写进 controls.ini 的原始行）：
\`\`\`
profile = custom      keyboard_driving = 1
sprint = SPACE        jump = X        reload = CTRL    crouch = SHIFT
interact = E          cover = C       enter_vehicle = F
aim_key = RMB         shoot_key = SHIFT, LMB
horn = B              headlights = J
\`\`\`

## 下载

| 文件 | 大小 | SHA-256 |
|---|---|---|
| \`GTA6LeiMengLauncher-v1.33.8-win-x64-standalone.zip\` | 86,834,198 B（82.8 MB） | \`7f27c9a1d9f92447980b994b8d34ed2bfa126be3851712d5b68b4af25fb405f8\` |
| \`GTA6LeiMengLauncher-v1.33.8-win-x64-fx.zip\` | 22,953,392 B（21.9 MB） | \`14a610ef44c1660228220e13dfa6ea4ed10725efb9b7e04a05002f5ce5d4efdb\` |

standalone 自带 .NET 运行时，解压双击即用；fx 需要先装 .NET 8 Desktop Runtime。

## 升级注意

- 直接覆盖 exe 即可，配置与存档不动。
- **已经用「编辑按键」改过配置的，请进游戏前重开一次启动器**：这一版会把那份 json 归一化，并在你点「保存」时写出新的 controls.ini；如果你自己又改过别的键，以你改的为准（一个键一个动作的规则不变）。
- 已经装好 larp 的机器，装上这一版后点「保存」一次（或直接用发布包里的行为），`E:\Larp\controls.ini` 就会是新键位；想回退就把同目录的 `controls.ini.leimeng.bak` 或 `controls.ini.before-v1338` 复制回去。

## 已知限制（larp 本身决定，改键改不掉）

1. 载具里的 Shift 还兼任「左摇杆侧倾」（Crouch / Horn 项），这是 larp 的虚拟按钮表固定的；手刹是虚拟 A，所以空格在车里是手刹。
2. RT 同一颗按钮既是开枪又是油门 —— 加速键和开枪键必须一起写进 `shoot_key`，否则开枪会丢，本版已经写成 `SHIFT, LMB`。
3. 对话里选择选项用的也是互动键（D-pad Right），所以 E 在对话中会同时是「互动」与「确认」。
4. 换角色是虚拟 D-pad Down（↓ 键），跟 E 无关 —— 以前 E 的冲突来自上下车，现已改成 F。
