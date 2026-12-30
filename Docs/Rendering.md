# 战斗渲染技术记录

## 基线与入口

项目使用 URP、Linear 色彩空间。GraphicsSettings 定义默认管线，QualitySettings 各档可覆盖。色板是 sRGB 设计值，不直接当作线性光强使用。见 [美术规范](ArtDirection.md)。

正式入口为 StartState → 选装 → BattleState。DreamArenaSet 引用地图预制体，场景本身不代表最终地面材质。不要用 BattleState_test 的灯光判断正式效果。

## 第一轮：环境补光

`Assets/Scenes/BattleState.unity` 的 RenderSettings 使用 Flat（m_AmbientMode 3），将 m_AmbientSkyColor 从 (0.35, 0.37, 0.42) 调到 (0.48, 0.53, 0.68)，Alpha 保持 1。目标是让背光面偏蓝紫，不对整屏染色。仅影响使用该环境光的表面，Unlit、烘焙光照或运行时覆盖可能使差异不明显。回退时只恢复该颜色。

## 第二轮：DreamToy 软胶牌身

基线为 Unity 2022.3.34f1c1 / URP 14.0.11，目标为 Forward 下的不透明动态物体。`Assets/shader/DreamToy.shader` 在 Inspector 中显示为 `MyShader/DreamToy`。用主光包裹漫反射、带冷色的间接光、宽高光和视角边缘光表现软胶。附加光只参与漫反射。共用 UnityPerMaterial 布局，提供前向、投影、深度和深度法线通道。不提供透明裁切、法线贴图、金属反射或烘焙光照贴图支持，不要全局替换 Lit。

### 接入范围

`Assets/Resources/Prefab/Map/DominoMaterials/Clockwork/` 下的 `Ivory.prefab → Visual/Body` 使用独立的 `IvorySoft.mat`。DominoPool 实例化预制体后，DominoPiece 通过 MaterialPropertyBlock 写 `_BaseColor`，摇摆时向白色插值。保留 `[MainColor] _BaseColor`，不要改成材质实例逐帧调色。装饰子节点、共享 WhiteBoxSurface 和代码生成的备用白盒未改。回退时只需将 Body 材质槽重新指定为 `Map/WhiteBoxSurface.mat`。

|Inspector 参数|牌身值|调整依据|
|---|---|---|
|Light Wrap|0.36|增大可提亮侧面，过大会削弱体积感|
|Shadow Tint|RGB 0.80 / 0.84 / 1|背光染色，避免纯黑|
|Smoothness|0.32|越大高光越集中，不等同于 Lit 粗糙度|
|Soft Highlight|0.11|反光过亮时先降低此项|
|Rim Strength|0.09|控制掠射角的淡蓝亮边，不改变轮廓几何|
|Rim Color|#DDF4FF|避免使用敌弹提示色|

### 样板验证

从 StartState 进入多米诺骨牌，检查北侧终点牌和后续放下的路线牌。确认 Console 无 DreamToy 编译错误，Body 材质为 IvorySoft，场景中无洋红色错误材质。比较直立、临界摇晃、倒地和对象池复用后的颜色；按 [美术规范](ArtDirection.md) 验收。用 Frame Debugger 检查有阴影光源时的投影及前向通道，比较同等牌数下的开销。

## 第三轮：地图地面、墙体与障碍物

入口分两类：前三张图由 `BattleState` 中的 `DreamArenaSet` 选择已有预制体；攀登由 `MapSceneBuilder` 生成地面和四壁并从 Resources 加载材质。以下路径均相对 `Assets/Resources/Prefab/Map/`。

|区域|实际使用的资源|本轮处理|
|---|---|---|
|Domino|`DominoMaterials/Clockwork/Walnut.mat`、`Lacquer.mat`|桌面及四壁原位换 Shader，保留木纹、贴图变换、前墙引用和装饰层|
|BlackAndWhite|`BlackAndWhite/Astrarium/Twilight.mat`、`BlueHour.mat`|各 48 格原位切换；不改 lattices 层级、顺序及隐藏墙|
|Climbing|`Climbing/Highland.mat`、`Ridge.mat`|沿用原路径和 GUID。地面和围挡共用两份材质，不涉及 SummitTrail 路线或光环|
|CockroachesSea|`CockroachesSea.prefab` → `RoomSoft/Soft*.mat`|21 份独立材质，40 个槽位：2 个地面网格、1 面实体墙、27 个道具网格、10 个柜体零件。仅替换激活房间中的目标槽位，不改共享 Coach 与第三方材质|

房间道具包括桌椅、积木、雕像、玩具车、木门、柜子及容器等。`Cabinet 1` 的框架、抽屉、深色部件分别使用 `SoftFrame`、`SoftDrawer`、`SoftHandles`。植物、双面金属件、墙画、护盾、空气墙、关闭的重复房间及背景不在替换范围。原 `_BaseMap`、平铺和偏移沿用，`SoftFloor` 平铺为 5×5。DreamToy 不采样原 Lit 法线和金属图，细节对比降低属于预期；不能直接替换透明、双面或交互 Shader。

### 参数与兼容性

`Soft Pigment` 是混合目标，`Pigment Mix` 是混入比例。先将底图乘 `_BaseColor`，再在 Linear 空间混入目标色。`Lighting Weight` 在混色结果和完整光照之间插值，最后应用雾。新参数默认混色 0、光照权重 1，保持已有 IvorySoft 路径的计算结果。没有新增纹理采样或渲染通道。

|材质类别|混色比例|光照权重|Wrap / Smoothness|高光 / 边缘光|
|---|---:|---:|---|---|
|桌面 / 攀登地面 / 房间地板|0.22 / 0.62 / 0.36|0.68|0.42 / 0.18|0.018 / 0.008|
|墙体|0.56|0.82|0.40 / 0.27|0.055 / 0.05|
|棋格|0|0.12|0.40 / 0.18|0.008 / 0|
|房间道具及柜体|默认 0.22；积木 0.08、门 0.34、柜框 0.38、抽屉 0.36、深色件 0.85|0.86|0.36 / 0.32|0.085 / 0.06|

