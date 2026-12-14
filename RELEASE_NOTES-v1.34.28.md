# v1.34.28 — 存档自动刷新、导出/导入支持全部或单个

## 这一批做两件事

1. **游戏内删除/新增存档后，启动器存档列表自动同步**
   - 存档管理器页打开期间用 FileSystemWatcher 监听所有层的存档数据根（递归），游戏里删档、存档、新增槽都会触发刷新（800ms 去抖）。
   - 刷新只重读槽列表并保留当前选中项（按「容器 + 槽」恢复选择），不会打断详情与列表操作；切到别的页面会停止监听，回到本页重新开始。
   - 实测：把真实槽目录临时改名模拟游戏内删档，约 1 秒内列表从 4 个槽变为 3 个；改回后自动恢复为 4 个槽并保持原来的选中项。

2. **导出 / 导入支持「全部存档」或「单个存档槽」**
   - 点「导出存档」或「导入存档」后先弹出范围选择窗：第一行是「全部存档（N 个槽，整份容器）」，下面逐条列出每个槽（SARC 编号 · 槽名 · 时间）。
   - 导出全部：把整个存档容器压缩成 zip（含所有槽与设置文件）；导出单个：只压缩该 SARC 槽目录。
   - 导入全部：先自动备份当前整份容器，再用 zip 整份覆盖；导入单个：只覆盖 zip 里选中的那个槽，其它槽与设置文件保持不动；每次导入前都自动备份。
   - 兼容旧的整容器 zip 与单槽 zip（自动识别顶层目录包裹）；PS5 存档容器（PPSA / sdimg）继续拦截并提示；解压带路径穿越校验。
   - 范围弹窗按钮文案改为「SARC0000 · 存档槽 1 · 26/12/06 09:16」，在 150% 缩放下也能完整显示。

## 实测

- 启动器运行环境：Windows x64，.NET 8，E:/GTA6LeiMengLauncher/GTA6蕾萌启动器.exe（1.34.28.0）。
- 核心逻辑自测全部通过：ExportSlots 单槽/全部、InspectSaveZip 单槽/整容器/PS5 拒绝/非法 zip、ImportSlot 单槽/从整容器 zip/不改其它槽、ImportAll 全容器恢复、每次导入自动备份、浅层与无包裹 zip。
- 界面实测：打开存档管理器列出 4 个槽（SARC0015 自动保存、SARC0002 存档槽 3、SARC0001 存档槽 2、SARC0000 存档槽 1）；导出范围弹窗与导入范围弹窗均正常显示；真实槽目录改名后列表自动刷新为 3 个槽，改回后恢复 4 个槽。

## 下载

- GTA6LeiMengLauncher-v1.34.28-win-x64-standalone-single.exe — 105,904,907 B（101.0 MB），自包含单文件
- GTA6LeiMengLauncher-v1.34.28-win-x64-standalone.zip — 104,437,503 B（99.6 MB），自带 .NET 的目录形态
- GTA6LeiMengLauncher-v1.34.28-win-x64-fx.zip — 40,126,122 B（38.3 MB），需 .NET 8 Desktop Runtime
- GTA6LeiMengLauncher-v1.34.28-SHA256SUMS.txt

~~~
f82050472366a2120ea6e8aee5da384c25d8ca05626db949eaeca3246813d73f  GTA6LeiMengLauncher-v1.34.28-win-x64-fx.zip
379ded0b90500c75f7d858ed5661fc23202f395d5e9ce300a83248a50d62d66c  GTA6LeiMengLauncher-v1.34.28-win-x64-standalone.zip
019e8c0e0dd6df91c480fa66575fce0febb0d0e1ee380dba6ca7814fcd02b482  GTA6LeiMengLauncher-v1.34.28-win-x64-standalone-single.exe
~~~

## 从 v1.34.27 升级

直接替换启动器 exe（或整目录覆盖）即可；存档容器与配置无需迁移。
