# GTA6 蕾萌启动器 v1.34.15（含 v1.33.8 起的全部批次）

> 这一版把 12 月 12 日这轮的十条反馈一次做完：VODKA 改名 vodka 并升为默认层、性能评估按已装兼容层综合并给 1080p / 2K / 4K 三档、找不到游戏目录能手动选、每层都能改安装位置、删掉「键位同步」、vodka 页接上它自己启动器的常用功能，并把 vodka 的官方包装进 exe、给它装上 Kerosene 与 Menyoo。

## 十条反馈逐条对照

| 你的反馈 | 现在的行为 |
| --- | --- |
| ① 今天改过的版本统一改成 v1.33.8 | 程序版本 1.33.8 / 1.33.8.0；界面左下、右下、关于页、状态栏都显示 v1.33.8 |
| ② VODKA 改成 vodka | 全程序 105 处文本统一小写（层名、日志标签、页签、下拉项）；类名等内部标识没动 |
| ③ 左下角游戏目录那一块往上移、空区域居中，别压版本号 | 侧栏底部那块改成按层数自适应高度，块底固定留 30 px 给版本号；5 层也压不到 |
| ④ 启动方式默认 vodka 且排第一；兼容层已装一行也按这个顺序，超出界面要处理 | 启动方式默认 vodka（老配置里存着 larp 的会一次性迁过来），下拉 vodka 第一；「5/5 已装」那行按同样顺序把五个层名全部列出（自动折成两行，不再截断成「等 N 层」） |
| ⑤ 性能评估按 5 个兼容层综合打分取高，增加 1080p / 2K / 4K 的最高帧、平均帧、low 帧 | 分数按已装层乘系数后取最高（vodka x1.08、foxhound x1.04、darner x1.02、larp x1.00、revictory x0.90），右侧卡多出三行：1080p 最高 77 / 平均 59 / low 41、2K 一行、4K 一行 |
| ⑥ 删掉「键位同步」按钮和功能 | 启动页「编辑按键」右边的「键位同步」整块删了（键位仍由「编辑按键 → 保存」写回 larp 的 controls.ini） |
| ⑦ 自动找不到游戏目录时要能手动选；兼容层安装要能选安装位置 | 启动页按钮行只剩「启动游戏 / 重新识别目录 / 全屏 / 开场」；点「重新识别目录」时先自动扫，扫不到才弹目录选择框，选完校验（选错会提示再往里选一层）；开源兼容层页的「安装位置」排在「还原上个版本」下面，五个内置层都能改目录（自定义层提示改不了） |
| ⑧ 各页排序统一 | 开源兼容层页签、存档管理器「当前显示层」、内置修改器与联机工具的层开关、关于页的兼容层清单，全部改成 vodka → larp → Darner → Foxhound → ReVIctory |
| ⑨ vodka 现在是「本地构建」，要能立即更新、内置进启动器，界面同步它自己启动器的常用功能 | 版本号改读 vodka-launcher.exe（显示 v0.5.5，并提示发现 v0.6.0）；vodka 的官方包 16.4 MB 已嵌进 exe，联网失败就用内置包装；vodka 页新增「PC 设置 / 运行时 / 启动器设置」三个按钮，并把 RTXMFG-Universal.status.json 的校验结果（注入钩子、NVIDIA 兼容、桥接、Streamline 版本）直接显示出来 |
| ⑩ 给 vodka 装 Kerosene 和 Menyoo | 已装好：E:\Vodka\mods\Kerosene.asi（2,716,672 B）+ ViceHook.dll + mods\Kerosene\；E:\Vodka\dxgi.dll（7,424,512 B）+ menyooStuff\，Menyoo 开关键改成 F8 |

## 第二批界面反馈（同一版本 1.33.8 · 用户 m33056）

| 你的反馈 | 现在的行为 |
| --- | --- |
| ① 按页面按钮排版调窗口比例 | 窗口 1240x800（最小 1100x720），贴屏幕左上；按钮行「启动游戏 / 重新识别目录 / 全屏 / 开场」四个都在，右侧卡 320 固定，海报区不再挤压 |
| ② 删「手动选择」；自动识别失败时点「重新识别目录」再转手动 | 「手动选择」按钮已删；点「重新识别目录」先自动扫，扫不到才弹目录选择框，选中的目录会校验（不像游戏目录会提示「请再往里选一层」） |
| ③ 性能评估条简化，只留达标情况和 1080p 最高 / 平均 / low | 启动页那条只剩「性能评估 达标」+「1080p 最高 77 / 平均 59 / low 41」；右侧卡里的三档和画质建议完整保留 |
| ④ 已装层名显示全，分行也行 | 「5/5 已装」下面五个层名全部列出，按可用宽度自动折行（Vodka · Larp · Darner · / Foxhound · ReVIctory），不再出现「等 N 层」 |
| ⑤ 模组数量删除 | 右卡只剩「存档数量 6 个」，模组数量那格整个去掉 |
| ⑥ 安装位置按钮移到还原上个版本下面 | 兼容层页的「安装位置」紧挨在「还原上个版本」左边（同一行，一层一行；后来按第三批第 2 条改成一排五个紧凑按钮，见下表） |
| ⑥ vodka / larp 改名 Vodka / Larp | 层名、页签、启动方式下拉、侧栏层列表、关于页清单全部首字母大写；内部 mode 键（cfg.BootChoice、目录判断、进程名）保持小写不动 |
| ⑦ Vodka 页删开关与多余按钮 | 中间那个悬空开关、PC 设置、运行时、启动器设置、同步按键、打开 bindings.ini 全部删掉；只留「启动 Vodka / 启动器窗口 / 保存参数 / 程序目录 / 数据目录」；键位同步改成打开页面时自动做（日志里留一行） |
| ⑧ 关于页兼容层 5 个显示不全 | 改成两列网格（3 行 x 2 列），5 个层全部可见，最后一个不会再被底部卡片截掉 |
| ⑨(a) 关于页 vodka 版本号与兼容层页对不上 | 关于页原来读 vodka.exe 的 FileVersion（0.1.0），现在改读 vodka-launcher.exe，两处都显示 v0.5.5 |
| ⑨ 版本号后面加安装目录 | 每层第二行「版本号 + 仓库名」，第三行是安装目录（Vodka E:\Vodka、Larp E:\Larp\bin、Darner E:\Darner、Foxhound E:\Foxhound、ReVIctory E:\ReVIctory\target\release），过长自动截断 |
## 第三批界面反馈（同一版本 1.33.8 · 用户 m33409）

| 你的反馈 | 现在的行为 |
| --- | --- |
| ① 窗口再大点，导航页性能评估条太靠上 | 窗口 1240x800 → **1320x900**（最小 1160x780）；启动页硬件卡高度 190 → 228，性能评估条落到「硬盘」那一行下面，不再压在硬件行上 |
| ② 兼容层页每层的安装位置按钮移到「还原上个版本」左边 | 那一行从右往左排：**安装位置｜还原上个版本｜历史版本｜检查更新｜更新状态**；五个按钮改成无图标紧凑样式（内边距 16），整排约 540 px，不再压住左边的层名与「当前 v…」 |
| ③ 模组管理器里「修改器」「联机工具」的检查更新左边加安装位置 | 两张卡都新增「安装位置」，可选 Kerosene / Menyoo 的包目录，写进 launcher.config.json 的 ToolHomes（下载、解压、备份、版本号全部跟着走） |
| ④ 关于启动器兼容层下面加「内置修改器」，Darner / Kerosene / Menyoo 各显示版本、目录、状态 | 新增「内置修改器」两列网格三格：Darner 修改器（内置 v1.33.8 · 雷萌桥 + 作弊菜单 · 待启用/已注入）、Kerosene 修改器（v0.10.1-alpha · E:\Kerosene · 已装 5/5 层）、Menyoo 联机修改器（v3.5.0 · E:\Menyoo-DX12 · 已装 5/5 层） |
| ⑤ 今天改动的版本统一 1.33.8 | 版本仍 1.33.8 / 1.33.8.0，没有升号 |


## 第五批：按键同步修复（同一版本 1.33.8 · 用户 m33870）

反馈：在启动器里按 larp 的按键设置同步到 Vodka，进游戏完全没有效果。

**真因**：同步时在 bindings.ini 末尾追加的说明块用了分号注释，而 vodka 的解析器只认 #，遇到 ; 直接整份文件作废：

```
WARN larp_hle::modules::gameinput::mnk: mouse and keyboard: off, bindings.ini failed to parse: line 49
```

于是鼠标键盘映射**整体关闭** —— 不是某个键不对，是全部没用。这个问题从 v1.33.12 第一次接入 vodka 就存在，之前只验证了「文件写进去了」，没验证「vodka 读得动」。

| 反馈 | 处理 |
| --- | --- |
| 按键同步进 Vodka 没效果 | 注释符 ; 改成 #（vodka 只认 #），且改纯 ASCII，不再写中文进这个文件 |
| 方向键 / 换角色没同步 | 映射表补 DpadUp / DpadDown / DpadLeft / DpadRight，19 槽 → 23 槽（换角色的 P 现在也在 vodka 里） |
| 以后别再写坏 | 写入后自检：任何非注释行不含 = 就回滚 .bak 并报错，坏文件不上线 |

实测（真机，点「启动游戏」）：

```
INFO larp_hle::modules::gameinput::mnk: mouse and keyboard: on, as bindings.ini binds them file=E:\Vodka\bindings.ini buttons=17 sensitivity=0.135 sprint=TapA
```

游戏正常进到「选择账户」界面，F / Enter 提示可用。进游戏后按 F10 → Controls 可以直接核对每一项。

## 第六批：全屏 / 修改器热键 / 输入法（同一版本 1.33.8 · 用户 m33953）

| 你的反馈 | 现在的行为 |
| --- | --- |
| ① 选了全屏，Vodka 启动游戏不全屏（以前可以） | 启动器的全屏是每 1.5 秒扫一次进程再套全屏，而进程白名单里只有 victory / scarlett / darner / larp，**没有 vodka**（Vodka 层的窗口进程就是 vodka.exe）→ 永远套不上。加上 vodka（排除 vodka-launcher.exe）之后实测日志出现「已切成无边框全屏 2560x1600」，画面铺满整屏、没有标题栏 |
| ② 模组管理器里 Kerosene 在游戏内按 F5 没反应 | Kerosene 的自动选键会避开模拟器自己的键：Vodka 上 F5-F10 全被占（F5 是徒步/驾车模式、F6 光标锁、F8 自动回正），菜单键落在 **F4**。启动器原来把 Hotkey 写死成 F5，现在改成 F4，并给 E:\Vodka\mods\Kerosene\settings.ini 显式写 menu_key=F4。实测进游戏后按 F4 弹出 Kerosene 主菜单（中文，1/18） |
| ③ 启动游戏后自动切英文输入法 | ImeGuard 之前只认 game_scarlett_master / victory / darner 三个进程名，Vodka 层从未被处理；而且只摘掉输入法上下文，中文输入法会被重新挂上。现在进程名单加上 larp / vodka，摘除后再向游戏窗口发 WM_INPUTLANGCHANGEREQUEST 切到 00000409（英文）。实测日志「已关闭 vodka.exe 的中文输入法、并切到英文（窗口 1050474）」 |
| ④ 版本统一 v1.33.8 | 版本仍是 1.33.8 / 1.33.8.0 |