`BlackAndWhiteRuleHandler` 在初始化、占地和联机副本更新时通过 MaterialPropertyBlock 覆盖 `_BaseColor` 和 `_Color`。DreamToy 只读 `_BaseColor`。棋格用白底图，禁止混入固定色。光照权重仅影响着色结果，不减少光照计算成本；从 Unlit 切换后重点对比 96 格同屏时的 GPU 时间。若光照妨碍判读，可先将两份棋格的 Lighting Weight 同时调为 0 复查。

### 回归检查与回退

- 从正式入口进入多米诺，观察木纹、沿墙移动及南墙镜头遮挡；黑白棋盘用主机和客户端观察同一次占格，核对颜色归属。
- 蟑螂海绕过柜体、门和积木，对比视觉边缘与实际阻挡；触发护盾并确认没有被替换。单人攀登确认四壁、途经星台与路线反馈。
- 检查 Console 的 Shader 错误；同机位比较亮暗、法线细节损失和帧时。当前仅做资源静态校验，未完成 Unity 运行及联机验收。
- 回退本轮时成组恢复六份原位材质和 `CockroachesSea.prefab` 的材质引用，再撤销 `RoomSoft` 及其元数据和本轮 Shader 参数变更。保留前一轮 IvorySoft 及 DreamToy 本体。手动重导地图预制体后需再次核对房间槽位。

## 第四轮：光与狂风恶魔

角色专用材质位于 `Assets/Material/DreamToyCharacters/`。`Assets/Resources/Prefab/Character/Light.prefab` 和 `Gale.prefab` 只在各自嵌套模型实例中覆盖 `SkinnedMeshRenderer.m_Materials.Array.data[i]`。不重新导入 FBX，不改原材质映射、骨骼、动画、武器、技能或碰撞器。引用正式角色 Prefab 的测试场景也会继承外观。若重新导出 FBX，需复核 Renderer 的本地 ID 和槽序。

|材质|槽数|Wrap / Smoothness|Soft Highlight / Rim Strength|轮廓色|
|---|---:|---|---|---|
|LightHair|4|0.40 / 0.38|0.115 / 0.23|`#DAF4FF`|
|LightBody|2|0.44 / 0.27|0.080 / 0.17|`#FFF0E5`|
|GaleBody|1|0.44 / 0.26|0.075 / 0.16|`#FFECCF`|
|GaleHair|3|0.38 / 0.36|0.105 / 0.23|`#C9F3FF`|
|GaleWoven|6|0.42 / 0.21|0.055 / 0.16|`#DBEBFF`|
|GaleHide|10|0.38 / 0.30|0.085 / 0.18|`#FFE4BF`|
|GaleFang|8|0.34 / 0.33|0.095 / 0.12|`#FFF3DC`|

### 光照与颜色通路

- 七份材质均为 `Character Rim = 1`、`Lighting Weight = 0.82`、`Pigment Mix = 0`，基础乘色白。以 `1 − saturate(N·V)` 为掠射程度，0.39 到 0.97 之间平滑提亮，向光侧压低强度。边缘色乘 `_BaseColor`，跟随阵营和受击变化。该项默认 0，场地与骨牌继续用原先的三次方衰减，无额外网格、纹理采样或绘制通道。
- Light 将 `light_toon` 的 `_MainTex` 和平铺偏移转给 `_BaseMap`，不再使用旧 Toon 的分段阴影、光照遮蔽图及暖色自发光。`body[1]` 继续使用 `Unlit/face` 和原 SDF 阴影图，重点复查脸颈明暗衔接。Gale 沿用 Body、Raiment 底图，保留脸、耳、黄铜与玉石的 19 个 Lit 槽。
- `ICharacter` 在 Awake 按 Renderer 首槽缓存颜色，再用 MaterialPropertyBlock 写入。保留 `_BaseColor` 的 Color 类型和槽序。Light 在 Solo / 联机按阵营乘色；Gale 沿用 preserveModelColors。受击闪红约 0.12 秒，连续受击重新计时。不要在绑定玩家后替换材质或另写覆盖整个属性块的脚本。

### 验证与回退

1. 在 Unity Test Runner → PlayMode 运行 `LightKeepsFaceShaderAndUsesToyMaterials`、`SoloSidesUseOriginalPlayersAndAI` 及调用 `CheckGale` 的联机用例。检查材质引用、贴图、轮廓参数与保留槽，确认 Console 无着色器错误。
2. 单机分别观察待机、走动、转身和攻击；主机与客户端对比 Light 两阵营、Gale 原色、连续受击、倒地与复活。浅色地板、深色棋盘各观察一次，确认光边不遮挡敌弹。
3. 回退时在两个模型实例中仅还原本轮材质槽覆盖，再撤回专用材质、对应测试更新和 Shader 中的角色轮廓分支。不要对整个角色执行 Revert All。静态资源核对不代表 Unity 编译、画面或联机验收通过。

## 第五轮：弹幕、命中与死亡

### 弹体和预警

`Assets/shader/DreamToyCombat.shader` 是 DreamToy 的 URP 透明分支，材质位于 `Assets/Material/DreamToyCombat/`。它用面向相机的单个 Quad 计算球面渐变、奶油色高光和抗锯齿边缘，不依赖场景光照和 Bloom。使用普通 Alpha 混合、深度测试、关闭深度写入，不额外投影。队列为星屑 3010、己方 3040、危险弹 3050；场景遮挡仍生效。不是用不透明角色 Shader 直接替换粒子。

- `Resources/Prefab/Bullet/FireBall` 和 `DreamStar` 保留根引用及 BulletGameObject，`keepModelScale = true`。前者移除循环粒子、默认拖尾和回收爆炸，后者改用内嵌星纹。配置中无拖尾或爆炸覆盖；后续不要在配置层重新打开高亮拖尾。六份逻辑弹仅禁用根 MeshRenderer，`IBullet.SetBelong` 不再为禁用的根实例化旧材质。
- 逻辑弹根缩放 0.1，Y 轴胶囊半径 0.5，水平飞行时半径 0.05。表现子 Quad 边长 0.20，Shader 将局部坐标映射到 ±2，彩壳在半径 1 截止，世界直径 0.10。外侧对比边宽按屏幕像素调整，非伤害范围；这是相机正对的读图标记，不等同于斜视胶囊投影或与玩家相交的总距离。改逻辑弹尺寸时要同步复核两份表现体和测试。
- `BulletGameObject.DistinguishBulletGameObject` 每次借出按本机角色归属重选共享材质。己方非零同归属用 FriendlyPearl，其余用 DangerPearl 或 DangerStar，找不到本机角色时保守显示危险。远端 Rent 沿用 Team 和 Model，不新增网络字段。攻击线、区域网格、地图预警位置与时间均不改。`PatternArea/Veil` 和 `Flash` 保留透明 Shader，仅降低填充 Alpha，保留原有边界和进度槽位。

