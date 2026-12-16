# HAKONIWA 云上箱庭

> 一庭云影，半盏清欢。

HAKONIWA 云上箱庭是一间漂浮在云端的单人 3D 小屋：木地板、暖灯、唱片机、窗边轻轻摇晃的玻璃风铃，以及傍晚铺满云海的晚霞。  
使用 Unity 6 + URP 制作，所有自定义设置（音量、环境音、动作配置、画质档位、模型选择与姿态等）均以轻量方式保存在本机。

- GitHub：<https://github.com/NoIX-09/Hakoniwa>
- 博客：<https://noix09.com/zh-CN/blog/hakoniwa/>
- 作品页：<https://noix09.com/zh-CN/works/hakoniwa/>

## 功能特性

- **两阶段天空与天气**：黄昏晚霞（Poly Haven CC0 HDRI）与程序化星夜（月亮、月晕、银河、三层星点）；面板“天气”页可选择城市获取实时天气（Open-Meteo，失败回退 MET Norway），支持晴 / 细雨 / 雪 / 多云 / 雾与真实天气、时间联动。
- **漫游与镜头**：第三人称点击寻路 / 摇杆移动，第一人称漫游；墙、屋顶与树会按遮挡自动淡出；支持缩放、视角切换、双指捏合。
- **场景交互**：电视面板、唱片机、落地灯、云朵坐垫、碗形坐垫、桌上的小笼包与热茶、可拨响的风铃。进场时角色默认坐在云朵坐垫上。
- **动作系统**：等待模型载入后默认坐姿；支持挥手、坐下、跳舞、游戏、喝水、吃东西、唱歌；动作列表、待机随机动作与触发点动作可在面板配置并持久化。
- **声音**：运行时程序化生成 5 首内置 BGM（内置八音盒 / 午后微风 / 星夜 / 檐下细雨 / 暖炉）与环境音（风、雨、雪、风铃、脚步、布料、蒸汽等），不随仓库分发音频；支持本地 `Music` 文件夹曲目（mp3 / ogg / wav）；播放模式可选 顺序 / 列表循环 / 单曲循环 / 随机，播放列表支持勾选启用、全选 / 全不选、上下调整顺序并自动保存；音乐与提示音音量、环境音音量、静音状态分别可调。
- **统一面板**：点击电视或 HUD 按钮打开磨砂玻璃面板，页面包括首页、天气、模型、动作、音乐、图库、关于、设置；窄屏 / 竖屏会按宽度重新计算缩放并重建布局。
- **画面档位**：光效、阴影、粒子效果各自提供 低 / 中 / 高 三档，可在“设置”页实时切换并自动保存；支持“恢复默认”。
- **移动端适配**：横屏自动旋转、触控点击 / 拖动视角 / 双指缩放、屏幕虚拟摇杆、触屏操作提示与默认较省性能的画质档位。
- **图库**：`P` / `F12` 截图并保存在本机 `Photos` 文件夹。
- **角色模型槽**：支持从本机 `Models` 目录或 `Resources/Models` 加载自备 `.glb / .gltf / .vrm` 模型；支持旋转、缩放、重置与选择记忆。

## 操作说明

### 桌面端

| 操作 | 说明 |
| --- | --- |
| `W` / `A` / `S` / `D` 或方向键 | 移动 |
| 左键点击地面 / 可交互物体 | 寻路或交互 |
| 左键拖动 | 旋转视角（第一人称下为转动视线） |
| 滚轮 | 缩放 |
| `V` | 切换第一 / 第三人称 |
| `T` | 切换时间模式（自动 / 黄昏 / 夜），选择会被记住 |
| `Y` | 切换天气 |
| `P` 或 `F12` | 截图保存到图库 |
| 面板 → 天气 | 选择城市、切换自动 / 黄昏 / 夜、手动演示天气或跟随实时天气 |
| 面板 → 音乐 | 播放 / 暂停 / 切歌，切换播放模式，勾选曲目与调整播放顺序 |
| HUD 右上角电源键（首页键右侧） | 退出应用 |
| `Esc` | 关闭面板 |

### 移动端

- 左侧虚拟摇杆：移动；也可以直接点击地面让角色寻路。
- 单指拖动空白区域：旋转视角 / 第一人称转动视线。
- 单指点按可交互物体：交互。
- 双指捏合：缩放。
- 右上角 HUD 按钮与面板内按钮均可触控；手机默认只允许左右横屏自动旋转。

## 画面设置与持久化

“设置”页包含三个独立档位，修改后立即生效并写入 `PlayerPrefs`：

| 档位 | 光效 | 阴影 | 粒子效果 |
| --- | --- | --- | --- |
| 低 | 关闭泛光 / 暗角 / SSAO / 实时反射探针，渲染比例 0.85，MSAA 关闭，低抗锯齿 | 阴影距离 12，1 级级联，主光 / 附加光阴影 1024，关闭附加光阴影与软阴影 | 密度 30% |
| 中 | 保留泛光 / 暗角 / SSAO（强度约 62%）与定时反射探针，渲染比例 1.0，MSAA 2x，FXAA | 阴影距离 18，2 级级联，主光 / 附加光阴影 2048，软阴影开启 | 密度 65% |
| 高 | 完整泛光、暗角、SSAO、实时反射探针，渲染比例 1.15，MSAA 4x，SMAA High | 阴影距离 26，4 级级联，主光 / 附加光阴影 4096，软阴影开启 | 密度 100% |

