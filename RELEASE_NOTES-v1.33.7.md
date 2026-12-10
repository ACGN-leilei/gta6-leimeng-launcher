# GTA6 蕾萌启动器 v1.33.7

这一版只动按键：载具加速、喇叭、上下车、互动四处的默认值与写回逻辑。

## 补丁 7：撬锁按住滚轮键 + 拖鼠标（左右摇杆都绑上）（2026-12-11 04:05）

玩家反馈：「撬锁按住滚轮键 + 拖鼠标无效」。

larp 里没有「撬锁」这个动作，它的对应机制叫 Puzzle drag（controls.example.ini 第 77-82 行原文）：按住一个键不放，移动鼠标驱动对应摇杆并在原地保持，松开回中心，按住期间镜头暂停 —— 用来做滑锁 / 拖动 / 转盘 / 转锁芯这类谜题。它配一个 stick_drag_range（从中心到满摇杆的鼠标计数，默认 400）。

这一版改三处：

| 项 | 之前 | 现在 | 为什么 |
|---|---|---|---|
| left_stick_drag | MOUSE3 | MOUSE3（不变） | 撬锁到底读左摇杆还是右摇杆，从配置和 exe 字符串都判断不出来 |
| right_stick_drag | 没写 | MOUSE5（鼠标侧键 1） | 两条路都铺好，按住滚轮键不动就换侧键 1 试 |
| stick_drag_range | 400（larp 默认） | 200 | 400 要拖很远才算满行程，轻拖一小段带不动锁芯，玩家看起来就是「没反应」 |

- Core/InputMap.cs：LarpDefaults 增加 right_stick_drag = MOUSE5（缺项才补，玩家自己改过的不覆盖）；ExportLarp 覆盖写 stick_drag_range = 200。
- 「编辑按键 → 保存」的提示串里加了玩法说明，避免再被当成坏了。
- 实证（F10 → 右方向键切到 Controls 页，2026-12-11 04:05）：

    Puzzle drag: left stick (hold)    Mouse3
    Puzzle drag: right stick (hold)   Mouse5
    Headlights (in vehicle)           J
    Aircraft: throttle up / climb     Shift

玩法：**按住**滚轮键别松，再慢慢拖鼠标；按住期间镜头不动是对的。左摇杆那条不灵，就按住侧键 1 用右摇杆。

## 补丁 6：切手雷改到鼠标侧键（投掷仍是 G）（2026-12-11 03:45）

larp 没有组合键宏 —— 一个物理键只能映射到一个虚拟手柄按钮（cover = C, G 这种逗号写法是「两个键发同一个按钮」，反过来不行）。
所以「按 G 直接切出手雷再投出去」不在它的能力范围内，投掷前必须在武器轮里选一次投掷物（Xbox 手柄也一样）。
这一版把「选一次」这一步做顺手：

| 之前 | 现在 |
|---|---|
| 按 TAB 打开武器轮 → 动鼠标选投掷物 → 松开 → 按 G 扔 | 按住鼠标侧键拨到投掷物 → 松手即装备 → 按 G 扔（装好后可连扔） |

- weapon_wheel：TAB → MOUSE4（鼠标侧键）；LarpDefaults 与 ExportLarp 同步，老的 weapon_wheel = TAB 会被一次性迁到 MOUSE4，玩家自己改过的值不动。
- 投掷仍是 cover = G, C（虚拟 RB，与找掩护共用同一条按钮）；melee（虚拟 X）是「丢弃」，不挂任何键。
- 「编辑按键 → 保存」的提示里写清了这条限制，避免玩家以为 G 坏了。

## 关于「投掷到路人后游戏闪退」

不是启动器崩的，是游戏代码自己崩的：
- E:/Larp/data/7952987A/temp/00000000-0000-0000-0000-000000000000.dmp（32,823,624 B）
- ExceptionCode = 0xC0000005（ACCESS_VIOLATION），参数 0x0 / 0x18（读空指针 +0x18），异常地址落在 E:/Larp/cache/images/larp-image-b99f876b74d4a77f.dll +0x3de6d94，即游戏自身的 larp 重编译镜像。
- 崩溃前 19:33:51 / 19:33:54 有两条 larp_gpu::queue WARN（present 时 fence 未到），19:33:57 有一条 descriptor WARN（unordered buffer view 被拒绝）。
- 现场未出现显卡 TDR（无 nvlddmkm 153、无 device removed）；那 32.8 MB 的 minidump 可以直接发给 larp 上游。
- 缓解：别对着人群扔爆炸物、扔前存个档；显存只有 8 GB，1080p + 粒子品质降档更稳。

## 补丁 5：投掷 = G 键（侧键与 X 其实是「丢弃」）（2026-12-11 03:30）

玩家实测：鼠标侧键与 X 在游戏里触发的是**丢弃**，不是投掷。补丁 4 把投掷挂在 `melee`（虚拟 X）上是错的，这一版改掉。

- **投掷 -> G**，写进 `cover` 项（虚拟 **RB**）。手柄上装备手雷时 RB 就是投掷，larp 里它叫 Cover / Car fire。
- 找掩护（C）与投掷（G）共用同一颗虚拟按钮，写进 ini 时合并成 `cover = C, G` —— 两个键都能用；代价是装备着投掷物时按 C 也会扔出去（游戏里本来就是同一颗 RB，larp 层分不开）。
- **侧键不再参与投掷**：`melee` 那行已从 controls.ini 移除，侧键恢复空闲；丢东西仍按 X（`jump` 项 = 虚拟 X）。
- 徒步方案左列「投掷」的默认键从「鼠标侧键 1」改成 **G**。

实测（点一次「保存」后，E:\Larp\controls.ini）：

