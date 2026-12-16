# 第三方素材与许可证清单

本项目使用的第三方美术资源均来自公开可商用素材站；许可证原文保存在 `Assets/Art/**/LICENSE-*.txt` 与 `Assets/Art/Fonts/OFL.txt`、`Assets/Art/UI/Icons-LICENSE.txt` 中。若本清单与原始许可文本存在差异，以原始许可文本为准。

> 说明：角色模型（含本地自备模型）与音频文件不随本仓库分发；音频由运行时程序化生成，角色模型由使用者在本机自行提供并自行确认授权。

## 需要署名（CC-BY 4.0）

| 素材 | 作者 / 来源 | 许可证 | 本地修改与用途 |
| --- | --- | --- | --- |
| `Assets/Art/Props/Furin/JapaneseFurin.glb`（Japanese Furin Outdoor Decorative With Animation） | ferofluid（<https://sketchfab.com/ferofluid>），来源 <https://sketchfab.com/3d-models/japanes-furin-outdoor-decorative-with-animation-0dae2e472e864c9aa90a16c3aa3a9015>，经 Objaverse 1.0 副本获取 | [CC-BY 4.0](https://creativecommons.org/licenses/by/4.0/) | 将模型自带的 3 段动画合并为单条循环动画 `JapaneseFurinCombined.anim`；场景中按 3 个不同大小实例挂在右前屋檐下。许可原文见 `Assets/Art/Props/Furin/LICENSE-japanese-furin.txt`。 |

## 字体与图标

| 素材 | 作者 / 来源 | 许可证 | 许可原文 |
| --- | --- | --- | --- |
| Material Icons（`Assets/Art/UI/Fonts/MaterialIcons-Regular.ttf`） | Google | Apache License 2.0 | `Assets/Art/UI/Icons-LICENSE.txt` |
| 霞鹜文楷 LXGW WenKai 许可说明 | LXGW（<https://github.com/lxgw/LxgwWenKai>） | SIL Open Font License 1.1 | `Assets/Art/Fonts/OFL.txt`（当前构建未随包分发该字体文件，界面中文使用系统字体） |

## CC0 1.0 公有领域素材（无需署名）

以下素材均声明为 **CC0 1.0 Universal**，可自由用于个人与商业项目，无需署名；此处列出以便追溯来源。

| 目录 / 文件 | 来源与作者 | 本地修改 |
| --- | --- | --- |
| `Assets/Art/Sky/SunsetSky.hdr` | Poly Haven — `qwantani_sunset_puresky`（<https://polyhaven.com/a/qwantani_sunset_puresky>） | 用作黄昏阶段天空 HDRI；许可见 `Assets/Art/Sky/LICENSE-sky.txt`。 |
| `Assets/Art/Grab3D/CherryBlossomTree.glb` | Grab3D — Cherry Blossom Tree（<https://grab3d.com/models/nature/cherry-blossom-tree/>） | 树冠烘焙叠加为 5 层错角树冠（单一网格、整体虚化）；许可见 `LICENSE-cherry-blossom-tree.txt`。 |
| `Assets/Art/Grab3D/bamboo-steamer-basket.glb` | Grab3D — Bamboo Steamer with Bao Buns（<https://grab3d.com/models/food/bamboo-steamer-basket/>） | 桌面主体摆件；许可见 `LICENSE-bamboo-steamer-basket.txt`。 |
| `Assets/Art/Grab3D/coffee-table-square.glb` | Grab3D — Coffee Table（<https://grab3d.com/models/furniture/coffee-table/>） | 去掉下层薄荷绿搁板并改为方形轮廓；许可见 `LICENSE-coffee-table.txt`。 |
| `Assets/Art/Grab3D/clouds-no-stand.glb`、`cloud-platform.glb` | Grab3D — Clouds / Cloud Platform（<https://grab3d.com/models/nature/clouds/>、<https://grab3d.com/models/nature/cloud-platform/>） | 去掉展台细木杆与圆脚；用作浮岛云层与地基云；许可见 `LICENSE-clouds.txt`、`LICENSE-garden-props.txt`。 |
| `Assets/Art/Grab3D/curtains-apricot.glb` | Grab3D — Curtains（<https://grab3d.com/models/furniture/curtains/>） | 重新着色为杏色奶茶窗帘；许可见 `LICENSE-garden-props.txt`。 |
| `Assets/Art/Grab3D/stone-lantern.glb` | Grab3D — Stone Lantern（<https://grab3d.com/models/props/stone-lantern/>） | 庭园前景石灯笼；许可见 `LICENSE-hedge-lanterns.txt`。 |
| `Assets/Art/Grab3D/television-wall.glb`、`wall-clock-warm.glb`、`turntable-warm.glb` | Grab3D Cozy Home / Electronics Kit（<https://grab3d.com/>） | 电视去掉底座仅保留壁挂面板；时钟与唱片机调整为暖木色；许可见 `LICENSE-cozy-electronics.txt`。 |
| `Assets/Art/3DAssets/sofa-pets.glb`、`floor-lamp-warm.glb`、`tv-unit-warm.glb`、`bowl-cushion-milktea.glb`、`flat-rock-slab.glb`、`stone-floor-slab.glb` | 3dassets.dev（Cozy Home Interiors / Enchanted Harp Garden / Stylized Trees and Rocks Kit / Pets and Companions HD / Andean Terraces 等） | 家具改色为奶油布艺与暖棕木色；各模型来源链接与许可见 `Assets/Art/3DAssets/LICENSE-*.txt`。 |
| `Assets/Art/Yoiyami/ModularHouse/*.glb`、`kumo_zabuton_milktea.glb` | 宵闇素材庫 / Yoiyami Asset Vault — Modular Japanese House 60，作者 イケハヤ / ikehaya | 组合为箱庭的墙、地板、栏杆、窗与云朵坐垫；模型来源链接见 `Assets/Art/Yoiyami/LICENSE-modular-house.txt`。 |
| `Assets/Art/Yoiyami/Paper001_Color.jpg`（及由它重着色的墙纸 / 地板图集） | ambientCG — Paper001（<https://ambientcg.com/a/Paper001>） | 用作和纸墙纸与纹理叠色；许可见 `Assets/Art/Yoiyami/LICENSE-paper.txt`。 |
| `Assets/Art/Kenney/Furniture/pottedPlant.glb`、`rugRound.glb` | Kenney — Furniture Kit 2.0 / Nature Kit 2.1（<https://www.kenney.nl>） | 盆栽与圆毯（圆毯重设为奶白 / 浅灰）；许可见 `Assets/Art/Kenney/LICENSE-furniture.txt`、`LICENSE-nature.txt`。 |

## 项目自身代码与程序化内容

- `Assets/Scripts/**`、`Assets/Shaders/**`、运行时生成的 UI 贴图、程序化天空 / 音频、场景布局与构建逻辑为本项目原创内容。
- 除第三方素材各自的许可证外，本项目原创代码与原创内容采用 MIT License（见根目录 `LICENSE`）；第三方素材不适用 MIT，仍遵循各自许可证。
- 第三方素材的修改版本（如合并动画、重着色模型）仍遵循原素材许可证；CC-BY 素材的署名要求同样适用于修改后的版本。