注意：F4 要在**进了游戏世界之后**才响应，标题/选账户界面按不出来（那时 Kerosene 的脚本还没跑）。

## 第七批：Vodka 按键槽位修正（同一版本 1.33.8 · 用户 m34086）

你说的：Vodka 层里空格原地不跳、按空格反而在跑，原地跳要按 X，Ctrl 按了不蹲。

两处都出在 bindings.ini 的槽位换算上：

1. **larp 的项名不是动作名，是它自定义的虚拟手柄按钮**（F10 → Controls 面板里写着：Sprint(A) / Jump(X) / Reload+Cancel(B) / Crouch+Horn(LS)）。旧的换算表按「同名对同名」搬，于是

   - A 槽拿到 jump（近战键 X）→ 按 X 才跳；
   - B 槽拿到 cancel（Backspace）→ 蹲下键根本没进 B；
   - X 槽拿到 reload（Ctrl）→ 按 Ctrl 只到近战槽，蹲下无效；
   - Sprint 槽拿到 sprint（空格）→ 空格只走 Vodka 自己的冲刺切换，不跳。

   现在改成 A ← sprint + confirm、B ← reload、X ← jump；LS ← crouch（Shift 奔跑）本来是对的，没动。

2. **Vodka 自带的 native 动作槽会抢同一个键。** bindings.ini 里 Dive = Ctrl、SwitchShoulder = X 是 Vodka 的内建动作，键被它们占着，虚拟按钮槽就收不到那一下 —— 只改上面那层时，实测按 Ctrl 仍然不蹲。现在生成时会把这几个动作槽挪到空键：Dive = V、SwitchShoulder = Z。

实测（Vodka 层，真机进世界）：

| 按键 | bindings.ini 现在写成 | 实测 |
| --- | --- | --- |
| 空格 | A = Space, Enter | 起跳 |
| Ctrl | B = Ctrl | 蹲下（截图 shots/v1347_n1.png） |
| X | X = X | 近战 |
| Shift | LS = Shift | 奔跑 |
| V / Z | Dive = V、SwitchShoulder = Z | Vodka 原本的下潜 / 换肩挪到这里，不再和上面三个键打架 |

larp 的 controls.ini 不用动：sprint = SPACE（跳跃）、reload = CTRL（蹲下）、jump = X（近战）、crouch = SHIFT（奔跑）本来就是对的，问题只在往 Vodka 换算的那一步。

## 第八批：Vodka 跳过开场动画（同一版本 1.33.8 · 用户 m34287）

用户反馈：在 Vodka 自己的启动器里勾了「跳过开场动画」，从蕾萌启动器启动游戏照样播开场。

**原因**：蕾萌启动器启动 Vodka 走的是命令行 vodka.exe run ...，不读 vodka 启动器界面的设置；而跳过开场是「给游戏」的参数 -skipToIIS，必须放在 -- 之后传给标题进程。之前只拼了 --execute --console series-s，所以勾了也没用。larp 层一直是这么传的（bin/launch.ps1 第 100-101 行），Vodka 层漏了。

正确命令行：

    vodka.exe run "<游戏目录>\game_scarlett_master.exe" --execute --console series-s -- -skipToIIS

**改动**：

- LauncherActions.VodkaArgs 在「保留开场动画」关掉时追加 -- -skipToIIS（与 larp 层共用同一个开关 LarpIntro，两层一致）。
- Vodka 页新增「开场：跳过 / 开场：保留」按钮（点一下切换并写回配置），参数预览串同步显示实际会跑的命令。
- 中文 / 英文词典补齐这三条新文案。

**实测**：点「启动游戏」后抓到 vodka 进程的命令行是

    "E:\Vodkaodka.exe" run "E:\GTA6.Xbox.v1.0.2.1-CYBERLEEK\game_scarlett_master.exe" --execute --console series-s -- -skipToIIS

游戏正常进到「选择账户」界面，play.log 继续写帧记录 —— 参数被接受、启动没被破坏。Vodka 页截图里预览串与「开场：跳过」按钮与之一致。

## 第九批：Vodka 层内置修改器（Kerosene）的菜单键是 F4（同一版本 1.33.8 · 用户 m34400）

你说的：从 Vodka 进游戏，内置修改器按 F5 怎么按都不出来。

插件本身是好的，问题在键号：

- mods\ViceHook.log 记着 plugin Kerosene.asi loaded、overlay: ready —— 加载成功；
- Kerosene 的 menu_key 如果是 auto，它会**避开模拟器自己占用的键**。Vodka 占着 F5-F10（F5 徒步模式、F6 光标锁、F8 自动回正），所以自动落点是 **F4**；
- 界面上却一直写着 F5（从 larp 沿用的文案），于是按 F5 永远没反应。

这次做了三处：

1. **启动前自愈**：每次从启动器启动 Vodka，先看 mods\Kerosene\settings.ini 的 menu_key，是 auto 或空就落成 F4 并写一行日志（重装或更新 Kerosene 会把 ini 覆盖回 auto，所以每次启动都校一遍）。
2. **文案按层写清楚**：内置修改器页副标题改成「内置菜单按层热键（larp F5 · vodka F4 · Darner F6）」，Vodka 那行直接写「原生启动后按 F4」。
3. **实测**（Vodka 层真机进世界，2026-12-12 13:15）：

   | 操作 | 结果 |
   | --- | --- |
   | 按 F4 | Kerosene 主菜单出来（菜单底部也印着「F4: 关闭」）· shots/v1349_f4.png |
   | 再按 F4 | 菜单关闭（无残留暂停） |
   | 按 F5 | 没有任何菜单（F5 是 Vodka 自己的徒步模式键）· shots/v1349_f5.png |

各层 Kerosene 菜单键：

| 层 | 菜单键 | 说明 |
| --- | --- | --- |
| Vodka | **F4** | F5-F10 被模拟器占用，auto 会落到 F4 |
| Larp | F5 | larp 占 F6/F7/F9/F10，auto 落到 F5 |
| Darner | F6 | 注入式 |
| Foxhound | F7 | 注入式 |
| ReVIctory | F7 | 注入式 |

想把 Vodka 的菜单键换回 F5 也可以：手改 mods\Kerosene\settings.ini 的 menu_key=F5，但那会顶掉 Vodka 的徒步模式切换键，不推荐。

## 第十批：内置菜单热键 larp F5 改成 F3（同一版本 1.33.8 · 用户 m34480）

你说的：内置菜单的按层热键从 F5 改成 F3，Kerosene 的 F4 不变。

原因很简单：larp 层一直用 F5，可 larp 自己的雷萌桥菜单也吃 F5，两个菜单撞在同一个键上，按下去先弹谁看运气。

这次做了三处：

1. larp 层的 Kerosene 菜单键默认值 F5 → **F3**（Targets 里 larp 的 Hotkey；Darner 仍是 F6、Foxhound / ReVIctory 仍是 F7）。
2. 启动前自愈扩到 larp：每次从启动器启动 Larp，看 mods\Kerosene\settings.ini 的 menu_key，是 auto 或空就落成 F3 并写日志（和 Vodka 的 F4 同一套逻辑，共用一个 EnsureMenuKey）。
3. 文案跟着改：内置修改器页副标题现在是「内置菜单按层热键（larp F3 · vodka F4 · Darner F6）」。

实测（2026-12-12 13:33-13:42）：

| 验证项 | 结果 |
| --- | --- |
| larp 层启动后 settings.ini | 原来是 auto，启动器把它落成 **menu_key=F3** |
| F3 这个键值 Kerosene 认不认 | 认 —— 把 Vodka 层的 menu_key 临时改成 F3，进世界按 F3 照样弹出 Kerosene 主菜单（shots/v1350g_f3.png），测完已改回 F4 |
| 各层最终热键 | larp **F3** · Vodka **F4** · Darner F6 · Foxhound F7 · ReVIctory F7 |

顺带修了一个真 bug：启动器 v1.33.8 把默认启动方式改成 vodka 时，那段一次性迁移写成了「每次启动若 BootChoice 是 larp 就改回 vodka」，于是玩家在「启动方式」里手动选 Larp 会被下次启动悄悄重置。现在加了 BootVodkaMigrated 标记，只迁一次，之后你选哪层就记住哪层。

## 第十一批：菜单键按层分配（同一版本 1.33.8 · 用户 m34670）

反馈：larp 层的 Kerosene 菜单键改回 F5、larp 层的雷萌桥菜单改成 F4、Vodka 层的 Kerosene 菜单键改成 F3、Vodka 层的雷萌桥菜单改成 F4。

| 层 | 雷萌桥菜单（宿主） | Kerosene 菜单 |
|---|---|---|
| Larp | **F4** | **F5** |
| Vodka | **F4** | **F3** |
| Darner | F5（不变） | F6（不变） |

真因与改法：

- 雷萌桥的呼出键原来写死在宿主 dll 里（third_party/gta6-mod-sdk/src/menu.cpp 的 key_pressed(VK_F5)，界面提示与角标也写死 F5），没有任何配置项，所以「按层换键」根本做不到。
- 现在 menu.cpp 读环境变量 LEIMENG_MENU_KEY（F1-F12，缺省仍是 F5），提示行与角标跟着变量走；启动器在「启动 larp」「启动 vodka」时把它设成 F4。Darner 层不设，保持 F5。重编的 gta6-mod-sdk.dll（670,720 B，sha256 0cf943175555135e3be6fc0df0f4d5e5399610d7a03227d0a7955d6293c685de）已随 exe 内嵌，并部署到 plugins/mod-sdk。
- Kerosene 侧：larp 从 F3 改回 F5（本来就是 auto 的落点），Vodka 从 F4 改成 F3。EnsureMenuKey 增加「纠正上一版写进去的旧值」：上一版自动写入的 F3 / F4 会被改成新值，玩家自己手改的键仍然尊重。
- 内置修改器页文案按层更新：雷萌桥 larp / vodka F4、Darner F5；Kerosene larp F5、vodka F3。
- 实测：E:/Vodka/mods/Kerosene/settings.ini 的 menu_key 由上一版的 F4 自动纠正为 F3（启动日志「[vodka] Kerosene（Vodka 层）的菜单键原来是 F4，已落成 F3」）；重编 dll 内含 LEIMENG_MENU_KEY 字样，宿主随游戏加载（ViceHook.log 有 script registered）。

