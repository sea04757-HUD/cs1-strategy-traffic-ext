# Strategy Traffic Relief Extension (`StrategyTrafficExtMod`)

《城市：天际线》一代（CS1）**轻量级、零 Harmony** 防堵车 Mod：**普通玩家可单独安装开箱即用**，同时可与 [TM:PE](https://github.com/CitiesSkylinesMods/TMPE)（MIT）和平共存，并在安装 `StrategyBridgeMod (Core)` 时自动联动 AI 策略指挥台。

## 玩家直接安装（无需编译、无需前置 Mod）
1. 下载本仓库 [`release/StrategyTrafficExtMod-v1.1.0.zip`](./release/StrategyTrafficExtMod-v1.1.0.zip)（或在右侧 **Releases** 下载）并解压。
2. 将解压出的 `StrategyTrafficExtMod` 文件夹放入游戏本地 Mod 目录：
   `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`
   最终路径示例：
   `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\StrategyTrafficExtMod\StrategyTrafficExtMod.dll`
3. 启动游戏，在 **内容管理器 → 模组** 中勾选启用 **Strategy Traffic Relief Extension**。
4. 载入城市后，在游戏 **选项 → Strategy Traffic Relief Extension** 中即可：
   - 点击 **一键清理全城支路冗余红绿灯**（保留主干道十字路口与手动红绿灯）；
   - 点击 **一键应急疏通长期死锁私家车**；
   - 按需开启 **载入存档时自动清理一次** 或 **每 45 秒后台死锁疏通**（默认关闭，完全由玩家掌控）。

## 核心特性
- **可独立使用 + 自动联动**：零前置依赖，单装即可通过游戏内选项面板使用；若同时安装了 `StrategyBridgeMod (Core)`，会自动注册扩展接口供外部 AI 指挥台读取堵点与执行治堵。
- **零 Harmony、超轻量**：不改写原版寻路与变道 AI，随时可开可关，无坏档风险。
- **与 TM:PE 安全共存**：纯反射软探测 TM:PE（零编译期依赖），自动保护 TM:PE 定时与手动红绿灯；检测到 TM:PE 时，死锁车辆疏通默认让位（可在选项中自由切换）。
- **精准识别主干道十字路口**：按相邻 ≥4 车道路段的切向夹角判定真正的主干道相交，避免把单条主干道的 T 字口误判成大路口。
- **死锁车辆正向白名单**：仅处理长期卡死的普通私家车（排除应急、公交、装卸与拖挂车），按阻塞程度优先清理堵点车头，内置 15 秒冷却保护。

## 开发者自行编译
```powershell
# 如游戏不在默认路径，先设置环境变量：
$env:CS1_GAME_DIR = "D:\SteamLibrary\steamapps\common\Cities_Skylines"
powershell -ExecutionPolicy Bypass -File build.ps1 -Deploy
```

## 开源协议
MIT License（见 [LICENSE](./LICENSE)）。