### 命中、倒地和复用

`Light`、`Gale` 根各挂一个 `DreamToyFeedback`，启停时订阅/退订 `ICharacter.HitTaken`。事件发生时 HP 已更新，倒地标记尚未设置，按 `GetHP() <= 0` 选分支。正常扣血播放 0.14 秒跟随短闪，致死替换成 0.38 秒定点上浮碎片。每人只保留一个计时器和属性块；同帧连击覆盖，不按弹数实例化。`LateUpdate` 通过 `Graphics.DrawMesh` 提交单张卡片，使用缩放游戏时间，复活、状态不符或禁用时停止。`HitConfetti` 必须保留 `_TOY_BURST` 关键字。

单机及主机按实际扣血触发，副本沿用非快照 HP 下降事件；同血量、治疗、定位快照和复活不新播星屑。一次同步帧若合并多次扣血只产生一次新反馈。原受击动画、音效与闪色保持原行为。回收、超时、护盾消弹和远端裁剪不代表伤害，不能在 ReturnVisual 上补角色爆炸。

### 验收与回退

1. Test Runner → PlayMode 运行 `DreamToyCombatVisualsFollowTeamAndHealth`、`PlayerAssemblyAndDreamerPatterns`，再跑现有预警范围与联机用例。核对胶囊、弹速、回收后的敌我材质、连续扣血及倒地复活。
2. 在两端分别观察中立、己方和敌方弹；相同画质与镜头下检查星环间隙、重叠预警、浅地板和深棋格的可见性。Frame Debugger 核对四份共享材质和渲染顺序；Profiler 对比同等弹数下的透明覆盖、批次和 GC。静态检查和 C# 编译不能代替这些测量。
3. 回退时成组恢复两份表现体、六个根 Renderer、两份区域透明度和两处表现代码；只移除两个角色新增的反馈组件，保留上一轮模型槽覆盖。最后撤回特效资源及对应测试。不可对整个角色预制体执行还原。

## 第六轮：天空、云层、远山与场内环境光

### 实际渲染路径

正式战斗为正交俯视，镜头焦点受场地范围约束。背景使用各地图已有的「夜幕云海」水平网格（168 × 104，局部 Y = -7），不是 Unity Skybox。前三图位于 Moonlight；攀登的云海随单人 `SummitTrail` 生成。没实例化该预制体时仍有地面云影和环境光，不会额外生成背景。整块不透明地板会遮住云海，黑白棋盘有边缘留白，适合检查真实露空区域。

`MapSceneBuilder.BuildEnvironment` 在运行时设置 Flat 光和 `arena.ambientColor`，覆盖第一轮场景默认补光。本轮仅改 `Assets/Resources/Config/MapConfigTable.asset` 四个 ambientColor，不更改光源强度、相机、雾、场地尺寸和出生点。天光影响受光表面，不给角色、弹幕或 UI 叠加全屏滤镜。主菜单 `Night.png` 未改，四张 Cloudsea 不再引用它。

### 资源与参数

路径相对 `Assets/Resources/Prefab/Map/`。每行第一列为 `Cloudsea.mat` 所在目录，第二列为地表材质。`_SkyLayout` 顺序是世界跨度、地平线 Z、相位、风速；`_CloudMotion` 为跨度、风速、相位、强度。两组是 Vector，不要作 sRGB 颜色换算。

|云海目录|地面|跨度 / Z / 相位 / 风速|强度|环境色 RGB|
|---|---|---|---:|---|
|DominoMaterials/Clockwork|同目录 Walnut|44 / 22 / 0.64 / 0.21|0.126|0.48 / 0.46 / 0.56|
|CockroachesSeaMaterials/Moonroom|RoomSoft/SoftFloor|25 / 9 / 0.40 / 0.105|0.083|0.43 / 0.47 / 0.55|
|BlackAndWhite/Astrarium|同目录 BlueHour、Twilight|23 / 12 / 0.07 / 0.12|0.035|0.39 / 0.43 / 0.56|
|Climbing|同目录 Highland|40 / 19 / 0.31 / 0.27|0.145|0.43 / 0.51 / 0.61|

- `Assets/Material/DreamToyClouds.png`：512² RGBA 数据贴图，Linear、Repeat、Mip Maps，Alpha 不作为透明度处理。R 是云团覆盖，G 是内部柔光，B 是远山轮廓，A 是独立模糊云影。R/G/A 双轴平铺，B 横向平铺、纵向采样限制在 0.04–0.96。不要在导入时去除 Alpha 或打开 sRGB。
- `Assets/shader/DreamToySky.shader`：`MyShader/DreamToySky`，不透明、深度测试和写入，Geometry+400，复用一个已有网格。世界 XZ 渐变、两次山脊采样和两次云层采样；不同尺度及漂移速度形成纵深。非体积云，不引入摄像机或额外灯光。
- `Assets/shader/DreamToy.shader`：仅地板打开 Ground Cloud Light（`_TOY_CLOUDS`），前向片元增加一次 A 通道采样。乘色放在光照混合之后、雾之前，按朝上法线衰减，强度上限 0.18。不改原底图、UV、棋格 MPB、阴影或深度通道。两种棋格保持相同世界坐标参数；其他材质默认关闭。背景和地面使用 `_Time.y`，是本地装饰动画，不读写联机时钟或随机数，不要求跨端逐像素同步。

### 验收和回退