## 第十二批：雷萌桥菜单按 F4 真能用（同一版本 1.33.8 · 用户 m34848）

反馈：Vodka 的蕾萌桥菜单按 F4 没反应，Larp 的蕾萌桥菜单按 F4 也没反应。

两个真因：

1. **这两层从来没装过宿主。** E:/Larp/mods 与 E:/Vodka/mods 里只有 Kerosene 与 ViceHook.dll，没有 gta6-mod-sdk.dll —— 没有宿主就没有雷萌桥菜单，按什么键都不会有反应。更糟的是启动器原来在 LarpTrainer 为 false（本机配置就是 false）时会调 RemoveFromLarp 把宿主删掉，所以手动拷进去的也会消失。
2. **Vodka 层不能挂原生 overlay。** 宿主默认 hook D3D12/DXGI，Vodka 层一加载就设备移除闪退，crashes.log 原文：host GPU failure: a host command list did not reset (0x887A0005); device removed: 0x887A002B。

改法：

- 启动 larp / vodka 时**总是**幂等部署宿主（宿主 + gta6-mod-sdk\ 子目录里的雷萌桥），不再因为某个开关是 false 就删。
- Vodka 层写 external-window.txt 让宿主走**外部窗口模式**：不 hook D3D12，菜单画在自己的小窗里（不进游戏画面，但绝不会闪退）；Larp 层保持原生 overlay，菜单直接画在游戏画面上。
- 两层的呼出键都是 **F4**（宿主读启动器下发的 LEIMENG_MENU_KEY=F4）。

实测（截图在仓库外 shots\）：

| 层 | 模式 | 结果 |
|---|---|---|
| Larp | 原生 overlay | 进世界后按 F4，游戏画面右侧弹出「作弊菜单 01·同步状态 … 17·天气切换」，37 fps 正常 |
| Vodka | 外部窗口 | 进世界后按 F4，独立的 gta6-mod-sdk 小窗弹出同一份菜单，游戏停在 60 fps 不崩 |

## 第十三批：菜单键按层再分配（同一版本 1.33.8 · 用户 m35032）

反馈：Vodka 和 Larp 的蕾萌桥菜单都改成 F3，Vodka 的 Kerosene 菜单改成 F4，版本仍 1.33.8。

| 你的要求 | 现在的键 |
| --- | --- |
| Vodka / Larp 的雷萌桥菜单改 F3 | 启动 larp 与 vodka 时都下发 LEIMENG_MENU_KEY=F3，宿主直接按 F3 响应（上一版是 F4） |
| Vodka 的 Kerosene 改 F4 | E:\Vodka\mods\Kerosene\settings.ini 的 menu_key 落到 F4；启动器把上一版自己写进去的 F3 也视为旧值纠正，你手动改成别的键则不动 |
| Larp 的 Kerosene | 仍 F5（与本次要求一致，没动） |
| 版本 | 仍 1.33.8 / 1.33.8.0，没升号 |

现在的按键格局：

| 层 | 雷萌桥菜单 | Kerosene 菜单 |
| --- | --- | --- |
| Larp | F3（原生 overlay，菜单画在游戏画面里） | F5 |
| Vodka | F3（外部窗口，菜单在独立小窗） | F4 |
| Darner | F5 | F6 |

实测：Vodka 层进世界按 F3，独立的 gta6-mod-sdk 小窗弹出「02 · 作弊码 · 全开 / 全关 … 17 · 天气切换」，游戏停在 60 fps 不崩（shots\v1360_f3.png）。

## 第十四批：Vodka 菜单不留小框 · Larp 改名 LarpCity（同一版本 1.33.8 · 用户 m35159）

反馈：Vodka 的雷萌桥菜单挂在游戏左下角一块白框太丑；开源兼容层里 Larp 的「装蕾萌修改器」开关删掉；Larp 改名 LarpCity 并全局同步；版本仍 1.33.8。

| 你的要求 | 现在的样子 |
| --- | --- |
| Vodka 菜单左下角那块丑框 | 那块是宿主在菜单收起时画的角标（F3 Cheat menu）加一条启动通知。现在 Vodka 层下发 LEIMENG_HIDE_IDLE_TEXT=1：菜单收起时宿主一个字都不画，窗口直接隐藏（实测从 108x21 掉到空窗，游戏画面左下角干净）；按 F3 打开照旧（shots\v1369_sdk_open.png） |
| 删 Larp 的「装蕾萌修改器」开关 | 开关已删。启动 LarpCity 时总是幂等部署宿主（宿主 + mod），不再有「关掉就不装」这条路 |
| Larp 改名 LarpCity | 侧栏层名、兼容层页签、关于页、存档层筛选、按键同步对话框、修改器页文案全部显示 LarpCity；内部键仍是 larp（hidden layers、备份目录、LarpLock 判断都靠它），存档与备份不受影响。larp.exe / controls.ini / settings.ini 文件名不变 |
| 版本 | 仍 1.33.8 / 1.33.8.0 |

打开菜单的样子没变：右侧一栏 02 · 作弊码 全开 / 全关 … 24 · 敌方缴械，底部一行状态。

## 第十五批：更新说明自动翻译 · Vodka 显示名 · 版本 1.34.0（用户 m35363）

| 用户的话 | 这一版怎么改的 |
|---|---|
| 立即更新的版本对比要按本机语言自动翻译 | 开源兼容层每层、模组管理器「修改器 / 联机工具」点「立即更新」弹出的对比窗，打开后按本机语言自动翻一份：先本机词表秒出，再后台换在线译文；左下「看原文 / 看译文」随时切换 |
| 存档和模组管理器的 vodka 改名成 Vodka | AutoBoot.Label 一起管 vodka 到 Vodka、larp 到 LarpCity，内部键仍是 larp / vodka（存档目录、bindings.ini 不受影响） |
| 今天改的版本统一 1.34.0 | 程序集 1.34.0 / 文件版本 1.34.0.0 |

翻译链路（按顺序，谁先通用谁）：

1. LEIMENG_TRANSLATE_URL 环境变量（自建或镜像，模板里写 {q} 与 {lang}）；
2. MyMemory 免费接口 api.mymemory.translated.net，带 de=<邮箱> 走独立配额（LEIMENG_TRANSLATE_EMAIL 可换），整篇按 450 字切块、并发 4 请求；
3. Google 免费端点（本机常被 429，放最后兜底）；
4. 都拿不到就跟内置 changelog 词表做术语级翻译（永远有中文可看），并静默 30 分钟不再重试。

实测（Kerosene 修改器 v0.10.1-alpha 到 v0.11.0-alpha）的日志：

    [i18n] 对比窗：语言=zh enabled=True left=True right=True
    [i18n] 词表结果 left 6968→6670 right 5429→5175
    [i18n] 在线翻译：13 块 · 失败 0
    [i18n] 在线翻译：10 块 · 失败 0

两侧说明都变成中文（「变身成任何人并保留剧情，1:1 还原服装…」），副标题标注「已按本机语言（zh-CN）自动翻译 · 在线翻译」。译文按内容哈希缓存在 cache/translate/<lang>，同一份说明第二次打开是瞬间的。

## 第十六批：英文界面补译（版本 1.34.0 · 用户 m35840）

| 用户的话 | 这一版怎么改的 |
|---|---|
| 版本 1.34.0 界面英文补充翻译 | 界面语言切 English 后把六个页面（Play / Layers / Trainer / Saves / Mods / About）连同每页的 tab 全点一遍，退出时启动器把没翻到的中文写进 lang-missing.txt；这次抓到 6 条新文案，逐条补进词典，另外修掉 5 处「数字 + 中文量词」的拼接 |

改法三处：

1. 词典补 10 条 —— Darner 修改器 → Darner trainer、内置 · 雷萌桥 + 作弊菜单 → Built-in - LeiMeng bridge + cheat menu、随启动器分发或装进各层 mods · 与兼容层同源、内置修改器页与内置修改器开关页的两条长副标题。
2. 拼接串改成带占位符的模板 —— 存档数量「{0} 个」（英文只留 6）、性能评估「{0} 分」（英文 87 pts）、兼容层「{0}/5 已装」（英文 5/5 installed）、下载包过滤提示「过 Windows 过滤的包共 {0} 个」、版本历史「· 附件 {0} 个」。
3. I18n 的记录条件 —— 以 [ 开头的运行日志不再进补词表（日志本来就该原样显示，之前会把 lang-missing.txt 灌成噪音）。

复查方式（可以自己复现）：界面语言切 English，六个页面和所有 tab 各点一次，关掉启动器，然后看程序目录里的 lang-missing.txt。这次的结果是这个文件根本没生成，也就是一处中文都没漏。

## 第十七批：自更新安装形态分三态（版本 1.34.0 · 用户 m36139）

上一版只分「整目录 / 单文件」两态，-standalone-single.exe 被当成普通单文件：用它的玩家点自更新，拿到的是 fx 包，升完级就从「免 .NET」变成「要装 .NET」。这一版按本机装法分三态取包。

| 本机装法 | 判定方式 | 自更新取哪份 | 怎么替换 |
|---|---|---|---|
| 整目录（自带运行时） | 旁边有 启动器.dll / coreclr.dll / deps.json | -standalone.zip | 整包铺开 |
| 框架依赖单文件（约 50 MB） | 单文件、体积 < 70 MB | -fx.zip | 只换 exe |
| 自包含单文件（免 .NET） | 单文件、体积 ≥ 70 MB | -standalone-single.exe | 只换 exe |

三点说明：

1. 体积是单文件形态唯一可靠的判据 —— 目录里没有可参照的 dll，exe 头里也不带这个信息（apphost 只有 390 KB，别拿它当整目录的信号）。
2. 某一版没发 -single.exe（v1.34.0 之前都没有）时退回 -standalone.zip 整包铺开：装完变成整目录形态，之后自更新一路拿 standalone，不会掉回要装 .NET。
3. 顺手修掉一个潜伏的判定 bug：旧代码把「目录里有 hostfxr.dll」当成单文件的标志，而自带运行时的整目录里同样有 hostfxr.dll —— 整目录形态一直被误判成单文件，只有这次三份拷出来对比才暴露。

实测（同一台机器拷三份各跑一次，日志原文）：

- 整目录：[22:59:28] 本机装法：整目录（自带运行时） · 取更新包：GTA6LeiMengLauncher-v1.34.0-win-x64-standalone.zip
- 框架依赖单文件：[23:16:41] Local install: single file - update package: GTA6LeiMengLauncher-v1.34.0-win-x64-fx.zip（这台机器界面语言是 English，所以这行日志是英文；三条都是最终代码跑出来的）
- 自包含单文件：[22:52:15] 本机装法：自包含单文件（免 .NET） · 取更新包：GTA6LeiMengLauncher-v1.34.0-win-x64-standalone-single.exe

## 第十八批：长时段闪退 —— 着色器堆抬到 2048 MiB（版本 1.34.1 · 用户 m36377）

现象：用 Vodka 进游戏玩 10 多分钟闪退，接着用 LarpCity 进游戏玩 30 多分钟闪退，都是 Device Lost。

取证（两层的 NVIDIA 着色器堆现状，一条命令看全）：

    larp.exe:  profile "Larp (shader heap)",   shader heap 1024 MiB (0x40000000)
    vodka.exe: profile "Pavise - vodka.exe",   shader heap not set (the driver's 512 MiB)

larp.exe 的官方帮助写着：Inspect or set NVIDIA's shader heap (driver setting 0x001ABC0F) to 1024 or 2048 MiB to prevent 0x887A0005 Device Lost crashes。也就是说这个堆撑不住时就是 0x887A0005 —— 和冒烟进世界那次（exit -2005270523）是同一条路，只是发生在玩了一段时间之后：

| 层 | 崩前用的堆 | 撑了多久 |
|---|---|---|
| Vodka | 驱动默认 512 MiB（从没设过） | 10 多分钟 |
| LarpCity | 1024 MiB | 30 多分钟 |

两边时长和堆大小的比例对得上，所以这一批把两层统一抬到 2048 MiB：

1. LarpGuard 的 HeapMb 由 1024 改 2048；Query / Ensure 一次管两个 profile —— 普通查询走 larp.exe nv-profile，带 --exe vodka.exe 时额外看 vodka.exe 那一行（--mb 按 basename 安装，一条命令把两个都写进去）。
2. 启动 Vodka 与启动 LarpCity 之前都做一次自检（之前只有 LarpCity 页那个按钮会查，从「启动游戏吧」直接进游戏时压根没查过 —— Vodka 层更是从来没有这一步）。
3. 检查页与 LarpCity 页的文案跟 HeapMb 走，不再写死 1024。

第一次设置要一次 UAC（提权写驱动 profile），之后每次启动只是查询，秒过。

实测日志（两层各跑一次）：

- [01:10:09] · [larp] 着色器堆已就位（2048 MiB · larp + vodka)
- [01:10:52] · [vodka] 着色器堆已就位（2048 MiB · larp + vodka)