```
cover = G, C          # RB：装备手雷时是投掷(G)，空手/持枪是找掩护(C)
left_stick_drag = MOUSE3
stick_drag_range = 400
flight_fire = LMB
```

## 补丁 4：撬锁 = 滚轮键、投掷 = 侧键、飞行开火 = 左键（2026-12-11 03:00）

larp 里没有独立的「撬锁」「投掷」项，能借的只有两套机制，本版把它们接进启动器：

- **撬锁 → `left_stick_drag = MOUSE3`**（滚轮按下）。larp 的谜题拖拽是「按住一个键 + 移动鼠标驱动左摇杆」，转锁芯 / 转盘都走这条；`stick_drag_range = 400` 是它的位移系数。
- ~~投掷 → `melee = MOUSE4`~~（**已作废，见补丁 5**：侧键与 X 在游戏里是「丢弃」不是投掷，现改为 `cover = G`）。
- **飞行载具开火 → `flight_fire = LMB`**。`flight_*` 只在小飞机 / 直升机驾驶座生效：绑上以后左键在天上只开火，落地仍是 `shoot_key = LMB`（开火 + 载具油门）。

启动器这边：徒步方案左列新增「撬锁」「投掷」两行（左列因此 11 行，行高压到 28，免得多出来的一行被下面的编辑卡盖住）；飞行载具页的「开枪」默认键从 E 改成鼠标左键；键名转换新增 `MOUSE3 / MOUSE4 / MOUSE5`（原来中键写的是 MMB，larp 不认）。

游戏内核对：F10 → Controls，往下翻到 `Horn (in vehicle)` 附近的几行，应看到 `left_stick_drag = Mouse3`、`melee = Mouse4`、`flight_fire = Mouse1`。

## 补丁 3：飞行载具的油门改成 Shift（2026-12-11 02:25）

玩家反馈：飞行载具的加速还是 Z，和地面/载具上的 Shift 不统一。larp 的 `controls.ini` 本来就有**独立的飞行油门项**（`flight_throttle_up` / `flight_throttle_down`），只是启动器从来没写过它。

- 「编辑按键」→「飞行载具」→「加速」的默认键从 **Z 改成 Shift**（「减速」保持原来的键，单独可改）。
- 点「保存」时会真的写出 `flight_throttle_up = SHIFT` 与 `flight_throttle_down = ...`（以前这两行不写，还会被导出时的清理逻辑删掉）。
- 飞行油门是独立项，跟 `shoot_key`（RT 射击/油门）、`crouch`（LS 侧倾）互不影响 —— 飞机里 Shift 只加推力，不会顺手开火。
- 界面保存提示同步改成「飞行油门是独立项 flight_throttle_up / flight_throttle_down」。

实测（`E:\Larp\controls.ini`，点一次「保存」后）：

```
sprint = SPACE        # 空格 = 跳跃那项对应的虚拟 A
jump = X
crouch = SHIFT        # 地面疾跑 / 载具侧倾
shoot_key = LMB       # 射击 / 油门
flight_throttle_up = SHIFT
flight_throttle_down = Q
```
## 补丁 2：Shift 不再一键多动作（2026-12-11 02:00）

上一版把加速写成 `shoot_key = SHIFT, LMB`，而 Shift 同时还是 `crouch`（疾跑 / 侧倾）——
一按 Shift 会同时发出 LS 与 RT 两个虚拟按钮，游戏里就成了「快速攻击」和「投掷」一起触发。

- Shift 现在只挂在 `crouch` 一项上：徒步是疾跑，载具里是侧倾。
- `shoot_key = LMB`：开火与油门都在鼠标左键（载具里 RT 就是 gas）。
- 新增 `lmb_melee = 1`：空手时鼠标左键也出拳（虚拟 X = 快速攻击）；有枪时仍是 RT 开火。
- 撬锁 / 投掷在 larp 里没有独立项，跟着游戏自己的交互提示与 RB 槽走，larp 层改不了。

包（同名，内容更新）：

| 包 | 大小 | SHA-256 |
|---|---|---|
| `GTA6LeiMengLauncher-v1.33.7-win-x64-fx.zip` | 22,956,371 B | `5a99bb2561218bb8663623cd1fc61144ca441c0d4fd5e62326f4b63d17f57f40` |
| `GTA6LeiMengLauncher-v1.33.7-win-x64-standalone.zip` | 86,837,160 B | `d174b0cecf45535784d757881a2590f6defb4063cbc420a0c54e478a6c53ce77` |

## 这一版修了什么

| 你遇到的情况 | 现在 |
|---|---|
| 编辑按键里「加速」是鼠标左键 | 载具加速 = **鼠标左键**（RT 本来就是油门）；Shift 只做疾跑 / 侧倾 |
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
| GTA6LeiMengLauncher-v1.33.7-win-x64-standalone.zip | 82.8 MB | d174b0cecf45535784d757881a2590f6defb4063cbc420a0c54e478a6c53ce77 |
| GTA6LeiMengLauncher-v1.33.7-win-x64-fx.zip | 21.9 MB | 5a99bb2561218bb8663623cd1fc61144ca441c0d4fd5e62326f4b63d17f57f40 |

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
# v1.33.7 第二版（追加）：换角色改 P、Shift 也加油门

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
| \`GTA6LeiMengLauncher-v1.33.7-win-x64-standalone.zip\` | 86,837,160 B（82.8 MB） | \`d174b0cecf45535784d757881a2590f6defb4063cbc420a0c54e478a6c53ce77\` |
| \`GTA6LeiMengLauncher-v1.33.7-win-x64-fx.zip\` | 22,956,371 B（21.9 MB） | \`5a99bb2561218bb8663623cd1fc61144ca441c0d4fd5e62326f4b63d17f57f40\` |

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