1. Unity 导入后在 Test Runner → PlayMode 跑 `DreamToyCloudsUseGroundOnly` 五组资源用例及 `CameraTilesBounds`、`CameraRoomBounds`、`CameraDominoBounds`、`CameraSummitBounds`。材质测试检查绑定与参数，不代表最终画面可见。
2. 4:3、16:9、21:9 下从中央移动至边角。固定机位对比 0 秒与 5 秒，检查地板和棋格接缝、露空区域的山脊和云底；联机核对占地、弹幕和前墙隐藏。用 Frame Debugger 确认非地面材质未启用云影变体，Profiler 对比同画质 GPU 帧时。
3. 如地面干扰战斗，先关闭对应材质 Ground Cloud Light；棋盘两份一起调整。完整回退时只恢复四份 Cloudsea、五份地板本轮新增属性和关键字、表中的四个环境色，再撤回天空 Shader、数据贴图、地表分支与测试。不要还原此前的软胶地面或角色材质。

## 第七轮：DreamToy UI 公共组件与页面接入

### UGUI 美术资源

`Assets/Resources/UI/DreamMenu/Toy/` 使用独立 Single Sprite，100 PPU、无 MipMap，Sliced 的 Pixels Per Unit Multiplier 设为 1。四边等距的九宫格边距：Berry / Soda / Back 30，Panel 40，Card 28，Rim 25，Tab 29，Choice / Picked 26，Meter 33，Track / Gel 8。Tick 与 Medal 为整图，供 DreamArt.customImage 使用。沿用原 Panel、Action、RoundedPanel 导入配置所在资源，不覆盖共享图。修改时保持九宫格中心纯色、顶边中点可采样，检查 16 高的滑条及窄卡片，不给背景加射线。

- `Scenes/MainMenuState` 的 StartGameBtn 在 ModeButton 上单独覆写 Berry 与深色字；联机入口用 Soda。`SelectState` 复用 ReadyCard，阵营按钮单独用 Tab。`CharactorState`、`WeaponState`、`MapState`、`PersonalMenu.prefab` 共用 Parts 下三种 PickCard 与普通、紧凑预览面。`GameOverState` 使用 ResultStat、返回及再战按钮。场景的显式 Sprite、文字色和 ColorBlock 覆盖需和预制体一起检查。不要通过 MenuPage.Open 重刷样式。
- `DreamToyButton` 仅挂在具有根 Image 的指定按钮上。用 BaseMeshEffect 在原网格追加焦点环，指针或选中事件驱动。Time.unscaledTime 驱动按压 60 ms 下沉 3 单位，120 ms 回弹，静止不持续标脏。只处理底图顶点，不移动 RectTransform、文字、滑条或点击区域，不主动提交点击。选中勾和内框仍由 SelectionCard.Highlight 控制；只有三个难度按钮使用 SpriteSwap 的 Disabled Sprite 表示已选。
- `BattlePanel.prefab` 的 Player、Mission、Score、Clock、Ability 使用 Meter。两条 Slider 的 Background 和 Fill 分别用 Track、Gel，沿用 fillRect 锚点；颜色在预制体设置供 PlayerInfoUI 缓存和闪红恢复。未改变 TrackCard 的 18% 遮挡透明度、原计时、专属技能或在线姓名锚点。MapSceneBuilder 的动态备用 HUD 不套用本版皮肤。

### 验收与回退

1. Test Runner → PlayMode 运行 `ToyMenuButtonsKeepTheirHitArea`、`ToyMetersKeepTheirSliderFill`、`MenuBindingPreservesAuthoredLayout`，再跑 `OriginalMenusPreserveChoicesAndReplay`、`SoloSidesUseOriginalPlayersAndAI`、`EditableLobbyButtonsRoundTrip`、`CameraFollowsLocalPlayer`、`MenuHostThreeOriginalMapsAndReturn` 和 `FourSeatsGuestUsesOriginalViewsAndWaitsForHost`。静态检查与独立 C# 编译不等于执行用例。
2. 在 1280×720、1920×1080、2560×1080、1024×768 及 690×385、689×385、690×384 下确认宽 <690 或高 <385 的紧凑分界。检查键鼠导航、快速按下移出再松开、文字与中心点击、取消和确认、零至三项统计。实机录制四人姓名、倒地恢复、任务卡淡出再恢复及多米诺最后 30 秒。Frame Debugger 查看切换纹理的批次，Profiler 对比空闲帧与焦点切换的 UI 重建和 GC。
3. 回退时先还原六个菜单场景、PersonalMenu、BattlePanel 和 Parts 中本轮组件及视觉字段，再撤回 Toy 目录、DreamToyButton、菜单色值及 UI 测试增量。保留之前的角色、弹幕、天空测试和战斗场景改动。

## 第八轮：UI-02 主菜单与选择插画

以下图片路径相对 `Assets/Resources/UI/DreamMenu/`。沿用 UGUI、Single Sprite、100 PPU 与 sRGB，不引入新材质、摄像机或第三方运行时依赖。

|文件|规格|实际入口和约束|
|---|---|---|
|`Toy/Daydream.png`|1920×1080|仅 `MainMenuState.unity` 的 Sky.customImage，既有全屏拉伸；重要物体在独立前景，其他页面继续引用 Night。|
|`Toy/StarGate.png`|1380×1000|同场景 Portal.customImage，匹配 690×500 的矩形，保留原浮动节点、按钮与标题。两层替代旧图，不叠加第三层。|
|`Toy/CloudStand.png`|540×118|`CharactorState.unity` 和 `PersonalMenu.prefab` 各两个 Artwork 的首个子节点。Image 等比、射线关闭。|
|`Illustrations/Swarm、Tiles、Summit、Domino.png`|各 512²|分别对应 CockroachesSea、BlackAndWhite、Climbing、Domino。|
|`Illustrations/Glyph01–04.png`|各 256²|依次为 NormalWeapon、ShotGun3、ShotGun6、TrackingGun。Glyph05–11 是弹幕，勿按武器批量替换。|

`MenuPreview.Show` 在跟随选择时按已有 Key（Light 或 Gale）和有效 Sprite 决定底座显隐；无选择时整个预览隐藏。未绑定底座的卡片不受影响。以预览框短边 L 校准，居中下移 0.413 L，宽 0.78 L，高为宽 × 118/540；四处尺寸按原布局预设，不做每帧重排。框尺寸变化时复核普通 349×221、单机紧凑 317×343、联机紧凑 317×262。底座图在角色后多一张 Image，Profiler 观察批次与透明覆盖。

