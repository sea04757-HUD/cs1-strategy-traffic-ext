# Strategy Traffic Relief Extension (StrategyTrafficExtMod)

《城市：天际线》一代（CS1）**轻量级、零 Harmony** 防堵车扩展 Mod，可与 [TM:PE](https://github.com/CitiesSkylinesMods/TMPE)（MIT）和平共存，专为配合 StrategyBridgeMod (Core) 与 AI 策略指挥台设计。

## 玩家直接安装（无需编译）
1. 下载本仓库 elease/StrategyTrafficExtMod-v1.0.0.zip（或直接复制 elease/StrategyTrafficExtMod/ 文件夹）。
2. 将 StrategyTrafficExtMod 文件夹放入游戏本地 Mod 目录：
   %LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\
   最终路径示例：
   %LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\StrategyTrafficExtMod\StrategyTrafficExtMod.dll
3. 启动游戏，在 **内容管理器 → 模组** 中同时勾选启用：
   - Strategy Bridge Mod (Core)（核心桥接 Mod）
   - Strategy Traffic Relief Extension（本防堵车扩展 Mod）

> **说明**：本版本暂不含独立游戏内 UI 面板，通过核心桥接 Mod 与外部策略指挥台联动生效；卸载或关闭本扩展后，核心 Mod 与存档均不受任何影响。

## 核心特性
- **零 Harmony、超轻量**：不改写原版寻路与变道 AI，随时可开可关，零坏档风险。
- **与 TM:PE 安全共存**：纯反射软探测 TM:PE（零编译期依赖），自动保护 TM:PE 定时与手动红绿灯；检测到 TM:PE 时，死锁车辆疏通默认让位（可手动覆写）。
- **实时拥堵热点诊断**（summary.extensions.traffic）：上报全城平均通畅度、拥堵路段数、停滞车辆数与 Top 8 堵点坐标/红绿灯状态。
- **冗余红绿灯治理**（ext_traffic_optimize_lights）：清理支路冗余红绿灯，按切向夹角准确识别并保留主干道十字路口，默认保留玩家手动设置的 CustomTrafficLights。
- **死锁车辆限量疏通**（ext_traffic_clear_stuck）：正向白名单仅处理长期卡死的普通私家车（排除应急/公交/装卸/拖挂车），按阻塞程度优先清理堵点车头，内置 15 秒冷却保护。

## 开发者自行编译
`powershell
# 如游戏不在默认路径，先设置环境变量：
 = "D:\SteamLibrary\steamapps\common\Cities_Skylines"
powershell -ExecutionPolicy Bypass -File build.ps1 -Deploy
`

## 开源协议
MIT License（见 [LICENSE](./LICENSE)）。
