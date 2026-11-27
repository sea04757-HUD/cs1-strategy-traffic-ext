# 城市天际线 1 · 轻量防堵车 Mod（Strategy Traffic Relief）

《城市：天际线》一代（CS1）**零前置依赖、零 Harmony** 的轻量级防堵车 Mod：**单装即可直接在游戏内使用**，与 [TM:PE](https://github.com/CitiesSkylinesMods/TMPE)（MIT）和平共存；若同时安装了 `StrategyBridgeMod (Core)`，还会自动解锁 AI 策略指挥台联动。

## 为什么做这个 Mod？
- **不替代、不冲突 TM:PE**：不改写原版寻路与变道 AI，零 Harmony 注入，随时可启用/卸载，无坏档风险。
- **开箱即用**：不需要任何前置 Mod，装好进城就能在游戏原生“选项”面板里一键治堵。
- **精准不误伤**：通过相邻主干道的切向夹角识别真正的“主干道十字路口”并保留红绿灯，只清支路冗余红绿灯；死锁疏通仅针对长期卡死的普通私家车，绝不误删应急车、公交车、货车或拖挂车。

## 玩家直接安装（无需编译）
1. 在右侧 **Releases**（或本仓库 [`release/StrategyTrafficExtMod-v1.1.0.zip`](./release/StrategyTrafficExtMod-v1.1.0.zip)）下载最新压缩包并解压。
2. 将解压出的 `StrategyTrafficExtMod` 文件夹复制到游戏本地 Mod 目录：
   `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`
   （确认最终路径为 `...\Addons\Mods\StrategyTrafficExtMod\StrategyTrafficExtMod.dll`）
3. 启动游戏，在 **内容管理器 → 模组** 中勾选启用 **Strategy Traffic Relief Extension**。
4. 载入任意存档后，打开游戏 **选项 → Strategy Traffic Relief Extension** 即可使用：
   - **一键清理全城支路冗余红绿灯**（自动保留主干道十字路口与你手动设置的红绿灯）；
   - **一键应急疏通长期死锁私家车**（单次最多 15 辆，内置 15 秒冷却）；
   - 可选开启 **载入存档后自动清理一次** 或 **每 45 秒后台防堵疏通**（均默认关闭）。

## 与 TM:PE 共存机制
- 通过纯反射软探测 TM:PE（零编译期依赖）。
- 检测到 TM:PE 时，自动保护 TM:PE 的定时信号灯（Timed Traffic Lights）与手动信号灯；
- 死锁车辆疏通默认向 TM:PE 让位（尊重 TM:PE 的禁止车辆消失设置），可在选项面板中按需切换。

## 可选联动：AI 策略指挥台
如果你同时启用了 `StrategyBridgeMod (Core)`，本 Mod 会自动注册：
- 只读拥堵热点报告（`summary.extensions.traffic`：全城平均通畅度、拥堵路段数、Top 8 堵点坐标与红绿灯状态）；
- 受控治堵指令（`ext_traffic_optimize_lights`、`ext_traffic_clear_stuck`）。

## 开发者自行编译
```powershell
# 如游戏不在默认 Steam 目录，先设置环境变量：
$env:CS1_GAME_DIR = "D:\SteamLibrary\steamapps\common\Cities_Skylines"
powershell -ExecutionPolicy Bypass -File build.ps1 -Deploy
```

## 开源协议
MIT License（见 [LICENSE](./LICENSE)）。