八张既有图仅换 PNG，不换 `.meta`、GUID、Resources 路径或 SelectionCard 的 OriginalSprite。准备摘要、单机卡片与个人选装会共用对应图。地图及武器配置和旧回退图不变。新增三张图的导入设置分别基于 Night、Gate、Dawn；后续如做压缩，注意星门透明边、文字区域色带和小图白边。

### 验收与回退

1. Unity 导入后运行 `ToyShowcaseSpritesImportAtDesignSize`、`OriginalMenusPreserveChoicesAndReplay`、`EditableLobbyButtonsRoundTrip` 和 `SoloSidesUseOriginalPlayersAndAI`。检查两种阵营的光、狂风恶魔、个人选装从角色切到武器再切回。窗口跨过 690×385 分界时检查底座与立绘的相对位置、四图和四种枪的普通/紧凑选择。16:9、4:3、21:9 检查星门、标题和右框。
2. 本轮静态比对插画尺寸和 GUID、四处预览绑定与边界、合成缩略图及独立程序集编译。未据此认定实机、联机或内存表现通过。
3. 回退只需把主菜单的两处 customImage 复原为 Night 和 Gate，移除四个 CloudStand 子节点和引用、撤回 MenuPreview 中的可选字段与显隐、还原八张原图，再移除 Toy 下本轮三张图和对应元数据、测试增量。保留上一轮按钮、星章、面板与 HUD。

## 第九轮：UI-03 菜单全屏背景和选中反馈

### 背景和相机

本轮覆盖第八轮的 Sky 配置，不改 Portal。九处 `Canvas/Sky` 均已改成原生 `Image`，Inspector 的 Source Image 直接引用 `Assets/Resources/UI/DreamMenu/Toy/` 下三张 1600×900 不透明 RGB 图，Single Sprite、sRGB、无 MipMap。Sky 与 DreamMenu 同级且先绘制，白色不透明，Raycast Target 关闭。原自绘背景虽绑定图片，但场景中未显式序列化 CanvasRenderer；新版显式保存 CanvasRenderer，不依赖运行时补齐。原先不可见的确切原因尚未通过实机确认。旧 Night、Daydream 保留用于回退。

- `MainMenuState` → PopSky；`SelectState`、`WeaponState`、`MapState` 和 `OnlineLobby.prefab` → PopSoda；`StartState`、`CharactorState`、`GameOverState` 和 `PersonalMenu.prefab` → PopOrbit。
- `Sky` 使用 AspectRatioFitter 的 Envelope Parent，宽高比 16:9，中心轴心，超宽屏上下裁切、4:3 左右裁切。运行时 SizeDelta 可非零。深色直压文字与三张原图的最低静态对比度约 5.94:1；不代表过渡帧或动态颜色。ResultRibbon 位于结算星章和标题之后，承担动态胜负色的对比，不截获射线。
- 七个非战斗场景的相机使用 Solid Color 和对应的浅蓝或淡紫底，避免切换时 Canvas 暂时隐藏而绘制默认天空盒。主界面转联机大厅及个人选装时不改 Canvas 启停、加载时序或会话状态。不要对 BattleState 或全局 RenderSettings 应用此设置。常驻 Sky 原本就有全屏锚点，是否还有其他原因导致天空盒可见需实机确认。

### 选装资源与动效

- `Illustrations/Glyph05–11.png` 各 256²，保留原导入设置、GUID 和原卡面匹配。按顺序对应 ID 1、2、3、10、11、12、13。只替换菜单图，弹体和弹幕配置不变。
- `Toy/StandGlow.png` 为 512² 透明图。`CharactorState` 和 `PersonalMenu` 的普通/紧凑 Artwork 按 CloudStand、StandGlow、原有图案及立绘的顺序显示。光环 Image 全框等比，不接收射线。`MenuPreview.Show` 以同一条件切换台面和光环，不给武器或回退图案添加装饰。
- `SelectionCard.Highlight` 仅进入当前选中态时让 Marker 相对原缩放从 0.72 到 1.12 再回到 1，150 ms。换行、撤选和停用时终止回弹并恢复原缩放，重复刷新不重播。`MenuPage` 在 180 ms 内把内容组从原透明度的 45% 淡到原值，快速重开不累计衰减。两者使用未缩放时间，不改变输入热区、布局和点击时序。

### 验证与回退

1. 静态校验九个背景引用、七个相机、四个展示层级、原卡片 GUID、七组尺寸裁切计算。使用背景原图对 1280×720、2560×1080、1024×768 的标题区域做抽样，不能替代实际文字、Canvas 过渡或运行中截图检查。
2. 在 Unity PlayMode 运行 `ToyShowcaseSpritesImportAtDesignSize`、`OriginalMenusPreserveChoicesAndReplay`、`MenuBindingPreservesAuthoredLayout`、`EditableLobbyButtonsRoundTrip`。手动连续切武器与弹幕、切换窗口大小并进出联机大厅，确认只显示一个背景，图形无拉伸、角色光环不残留、选中勾不缩小。用 Profiler 检查场景切换时纹理驻留和连续选中时分配；未做实机性能测量。
3. `OriginalMenusPreserveChoicesAndReplay` 检查主菜单、准备页和角色页的实际 Image、绘制次序、覆盖范围、透明度和已提交的网格。若仅退回 UI-02 画面，可保留原生 Image，主菜单换 Daydream、其他页面换 Night，恢复深底浅字和菜单相机原值并撤下 ResultRibbon。若回退整个 UI-03，再移除四处 StandGlow 和对应引用，保留 CloudStand。撤回淡入、角标、七张弹幕图和测试增量，最后撤回三张背景和光环及其元数据。不整份还原已含前几轮改动的场景或测试文件。

## 第十轮：UI-04A / B 战斗状态与任务信息