## 第十九批：Vodka 层按 Esc 不暂停（同一版本 1.34.1 · 用户 m36584）

用户反馈：从 Vodka 进游戏，按 Esc 不弹暂停菜单。

**真因**：vodka 的 `Menu` 槽本身就是「Pause / Menu (Start)」——它自己的内置说明写着

    MenuPause / Menu (Start)Open pause menu.Esc

（自带模板也是 `Menu = Esc`）。而我们的换算表只吃 larp 的 `pause`（F11），larp 里真正对着 Esc 的是 `menu` 项 —— 于是按 Esc 一个槽都没命中，游戏当然不暂停。

| | 修前 | 修后 |
|---|---|---|
| bindings.ini | `Menu = F11` | `Menu = Esc, F11` |
| 游戏内按 Esc | 无反应 | 弹暂停菜单（地图 / 游戏 / 商店 / 帮助 / 摄影工坊 / 设置），再按一次关闭 |

改法：`Core/VodkaKeys.cs` 换算表的 `("Menu", …)` 从 `{ "pause" }` 改成 `{ "menu", "pause" }`；顺带把 larp 的 `cancel`（Backspace）列进「vodka 无对应槽」清单 —— vodka 的取消就是 B 槽（蹲下键）。

实测（同一套动作：启动 → 进世界 → 按 Esc）：

    修复前：bindings.ini 是 Menu = F11，进世界按 Esc 画面毫无变化
    修复后：bindings.ini 变 Menu = Esc, F11，按 Esc 弹出暂停菜单；再按一次关闭、回到游戏

截图：`shots/v1397_1.png`（修复前，按 Esc 前后一致）与 `shots/v1398_2.png`（修复后，暂停菜单）/`shots/v1398_3.png`（再按一次已关闭）。

## 第二十批：存档管理器按游戏内的存档槽显示（版本 1.34.2 · 用户 m36794）

用户反馈：存档管理器里「当前显示层」下拉和「复制到目标层」多余，内置/添加层不该各存一份 —— 所有层进的是同一个游戏本体、共用一份存档；存档信息要跟游戏内加载界面一致。

**改法**

- 删掉「当前显示层」下拉与「复制到目标层」按钮，存档页只剩一排：刷新 / 打开目录 / 一键备份 / 导出存档 / 导入存档 / 一键删除。
- 列表改成按游戏内加载界面的存档槽列出：一行 = 一条存档（`(自动保存)` 或 `存档槽 N` · 时间 · 大小 · 版本）；larp / vodka / Darner / Foxhound / ReVIctory 各层目录里的同一份存档自动归并成一条，底部标「所有层共用 · N 份副本」。
- 时间取存档槽文件本身（版本号最大的 `vN` 目录里 `0` 号文件的写入时间），与游戏内加载界面 4/4 完全吻合：`26/12/12 20:16` 自动保存、`26/12/11 03:14`、`26/12/10 23:28`、`26/12/06 09:16`。
- 缩略图：游戏把缩略图存进自己加密的 ASAV 归档（zlib 各偏移解压、UTF-16 文本扫描、JPEG/PNG 签名都试过，读不出），所以改成游戏运行期间每 40 秒抓一张游戏画面，退出时贴给最新那条存档 —— 列表里有图可看，详情卡把「名字与进度百分比读不出」写明。

| | 之前 | 现在 |
|---|---|---|
| 列表 | 按层分开、可切换、可复制到别的层 | 一份游戏内视角的存档槽清单，所有层共用 |
| 时间 | 备份时间 | 存档槽本身的写入时间，与游戏内加载界面一致 |

截图：`shots/v1421_saves.png`（1320x900 与 2560x1600 两种窗口下都验过）。

## 第二十一批：备份列表也按「存档槽」看（版本 1.34.3 · 用户 m37078）

用户反馈：存档页已经按游戏内加载界面的存档槽列了，备份列表还是旧的分层视图（一行一个层、看不出备份里到底有什么）。

现在是同一套读法：

| | 改前 | 改后 |
|---|---|---|
| 卡片标题 | 层名 + 备份时间 | `备份 · 26/12/06 20:48` |
| 第二行 | 大小 · 文件数 | 大小 · `2 个存档槽` · 文件数 |
| 第三行 | 层名 | 备份的完整目录（能直接看出是哪一层、哪份容器）|
| 详情卡 | 层 / 时间 / 大小 / 目录 | 平台 / 时间 / 大小 / `槽（SARC0000 · SARC0015）` / 来源层 / 目录 |
| 一键还原 | 弹窗问「还原到哪一层」 | 自动覆盖每一层里的同一份容器（含通用库），覆盖前先把当前存档再备份一次 |

槽号与槽数都是直接数备份里的 `SARC*` 子目录得来的，和存档页同一份数据源；旧的 `backup.json` 里没有这两个字段，读的时候现算，所以以前做的备份也能正常显示。

顺手修了一个显示问题：备份详情卡比存档详情卡多一行（来源层），说明文字原来按存档的行数定位，会压住目录那一行；现在备份页的说明段整体下移一行。

实测：`shots/v1434_backups.png`（5 份备份按时间倒序、每份都标出 N 个存档槽与来源层，选中项详情完整）。

## 第二十二批：Vodka 的 F10 设置面板中文对照（版本 1.34.4 · 用户 m37232）

用 Vodka 进游戏按 F10 弹出的是模拟器自带的设置面板，全英文。查下来改不了字：面板用内嵌位图字体，只有英文字形。

| 实验 | 改法 | 结果 |
|---|---|---|
| 1 | 把 Frame-rate cap 换成「帧率上限」（同字节长度） | 面板该行画成 4 个方框 |
| 2 | 换成全角「ＡＢＣ日」（12 字节） | 还是 4 个方框 |
| 3 | 把字体候选表首项指到 MS Gothic 再写中文 | 面板外观与文字都没变 |

结论：这条 overlay 的字形是编译进 exe 的，非 ASCII 字符没有字形可画。所以改成给中文对照 —— Vodka 页新增按钮：

- 「F10 设置中文对照」按钮（Vodka 页按钮行最后一个）→ 弹出对照窗，列出面板 71 项的中文名 + 中文说明，外加面板操作键位（上下移动 / 左右翻页 / A 或回车改值 / B 或 Esc 关闭 / F10 收起）、顶部页签含义、右侧两列（当前值 / 生效方式 now · next start · now, resets）的含义。
- vodka.exe 本身一个字都没改（未打补丁，文件仍是原始 27,332,096 B，sha256 de963401c671b865…），换目录或重装都不影响。
- 英文界面下同一按钮给出英文原文对照。

## 第二十三批：Vodka 层鼠标右键开不了镜（版本 1.34.5 · 用户 m37555）

用 Vodka 玩，拿着手枪按鼠标右键不开镜。查下来是键位换算漏了一环。

| 项 | 值 | 说明 |
|---|---|---|
| vodka 的瞄准槽 | LT（左扳机） | vodka 只把手柄按键交给游戏，鼠标按钮必须写进 bindings.ini 才会被发出去 |
| 改之前的生成结果 | LT = Q | 取自 larp 的 aim_key = Q —— 那是 larp 层「虚拟 LT」的 fallback，主输入走游戏自己的鼠标右键 |
| 后果 | 鼠标右键不在任何槽里 | 按右键没有任何按键发给游戏；反而按 Q 会开镜 |

修法：LT 固定绑 Mouse2（右键），larp 的 aim_key 值跟在后面保留 → LT = Mouse2, Q。

- 代码在 Core/VodkaKeys.cs：新增强制补充表 Fixed = { LT → Mouse2 }，生成 bindings.ini 时插到最前，即使 larp 侧没有 aim_key 也会写进去。
- 载具里 LT 是刹车/倒车，绑上右键后按右键也会带一下刹车 —— 与 vodka 自己的 VehicleAim = Mouse2 一致，不额外占键。
- 保留 Q：习惯 Q 开镜的玩家照样能用。

实测记录：