持久化内容（`PlayerPrefs`）：

- 音乐音量、静音状态、环境音音量：`Hakoniwa.Audio.*`
- 播放模式与播放列表（启用状态 / 排序）：`Hakoniwa.Audio.PlayMode` / `.Playlist.Disabled` / `.Playlist.Order`
- 动作列表随机开关与触发点动作：`Hakoniwa.Action.Random.*` / `Hakoniwa.Action.Trigger.*`
- 画面档位：`Hakoniwa.Quality.Lighting` / `.Shadows` / `.Particles`
- 时间模式：`Hakoniwa.Sky.TimeMode`
- 实时天气城市：`Hakoniwa.Weather.City`
- 模型选择、旋转与缩放：`Hakoniwa.Model.Selected` / `.Yaw` / `.Scale`

桌面端默认“光效 / 阴影 / 粒子 = 高”；手机端默认“中 / 中 / 低”。

## 项目结构

```text
Hakoniwa/
├── Assets/
│   ├── Art/
│   │   ├── 3DAssets/        # 3dassets.dev CC0 家具与坐垫模型
│   │   ├── Animations/      # 运行时场景动画片段（CloudMobilePop）
│   │   ├── Fonts/           # 字体许可说明
│   │   ├── Grab3D/          # Grab3D CC0 模型（樱花树、方桌、电视、窗帘、石灯笼等）
│   │   ├── Kenney/          # Kenney CC0 家具模型
│   │   ├── Materials/       # 运行时 / 场景使用的材质与粒子贴图
│   │   ├── Props/Furin/     # 日式玻璃风铃模型、合并动画与 CC-BY 许可
│   │   ├── Settings/        # URP 后处理 Volume Profile
│   │   ├── Sky/             # 黄昏 HDRI
│   │   ├── UI/              # 图标字体、许可文本与玻璃 UI 贴图
│   │   └── Yoiyami/         # 宵闇素材庫 CC0 房屋构件、纸墙纹理与云朵坐垫
│   ├── Resources/Models/    # 本地模型槽占位说明（模型文件不入库）
│   ├── Scenes/Hakoniwa.unity
│   ├── Scripts/
│   │   ├── Core/            # 输入、设置、交互、寻路、墙体淡出等基础模块
│   │   ├── Character/       # 角色控制、动画驱动、模型槽与脚步
│   │   ├── World/           # 天空、天气、音频、风铃、桌面交互等
│   │   ├── UI/              # 电视面板、UI 工具、HUD、移动端控件
│   │   └── Settings/        # 光效 / 阴影 / 粒子画质控制器
│   ├── Settings/            # URP 管线与渲染器资产
│   ├── Shaders/             # 星夜天空盒与磨砂玻璃着色器
│   └── StreamingAssets/Models/  # 构建后模型槽占位说明（模型文件不入库）
├── Packages/                # Unity 包依赖（URP、Input System、glTFast 等）
├── ProjectSettings/         # Unity 项目设置
├── .gitignore               # 忽略生成目录、本地模型、音频与本地脚本
├── README.md
└── THIRD_PARTY_NOTICES.md   # 第三方素材来源与许可证清单
```

> 本地角色模型、BGM / 音频文件不进入仓库；详细说明见下文与 `.gitignore`。

## 运行与构建

1. 使用 Unity **6000.3.28f1** 打开项目。
2. 加载 `Assets/Scenes/Hakoniwa.unity` 并运行。
3. 打包前请确认 `ProjectSettings` 中的平台、分辨率与签名配置符合目标设备要求。

### 构建产物（v1.0.0）

以下目录由 Unity 在本地生成，已被 `.gitignore` 忽略、不进入仓库；发布包中不含自备模型与音频文件：

| 平台 | 路径 | 说明 |
| --- | --- | --- |
| macOS | `Builds/macOS/Hakoniwa.app` | Universal（x86_64 + arm64），macOS 12+，ad-hoc 签名 |
| Windows | `Builds/Windows/Hakoniwa.exe` | Windows 64-bit，Mono 后端 |
| WebGL | `Builds/WebGL/index.html` | 需通过 HTTP 服务访问，使用 Brotli（`.br`）压缩 |

本地资源约定：

- 角色模型放在 `Application.persistentDataPath/Models`、`Assets/StreamingAssets/Models` 或 `Assets/Resources/Models`；角色模型为使用者自备素材，仅保留在本机，不随仓库分发，请自行确认模型授权。
- 自定义音乐放在 `Application.persistentDataPath/Music`，或在音乐页点击“文件夹”打开。
- 截图保存在 `Application.persistentDataPath/Photos`。

## 素材与许可证

- 完整第三方素材来源、作者、许可证与本地修改说明见 **[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)**。
- 第三方素材许可原文保存在各自目录的 `LICENSE-*.txt` / `OFL.txt` 中；其中日式玻璃风铃为 **CC-BY 4.0**，需要保留作者署名（ferofluid / Sketchfab）。
- 声音与角色模型：音频由运行时程序化生成，仓库不分发；角色模型由用户自备并仅存于本机，需自行确认模型授权。
- 除上述第三方素材外，本项目原创代码与原创内容采用 **[MIT License](LICENSE)**；第三方素材仍遵循各自许可证（见 `THIRD_PARTY_NOTICES.md`）。