`MapSceneBuilder.BuildHUD` 优先实例化 `Assets/Resources/UI/DreamMenu/BattlePanel.prefab`。这次只替换 Player、Mission、Score 的皮肤，保留 1920×1080 按宽度缩放、外框位置和尺寸。Clock、Ability、在线提示、姓名及备用 HUD 不换皮。`Toy/` 下新增 11 张 Single Sprite，100 PPU、无 MipMap、Full Rect。`HudPanel / HudTrack / HudGel / HudRule` 四边切片分别 29 / 16 / 12 / 4；`HudDawn / HudDusk` 是本预制体专用的阵营图，另有 `HudHeart / HudSan / HudWarning / HudMission / HudObjective`。所有新增 Graphic 显式带 CanvasRenderer，不收射线。

### 状态刷新

- HP、SAN 保留原名、Slider 与 fillRect（Sliced）。填充宽 208，高 24 / 18，Background 在四边各多 4 单位。初始为空。`PlayerInfoUI.BindMeters` 读取本局本地角色初始化生命作为原比值基准，并非新最大生命属性。无有效初值显示「—」。数字仅在整数百分比改变时重写；正数未满限制在 1–99%，避免舍入成空或满。警告判断看未取整比例，不看文字。
- 扣血时真实填充立即更新，闪红 0.2 秒。`DamageTrail` 在 Background 和 Fill 之间，复用一个 Image，0.25 秒按剩余时间平方收缩。再次扣血从上一笔真实值重新开始。闪色结束按当前比例选正常色或低血色，(0, 0.3] 仅让警告图标轻微呼吸。增加生命、生命归零和 Release 清理残影与闪色。所有效果跟随游戏时间，不改伤害、死亡或复活判定。
- SAN 上限沿用 `GetSan()`。有有效上限时，非副本在 Begin 用 `GetCurrentSan()` 初始化；副本不读取绑定前的默认值或绑定时的预填值，等 `SetSan_UI` 首次推送。无有效上限和未同步均显示「—」，有上限的零值或负值显示 `0%`。不新增同步字段或推送。

### 任务、进度和遮挡

Mission 仍为 548×204。标题、说明、目标从上到下分别占 15–61、62–112、119–187，目标 451×68 可换行，沿用原文字来源与 Best Fit。Score 内的星章随底板显示；`taskProgressUI` 仍为同级独立文字，602×56，居中向右让出图标位。多米诺沿用 `BattlePanel.Open` 隐藏 Score 和进度、显示专属计时。`TrackCard` 分别管理 Player、Mission、Score 以及以 Score 为范围的进度文字。子图不加独立 CanvasGroup，避免重复乘 18% 透明度。

### 验收与回退

1. 本轮做 PNG、切片、预制体引用及父子关系检查，按设计色计算常态对比度，并用离线字体排版检查长目标与进度。独立编译运行时和测试程序集不等于 Unity 导入和实机验证。
2. PlayMode 运行 `ToyMetersKeepTheirSliderFill`、`ToyPlayerMetersDistinguishWaitingEmptyAndLowHealth`、`ToyMissionKeepsProgressIndependent`、`CameraFollowsLocalPlayer` 及原有单人、AI 和主客机回归。检查两端首包、连续受击、理智耗尽、复活、长文本、四图切换与角色遮挡恢复。4:3、16:9、21:9 和小窗口下核对字形和弹幕可见性。用 Profiler 比较待机、连续受击的 Canvas 重建与分配。
3. 回退仅撤销本轮 BattlePanel 预制体、同名脚本的四处新引用、PlayerInfoUI 展示和测试增量，恢复第七轮 Meter / Track / Gel 与原阵营图，最后移除这 11 张 Hud 图片及元数据。保留既有菜单、镜头、地图和联机改动。

## 第十一轮：UI-04C 地图技能、计时、战斗铭牌与联机提示

沿用 `BattlePanel.prefab` 的 Clock、Ability、onlineStatus、SoloName 和 onlineName1–4。`Toy` 新增 14 张 HUD 图：`HudCross / Nine / Purify / Split / GoldTile / Shove / Waypoint`（各文件均以 Hud 为前缀）、`HudWatch / Chain / Wait / Controls / Confirm` 为 128²；`HudKey` 为 64² 切片 18，`HudPlate` 为 56×44 切片 22。底板和冷却条复用 HudPanel、HudTrack、HudGel。新节点均关闭射线。

- `BattlePanel.ShowCooldown` 只投影地图技能，不模拟施法。单人 AI 的 `SoloDuel.LocalCooldown` 只读现有剩余值。离线多米诺读 GoldenCooldownLeft / PushCooldownLeft 和控制器实际键位。联机读本座位的 Cooldown，不另减时间。显示分母对齐现有规则：棋盘 8 秒，蟑螂海天使 10 秒、恶魔 8 秒，多米诺读 goldenCD / pushCD；规则调整需复查这组展示参数。冷却条按 `1 - 剩余/总时长` 更新。倒地、无技能和未进入联机 Playing 时关闭键帽与进度。有效冷却归零才触发 0.24 秒、最大 1.10 倍的图标反馈；保留原文字，正式栏用独立键帽替代开头的 [Q]，后备 UI 保留原提示。
- `DominoHud` 继续用同一剩余时间、路线和连锁状态；小于 30 秒的 1.12 倍心跳保留，缩放轴心在时间文本中央。Clock 与普通 Score 互斥，技能正文与 Ability 仍按各自原分组淡化。
- `BattleHud` 复用原 AfterFollow 回调与离屏检查。四个座位和一个 AI 分别绑定预制体内的铭牌，底板是原 Text 的前置同级，徽章是底板子级。原本机姓名、血量、倒地字符串与禁用富文本的约束不变；复活色保持 0.45 秒。SignalCard 与 onlineStatus 同范围独立淡化，仅联机启用。确认优先于等待；未改 Esc 确认窗口、权限、角色控制或同步字段。

验收：在 Unity Test Runner 跑 `ToySkillMeterFollowsCooldownAndHidesUnusedKey`、`ToyPlatesFollowNamesAndHideOffscreen`、`ToyMissionKeepsProgressIndependent`、`CameraFollowsLocalPlayer` 和现有单机及双端用例。观察施法失败、冷却结束、倒地复活、攀登提示、链路与最后 30 秒、长昵称和 Esc 确认。静态绑定、离线排版和独立编译不能替代实机验收。回退时仅移除本轮 HUD 引用、对应预制体增量、表现代码、只读属性、测试和 14 张图片，保留 UI-04A/B。