- 输入链健康：进世界后按 W 角色会走、按 Esc 弹出暂停菜单（VI 界面，地图/游戏/商店/帮助/摄影工坊/设置）。
- 启动器日志：已按 larp 更新 vodka 键位：25 项；文件里 LT = Mouse2, Q（改之前是 LT = Q）。
- vodka 自己的日志：mouse and keyboard: on, as bindings.ini binds them, buttons=18 —— 鼠标按钮全部经 bindings.ini 映射，这一条正是「右键必须先有槽」的证据。
- 当场没能目视开镜：本机当前存档是任务开场（角色空手、Kerosene 菜单在该场景唤不出），没有武器可举。拿枪后按右键即可确认。

## 第二十四批：启动页的诊断与清理（版本 1.34.6 · 用户 m37756）

「启动游戏吧」这一页不再有「开场」按钮（开场动画在「开源兼容层 · Vodka」页里仍然可选「跳过 / 保留」），换成两个新按钮：**诊断** 与 **清理**。

### 诊断：20 项电脑体检

参考 Vodka 启动器的电脑检查与运行库，逐项给结论，分五组：

| 组 | 项 |
| --- | --- |
| 系统 | Windows 版本与 build、是否 64 位、管理员权限 |
| 硬件 | CPU、显卡与显存、内存与通道、显示器与刷新率、硬盘与读写 |
| 驱动与运行库 | 显卡驱动版本与日期、.NET 运行时、Visual C++ 运行库、WebView2 运行时、DirectX 12 |
| 游戏与兼容层 | 游戏目录、已装层、NVIDIA 着色器堆（2048 MiB）、TDR 超时 |
| 磁盘 | 安装盘剩余、游戏盘剩余、updates 里下载与备份的占用 |

不通过的项会多一行橙字告诉你「怎么修」（例如装一次 Microsoft Visual C++ 2015-2022 可再发行组件包 (x64)），底部三个按钮：重新检测 / 复制报告 / 关闭 —— 复制出来是纯文本，直接能贴给别人看。

本机实测 20 项全部通过：Windows 10 Home China · 26H2 · build 26300.10075、i9-14900HX、RTX 5070 Laptop（8 GB）、32 GB 双通道 5600 MHz、BOE 2560x1600 300 Hz、显卡驱动 32.0.101.7082、.NET 8.0.34、VC++ 14.51.36247.0、WebView2 158.0.4370.61、d3d12.dll 10.0.26100.10068、着色器堆 2048 MiB、TdrDelay 60 秒。

### 清理：updates 里的旧包与旧备份

扫的是启动器自己的更新目录，四类东西：

- **已下载的版本包** —— updates\<tag>\ 里下载完的 zip 与解压出来的 unpack；
- **更新时备份的旧安装** —— updates\backup-<时间戳>\，每次自更新留下的整份旧安装；
- **备份的旧启动器** —— updates\backup\*.exe；
- **替换脚本与残留** —— updates\swap-*.cmd、*.previous.exe。

列表里每行给出名字、组别、大小、时间、文件数与完整路径；勾选（或全选）后点「删除选中」才会动手，动手前弹一句确认。删掉的全是启动器自己的下载与旧备份，不碰游戏、兼容层和存档；正在使用中的文件会跳过，并如实告诉你几项没删掉。

本机实测：扫出 26 项、合计 2.99 GB（全部是 12-06 到 12-13 的自更新旧安装备份，最大一份 463.5 MB）；体检报告里的「下载与备份占用」是 4.67 GB，差额是 updates 里还在用的那份与不在清理范围内的东西。

### 顺带

- 两个新窗与新增的 86 条文案都补了英文词条（界面语言切 English 时不再是中文）。
- 修了两处显示细节：显示器刷新率重复写了一次 Hz、硬盘容量漏了 GB。


## 第二十五批：层更新的下载失败（版本 1.34.7 · 用户 m38022）

### 玩家报的现象
从 Releases 下三个包（两个压缩包 + 自包含单文件 exe）分别装好，打开客户端 → 开源兼容层 → 「立即更新」→ 走到最后报「下载失败 · 手动下载后放进安装目录」，只能自己去 GitHub 下载再手工覆盖。

### 真因（三条，都有本机取证）
1. **只有 2 个镜像，直连先硬等 20 秒**：DefaultMirrors 只有 ghfast.top 与 gh-proxy.com，直连 GitHub 那一段固定等 20 秒才放弃 —— 小带宽下光这一步就吃掉三分之一的时间片。
2. **先下几十 MB 的「源码整包」**：层更新默认取 `archive/refs/tags/<tag>.zip`，larp / ReVIctory 这类上百 MB 的包在小带宽下会被时间片反复切断，三轮下来玩家干等三四分钟才看到失败。
3. **安装目录写不进去也报「下载失败」**：包被写到 `<安装目录>\updates`，装在 Program Files、OneDrive 桌面或解压出来的只读目录时这里写不进去，错误被统一成一句「下载失败」。

实测（2026-12-13 本机）：直连 github.com 12 秒超时；ghfast.top 1.30 秒通、gh-proxy.com 0.98 秒通、ghproxy.net 4.77 秒通；几分钟后再测 gh-proxy.com 已不通 —— 镜像本身也在飘。

### 改法
- **下载通道实测**：更新前先并发测一遍（直连 + 每个镜像各取 256 KB，5 秒封顶），按实测速度排序再下载，10 分钟内复用结果，失败自动重测。
- **直连只给 8 秒**（原来 20 秒），拿不到就直接换镜像续传。
- **时间片 45 秒 → 90 秒**，慢链路多给一轮机会。
- **镜像补到三个**（ghfast.top / gh-proxy.com / ghproxy.net），按实测速度排。
- **慢链路跳过源码整包**：实测最快通道 < 150 KB/s 时不再试几十 MB 的源码包，直接取小的 Release 附件。
- **包放可写目录**：`<安装目录>\updates` 写不进去就退到 `%TEMP%\GTA6LeiMeng\updates`。
- **已有包直接用**：同名包已存在且大于 256 KB 时跳过网络直接安装 —— 手动放进来的包现在也认，不用再覆盖安装目录。
- **失败时给出口**：弹窗点「是」就打开浏览器里的直链、同时打开下载目录，包放进去保持同名，点「重试下载」直接装。
- **诊断窗新增「更新与下载通道」**：可用通道与实测速度、不通的通道、更新包存放目录。
- **清理窗补一处漏项**：直接落在 updates 根下的包（那二十来个 zip / exe）以前算进了占用却一条都列不出来，现在能勾选删掉。

### 实测
- 诊断窗：`更新与下载通道 · 下载通道 2 条可用 · ghfast.top 216 KB/s · 1196 ms · gh-proxy.com 148 KB/s · 1729 ms`、`不通的通道 ghproxy.net · 直连 GitHub`、`更新包存放目录 E:\GTA6LeiMengLauncher\updates`，25 项全通过。
- 清理窗：`可清理 23 项 · 合计 1.68 GB`（含 larp-v1.2.3-windows-FULL.zip、ReTerryDavis-ReVIctory-v0.10.0.zip、vodka-win64.zip、victory.exe 等）。
- 下载链路：ProbeChannelsAsync + DownloadAsync 在本机 8.77 秒下完 SHA256SUMS（350 B），内容与 release 附件逐字一致。

## 第二十六批：兼容层换了安装目录后启动失败（版本 1.34.8 · 玩家反馈 m38202）

玩家反馈：三种安装形态（`-standalone-single.exe`、解压版、两个压缩包）都在「开源兼容层 → 安装位置」里改过目录，点启动仍然报：

```
Vodka 没能启动：
启动 vodka 失败：Could not find a part of the path 'E:\Vodka\logs\play.log'.
```

日志上面一行是 `建 vodka 数据目录失败：Could not find a part of the path 'E:\Vodka\cache'`。

### 真因（不是下载坏，也不是没装好）