## 第十二轮：UI-05A 结算主视觉与动效

`GameOverState.StateBegin` 复用 `_draw`、`_winnerRace`、`BattleResult.Team` 和既有统计快照。`ResultView.Present` 只决定表现：明确平局优先；非平局的胜方 0 为原单人 GAME OVER；有效阵营比较本机和胜方；缺少归属时回退 Panel、Medal，不播放彩纸。标题原文、操作绑定、回房等待与重开均不由动画驱动。不要从下一局房间或已释放的角色重新读数据。

- `GameOverState.unity` 保留 PopOrbit、ResultRibbon、Star 和 GameOverText。`Toy/Result{Win,Loss,Draw}Ribbon.png` 各 1800×420，配套 `Result{Win,Loss,Draw}Star.png` 各 384×256，原生 Image 等比、无射线、显式 CanvasRenderer。关闭旧 Orbit。标题 Shadow 下移 4。星章只动局部缩放和旋转，0.26 秒到峰、0.44 秒回正归位，不与 MenuPage 的浮动位置和淡入冲突。
- 原 Stat Value Text 从首帧就写最终字符串。正数最多复制 3 个无射线显示层，暂时禁用原 Text 渲染，不关闭原对象。0.16 秒后按 75 ms 错峰，650 ms 内逐项收敛；分数仅动分子，秒数按当前区域格式保留一位小数，数量保留单位。零、未知格式和状态字不滚动。每项结束、切页或停用时恢复原文字并释放临时层。
- `ResultConfetti` 只在本机胜利时使用。单个 MaskableGraphic 每帧最多生成 48 个四边形，位于绶带后、天空前，不使用全局随机数，不拦截输入；延迟 0.16 秒，持续 1.55 秒。整段使用未缩放时间。无粒子预制体、额外相机或网络消息。

验收：在 PlayMode 跑 `ToyResultUsesLocalSide`、`ToyResultPreservesStatFormats`、`OriginalMenusPreserveChoicesAndReplay` 及主机、客机快速回房用例，检查暂停时间、长标题、空统计、连续再战和未播放完即离开。资源静态检查、离线排版及 C# 独立编译不是实机画面、性能或双端验收。回退仅恢复这一轮结算场景字段、GameOverState 与 ResultView、对应测试，撤下六图、ResultConfetti 及元数据，保留 UI-03 的背景、衬板和先前 HUD。

## 第十三轮：UI-05B 联机大厅、席位与个人选装

- 正式入口是 `OnlineView.ShowLobby` → `MenuPage.Overlay("OnlineLobby")`。标题沿用 1280×720，内部 Lobby 为 1920×1080、缩放 2/3。只在本页覆盖按钮实例底图和必要的标签颜色；保留原有按钮热区、输入框根 Image 射线、三张联机地图的顺序和 `LobbyView.Bind` 命令。
- `Toy/Lobby*` 使用单张 Sprite、100 PPU、sRGB、无 MipMap。Panel、Seat、Field、Focus、Stripe 的四边九宫格分别为 38、26、25、28、7；Crown、Ready、Idle、Vacancy、Kit、Party 为 128×128。复用两枚 HUD 阵营徽章、等待沙漏和三张地图插画。装饰 Image 不接收射线。
- `Parts/LobbySeat` 保留四个嵌套实例引用。`LobbySeat.Refresh` 在原有值缓存之后更新本机框、阵营与状态；席号 1、当前本机 ID、准备标志独立判断，未选阵营关闭徽章。空席隐藏 Occupied，清空缓存席号，复用时重新显示。配装摘要仍来自已确认的 Runner，不预测请求结果。没有新增网络字段或计时器。
- `PersonalMenu` 的 Choices 和 Compact 共用已有焦点显隐逻辑；使用空心九宫格，保持页签文字可见。未修改选项身份、阵营过滤、确认/撤销、房间阶段变化时的自动关闭或角色底座切换。回退时将席位脚本与对应预制体同步还原，再移除本轮两页的实例覆盖与装饰，保留此前的背景与公共按钮。
- 回归入口：`ToyLobbySeatSeparatesHostLocalAndReady`、`EditableLobbyButtonsRoundTrip`、`PersonalMenuCommitsAndClosesWithRoom`、`FourSeatsGuestUsesOriginalViewsAndWaitsForHost`。实机另查客机等待确认、切图取消准备、P2 离房重入、身份标识、两套布局和键鼠射线；独立编译不替代 PlayMode 或双端测试。

## 黑白块：独立瓷面与末人离格判定