「安装位置」只改**程序目录**（`VodkaDir` / `LarpDir`），而 `data\ cache\ logs\` 三个目录用的是另一个字段 `VodkaHome` / `LarpHome`，默认硬编码 `E:\Vodka` / `E:\Larp`。玩家把层搬到别的盘、原来那块盘不在了以后：

- `VodkaHome` 仍指向 `E:\Vodka`（那块盘根本不存在）；
- 启动时 `Directory.CreateDirectory` 抛 `DirectoryNotFoundException`，日志只记一句「建 vodka 数据目录失败」；
- 接着 `new StreamWriter(play.log)` 同样抛异常，被外层 catch 转成「启动 vodka 失败」，整次启动直接终止 —— 而文案只说「路径找不到」，看不出是数据目录的事。

### 改法

1. 新增 `ResolveHome()`：数据目录裁决顺序 = 目录已在（尊重它，存档在里面）→ 安装目录里已经有 `data\` → 原配置的盘还在（首装就是这种）→ 安装目录可用 → 都不行就落到启动器目录下 `layers\<层名>`。裁决结果写回配置。
2. 「安装位置」换目录时（`AdoptInstallDir`）顺手把这一层的数据目录一并搬过去，状态栏提示「数据目录也改到 …（原来那个盘不在了）」。
3. 建目录失败不再一枪崩死：先把 home 落到安装目录再试一次；`play.log` 写不出来时只记一条警告，游戏照常启动（只是这一局没有 play.log）。
4. 同一套逻辑覆盖 `Vodka` 与 `LarpCity` 两层（`LarpLogPath` 也走 `ResolveHome`）。

### 实测（故意把配置改成坏路径）

把 `launcher.config.json` 的 `VodkaHome` 改成 `Z:\Vodka`（本机没有 Z 盘），点「启动 Vodka」，启动器日志原文：

- `[10:41:25] ! [vodka] 数据目录 Z:\Vodka 的盘不在了，改用 E:\Vodka`
- `[10:41:25] ✓ 已启动 vodka（Series S）· 日志 E:\Vodka\logs\play.log`

配置文件里的 `VodkaHome` 同时被写回 `E:\Vodka`，play.log 当场重建，游戏正常进到编译管线界面。

五个判定用例（tools-tmp/t818）：数据目录在别的不存在的盘 → 跟安装目录；数据目录正常 → 不动；换安装位置时数据目录的盘不在 → 一并搬；数据目录与安装目录的盘都不在 → 落到 `layers\Vodka`；层装在盘根 `D:\` → 拼出 `D:\data`，没有多余反斜杠。
## 第二十七批：诊断加运行库环境检测 + 运行库下载器（版本 1.34.9 · 用户 m38729）

需求：启动页的诊断要加运行库环境检测，清单与 Vodka 启动器的「运行库」页一致；再配一个对应的软件工具下载器和安装目录，下载器沿用蕾萌启动器自己的下载通道。

### 体检里新增「运行库环境」组

9 项，与 Vodka 启动器「运行库」页一一对应：

| 名称 | 角色 | 目标目录 |
| --- | --- | --- |
| Direct3D 12 Agility SDK 1.620.2 | D3D12 核心组件 | D3D12\ |
| SDL3 3.4.20 | 窗口与输入 | 层根目录 |
| NVIDIA DLSS 310.9.16 | RTX 超分辨率 | dlss\ |
| NVIDIA DLSS Ray Reconstruction 310.9.16 | RTX 光线重建 | dlss\ |
| DLSS INT8 Accelerator 0.4.3-bugfix2 | RTX 20/30 INT8 加速 | dlss-int8\ |
| AMD FidelityFX 2.4.0 | 通用 FSR | fsr\ |
| Intel XeSS 3.0.2 | Intel XeSS SR + FG | xess\ |
| NVIDIA Streamline 2.14.16 | DLSS 帧生成 + Reflex | streamline\ |
| Universal MFG-Unlocker 1.7.3 | RTX 20/30/40 DLSS FG 解锁器 | mfg\ |

检测方式：看当前启动层目录里对应位置的文件在不在（D3D12Core.dll / SDL3.dll / nvngx_dlss.dll / nvngx_dlssd.dll / dlssg_sm86.dll / amd_fidelityfx_*.dll / libxess*.dll / sl.*.dll / MFGUnlocker*.dll），在就再读一次文件版本号写进报告，不在就给出「缺这一项」。

体检入口没变：启动游戏吧 → 诊断。

### 运行库下载器

诊断窗底部新增「运行库下载器」按钮。窗口顶部可切层（Vodka / LarpCity / Darner / Foxhound / ReVictory），列表分「为你的显卡推荐」（前 3 项）与「其他下载」（后 6 项），每行给出名称、版本、角色、目标目录、当前状态（在就显示读到的文件名与版本，不在就「缺这一项」），右侧两个按钮：下载安装 / 重装、文件夹（打开该项目的目标目录）。

底部按钮：补齐推荐项、全部下载、重新检测、打开目录、关闭。装完或关闭后体检会自动重跑，报告数字跟着变。

下载与安装：

- 走启动器同一套通道（直连 8 秒打底 + 镜像并发实测排序 + 10 分钟缓存），慢链路也走镜像续传。
- 包下载到 updates\runtimes 复用，同一个包第二次装不用再下（d3d12 的 nupkg 35 MB、SDL3 的 zip 1.1 MB 都会留在那里）。
- zip / nupkg（本质也是 zip）解开后按文件名挑出该项目需要的文件，按各自的目标子目录落进层目录；DLSS、DLSS RR、AMD FidelityFX 三项是 raw 目录型（源地址是一串文件的目录），逐文件取。
- INT8 / XeSS / Streamline / MFG 四项带官方 SHA-256，取到的包先校验再解压。

### 实测

- 本机 E:\Vodka 已经装齐这 9 项，改造前体检是「23 项通过 · 9 项要注意」，改造后是「32 项通过 · 1 项要注意」，下载器头部显示「Vodka 已就位 9/9 · 装到 E:\Vodka」。
- 下载链路单独跑过：Direct3D 12 Agility SDK 1.7 秒装好 6 个文件共 29.0 MB，读回 D3D12Core.dll · 1.620.2.0.20261106.5；SDL3 11.2 秒装好 1 个文件，读回 SDL3.dll · 3, 4, 20, 0。

### 一个自己挖的坑

第一版检测只认出 SDL3 一项。原因是目标目录已经带了子目录（dlss\、xess\ 这些），检测路径又按「子目录 + 文件名」拼了一次，最后找的是 E:\Vodka\dlss\dlss\nvngx_dlss.dll。改成相对目标目录的文件名之后就 9/9 了 —— 顺带说明「文件在不在」这类判定，路径只能拼一次。
## 第二十八批：导航页内置修改器状态 + 大包下载改成断点续传（版本 1.34.10 · 用户 m38816）

玩家反馈两条，一起做掉。

### 一、导航页：只显示「内置修改器已连接」的层

左下角那个状态块原来是「每层一行：已连接 / 缺失」，Vodka 装好了、其它层没装的时候，下面挂着四行「缺失」，看着像整台机没配好。

现在改成：

- 第一段仍旧是「游戏目录已识别」+ 目录名；
- 下面一行小标题「内置修改器已连接」，只列**真的装了内置修改器**（Kerosene 或 Menyoo）的层，并带上那一层的菜单键，例如 `Vodka  F4`、`LarpCity  F5`；
- 没装的层整行不画；一层都没有时显示「还没有层装内置修改器」。

判据是磁盘上的真实文件，不看 tools.json：

- Kerosene 在位 = `<层>\mods\Kerosene.asi` + `ViceHook.dll`；
- Menyoo 在位 = `dxgi.dll` + `menyooStuff\`。

块高按实际行数算，块底固定给版本号留 30 px。

### 二、「运行库下载器」里 Streamline 一直下载失败

玩家的截图里，9 项到 8 项，只剩 **NVIDIA Streamline 2.14.16**（276 MB）显示「缺这一项」，点「下载安装」最后报「超时（一直没有数据）」。

真因不是网络不通，是**下载器自己的时间片算法**：

- 镜像阶段每个源「拿到第一块之后再给 90 秒总时长」，到点就掐；
- Streamline 包 276 MB，玩家侧镜像约 150 KB/s，90 秒只能到 13 MB；
- 3 轮 × 3 源一共 9 个时间片，最多攒 120 MB，怎么试都到不了 276 MB；
- 报错文案还是「一直没有数据」，实际已经下了十几兆 —— 越看越像网络断。

改成**空闲超时**：

| 项目 | 原来 | 现在 |
|---|---|---|
| 单源终止条件 | 拿到首块后固定 90 秒 | 每收到一块重置 30 秒；30 秒没有新数据才换源 |
| 首块（新文件） | 12 秒 | 12 秒 |
| 首块（续传） | 20 秒 | 30 秒 |
| 单源硬上限 | 90 秒 | 45 分钟 |
| 轮数 | 3 | 5（每轮都是 `.part` 续传，失败只花一次重连） |
| 超时文案 | `超时（一直没有数据）` | `卡住了（这次收到 12.3 MB）` / `45 分钟没下完（这次收到 …）` |

这样只要镜像还在吐数据就一直下，150 KB/s 也能把 276 MB 走完。

顺带把断点说清楚：下载没走完时，运行库下载器会直接告诉你

> 下载没走完（已收到 128.4 MB）：再点一次「下载安装」会接着下，不用重来

`.part` 留在缓存目录里（`updates\runtimes\`），下次点同一个按钮带 Range 续传，不从头再来。

### 三、实测

- 本机镜像实测 `ghfast.top 216 KB/s`、`gh-proxy.com 148 KB/s`，拿 Intel XeSS 3.0.2（76.8 MB）当靶子跑完整的 `DownloadAsync`：进度 0% → 5% → 10% 持续前进，**跨过 90 秒仍在继续**（旧代码到 90 秒必然中断），939 秒后 76,839,749 B 整包落盘、无报错。
- 侧栏实测：本机五层都装过 Kerosene，块里依次是 `Vodka F4` / `LarpCity F5` / `Darner F6` / `Foxhound F7` / `ReVIctory F7`，层名用的是显示名（不是内部键 `larp` / `vodka`）。
## 第二十九批：运行库装完之后点启动没反应（版本 1.34.11 · 玩家反馈 m39104）

**反馈**：玩家把 9 项运行库全部装完（装到 `D:\GTA6LeiMengLauncher\Vodka`），回启动页点「启动游戏」没反应，也没有任何弹窗。

**为什么之前一声不响**
| 环节 | 之前的行为 | 结果 |
| --- | --- | --- |
| `LauncherActions.StartVodka` | 只要 `Process.Start` 成功就返回「已启动 vodka（Series S/X）」 | 进程秒退也算成功 |
| `LaunchPage.AfterLaunched` | 没开「启动后关闭」时把启动器缩到任务栏 | 界面上什么都看不到 |
| `RuntimeInstaller` 落盘 | `File.Copy(..., true)` 直接覆盖层根目录里的 DLL，不备份 | SDL3.dll 这类被换掉后，游戏一声不响地起不来 |

**这一批做了什么**

1. **启动早退看门狗**：点「启动游戏」后盯住层进程一分钟，一旦提前退出就把启动器亮回前台，弹窗写明「启动后 N 秒退出 + 退出码」，附两种最常见原因与该层 `play.log` 末尾 16 行。
   - 实测：把 Vodka 目录指到一个「3 秒后以退出码 7 结束」的假 `vodka.exe`，点启动 → 日志 `[01:05:07] × 层在启动后 4 秒退出了（退出码 7）· 日志 E:\Vodka\logs\play.log`，弹窗正文「游戏启动后 4 秒就退出了（退出码 7）。… 日志：E:\Vodka\logs\play.log」。
2. **覆盖前先备份**：9 项里只有 SDL3 落在层根目录（目标 `.`），会盖掉游戏自己加载的原生 DLL —— 现在复制前先存成同名的 `.bak-runtime`（只留最早那份原始版本，不反复覆盖），装完提示「换掉的原生 DLL 已备份成 .bak-runtime」。
3. **装错目录会提醒**：运行库下载器标题行下面，如果当前层目录里一个 exe 都没有，直接橙色警告「⚠ 这个目录里没有 exe —— 装到这儿的运行库游戏多半用不上，先在上面换一层」。
   - 实测：切到 LarpCity（`E:\Larp` 顶层没有 exe）→ 标题行「LarpCity 已就位 0/9 · 装到 E:\Larp」，下一行就是这条警告。

**玩家的自救顺序**：先看弹窗里的退出码与日志末尾 → 若层根目录里有 `SDL3.dll.bak-runtime`，把 `SDL3.dll` 换回备份再启动 → 还不行就「诊断 → 运行库下载器」确认装到的确实是装着 exe 的那一层。

## 第三十批：启动崩溃时说清是哪一层 DLL 崩的，并给一键还原（版本 1.34.12 · 玩家反馈 m39287）

玩家的截图上，弹窗只说了两件事：游戏启动后 8 秒退出，退出码 -1073741819，末尾贴一段日志。可日志里密密麻麻是
#3 nvngx_dlss.dll+0x1d6a9 这种十六进制栈，没人能一眼看出问题出在哪。玩家只能猜，猜完再来回问。

这一批把「猜」变成「直接告诉你是哪一块崩的，并且当场帮你还原」。

### 崩溃位置翻译（新建 Core/CrashHint.cs）

弹窗先把日志末尾 20 行里的 「模块名+0x偏移」 全部抓出来，按首次出现去重，再对照一张表翻成中文：

| 崩溃模块 | 给玩家的说法 | 提示 |
| --- | --- | --- |
| nvngx_dlss.dll | DLSS 超分辨率组件 | 层目录 dlss 子目录里的 DLL 与显卡驱动/游戏期望的版本不配套（310.x 属于 DLSS 4，驱动太旧会直接报访问冲突） |
| nvngx_dlssd.dll | DLSS 光线重建组件 | 同上，属于光线重建那一份 |
| nvngx_dlssg.dll | DLSS 帧生成组件 | 多半是 Streamline 与游戏版本配套问题 |
| _nvngx.dll / nvngx.dll | NVIDIA NGX 分发器 | 由显卡驱动提供，先更新驱动再还原运行库 |
| sl.interposer / sl.common / sl.reflex / sl.dlss_g | NVIDIA Streamline | 帧生成与 Reflex 的中间层 |
| mfgUnlocker.dll | MFG 解锁器 | 只给 RTX 20/30/40 用，超范围会崩 |
| libxess / libxell | Intel XeSS | 同上 |
| sdl3.dll | SDL3 窗口与输入库 | 层根目录里同名 DLL 顶掉了游戏自带的那份 |
| d3d12core / d3d12sdklayers | Direct3D 12 核心组件 | 层里的 D3D12 子目录与系统运行库冲突 |

退出码也翻成人话：0xC0000005 访问冲突、0xC000001D 非法指令、0xC0000135 找不到所需的 DLL、0xC0000142 DLL 初始化失败、
0xC000007B 32/64 位混用、0xC0000409 栈溢出、0xE0434352 .NET 未处理异常。

弹窗现在的正文是四段：退出码 + 代码含义 → 崩溃位置（最多两个模块）→ 这一块的处置建议 → 日志末尾。
玩家截图里那一例，弹窗会直接写「崩溃位置：DLSS 超分辨率组件（nvngx_dlss.dll） → NVIDIA NGX 分发器（_nvngx.dll）」。

### 一键还原（Core/RuntimeInstaller.cs）

以前装运行库是直接覆盖，装了哪几个文件、原来那份是什么，事后无从查起 —— 玩家想退回去只能重装整层。
现在每写进一个文件都记一行到层目录的 .leimeng-runtime.txt（运行库 Id + 相对路径），覆盖层根目录里的原生 DLL 之前
还会先存一份 同名 + .bak-runtime。

于是崩溃弹窗多了一句：要现在把这层装的运行库还原回去（改回游戏自带的那套）吗？
选「是」之后逐个文件还原：有 .bak-runtime 的拷回去并删掉备份，没有的直接删；最后清空安装记录。
实测还原 1 个文件后弹「已还原 1 个文件，这层的运行库回到装之前的样子 · 现在重新点「启动游戏」试试。」

运行库下载器底部也多了一个「还原运行库」按钮，不用等崩了才想起来。

### 体检补两项（Core/HealthCheck.cs）

- 启动器装过的运行库：显示这层有没有安装记录，没装过就写「没装过（用游戏自带的那套）」。
- DLSS 组件配套：读 dlss 目录里 nvngx_dlss.dll 与 nvngx_dlssd.dll 的版本号，两份必须一致；混版本正是
  「在 dlss 里报访问冲突」的经典成因。本机实测显示「超分 310.9.16 · 光线重建 310.9.16」。

### 实测

| 场景 | 做法 | 结果 |
| --- | --- | --- |
| 崩溃定位 | 假层 E:\TmpVodka 里放一个 3 秒后以 -1073741819 退出的假 vodka.exe，并向 stdout 打印玩家那 19 行崩溃栈 | 弹窗给出「访问冲突（读写非法内存）」与「崩溃位置：DLSS 超分辨率组件（nvngx_dlss.dll） → NVIDIA NGX 分发器（_nvngx.dll）」，日志尾行同步写「崩溃模块：…」 |
| 一键还原 | 同一场景里 dlss\nvngx_dlss.dll 是覆盖后的 22 字节假文件，旁边有 18 字节的 .bak-runtime，安装记录写着 dlss 一项 | 点「是」后弹「已还原 1 个文件，这层的运行库回到装之前的样子」；磁盘上 dll 变回原来的 18 字节，.bak-runtime 与安装记录都被清掉 |
| 体检新增两项 | 打开诊断 | 「启动器装过的运行库 没装过（用游戏自带的那套）」「DLSS 组件配套 超分 310.9.16 · 光线重建 310.9.16」，34 项通过 |

### 顺带说清一个坑

启动器启动层的时候会用自己的一份日志重定向把 play.log 截断重建，所以崩溃栈要由游戏自己往标准输出/标准错误里打印，
启动器才收得到、写进 play.log、弹窗才读得到。自己往 play.log 里塞文本是没用的 —— 一启动就被冲掉。
## 第三十一批：认得出「游戏自己崩的」，别再让人瞎换驱动（版本 1.34.13 · 玩家反馈 m39527）

上一批把崩溃栈翻成了人话，玩家照做更新了显卡驱动 —— 再启动，还是弹窗。这次的日志末尾完全不是 DLL 栈，
而是一串 BacktraceBreakpad … http_upload.cc 的崩溃上报参数，退出码 -529697949（0xE06D7363）。
也就是说：这一回崩的不是启动器装进去的运行库，是游戏自己的代码抛了 C++ 未捕获异常，而且它已经在准备把 minidump 发回发行方。
上一版的弹窗遇到这种日志只会说「最常见的原因：安装目录不对 / 驱动太旧 / 换掉了原生 DLL」—— 全是白折腾。

### 认出 Breakpad 上报（新建 Core/GameCrashHint.cs）

日志里出现 BacktraceBreakpad、upload_file_minidump、crashcontext.log 任一条，就判定为游戏本体崩溃，再把这几样挑出来：

| 从日志里挑 | 拿出来做什么 |
| --- | --- |
| parameter TitleID | 告诉玩家崩的是哪份游戏（对不上时说明游戏目录里混了别的版本） |
| parameter device.model / xbox.os.version | 主机预设与模拟的系统版本 |
| parameter memory.load_percent | 崩溃时内存占用（占用很高更可能是内存不够，而不是 DLL） |
| crashcontext.log 与 upload_file_minidump 的路径 | 玩家想深挖时去哪找这两份文件 |
| URL 与 Payload size | 游戏已经把 minidump 发回发行方（这一例 19,634,125 字节 = 18.7 MB） |

弹窗正文因此变成：退出码 → 「游戏本体抛出的 C++ 异常（不是运行库崩的）」→ 说明 + TitleID 那一行 + 两份文件 + 上报去向 → 「接下来」。
「接下来」是可直接照做的两步：先点「是」把这层装的运行库还原回游戏自带的那套、再启动一次；
还崩就说明这份游戏与这一层不配套 —— 在「开源兼容层」里换回上一个版本，或者换一层（LarpCity / Darner）。

退出码表也补了几条：0xE06D7363 游戏本体抛出的 C++ 异常、0xC0000374 堆被写坏、0xC00000FD 栈溢出、0xC0000022 没有权限。

### 日志也洗干净了

游戏日志是 Rust tracing 写的，满屏 ESC[2m ESC[0m 这类颜色码，贴进弹窗里全是乱码方块。
现在读日志尾巴时先剥掉 ANSI 序列，「日志末尾」只剩正文。

### 体检面板跟着能看

诊断里「运行库环境」组新增「上次启动」一项：读这一层最近 120 行 play.log ——
是 Breakpad 上报就显示「游戏本体崩溃上报（Breakpad） · TitleID … · 机型 … · 崩溃时内存占用 …%」，
提示「崩的是游戏自己的代码 —— 先在这层的「运行库下载器」里点「还原运行库」再试」；
日志里的崩溃栈要是带 Dlss / SDL3 这类组件，就显示「崩溃栈里有运行库组件：…」，指回还原按钮。

### 实测

用假层复现玩家现场：E:\TmpVodka\vodka.exe 三秒后按玩家日志原样打 9 行 Breakpad 参数（带 ANSI 色码）再退出 -529697949。

| 项目 | 结果 |
| --- | --- |
| 弹窗第一行 | 游戏启动后 1 秒就退出了（退出码 -529697949）。 |
| 代码含义 | 游戏本体抛出的 C++ 异常（不是运行库崩的） |
| 本体信息 | TitleID 7952987a · Xbox Series S · Xbox OS 10.0.22000.0 · 崩溃时内存占用 20% |
| 留下的文件 | T:\game_scarlett_master-20261214-013713-7676.crash.log 与 T:\00000000-0000-0000-0000-000000000000.dmp |
| 上报去向 | 游戏已经把这个 18.7 MB 的 minidump 传到发行方的收集点（submit.backtrace.io） |
| 日志末尾 | ANSI 已剥掉，只剩 http_upload 参数正文 |
| 体检「上次启动」 | 游戏本体崩溃上报（Breakpad） · TitleID 7952987a · Xbox Series S · Xbox OS 10.0.2… |

## 第三十二批：解压版一上手就「立即更新下载失败」（版本 1.34.14 · 玩家反馈 m39674）

**玩家的原话**：「解压 GTA6LeiMengLauncher-v1.34.13-win-x64-standalone 后打开启动器，立即更新 Vodka 和 LarpCity 都会下载失败」，三种安装形态都复现，只能手动下包放进安装目录。

### 本机还原现场

把 standalone 包解到一个空目录（E:\TmpLM），手写一份只含四个路径字段的 launcher.config.json，启动器就把两层识别成「当前 本地构建 · 发现新版本」，界面出粉色「立即更新」。走一遍确认：**这条路上启动器只取 Release 附件**（Vodka / LarpCity / 自定义层都是 PreferReleaseAsset），下载目录是可写的，失败文案就是 ContainerPage 里那句「下载失败 · 手动下载后放进安装目录」。

### 真因：能下包的通道太少，而且有一家已经失效

2026-12-14 用 Range 请求把手上认识的通道逐个实测（每个取前 128 KB）：

| 通道 | 结果 |
| --- | --- |
| gh-proxy.org | 206 · 128 KB / 1.2 s（新发现，之前不在池子里） |
| gh-proxy.com | 206 · 128 KB / 1.0 s |
| ghproxy.net | 206 · 128 KB / 3.3 s（慢但通） |
| ghfast.top | 连接即断（当时的前排通道，一直在先试） |
| hub.gitmirror.com / gh.llkk.cc / ghp.ci / ghproxy.cc / cf.ghproxy.cc / kkgithub.com / bgithub.xyz 等 | 全部 getaddrinfo 失败或超时 |
| codeload.github.com（源码包） | 200 · 80 KB / 1.5 s |
| api.github.com → release-assets.githubusercontent.com | 206 能通，但只有 34 KB/s，4 MB 要 120 秒 |

也就是说：池子里三家，一家当时已经挂了、一家只有 30 多 KB/s，玩家那边只要 gh-proxy.com 也不通，就彻底没有路 —— 而界面上只留一句「下载失败」。

### 这一批改了什么

1. **镜像池补一家、修顺序**：gh-proxy.org 实测可用，提到最前；ghfast.top 降到最后（别的地方还通，留着当备胎）。谁先谁后仍由「下载通道实测」按当次速度重排。
2. **源码包改走 codeload**：github.com 被墙时 codeload.github.com 往往还通。源码包地址会自动换算成 codeload 的等价地址，作为一条独立通道一起试（实测 larp v1.3.1 的源码包走这条 65 秒下完 10 MB）。
3. **新增 api.github.com 资产直链通道**：GitHub 的 Release 附件可以从 https://api.github.com/repos/&lt;owner&gt;/&lt;repo&gt;/releases/assets/&lt;id&gt; 下（要带 Accept: application/octet-stream，否则返回 1 KB 的 JSON）。这条不依赖任何第三方镜像，直连 GitHub 打不开、但 api 域名还能通的环境里就是唯一活路 —— 现在它会和镜像一起进候选队列。
4. **下载失败不再只有「自己找包」一条路**：弹窗改成三选 —— 「是」= 打开浏览器直链 + 打开下载目录；「取消」= 弹出一个输入框，把你手上的任意下载链接贴进来（别的镜像、网盘直链、朋友传的地址都行），启动器直接用这个地址下，下好照样自动改名安装。新增窗口「粘贴下载链接」。
5. 英文界面同步补 10 条词条。

### 实测

- 坏链接（不存在的仓库）：6 秒内返回，错误里逐个列出试过的通道 —— 「github.com HTTP 404；gh-proxy.com HTTP 404；ghfast.top HTTP 404；gh-proxy.org HTTP 404」。
- 贴一条镜像链接（gh-proxy.org 前缀的 vodka 包）：11 秒下完 18,128,079 B，落盘大小与上游一致。
- codeload 通道：larp v1.3.1 源码包 65 秒拿到 10,076,560 B。
- 正常路径（不贴链接）：vodka-win64.zip 20 秒下完 18,128,079 B，四家镜像当次全部可用（gh-proxy.com 242 KB/s、ghfast.top 182 KB/s、gh-proxy.org 178 KB/s、ghproxy.net 93 KB/s），直连 GitHub 仍不通。

### 遇到下载失败怎么办

1. 先点「立即更新」重试一次 —— 下载是断点续传的，上次留下的 .part 会接着下。
2. 弹窗点「取消」，把你手上能打开的任意下载链接贴进去（浏览器能下、能复制的直链都行）。
3. 或者弹窗点「是」，浏览器会打开官方直链、资源管理器会打开下载目录；把包下好放进那个目录（文件名别改），再点「重试下载」，启动器就直接装这个包，不再走网络。
## 第三十三批：下载一直失败时，直接用你电脑上已有的包（版本 1.34.15 · 玩家 m39929）

玩家反馈：v1.34.14 加了镜像校正和贴链接之后，还是有人更新 Vodka / LarpCity 时下载失败。这时候再去优化网络已经没意义了 —— 玩家的包大概率已经躺在他自己的硬盘上（浏览器下好了，只是没进启动器）。这一批做的是「认领本地文件」。

### 1. 更新失败时，先扫一遍本机

在线更新失败后不再直接弹「下载失败 · 手动下载后放进安装目录」，而是先在玩家电脑上找一遍：

| 扫哪里 | 说明 |
| --- | --- |
| 下载 / 桌面 / 文档 | 浏览器默认落点，占绝大多数 |
| %TEMP% | 从聊天软件、网页里点开过的包常留在这 |
| 启动器自己的目录（含 updates） | 之前下过一半的、手动放进来的 |
| 每个固定盘的根目录、\Downloads、\下载 | 不少人习惯把包丢在盘根 |

只认 .zip / .7z / .rar / .exe，跳过 .part 与 .previous.exe，跳过启动器自己的包（包含「蕾萌启动器」「leimenglauncher」「sha256sums」的文件），小于 256 KB 的一律不算。

打分：文件名正好等于要下的包名 +8，文件名里含层名或仓库名（vodka / larp / darner / foxhound / victory）+4，zip +2、其他 +1，≥4 MB +1，30 天内 +1；低于 4 分当噪音丢掉。

**名字命中优先**：只要有一个文件的文件名对得上，就不再列「只是个大 zip」的噪音（实测本机原先会列出测试残留的 xess-big.zip，改完后只列 vodka-win64.zip）。一个对得上的都没有时，才退回按分数排，让玩家至少还能自己挑。

### 2. 多一个常驻的「用本地包」按钮

不只在失败后弹 —— 兼容层页每个层的按钮行最左边常驻一个**用本地包**（图标是一个盒子）。点开就是同一张窗：列表里是找到的候选包（文件名 / 大小 · 时间 / 为什么觉得像 / 完整路径），双击或点「用这个安装」直接装；没有合适的就点**浏览其他文件…**自己挑一个 zip 或 exe。

### 3. 装的动作跟在线更新完全一致

先用 LayerBackup 备份当前版本，再解压覆盖，进度条逐文件走，装完卡片上写「已用本机的包覆盖 N 个文件 · 旧文件已备份到 updates\backup-时间戳」。装不上（文件不是层包、压缩包坏了）会直接弹窗说「这个文件装不上」，不会静默失败。

### 实测

- 造一个 400 KB 的 `vodka-win64.zip` 放在 %TEMP%，把 Vodka 的安装目录指到一个空目录，点「用本地包」：列表里**只有** `vodka-win64.zip`（400 KB · 26/12/14 02:4x · 「文件名里有 vodka」· 完整路径），xess-big.zip 已被过滤。
- 点「用这个安装」：3 个文件覆盖完成，卡片显示「已用本机的包覆盖 3 个文件 · 旧文件已备份到 updates\backup-20261214-024607」，按钮变「已安装」。
- 测完把配置改回 E:\Vodka，临时目录与备份都已清掉。

> 玩家的自救顺序现在是：再点一次「立即更新」（能续传）→ 失败时自动列本机包 → 都不行才需要手动把包放进 updates 目录。
## 下载

| 文件 | 大小 | 字节 | SHA-256 |
| --- | --- | --- | --- |
| GTA6LeiMengLauncher-v1.34.15-win-x64-standalone-single.exe | 101.0 MB | 105,871,048 | c70539c1068ef9e5b4c72641760b1de82260da50f9273e88e31b5b0b9915db7f |
| GTA6LeiMengLauncher-v1.34.15-win-x64-standalone.zip | 99.2 MB | 104,040,565 | c684822000edd6c2c3f4eac53397673fd79e028e112a4c2c7c91573bb7aaef76 |
| GTA6LeiMengLauncher-v1.34.15-win-x64-fx.zip | 38.3 MB | 40,159,961 | 3ab347c845b18fc07b865898bcffcf3f90cada4a9eefb4457dd2d94a2c83231c |
| GTA6LeiMengLauncher-v1.34.15-SHA256SUMS.txt | 353 B | 353 | 就是上面三个的清单 |

三种装法怎么选：

- **最省事**：`...-standalone-single.exe` —— 自包含单文件，双击直接跑，不用装 .NET、不用解压（100.9 MB）。首次启动会把它自己解到 %TEMP%\.net 下，冷启动比目录形态慢 2-4 秒。
- **目录形态**：`...-standalone.zip` —— 自带 .NET，解压双击即用；自更新检测到整目录时会继续走这份（99.2 MB）。
- **最小体积**：`...-fx.zip` —— 单文件但依赖 .NET 8 Desktop Runtime，装过 .NET 的机器上只有 38.2 MB。
- **校验**：`...-SHA256SUMS.txt` —— 三个包的 sha256 清单，下完可以 `certutil -hashfile 文件名 SHA256`（Windows）或 `sha256sum -c` 比对。

> 自更新按安装形态取包（v1.34.0 起）：整目录拿 `-standalone.zip`，框架依赖单文件拿 `-fx.zip`，自包含单文件拿 `-standalone-single.exe`。
> 升级前会把当前 exe 备份进 `updates\backup\`，出问题在关于页「版本还原」里挑回来。

## 升级注意

- exe 从 36.2 MB 变成 53.4 MB —— 多出来的是 vodka 的 16.4 MB 官方包（内嵌，玩家不用自己下）；standalone 包因此到 99.1 MB。
- 启动方式会从 larp 一次性迁到 vodka（只在 vodka 已装时迁移，之后你在下拉里选什么就一直是那个）。
- 老版本的 input.schemes.json / larp 的 controls.ini 不受影响，键位照旧。

## 已知限制

- vodka 自己的启动器没有命令行分页参数，三个按钮只是把它打开并在状态栏提示点左侧哪一栏。
- 三档帧率是按本机综合分推算的（不是实测帧数），用来横向比层与看趋势。
- 自定义兼容层的安装目录仍在「添加层」时确定，页面上会给提示。
- 键位同步按钮删了，但「编辑按键 → 保存」仍会把键位写回 larp 的 controls.ini。

## 第四批界面反馈（同一版本 1.33.8 · 用户 m33677）

| 你的反馈 | 现在的行为 |
| --- | --- |
| ① 开源兼容层每层的 5 个按钮，按模组管理器「修改器 / 联机工具」那 5 个按钮的顺序排 | 兼容层更新条改成同一顺序：**安装位置｜检查更新｜立即更新｜历史版本｜还原上个版本**（和工具卡完全一致，从右往左摆） |
| ② 关于启动器里「内置修改器」的状态全部改成已安装 | Darner 修改器 / Kerosene 修改器 / Menyoo 联机修改器 三格状态统一显示「已安装」（不再出现「待启用」「已装 N/M 层」） |
| ③ 今天改过的版本统一 v1.33.8 | 版本仍是 1.33.8 / 1.33.8.0（程序、关于页、左下、右下） |
| ④ 启动游戏吧 / 开源兼容层选 Vodka 启动会弹窗后闪退，要绑定原生启动器的开始游戏 | 真因不是 vodka 本体：配置里的 vodka 目录被写成了 `E:Vodka`（盘符后面少了根反斜杠），Path.Combine 拼出的是「E 盘当前目录下的 Vodka\vodka.exe」→ File.Exists 为假 → 侧栏显示「缺失」，点启动只弹一句「没找到 vodka.exe」就退出。现在：① 默认值改回 `E:\Vodka`；② 读配置时统一把「盘符 + 缺根反斜杠」的路径补回来（GameDir / 各层目录 / ToolHomes 都覆盖）；③ 启动前自愈，配置指错就按 home → E:\Vodka → 其他常见位置找一遍并写回；④ 真找不到 vodka.exe 时不再干弹窗，直接把 vodka 原生启动器打开，让你在「开始游戏」页点一下。实测点「启动游戏」→ vodka.exe 正常起、编译管线进度条在走，不再闪退 |