- `BlackAndWhiteRuleHandler.OnMapBegin` 按原 96 个 Plane 的中心定位。原 MeshCollider、墙碰撞和 `lattices` 子节点不变；预制体以黑白瓷面交替铺设并关闭 Moonlight，运行时隐藏原格 Renderer，旁挂 `PorcelainBoard`，保留 MoonKeeper 与弹幕。预置和动态加载场地共用该入口。
- `Prefab/Map/BlackAndWhite/` 下 TileWhite、TileBlack、WallWhite 使用 `MyShader/PorcelainGlaze`，沿用 URP 非金属 PBR，Smoothness 0.86、0.90、0.82，反射强度分别为 0.14、0.24、0.18；TileJoint 保留 URP/Lit 暗色缝底。共享两份运行时网格，不逐格实例化材质。
- 黑白块只保留原 Directional Light 负责直接光和实时阴影。地图根 `LightPanels` 下放单面水平 Quad，正向朝上、背面剔除，从棋面看见灯板。只用 Transform、MeshFilter、MeshRenderer，不投影、无碰撞。灯板名称不限，使用 `MyShader/LightPanel` 材质，默认暖白 `LightPanel_Warm`、冷白 `LightPanel_Cool` 的亮度分别为 1.0333 和 0.8。复制灯板会共享材质，独立调参需另存一份材质。灯板只模拟水平面，位置、绕世界 Y 轴的旋转和 X/Y 缩放决定灯形。
- `PorcelainReflection.UpdatePanels` 初始化及主相机渲染前复用列表收集组内 MeshRenderer，跳过未激活、Renderer 禁用、非灯板材质、零亮度和退化尺寸。按层级取前 8 块，连续超限仅警告一次。数量或参数变化时用 MaterialPropertyBlock 同步 `_PanelCount` 与三个定长数组：`_PanelPoses` 为世界位置和亮度，`_PanelAxes` 为水平轴和半尺寸，`_PanelTints` 为线性 RGB 和柔和度。瓷面只遍历有效数量，0 块时不影响棋盘和角色倒影。Intensity 范围 0–5；Softness 从 0 到 1 将扩散系数从 0.3 调到 1.3、倒影模糊系数从 0.12 调到 0.72，默认 0.5 对应原先的 0.8 / 0.42。扩散增大时中心亮度随覆盖率减弱。
- 仅对绑定棋盘范围的瓷面，`RoomLighting` 在 PBR 前调整环境漫射光。`PanelDiffuse` 按灯板局部坐标、半尺寸、高度及朝向近似宽柔光，不照亮角色或弹幕，不模拟遮挡。`WallWhite` 通过 `_IsWall` 区分墙体与翻起的砖；按棋面 Y=0 到墙顶 Y=5 渐亮，墙脚、内角与棋盘周边在 0.45 单位内柔和压暗，不额外压低直接光和镜面高光。`PanelReflection` 独立按视线反射方向求交，粗糙度控制柔边。无需烘焙、额外探针或反射相机。
- `PorcelainReflection` 在主相机渲染前用 ActorMirror 通道把存活角色的蒙皮网格投到同一张 384×256 纹理，按正交相机方向投影，低分辨率加 mip 采样软化，忽略弹幕与 UI。白墙用反射方向与棋盘平面交点采样 12×8 线性色图，仅可见砖面变化时上传，反射随高度衰减。属于局部近似反射，不是整场景二次渲染。资源随棋盘释放；实机需检查四人蒙皮绘制开销、脚底对齐和墙脚翻色。南墙仅露出 0.1 单位。
- `BlackAndWhiteScore` 按行列奇偶初始化 48:48。每帧收集存活角色阵营掩码，前帧非空、本帧为空才处理离格。双方同帧离开保色；离格优先于同帧范围技能。仍有人时忽略技能，空格上同时命中两方技能不改色。时间到不强行释放；90 秒比较白黑总数，第三项展示格数差。
- 单人、人机和主机共用场景判定，客机根据同帧存活角色位置显示下沉，以 Owners 确认翻色；首帧直接对齐，不播放补翻。未新增协议字段，短于快照间隔的踩踏可能在客机上不可见。归属和计分不等待动画完成。再踩时先恢复已确认的一面，再执行下压。
- 回归：`TileRules`、`CheckTileGame`、`FourSeatsGuestUsesOriginalViewsAndWaitsForHost`，另查白墙曝光、倒角高光、相机近侧、两人交替离格、倒地、快速折返、同色回落和技能避让。

## 关卡相机：俯视和第三人称

- `MapConfigTable` 每关 `arena.cameraMode`：TopDown（0，旧配置默认）沿用正交取景、地图边界和原俯角；ThirdPerson（1）使用 `thirdPerson` 透视参数。开局 `MapSceneBuilder.BuildCamera` 配置同一台 `ArenaCameraFollow`，不改游戏模式或网络数据。黑白块默认距离 8、俯角 30°、水平角 0°、垂直 FOV 60°、观察高度 1.2、前方预留 1.5、平滑 0.12 秒、鼠标灵敏度 0.18 度/像素。改表后重进战斗。
- 第三人称战斗自动锁定并隐藏指针，直接读取鼠标增量，水平环绕、垂直俯仰（18°–60°）。捕获首帧忽略增量，失焦、暂停、倒地、联机退出确认和解绑时释放。单机和联机本机采集共用当前帧水平朝向：WASD 转为世界 XZ，瞄准点取角色沿镜头水平前向 50 单位，不受跟随延迟、俯仰、避障和受击震动影响。AI 和主机模拟不二次变换。俯视沿用鼠标位置射线拾取地面，扣除震动位移。
- 避障从角色观察点到正常镜头高度构造竖直胶囊（半径 0.25），向理想机位水平扫过第 7 层，命中距离减 0.05 作为期望水平距离。只收缩 XZ，离墙后按平滑时间恢复。俯角由鼠标控制，避障不改变旋转或 FOV；相对角色的高度 `H = targetHeight + distance × sin(pitch)`，默认 5.2。黑白块可隐藏的外墙允许镜头退到墙外。为避免角色滑出画面，遇到该外墙时沿镜头水平前向的深度下限为 `max(minDistance, H / tan(min(89°, pitch + 0.72 × FOV / 2)))`，不超过当前无障碍机位的深度。默认俯角 30° 时，水平距离从约 5.43 缩至约 4.12。仅对棋盘根节点（含 `lattices`）下的 `wall` 使用该下限；其他实体仍优先避障，极近时可能裁掉角色脚部。白瓷视觉墙不是物理碰撞墙，主相机透视渲染期间单独隐藏眼睛所在外侧的近墙和灯板模型，渲染后恢复；灯板仍参与柔光与倒影。角色倒影按眼睛到角色镜像顶点的连线与 Y=0 的交点投到棋盘，正交沿用平行投影。透视 HUD 避让按目标深度换算屏幕尺寸。
- 回归：三种宽高比、贴四墙及角落转向、切回俯视、受击时瞄准、暂停退出光标、主客机各自旋转和移动。检查脚下预警、近身及身后弹幕，第三人称并不保证能看见身后所有来弹。

## 接入与验收

1. 从 StartState 进入三张正式地图，运行时选中地面 Renderer，记录所用材质及 Shader；检查 Lighting → Environment 是否仍为 Flat。无变化时先查场景切换、脚本覆盖和光照探针。
2. 同一机位、相同质量档比较向光面和背光面，检查白色高光是否丢失细节、阴影是否仍能标出落脚点。逐档复测，不直接修改共享 URP Asset。
3. 地图改色前查材质共享范围，优先使用地图专属材质。保留 land 标签、层、碰撞及相机边界。检查单机与联机双方的弹幕辨识度。
4. 每轮记录地图、质量档、截图、性能变化及回退参数。场景、角色、弹芯、扣血反馈、云海环境与第一版 UI 组件已接入，Unity 实机效果仍待验收。
