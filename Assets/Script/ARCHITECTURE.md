# DreamDreamGame 项目框架文档

> 本文档用于快速理解整个 `Script/` 代码框架。以后需要修改时，先读本文件定位模块，再去看具体源码，效率更高。
> 路径均相对于 `Assets/Script/`。工程：**dream_ClaudeOpus5**，Unity **2022.3.34f1c1**，URP 14.0.11。

---

## 0. 程序集划分（本工程新增）

代码不再全部堆在 `Assembly-CSharp` 里，拆成四个程序集，目的只有一个：
**让纯逻辑能被 EditMode 单测、让整关流程能被 PlayMode 集测**——
asmdef 无法引用预定义程序集 `Assembly-CSharp`，所以游戏代码必须自己有 asmdef。

| 程序集 | 位置 | 内容 |
|---|---|---|
| `DreamDream.Domino.Core` | `Map/Domino/Core/` | 多米诺的**纯逻辑**：数值表 / 路线反解 / 链条判定 / 空间网格。零 MonoBehaviour，可直接单测 |
| `DreamDream.Runtime` | `Assets/Script/`（根 asmdef） | 全部游戏运行时代码 |
| `DreamDream.*.Editor` | `BulletSystem/Editor/`、`Map/Editor/`、`Map/Domino/Editor/` | 编辑器扩展，`includePlatforms: [Editor]` |
| `DreamDream.Domino.Tests` / `DreamDream.PlayMode.Tests` | `Assets/Tests/` | EditMode 单测 / PlayMode 整关冒烟测试 |

> 预定义程序集会自动引用所有 asmdef，所以 `Assets/` 下其它零散脚本（Quixel、unity-chan、TMP 示例等）照常能调用游戏代码，不受影响。
> 预制体/场景对脚本的引用走 GUID，与所在程序集无关，拆分不会丢引用。

**跑测试**：
```
Unity.exe -batchmode -nographics -projectPath <proj> -runTests -testPlatform EditMode -testResults edit.xml
Unity.exe -batchmode -nographics -projectPath <proj> -runTests -testPlatform PlayMode -testResults play.xml
```

**不想走菜单直接进关卡**：打开 `Assets/Scenes/LevelQuickStart.unity`，
把 `LevelQuickStart.mapName` 改成 `CockroachesSea` 或 `Domino`，按 Play（见 `Script/LevelQuickStart.cs`）。

---

## 1. 项目概览

- 一个俯视/横版的**弹幕对战小游戏**：玩家角色（梦天使 / 梦恶魔）互相攻击，同时有 Boss「Dreamer（梦精灵）」和多种小游戏地图。
- 架构核心思想：**单例 Facade + 子系统（Manager）+ 抽象基类多态**。
  - 全局入口单例：`DreamDreamGame`（纯 C# 单例，不是 MonoBehaviour）。
  - 所有游戏逻辑拆成 `IGameSystem` 子系统，由 `DreamDreamGame` 持有并转发调用。
  - 场景/页面用 `ISceneState` 状态机切换。
  - 对象（子弹/角色/武器/地图/子弹发射器/AI 节点）都用抽象基类 + 具体子类。
- 命名约定：抽象基类习惯用 `I` 前缀但**多为 abstract class 而非 interface**（如 `IBullet`、`ICharacter`、`IWeapon`、`IMap`、`ISpawner`、`IGameSystem`、`IUserInterface`、`ISceneState`、`IDreamer`）。

---

## 2. 目录结构（Script/Script/）

```
DreamDreamGame.cs        # 全局单例 Facade（~420 行，持有所有子系统 + 大量转发方法）
GameLoop.cs              # MonoBehaviour 入口，DontDestroyOnLoad，驱动状态机
SceneStateController.cs  # 场景状态机控制器（加载场景 + 切换 ISceneState）
BulletPool.cs            # 子弹对象池（单例 poolInstance，按 bulletName 分池）

BehaviorTree/            # 通用行为树：Node / Selector / Sequence / Tree
BulletSystem/            # 子弹与发射器（本项目重点，见 §6）
  IBullet.cs             #   子弹抽象基类（OnEnable/OnDisable 已虚化+空安全）
  BulletGameObject.cs    #   子弹表现（拖尾/爆炸/材质区分归属；新增 Setup 特效覆盖）
  ISpawner.cs            #   发射器抽象基类（已补全发射循环 + 独立测试模式）
  Bullet/                #   具体子弹：NormalBullet / TrackingBullet / DataBullet(数据驱动通用弹)
  Spawner/               #   具体发射器：SquareSpawner / RingSpawner / FanSpawner / SpiralSpawner
  Pattern/               #   数据驱动弹幕：EmitLayer / BulletPatternData / PatternSpawner
  Config/                #   子弹配置：BulletMoveType / BulletConfig(可序列化行) / BulletConfigTable(SO表) / BulletConfigDatabase（新增，见 §6.5）
  Move/                  #   子弹运动策略：IBulletMoveStrategy / Straight / Tracking / Factory（新增）
  BulletFactory.cs       #   按编号构建/缓存 DataBullet 模板（新增）
  Editor/                #   弹幕编辑器窗口 + 自定义 Inspector（编辑器专用）
Charactor/               # 角色与武器（见 §7）
  HPElement.cs           #   所有可受伤对象的根基类（HP + Belong）
  ICharacter.cs / IWeapon.cs
  Charactor/             #   具体角色：Angel-Light / Demon-Bobo / Angel-Light-LightShield
  Weapon/                #   具体武器：NormalWeapon / ShotGun / DataWeapon(数据驱动通用武器)
  Weapon/Config/         #   武器配置：WeaponFireMode / WeaponConfig(可序列化行) / WeaponConfigTable(SO表) / WeaponConfigDatabase（新增，见 §6.5）
Dreamer/                 # Boss「梦精灵」+ 其行为树 AI 节点（见 §8）
Map/                     # 地图系统（见 §9）
  IMap.cs                #   地图抽象基类
  BlackAndWhite/ Climbing/ CockroachesSea/ Domino/
Npc/                     # 通用 NPC（见 §8.3）
  RivalNpc.cs            #   对抗 NPC 泛型基类：单人局顶替对手玩家，地图只写「打谁 + 干什么」
  NpcVisualBuilder.cs    #   NpcVisualSpec（白盒外观参数）+ 代码搭 primitive / 隐显
IManager/                # 各子系统（见 §5）
  IGameSystem.cs IUserInterface.cs ISceneState.cs
  BulletSystem.cs CharacterSystem.cs DamageSystem.cs DreamerSystem.cs
  EventSystem.cs InputSystem.cs MapSystem.cs PlayerInfoUI.cs
PageState/               # 各页面状态（见 §4）
Player/                  # PlayerInputHandler（输入）/ CameraController（相机跟随）
SelectPage/              # 无限滚动选择列表 UI：SelectList / SelectItem
Timeline/                # Timeline 控制 shader 属性：ShaderTrack/Mixer/Playable/ControlAsset
# 根目录杂项：FPSDisplay / cameraMove / Outline_Simple / rotate / sampleMove / test / biodTest / mathtest
```

---

## 3. 启动与主循环

```
GameLoop (MonoBehaviour, 场景里唯一常驻物体)
  Awake:  DontDestroyOnLoad + 随机种子
  Start:  m_SceneStateController.SetState(new StartState(...), "")
  Update: InputProcess() + m_SceneStateController.StateUpdate()
        └─ SceneStateController 负责异步加载场景、调用当前 State 的 StateBegin/StateUpdate
```

- `GameLoop.cs:7` 是唯一的 MonoBehaviour 主循环。
- `SceneStateController` (`SceneStateController.cs:11`)：`SetState(state, sceneName)` 会异步加载场景，加载完成后调用一次 `StateBegin()`，之后每帧 `StateUpdate()`。
- 另有 `test.cs`：一个测试入口，直接 new `BattleState` 跳过菜单，硬编码 gameInfo 启动战斗（调试用）。

---

## 4. 页面状态机（PageState/，均继承 `ISceneState`）

`ISceneState`（`IManager/ISceneState.cs`，注意它是**普通 class 不是 abstract**）：字段 `StateName`、`m_Controller`；虚方法 `StateBegin/StateEnd/StateUpdate`。

状态流转：
```
StartState → MainMenuState → SelectState ⇄ {CharactorState / MapState / WeaponState}
           → BattleState → GameOverState → MainMenuState
```

| 状态 | 职责 |
|---|---|
| `StartState` | 引导，首帧即切到 MainMenuState |
| `MainMenuState` | 主菜单：开始游戏 / 退出 |
| `SelectState` | 选择中枢：进角色/武器/地图编辑，或开始战斗 |
| `CharactorState` | 角色选择（类名拼写为 `CharactorState`），用 `SelectList` |
| `MapState` | 地图选择，用 `SelectList` |
| `WeaponState` | 武器 + 子弹双列表选择，按 `W` 切换列表 |
| `BattleState` | **战斗核心**：构造函数里 `DreamDreamGame.Instance.Initinal(gameInfo,this)`；`StateBegin` 调 `Begin()`；`StateUpdate` 调 `Update()` |
| `GameOverState` | 显示胜负，返回主菜单 |

> 关键：只有进入 `BattleState` 后 `DreamDreamGame` 才被初始化（见 §5 时序）。

---

## 5. 核心单例 DreamDreamGame + 子系统

### 5.1 DreamDreamGame（`DreamDreamGame.cs`，全局命名空间）
- **纯 C# 单例**：`DreamDreamGame.Instance`（懒加载，私有无参构造）。**不是 MonoBehaviour**。
- 持有全部子系统实例：`BulletSystem / MapSystem / CharacterSystem / DamageSystem / DreamerSystem / EventSystem / PlayerInfoUI`（以及 `BattleState` 引用）。
- 是一个巨大的 **Facade**：几乎所有跨系统调用都写成它上面的转发方法（如 `CreateBullet / Damage / GetBelong / GetCharacters / SetHP_UI ...`）。
- 生命周期方法：
  - `Initinal(Dictionary<string,string> gameInfo, BattleState)` (`:44`)：new 出所有子系统。`gameInfo["mapname"]` 决定地图。
  - `Begin()` (`:67`)：`MapBegin / GetDreamer / InitCharacter / PlayerInfoUIBegin`。
  - `Update()` (`:75`)：由 `BattleState.StateUpdate` 每帧驱动，转发到 MapSystem/PlayerInfoUI。
  - `Release()` (`:101`)：释放所有子系统并 `_instance = null`。
  - `GameOver(int race)` (`:345`)：Release + `gameOverDelegate.Invoke()` + 切 GameOverState。
- 新增：`Initialized`（`m_BulletSystem != null`）——判断战斗管线是否就绪，供发射器决定走对象池还是独立测试。
- 全局事件：`public GameOverDelegate gameOverDelegate;`（子弹池、BulletGameObject 等都订阅它做清理）。

**初始化时序（子弹能发出来的前提）**：
```
GameLoop → BattleState 构造 → DreamDreamGame.Initinal() [创建 BulletSystem + MapSystem 等]
        → BattleState.StateBegin → DreamDreamGame.Begin() [加载地图/角色/UI]
```

### 5.2 IGameSystem（`IManager/IGameSystem.cs`）
所有子系统基类：持 `m_DDGame`，虚方法 `Initialize / Release / Update`。

| 子系统 | 文件 | 职责要点 |
|---|---|---|
| `BulletSystem` | `IManager/BulletSystem.cs` | 子弹增删查，转发到 `BulletPool.poolInstance`。见 §6 |
| `CharacterSystem` | `IManager/CharacterSystem.cs` | 角色列表管理；`InitCharacter` 从 Resources 实例化玩家+武器+子弹；`AddCharacter/RemoveCharacter` 维护 angel/demon 计数，某方归零则 `GameOver` |
| `DamageSystem` | `IManager/DamageSystem.cs` | `Damage(victim,source,dmg)`；`CanBeDamaged` 仅当双方 `Belong` 不同才生效 |
| `DreamerSystem` | `IManager/DreamerSystem.cs` | 包一个 `DreamerAI`，读写 San（理智值） |
| `EventSystem` | `IManager/EventSystem.cs` | 订阅 `gameOverDelegate`，处理胜负日志 |
| `InputSystem` | `IManager/InputSystem.cs` | 空壳占位（实际输入在 `Player/PlayerInputHandler`） |
| `MapSystem` | `IManager/MapSystem.cs` | 持当前 `IMap`；转发地图生命周期；每帧遍历子弹池做 per-bullet 地图效果；`BulletInit` 返回 `BulletGameObject` |
| `PlayerInfoUI` | `IManager/PlayerInfoUI.cs` | HUD：血条/理智条/地图名/任务，`GameObject.Find` 拿 UI，继承 `IUserInterface` |

`IUserInterface`（`IManager/IUserInterface.cs`）：UI 基类，`m_RootUI` + `Show/Hide/IsVisible` + 生命周期。

---

## 6. 子弹系统 BulletSystem（重点）

### 6.1 运行时调用链
```
武器/AI/Spawner
  → DreamDreamGame.Instance.CreateBullet(prefab, pos, rot, bulletName, belong)
      → BulletSystem.CreateBullet
          → (DreamDreamGame 内先 SetBulletGameObject(tmp, MapSystem.BulletInit(tmp)))
          → BulletPool.poolInstance.Get(...)   # 按 bulletName 出池或 Instantiate
              → DreamDreamGame.SetBelong(bullet, belong)  # 触发 IBullet.SetBelong 换材质
  → 设置 Rigidbody.velocity = forward * speed
销毁：DreamDreamGame.DestroyBullet(bullet, name) → BulletPool.Remove（回池 SetActive(false)）
```

### 6.2 关键类
- `IBullet`（`BulletSystem/IBullet.cs`，继承 `HPElement`）：抽象子弹。
  - 字段：`m_Rigidbody`、`m_BulletGameObject`（表现体，OnEnable 时实例化）、`m_Atk`、`m_Speed`、`m_CollisionNum`（可反弹次数）、`m_BulletOwner`。
  - `OnTriggerEnter/OnCollisionEnter`：命中 `HPElement` 走 `Damage`，命中墙/其他走 `reflect()`（反射并递增碰撞计数，超次数销毁）。
  - 抽象方法：`GetBulletName()`（**必须返回已在池注册的名字**）、`Move()`。
  - `SetBelong`：按归属设置材质 `_Alpha` + 调 `BulletGameObject.DistinguishBulletGameObject`。
- `BulletGameObject`（`BulletSystem/BulletGameObject.cs`）：子弹表现。OnEnable 实例化拖尾 `bullet_TPrefab`，OnDisable 实例化爆炸 `bullet_ExplosionPrefab`；按 `m_belong` 切拖尾材质 `_AlphaClipThreshold`。
- 具体子弹：
  - `NormalBullet`（`Bullet/NormalBullet.cs`）：`GetBulletName()="NormalBullet"`，`Move()` 空（靠初速度直线飞）。
  - `TrackingBullet`（`Bullet/TrackingBullet.cs`）：`GetBulletName()="TrackingBullet"`，`Move()` 每帧朝异阵营目标 `Slerp` 追踪。
- `BulletPool`（`BulletPool.cs`，单例 `poolInstance`）：
  - `Awake` 里**硬编码注册**了池 key：`NormalBullet / TrackingBullet / Rebound1Bullet / Rebound2Bullet / Rebound3Bullet`。
  - `Get(tmp,pos,rot,name,belong)` / `Remove(bullet,name)`。⚠️ 用没注册的 name 会 `KeyNotFoundException`。

### 6.3 发射器 ISpawner（已补全）
`BulletSystem/ISpawner.cs`（abstract, MonoBehaviour）：
- 通用字段：`bulletPrefab / belong / numberOfBullets / waveNum / fireRate / Delay / autoStart / loop / directions[] / baseAngle / spinPerWave / radius`。
- **独立测试模式**（新增）：`standaloneTest`、`testBulletLifetime`。勾选或检测到 `!DreamDreamGame.Initialized` 时，`SpawnBulletWith` 改为直接 `Instantiate` 预制体（不走池/伤害/归属），到期自动销毁——用于空场景快速预览弹幕。
- 发射流程：`Awake→Init()`；`Start→(autoStart)BeginSpawn()`；协程 `SpawnRoutine`：等 `Delay` → 每波 `FireWave(waveIndex)` → 按 `1/fireRate` 间隔 → `loop` 则重复。
- 供子类用的辅助：`SpawnBullet(pos,dir)`、`SpawnBulletWith(prefab,pos,dir,speed,belong)`、`GetOriginPosition()`。
- 子类只需实现抽象 `Init()` + `FireWave(int waveIndex)`。
- 具体发射器（`Spawner/`）：
  - `SquareSpawner`：四方向（右/左/前/后）排线。
  - `RingSpawner`：360° 均匀环形（配 `spinPerWave` 旋转）。
  - `FanSpawner`：`fanAngle` 张角扇形。
  - `SpiralSpawner`：`arms` 条旋臂 + 每波旋转 = 螺旋。

### 6.4 数据驱动弹幕 + 编辑器（新增）
- `Pattern/EmitLayer.cs`：可序列化「弹幕层」。字段涵盖**子弹类型**(`bulletPrefab`)、**发射形状**(`EmitShape`: Single/Ring/Fan/Line/Grid)、**数量**(`count`/`rows`/`cols`)、**发射点**(`originOffset`/`radius`/`spacing`)、**方向**(`baseAngle`/`angleRange`/`spinPerWave`)、`speedOverride`/`belong`。核心方法 `GenerateShots(originPos, originRot, waveIndex, List<BulletShot>)` 把参数解算成一组「出生点+方向」。几何统一**绕 Y 轴、XZ 平面**（与项目 `AngleAxis(Vector3.up)` 一致）。`EmitShape.Grid` 即「发射矩阵」。
- `Pattern/BulletPatternData.cs`：`ScriptableObject` 资产。整体节奏(`delay/fireRate/waveCount/loop`) + `List<EmitLayer>`。`CreateAssetMenu` 路径 `Bullet/Bullet Pattern`。
- `Pattern/PatternSpawner.cs`：`ISpawner` 子类，读 `BulletPatternData` 逐层发射；带 `OnDrawGizmosSelected` 场景预览。
- `Editor/BulletPatternEditorWindow.cs`（`#if UNITY_EDITOR`）：菜单 **`Tools/弹幕编辑器 (Bullet Pattern Editor)`**。左侧编辑节奏+多层，右侧实时 2D 预览（缩放/切波次/方向线）。支持新建/保存 `.asset`、双击资产打开。
- `Editor/PatternSpawnerInspector.cs`：`PatternSpawner` 自定义 Inspector（打开编辑器、统计、Play 模式测试发射）。

> 让场景里的 pattern 发子弹：正式路径需 GameLoop+BattleState 初始化 + BulletPool + 已注册的子弹预制体；快速预览可勾 `standaloneTest` 在空场景直接跑（子弹预制体本身的表现体/拖尾/爆炸引用仍需配好）。

### 6.5 数据驱动子弹 + 武器（新增，重构）

把「子弹/武器 = 预制体 + 一个 C# 子类」的组装方式，改为「配置资产 + 编号驱动」。新增子弹/武器不再需要写子类、建独立预制体、改池注册，只需新建一个配置资产。

**子弹配置层（`BulletSystem/Config/`）**
- `BulletMoveType`（枚举）：`Straight`/`Tracking`……运动方式。
- `BulletConfig`（**普通 `[Serializable]` 类，不是独立资产**）：一颗子弹的全部数据——
  `id`(编号) / `bulletName`(池 key + GetBulletName) / `basePrefabPath` / `modelPrefabPath` / `trailPrefabPath` / `explosionPrefabPath`（资源统一用 **Resources 相对路径字符串**索引）/ `damage` / `speed` / `collisionNum` / `moveType` / `trackPower`。
- `BulletConfigTable`（`ScriptableObject`，`Create/Bullet/Bullet Config Table`）：**唯一的子弹数据文件**，持 `List<BulletConfig> bullets`。在 Inspector 里像 Excel 表一样成行增删所有子弹，避免一颗子弹一个 .asset。放 `Resources/Config/BulletConfigTable.asset`。
- `BulletConfigDatabase`（静态）：运行时 `Resources.Load<BulletConfigTable>("Config/BulletConfigTable")`，建立「编号/名称 → 配置」索引。`Get(id)` / `Get(name)` / `Reload()`。

**运动策略层（`BulletSystem/Move/`）**
- `IBulletMoveStrategy`：`OnSpawn` + `Move`。**无状态、可全局共享**；per-子弹状态（如追踪目标）存在 `DataBullet` 上。
- `StraightMoveStrategy`（等价旧 NormalBullet）、`TrackingMoveStrategy`（等价旧 TrackingBullet）。
- `BulletMoveStrategyFactory`：`BulletMoveType → 策略单例`。新增运动方式：加枚举 + 写策略 + 在工厂注册。

**运行时（`BulletSystem/`）**
- `DataBullet : IBullet`：通用子弹，`Configure(config)` 写入数值/选策略/加载模型；`OnEnable` 补齐表现 + 特效覆盖 + `strategy.OnSpawn`；`Update` 调 `strategy.Move`；`GetBulletName()` 返回 `config.bulletName`。**取代 NormalBullet/TrackingBullet**（后两者保留兼容，未删）。
- `BulletFactory`（静态）：按编号构建并缓存一个 **inactive 常驻模板** `DataBullet`（已 `Configure`），供对象池 `Instantiate` 作原型。`Clear()` 在 GameOver 时清理。

**调用链（数据驱动）**
```
武器/AI → DreamDreamGame.Instance.CreateBullet(bulletId, pos, rot, belong)
        → BulletConfigDatabase.Get(id) → BulletSystem.CreateBulletByConfig(config,...)
            → BulletFactory.GetTemplate(config)   # 备好模板
            → BulletPool.Get(template, ..., config.bulletName, belong)  # 出池/克隆并激活
            → DataBullet.Configure(config)         # 确保实例应用配置
```
> 与旧路径的区别：**不经过** `MapSystem.BulletInit` 的模型共享 hack（模型由配置决定，天然支持一张地图里多种不同模型的子弹）。

**武器配置层（`Charactor/Weapon/Config/` + `Charactor/Weapon/DataWeapon.cs`）**
- `WeaponFireMode`（枚举）：`Single`（等价 NormalWeapon）/`Spread`（等价 ShotGun）。
- `WeaponConfig`（**普通 `[Serializable]` 类**）：`id` / `weaponName` / `bulletId`(引用子弹编号) / `fireRate` / `fireMode` / `bulletNum` / `fireAngle` / 预留 `modelPrefabPath`、`muzzleEffectPath`。
- `WeaponConfigTable`（`ScriptableObject`，`Create/Weapon/Weapon Config Table`）：**唯一的武器数据文件**，持 `List<WeaponConfig> weapons`。放 `Resources/Config/WeaponConfigTable.asset`。
- `WeaponConfigDatabase`（静态）：`Resources.Load<WeaponConfigTable>("Config/WeaponConfigTable")` 索引。
- `DataWeapon : IWeapon`：Inspector 只填一个 `_weaponId`（武器编号），运行时从表解析 `WeaponConfig`；`Fire()` 按 `fireMode` 单发/散射，内部走 `CreateBullet(bulletId,...)`。**取代 NormalWeapon/ShotGun**（后两者保留兼容）。可运行时 `SetConfigById/SetConfig` 换武器。

**接入 DreamDreamGame（Facade 新转发方法）**
- `CreateBullet(int bulletId, pos, rot, belong)`、`CreateBullet(BulletConfig, pos, rot, belong)`（与旧 `CreateBullet(IBullet tmp,...)` 并存）。

**美术/配置需要手动准备的资产（代码无法生成）**
1. 一个基础子弹预制体，默认路径 `Resources/Prefab/Bullet/DataBulletBase`：需含 `Rigidbody` + `Collider(IsTrigger)` + `Renderer`(阵营材质槽，支持 `_Alpha`) + **`DataBullet` 组件**。可由旧 `NormalBullet` 预制体复制后把 `NormalBullet` 组件换成 `DataBullet` 得到。
2. **一个** 子弹配置表 `Resources/Config/BulletConfigTable.asset`（Create/Bullet/Bullet Config Table），在 `bullets` 列表里成行填所有子弹；每行 `modelPrefabPath` 指向一个带 `BulletGameObject` 的模型预制体（自带拖尾/爆炸即可）。
3. **一个** 武器配置表 `Resources/Config/WeaponConfigTable.asset`（Create/Weapon/Weapon Config Table），`weapons` 列表里每行 `bulletId` 指向对应子弹编号；武器预制体挂 `DataWeapon` 并填对应 `weaponId`。

> 兼容性：旧的预制体子弹（NormalBullet/TrackingBullet）与旧武器（NormalWeapon/ShotGun）**完全未删、仍可用**，新旧两套可并行。`BulletPool` 现按 `bulletName` **自动注册池 key**（`EnsurePool`），不再需要手动在 `Awake` 硬编码。

---


## 7. 角色系统 Charactor

继承链：
```
MonoBehaviour
 └ HPElement (abstract; m_HP, m_Belong, SetHP→0则Destroy(), 抽象 Destroy()/Die())
    ├ ICharacter (abstract)
    │   ├ Angel_Light   (race=1 天使; Skill=光盾光照脉冲协程)
    │   └ Demon_Bobo    (race=2 恶魔; Skill=前冲)
    └ (IBullet, IDreamer, Cockroach, Domino 也继承 HPElement)
 └ IWeapon (abstract)
    ├ NormalWeapon (单发)
    └ ShotGun      (bulletNum 发, fireAngle 扇形散射)
 └ Angel_Light_LightShield (独立; OnTriggerEnter 摧毁异阵营子弹)
```
- `HPElement`（`Charactor/HPElement.cs`）：`GetHP/SetHP`、`GetBelong/SetBelong`。**Belong = 阵营/归属**，是伤害判定与子弹材质的核心。
- `ICharacter`（`Charactor/ICharacter.cs`）：持 `m_Weapon`/`_animator`/`m_Race`/`m_Speed`；`SetWeapon` 绑定武器+枪口+动画速度；`SetHP` 覆盖版会触发 UI 更新与死亡协程；抽象 `Attack/Skill/EffectiveAttack/UnderAttack/DamageModifiers`；`WeaponAttack()→m_Weapon.Fire()`。
- `IWeapon`（`Charactor/IWeapon.cs`）：持 `m_Bullet`/`muzzle`/`target`/`m_FireRate`；`GetDir()` 返回 muzzle→target 的 XZ 归一化方向；抽象 `Fire()`。武器 `Fire()` 内部用 `DreamDreamGame.Instance.CreateBullet(...)` 造子弹并赋速度（`NormalWeapon`/`ShotGun` 是范例）。
- `BaseTrail.cs` 里的类实际叫 `TestTrail`（全局命名空间，测试用，与体系无关）。

---

## 8. Dreamer（Boss「梦精灵」）+ 行为树

### 8.1 行为树（`BehaviorTree/`，命名空间 `BehaviorTree`）
- `Node`：基类，含 `children`、`parent`、黑板 `_dataContext`。`SetData/GetData/ClearData`——`GetData` 会**沿 parent 链向上查找**（子节点能读根节点数据）。虚 `Evaluate()` 默认返回 `FAILURE`。`enum NodeState{RUNNING,SUCCESS,FAILURE}`。
- `Selector`：或/回退——按序执行，遇第一个非 FAILURE（SUCCESS/RUNNING）即返回；全 FAILURE 才 FAILURE。
- `Sequence`：与——按序执行，遇 FAILURE 立即返回；有 RUNNING 则 RUNNING；全 SUCCESS 才 SUCCESS。
- `Tree`（MonoBehaviour, abstract）：`Start` 里 `_root = SetupTree()`，`Update` 每帧 `_root.Evaluate()`。子类实现抽象 `SetupTree()`。

### 8.2 Dreamer AI（`Dreamer/`，命名空间 `Script.Dreamer`）
- `DreamerAI : Tree`（`Dreamer/DreamerAI.cs`）：构建并驱动 Boss 行为树。`SetupTree` 结构：
```
Selector (root)
 ├ Sequence (发狂攻击阶段)
 │   ├ DreamerAICheckSan       # 门控：San<=0→SUCCESS 继续攻击；San>0→FAILURE
 │   ├ DreamerAILineFire       # 在玩家 X 位置生成 AttackLine 三列
 │   ├ DreamerAIShotFire       # 4 发 TrackingBullet 360° 扩散
 │   └ DreamerAIRotateShotFire # 9 发 NormalBullet 旋转螺旋
 └ DreamerAIIdle               # 兜底：永远 RUNNING（待机）
```
  黑板 key：`sanCurrent / skillTimeCounter / skillTime / playableDirector / underAttactEffect`。
- `IDreamer : HPElement`（`Dreamer/IDreamer.cs`）：Boss 血/理智/好感；`SanCurrent` 属性（归 0 触发恢复），`SetSan/ReSetSan` 每帧 lerp 并更新 UI。⚠️ 它的 San 与行为树黑板的 `sanCurrent` 是**两套数据**。
- 攻击节点都通过 `DreamDreamGame.Instance.CreateBullet(...)` 发弹（`DreamerAIShotFire`/`DreamerAIRotateShotFire`），可作为发射弹幕的参考写法。
- `DreamerFire`(abstract MonoBehaviour) / `DreamerShotGunFire` : 另一套 Boss 武器（与 `IWeapon` 平行的旧实现）。
- `DreamerAttack/NormalAttack : HPElement`：接触即伤害（`OnTriggerEnter→Damage`）。
- `DreamerAIMoveToShotPosition`：移动节点，但在 `SetupTree` 中被注释、当前未用。

### 8.3 通用对抗 NPC（`Npc/`，命名空间 `Script.Npc`）

没有联机，`CharacterSystem` 一局只实例化一个角色 → 玩家没有对手，很多地图站着不动也能赢。
`RivalNpc<TTarget>` 就是给每张地图补一个「可被击杀、会重生的对手」用的基类。

- `RivalNpc<TTarget> : HPElement`（`Npc/RivalNpc.cs`，`TTarget : Component` = 这张地图的攻击目标类型）
  - 基类包干的共性：`Spawn(spawnPoint, belong, visual)` 落位/阵营/血量、`Tick(dt)` 骨架（**由地图规则处理器按逻辑帧驱动，不走 Unity `Update`**，所以关 `enabled` 就能整只停掉）、`retargetInterval` 选目标节流、走 `ComputeStandPoint` 站位点、平滑面向目标、血量归零后**假死 + `respawnDelay` 重生**（不销毁，保证地图始终有对抗方）。
  - 地图要实现的：`AcquireTarget()`（打谁）、`OnEngage(target, planarDistance, dt)`（靠近了干什么）。
  - 可选覆盖：`IsTargetValid(t)`（默认只判空+激活）、`IsSuspended`（结算演出期间停手）、`ComputeStandPoint(t)`（默认站在目标朝向轴上更近的那一侧，距离 `fireRange*0.6`）、`OnDefeated()` / `OnRespawned()`；`DropTarget()` 放完技能后强制重挑。
- `NpcVisualSpec` + `NpcVisualBuilder`（`Npc/NpcVisualBuilder.cs`）：无美术时代码搭白盒（身体 primitive + 头顶标记 + 根节点单个 `CapsuleCollider`，子件不留碰撞体避免一枪打两层）。有模型了把 `buildPrimitives` 关掉直接挂模型。`SetVisible` 用于假死隐显。
- 参考实现：`DominoRival : RivalNpc<DominoPiece>`（`Map/Domino/DominoRival.cs`）——全文只剩 `Bind` + 三个覆盖 + 一个外观常量。
- 新地图接法：`go.AddComponent<你的Rival>()` → 自己的 `Bind(handler, spawn)` 里注入引用后调 `Spawn(...)` → 在 handler 的 `OnMapUpdate` 里 `_rival?.Tick(dt)`。

---

## 9. 地图系统 Map

`IMap`（`Map/IMap.cs`, abstract, 命名空间 `Script.Map`）：地图基类。持名字/介绍/任务/出生点/音频/子弹预制体；生命周期 `MapInit/MapBegin/MapUpdata`；`BulletInit/BulletUpdata`（per-map 子弹效果）；`MissionCheck()`（胜负）；`hard/mid/easy`（难度）；`GetMission(ICharacter)` 按种族返回任务文本。

具体地图（都 `: IMap`，由 `MapSystem.Initialize` 按名注册）：
- `CockroachesSea`（蟑螂海）：定时刷蟑螂；无蟑螂 10s 天使胜 / 蟑螂满恶魔胜。配套 `Cockroach:HPElement`（死亡减 Boss San）、`CockroachAI:Tree` + `CockroachAIMove:Node`（射线避障游走）。
- `BlackAndWhite`（黑白格）：踩格子变黑，全黑即胜；`IsPointInRectangle` 做 2D 判定。
- `Climbing`（攀爬）：桩子，逻辑最少。
- `Domino`（多米诺骨牌）：正式关卡，规则在 `Map/Domino/DominoRuleHandler.cs`，详见 §9.4 与 `Docs/Level_Domino.md`。

> `MapSystem` 已改为**数据驱动**：从 `Resources/Config/MapConfigTable.asset` 按 `mapName` 取 `MapConfig`，再按 `ruleHandlerTypeName` 反射实例化 `MapRuleHandler`，`IMap` 只做路由不再需要子类。
> `MapRuleHandler` 持 `Config` 与 `Owner`（所属 `IMap`），可调 `SyncMissionCount(count)` 把自身计数回写到 `MissionTracker`，让 HUD 的任务进度文本正确显示。

### 9.1 一关所需的配置与场景对象

四张配置表（各一个文件，成行编辑）必须存在于 `Resources/Config/`：
`BulletConfigTable.asset` / `WeaponConfigTable.asset` / `CharacterConfigTable.asset` / `MapConfigTable.asset`。

**战斗场景资产本身是空的**（`Scenes/BattleState.unity` 只有场景设置，没有任何 GameObject）。
下面这些**按名字查找**的对象全部由 `Map/MapSceneBuilder.cs` 在 `BattleState.StateBegin()` 里
按 `MapConfig.arena` 代码生成，不需要美术摆场：

| 对象名 | 用途 |
|---|---|
| `player1position`（可继续 `player2position`…） | 角色出生点，`IMap.FindPlayersPosition` 逐个找；数量由 `arena.playerNum` 决定 |
| `dreamerposition` | Boss 出生点，坐标 = `arena.dreamerSpawnPosition` |
| `DreamerShotPosition` | Boss 的移动/射击目标点（`DreamerAIMoveToShotPosition`） |
| `CockroachesPosition` | 刷怪点父物体，子物体按 `arena.enemySpawnPointNum` / `enemySpawnRadius` 绕圈排布 |
| `BulletPool` | 挂 `BulletPool` 组件，子弹对象池 |
| `CurrentHP` / `CurrentSan` | 挂 `Slider`，血条 / San 值条 |
| `mapNameUI` / `mapIntroduceUI` / `missionIntroduceUI` / `taskProgressUI` | 挂 `Text`，HUD 文本 |
| `hard` / `mid` / `easy` | 挂 `Button`，难度切换（`BattleState.StateBegin` 绑定） |
| `EventSystem` | 没有它 UI 按钮点不动；用 `StandaloneInputModule`，与其它页面场景一致 |
| `floor` | Tag 与 Layer 均为 `land`，`PlayerInputHandler` 靠它做瞄准射线 |
| `wall_North/South/East/West` | Layer 为 `Wall`(7)，`IBullet.reflect` 的反弹射线用 `1 << 7` |
| `Main Camera` | 挂 `ArenaCameraFollow`，自动跟随第一个角色 |

> ⚠️ **场景必须注册进 `ProjectSettings/EditorBuildSettings.asset`**，否则 `SceneManager.LoadSceneAsync` 直接失败、整条流程卡死。
> `Scenes/BattleState 1.unity` 是**老的手工美术版战斗场景**（未注册），可用 `Tools/地图/导出当前场景为地图美术预制体` 转成美术预制体接回配置流程（见 §9.2）。
>
> 上表里的定位点、地板、围墙、灯光、相机，如果地图美术预制体（`arena.artPrefabPath`）里已经摆好同名/同类对象，
> `MapSceneBuilder` 会直接复用，只补生成缺的那部分。HUD 与 `BulletPool` 恒由代码生成。

#### 9.1.1 玩法参数：`MapConfig.parameters`（每张地图直接调 handler 数值）

`MapRuleHandler` 是**反射实例化**的（`MapSystem.CreateHandler` → `Activator.CreateInstance`），
所以它的 public 字段**没有 Inspector**，以前调一个数值（比如多米诺的放牌间隔）只能改代码默认值。

现在 `MapConfigTable.asset` 的每一行地图底部都有一张 `parameters` 表，一条 = 覆盖 handler 上的一个 public 字段：

| 环节 | 位置 |
|---|---|
| 数据 | `MapParam { string field; string value; }`（`Map/Config/MapConfig.cs`），值统一按文本存 |
| 写回 | `MapRuleHandler.ApplyConfigParams()`，由 `IMap` 构造时在 `OnMapInit` **之前**调用一次；每条都打 `Debug.Log`，关卡表现和代码默认值不符时 Console 一眼能看出是哪行改的 |
| 类型 | `float / int / bool / string / enum`（bool 顺手认 `1/0`），解析失败或字段不存在只警告并跳过，不炸关 |
| 编辑 | `Map/Editor/MapParamDrawer.cs`：左边字段名**下拉**（从这一行的 `ruleHandlerTypeName` 反射出可配字段 + 类型标签），右边按字段真实类型换控件（float/int/bool/enum）。选中字段会自动填入该字段的代码默认值 |

要点：
- **加参数零样板**：在 handler 上加一个 public 字段即可，下拉列表自动多一项，不用改任何表结构或代码。
- 字段名靠下拉选，拼不错；字段被改名/删掉时旧配置会显示成 `xxx (字段不存在)`，不会静默丢失。
- **难度按钮会后写**：`SetDifficulty` 在 `ApplyConfigParams` 之后执行，凡被它写的字段（多米诺的 `placeInterval`）配了也会被冲掉。所以难度相关数值要拆成三档字段各自可配（多米诺已改成 `placeIntervalEasy/Mid/Hard`）。

### 9.2 正式关卡「蟑螂海」（`Scenes/BattleState.unity`，配置驱动）

目前唯一跑得通的正式关卡，流程：
`StartState → MainMenuState → SelectState ⇄ {CharactorState / MapState / WeaponState} → BattleState → GameOverState`

**场地生成**（`Map/MapSceneBuilder.cs`，静态类）：
`BattleState.StateBegin()` 先调 `MapSceneBuilder.Build(MapConfigDatabase.Get(mapName))`，
再调 `DreamDreamGame.Instance.Begin()`——**顺序不能反**，因为 `MapBegin` / `PlayerInfoUIBegin` 立刻要 Find 这些物体。

- `Build()` 第一步是 `ClearScene()`：`DestroyImmediate` 掉当前场景所有根物体。
  用 `DestroyImmediate` 而不是 `Destroy`，是因为 `Destroy` 帧末才生效，本帧后面的 `GameObject.Find`
  仍会命中旧物体。`GameLoop` 在 `DontDestroyOnLoad` 场景里，不在根物体列表中，不会被误伤。
- 自带布景的调试场景（白盒）重写 `BattleState.BuildArena()` 为空实现即可跳过清场。

**场地参数**在 `MapConfig.arena`（`Map/Config/MapArenaConfig.cs`）：
地图美术预制体 / 天空盒与环境光 / 平行光 / 场地边长 / 围墙高度厚度 / 地面与围墙颜色 /
玩家数与出生半径 / Boss 出生点与射击点 / 刷怪点数量与半径 / 摄像机偏移与俯角 / 是否生成难度按钮。
改这一行就能换场地。

**每张地图的专属美术**（`arena.artPrefabPath`，Resources 相对路径）：
填了就在清场后第一个实例化，位置/绕 Y 旋转/缩放分别由 `artPrefabPosition` / `artPrefabRotationY` / `artPrefabScale` 控制。
生成顺序是「美术 → 灯光 → 白盒场地 → 定位点 → 摄像机」，后面每一步都会先看美术预制体有没有自带：

| 美术预制体里已有 | 行为 |
|---|---|
| 平行光 | 跳过默认灯，`buildLight` 也可手动关 |
| `player{N}position` / `dreamerposition` / `DreamerShotPosition` / `CockroachesPosition` | 直接复用，不覆盖美术摆的坐标 |
| `Camera` | 复用该相机并补挂 `ArenaCameraFollow`，避免两个 `AudioListener` |
| 自己的地面与围墙 | 把 `buildWhiteBoxField` 关掉；⚠️ 地面必须 tag+layer = `land`，围墙 tag = `wall`、layer = `Wall`(7)，否则瞄准射线与子弹反弹会失效 |

把手工搭好的场景转成美术预制体：打开该场景 → 菜单 **Tools/地图/导出当前场景为地图美术预制体**
（`Map/Editor/MapArtPrefabExporter.cs`），存到 `Assets/Resources/Prefab/Map/` 下，
控制台会打印该填进 `artPrefabPath` 的路径。导出时自动排除 `Canvas` / `EventSystem` / `BulletPool` / `GameLoop`——这些由代码生成。

**规则**在 `Map/CockroachesSea/CockroachesSeaRuleHandler.cs`：
- 每 `createRate` 秒刷一只蟑螂（难度按钮改 1/2/3 秒），**总量上限 `totalSpawnLimit`（默认 20）**；
- 场上蟑螂 ≥ `maxNum`(15) → 恶魔胜（失败）；
- 场上清零并维持 `winSustainTime`(10s) → 天使胜（通关）。
- ⚠️ 刷怪总量上限是通关的前提：无限刷时「清零维持 10 秒」永远达不成。
- 起始计数取场景里实际存在的 `Cockroach` 数量（`FindObjectsOfType`），不写死。

**选择流程**：`SelectState` 构造函数给默认 `gameInfo`（`CockroachesSea` / `Light` / `ShotGun3` / `NormalBullet`），
三个子页面选完回写同一个字典（`BackClick` 也保留选择，不再被默认值覆盖）。

**结束**：玩家死亡由 `ICharacter.CharacterDie` 协程触发 `GameOver(0)` → `GameOverState` 显示 `GAME OVER`。

### 9.3 白盒测试关卡（`Scenes/WhiteBoxTest.unity`）

一个**只含一个 GameObject** 的极简场景，挂 `Script/WhiteBoxTestBootstrapper.cs`，
在 `Awake` 里用代码生成整套白盒布景（地板 / 四面围墙 / 出生点 / `BulletPool` / HUD / 摄像机），
`Start` 里构造 `WhiteBoxBattleState` 走**完整真实管线**（`DreamDreamGame.Initinal` + 四张配置表 +
`DataWeapon`/`DataBullet` + `PlayerInputHandler`）。

用途是隔离故障：白盒跑得通 = 脚本管线没问题，锅在 `BattleState.unity` 的场景资产上。
Inspector 上可直接改地图 / 角色 / 武器 / 子弹名与场地尺寸。

与 `CockroachesSeaTestBootstrapper` 的区别：后者**绕过**了 `DreamDreamGame` 和所有配置表，
用内联的 `SimpleInline*` 假实现，只能验证蟑螂海规则本身，验证不了真实管线。

### 9.4 正式关卡「多米诺骨牌」（`Map/Domino/`，配置驱动）

策划案全文见 `Docs/Level_Domino.md`，这里只讲代码落点与实现上的取舍。

**一句话规则**：做梦人沿预设路线不停铺牌；**最大骨牌 T 被推倒 → 梦天使胜**，
**240 秒耗尽仍没倒 → 梦恶魔胜**。没有平局。

**文件清单**

| 文件 | 职责 |
|---|---|
| `Core/DominoSpec.cs` | §7.1 档位表 + 全部公式（Hmax / 回复速率 / 倒地伤害 / 1.5 倍推倒判定 / 玩家数缩放） |
| `Core/DominoRoute.cs` | 一条路线：拐点 + 四个调参字段，按弧长采样 |
| `Core/DominoRouteAsset.cs` | **阵型资产**（ScriptableObject）：路线 + 台座的世界坐标，纯文本几 KB，运行时从 `Resources/Config/DominoRouteTable` 读它重现阵型 |
| `Core/DominoRoutePlanner.cs` | §5.2 路线反解：二分 g，输出「放哪、朝哪、多重」的槽位表 |
| `Core/DominoChainSolver.cs` | §6 链条判定：空间网格 + 增量建边 + Reach_S/Reach_T 双向可达集 |
| `Core/DominoGrid.cs` | 均匀网格，把建边从 O(n²) 降到 O(n·k) |
| `DominoPiece.cs` | 骨牌本体（`HPElement`），双向平衡值 B、角度伤害、倒下结算 |
| `DominoPool.cs` | 骨牌对象池 + 纯代码白盒建模（零美术依赖） |
| `DominoDreamer.cs` | 做梦人环境 AI：补缺口 → 铺末端 → 死链换路线 + 槽位防拆保护 |
| `DominoRuleHandler.cs` | 规则中枢：胜负、倒计时、技能、倒下结算、连锁演出 |
| `DominoSkillController.cs` | 玩家地图技能（天使黄金骨牌 / 恶魔蛮力推倒），按 **Q** |
| `DominoPlayerBody.cs` | §4.7 玩家被牌顶开、防卡缝、蓝牌凝滞减速 |
| `DominoRival.cs` | 恶魔方 AI 对手 = `RivalNpc<DominoPiece>`（通用对抗 NPC，见 §8.3）+ 多米诺玩法（选后段大牌 / 施压 B / 蛮力推倒） |
| `DominoHud.cs` | 倒计时（<30s 变红+心跳）、路线进度、技能冷却 |
| `DominoRouteHolder.cs` | 阵型的**编辑期画板**：路线容器 + Gizmos + 与阵型资产互相读写；首末点自动吸到台座、拐点压平到桌面。运行时优先级：场景 Holder → 阵型资产 → `DominoRouteFactory` 现场生成三条 |
| `Editor/DominoRouteHolderEditor.cs` | **Scene View 可视化摆路线**（拖拐点球 / Ctrl+点地面加点 / Shift+点球删点 / 段中点插点）+ 实时显示「需 N 张牌 / g=x.xx / 可行 or 报红」 |

**三处与策划案不同的实现决定**（都是为了自洽，不是偷懒）

1. **牌高公式用档位表而不是 `h ∝ w^(1/3)`**。策划案正文的 1/3 次方与它自己 §7.1 的档位表冲突
   （表里 w:1→32 对应 h:0.6→8.0，指数约 0.75）。链条间距和推倒半径全建立在真实牌高上，
   用 1/3 会让最终牌不到 2 个单位高，与「最大骨牌 8 单位」的场景尺度直接矛盾。
   因此以**表为准**做 log-log 插值，路线反解也改成数值累加，规划间距与运行时牌高永远一致。
2. **牌数 `N` 用 ceil 而不是 floor**。原式 `N = floor(log(w_N/w0)/log g) + 1` 会让末牌重量
   **小于** `w_T/pushRatio`，直接违反约束 1「末牌必须推得倒最终牌」。改 ceil 后再把末牌压回
   `w_T/pushRatio`，既满足约束又不浪费一档体积。
3. **触碰条件用扫掠矩形而不是圆形**。策划案的 `distance <= h_i + w_j*0.5` 会把侧后方的牌
   误判成能推，链条会连出斜向假边。改成「沿倒向长 h_i、垂直方向宽 w_i」的矩形判定。

**性能约定**（§6.5 全部落实）：事件驱动置脏标记、同帧多次放牌只算一次；空间网格 + 增量建边；
双向可达集增量 BFS；删节点才全量重建（且删节点不可能让不通变通）；骨牌走对象池，倒下的牌
超过上限就回收复用，全程不 `Destroy`；只有正在倒的那几张切动态刚体，2.5 秒后收回 Kinematic。

**开局场上只有最终牌 T**（§5.0），起始牌 S 也得做梦人现摆，所以不存在开局撞大运直接连通。

---

## 10. 输入 & 相机（Player/）

- `PlayerInputHandler : MonoBehaviour`（命名空间 `Script`）：用 **Unity Input System** 处理移动(WASD 加减速+撞墙)、瞄准(鼠标/手柄→武器朝向)、开火(tap/hold/多连击→`weapon.Fire()`)、技能。`GetMousePosition` 对 "land" 层射线求瞄点。
- `CameraController : MonoBehaviour`（全局命名空间）：平滑跟随目标，并用 `BoxCollider` 边界 `ClampToBounds` 限制视口。
  ⚠️ **坑**：`mapBounds` 未赋值时 `InitializeBounds` 直接跳过，`minPosition`/`maxPosition` 保持 `(0,0)`；
  而 `ClampToBounds` 里的 `calculatedBounds == null` 因为 `Bounds` 是结构体恒为 false，不会提前返回，
  结果相机被钳死在 `(0, y, 0)`。用它必须配 `mapBounds`。
- 杂项：`cameraMove`（IKJL 调试转相机）、`sampleMove`（WASD 测试）、`rotate`（转向原型）。

---

## 11. 选择列表 UI（SelectPage/）

- `SelectList : MonoBehaviour`（全局命名空间）：无限横向滚动选择列表。`Init` 实例化 `displayNum` 个 item；`SetItemsInfo(names,sprites,descriptions)` 灌数据；A/D 键 `ListenSelect→MoveItems`；选中触发 `SelectAction` 事件。被 `CharactorState/MapState/WeaponState` 使用。
- `SelectItem : MonoBehaviour`：单个列表项（index/sprite/name/description/alpha）。

---

## 12. Timeline 控制 Shader（Timeline/）

一套自定义 Timeline，用轨道动画驱动某 `Renderer` 上的 shader float 属性：
- `ShaderTrack : TrackAsset`（绑 Renderer，创建 `ShaderMixer`）
- `ShaderControlAsset : PlayableAsset`（clip，含 `FloatVal`，创建 `ShaderPlayable`）
- `ShaderMixer : PlayableBehaviour`（按权重混合各输入 → `mat.SetFloat(ShaderVarName, val)`）
- `ShaderPlayable : PlayableBehaviour`（只持 `FloatVal` 的数据体）

---

## 13. 关键约定与坑（改代码前必看）

1. **Belong（归属/阵营）是核心**：伤害只在 `Belong` 不同才生效（`DamageSystem.CanBeDamaged`）；子弹材质/拖尾按 Belong 切换（`IBullet.SetBelong` / `BulletGameObject.DistinguishBulletGameObject`）。0/1/2 分别对应中立/两个阵营的材质槽。
2. **子弹池 key**：旧预制体子弹仍需 `GetBulletName()` 与池 key 一致；但池现已支持**按需自动注册**（`BulletPool.EnsurePool`，在 `Get/Remove` 时创建），不再会因未注册抛 `KeyNotFoundException`。数据驱动子弹用 `BulletConfig.bulletName` 作 key，自动生效。
3. **几何统一绕 Y 轴、XZ 平面**：主流写法 `Quaternion.AngleAxis(angle, Vector3.up)`，前向 = `transform.forward`(Z)。新发射器/弹幕请沿用（`SquareSpawner` 旧版曾混用 X/Y，已在重构中统一）。
4. **DreamDreamGame 是纯 C# 单例**，不能挂 Inspector；跨系统调用一律走 `DreamDreamGame.Instance.Xxx` 转发方法。子弹只有在 `Initinal/Begin` 之后才能正常创建（依赖 BulletSystem+MapSystem）。
5. **命名 typo 保留**：`Initinal`（非 Initial）、`CharactorState`/`Charactor`（非 Character）、`DreamerAICheckSan` 黑板键 `underAttactEffect`。改动/搜索时按现有拼写来。
6. **`I` 前缀多为 abstract class**，不是 C# interface。加子类用 `: IXxx` 继承。
7. **对象池回收 vs 销毁**：子弹「死亡」是 `SetActive(false)` 回池（`BulletPool.Remove`），不是 `Destroy`；`gameOverDelegate` 负责整体清理。独立测试模式例外（直接 Instantiate/Destroy）。多米诺骨牌同理走 `DominoPool`。
8. **编辑器脚本**放在 `Editor/` 目录并用 `#if UNITY_EDITOR` 包裹；本工程还额外给每个 `Editor/` 目录配了 `includePlatforms: [Editor]` 的 asmdef（见 §0）。
9. **伤害统一走 `HPElement.TakeDamage(source, damage)`**（本工程新增）。它默认就是 `SetHP(-damage)`，与旧行为完全一致；只有需要「伤害来源方向」的受击者才重写它——多米诺骨牌就是靠它拿到子弹飞行方向来算命中角度的。`DamageSystem.Damage` 是唯一入口。
10. **`Material.HasProperty` 不等于「能 GetColor」**：有些特效 shader 把 `_Color` 声明成 Vector/Float，`HasProperty` 为 true 但 `GetColor` 会刷错误日志。判断颜色属性请用 `HasColor`（`ICharacter.CacheHitFeedback` 已修）。

---

## 14. 常见修改入口速查

| 我想… | 去改 / 看 |
|---|---|
| 加一种新子弹（数据驱动，推荐） | 打开 `Resources/Config/BulletConfigTable.asset`，在 `bullets` 列表加一行填编号/模型路径/数值/运动方式；用 `CreateBullet(bulletId,...)` 发射。无需写子类/建独立预制体/改池注册 |
| 加一种新子弹（旧方式，兼容） | `BulletSystem/Bullet/` 新建 `: IBullet`，实现 `GetBulletName()/Move()`（池会自动注册同名 key） |
| 加一种新运动方式 | `BulletSystem/Config/BulletMoveType.cs` 加枚举 + `BulletSystem/Move/` 写策略 + `BulletMoveStrategyFactory` 注册 |
| 加一种新发射器（代码写死） | `BulletSystem/Spawner/` 新建 `: ISpawner`，实现 `Init()/FireWave()` |
| 用数据做弹幕（推荐） | 菜单 `Tools/弹幕编辑器` 建 `BulletPatternData`；场景挂 `PatternSpawner` 指定资产 |
| 空场景快速看弹幕 | `PatternSpawner`（或任意 ISpawner）勾 `standaloneTest` |
| 加武器（数据驱动，推荐） | 打开 `Resources/Config/WeaponConfigTable.asset`，在 `weapons` 列表加一行填 `bulletId`/发射形态；武器预制体挂 `DataWeapon` 并填对应 `weaponId` |
| 加武器（旧方式，兼容） | `Charactor/Weapon/` 新建 `: IWeapon`，实现 `Fire()`（参考 `ShotGun`） |
| 加角色 | `Charactor/Charactor/` 新建 `: ICharacter`，实现 `Attack/Skill/...` |
| 改伤害规则 | `IManager/DamageSystem.cs` |
| 加/改地图 | 打开 `Resources/Config/MapConfigTable.asset` 加一行（`mapName`/`ruleHandlerTypeName`/`missions`）；规则写在 `Map/` 新建的 `: MapRuleHandler` 里 |
| 加角色（数据驱动） | 打开 `Resources/Config/CharacterConfigTable.asset` 加一行（`prefabPath`/`race`/`defaultWeaponId`） |
| 改 Boss 行为 | `Dreamer/DreamerAI.cs` 的 `SetupTree`；节点在 `Dreamer/DreamerAI*.cs` |
| 加页面/流程 | `PageState/` 新建 `: ISceneState`，在相应状态里 `m_Controller.SetState(...)` 跳转 |
| 改 HUD | `IManager/PlayerInfoUI.cs` |
| 改输入/操作 | `Player/PlayerInputHandler.cs` |
| 不想开 UI 流程，直接验证战斗管线 | 打开 `Scenes/WhiteBoxTest.unity` 直接 Play；参数在 `WhiteBoxTestBootstrapper` 的 Inspector 上改（见 §9.2） |
| 直接进某一关（走真实管线） | 打开 `Scenes/LevelQuickStart.unity`，改 `mapName` 为 `CockroachesSea` / `Domino`，Play |
| 调多米诺关卡数值 | 首选 `Resources/Config/MapConfigTable.asset` → Domino 行 → `参数` 表（字段名下拉选，见 §9.1.1）；改默认值才动 `Map/Domino/DominoRuleHandler.cs` 顶部参数区；档位表在 `Core/DominoSpec.cs` |
| 调任意地图的玩法数值 | `MapConfigTable.asset` 对应行的 `parameters` 表加一条，字段名从下拉里选（见 §9.1.1）。handler 上加个 public 字段就能配，零样板 |
| 调多米诺路线 | 菜单 `Tools/多米诺/新建阵型编辑对象` → Scene View 里拖拐点球 / Ctrl+左键点地面加点 / Shift+左键点球删点 → 点 Inspector 的**「保存到资产」** → 场景里那个编辑对象可以删掉。运行时读 `Resources/Config/DominoRouteTable.asset` |
| 阵型为什么不生效 | `MapSceneBuilder.Build()` 开局先 `ClearScene()` 清掉场景所有根物体，`DominoRouteHolder` 活不到 `OnMapBegin`。所以**必须存成资产**；只存场景没用。Console 会打印本局阵型来自 Holder / 资产 / 代码默认 |
| 路线参数谁说话 | 默认以 Holder 上每条路线自己的 `spacingRatio / growthMax / startWeight / jitter` 为准；想用关卡参数统一压一遍，勾 `DominoRuleHandler.overrideRouteTuning` |
| 跑单测 / 整关冒烟测试 | `Assets/Tests/EditMode`（纯逻辑）、`Assets/Tests/PlayMode`（整关流程），命令行见 §0 |
| 给某张地图加一个和玩家对抗的 NPC | 新建 `: RivalNpc<你的目标类型>`（`Npc/RivalNpc.cs`，见 §8.3），只实现 `AcquireTarget` + `OnEngage`；handler 里 `AddComponent` → `Spawn(...)` → `OnMapUpdate` 里 `Tick(dt)`。照抄 `Map/Domino/DominoRival.cs` |
| 全局跨系统 API | `DreamDreamGame.cs`（加转发方法） |

---

## 15. 待办 / 已知问题

- `ISpawner`/`PatternSpawner` 的正式发射强依赖完整战斗管线（MapSystem/BulletPool）；已加 `standaloneTest` 缓解但独立模式不处理伤害/回收。
- ~~`BulletPool` 池 key 硬编码~~ 已改为按 `bulletName` 自动注册（`EnsurePool`）；旧硬编码名仅保留兼容旧预制体子弹。
- `Rebound1/2/3Bullet` 已在池注册但源码中未见对应 `IBullet` 子类实现（可改用数据驱动 `BulletConfig` + `collisionNum` 表达反弹）。
- 数据驱动子弹依赖手动准备的基础预制体 `Resources/Prefab/Bullet/DataBulletBase`（含 `DataBullet` 组件），以及四个配置表 `Resources/Config/*ConfigTable.asset`（各一个文件，成行编辑，见 §6.5、§9.1）。
- 数据驱动武器的通用预制体是 `Resources/Prefab/Weapon/DataWeapon`（含 `DataWeapon` 组件 + `muzzle`/`target` 两个子物体，名字小写，`PlayerInputHandler` 按名查找）。`WeaponConfig.modelPrefabPath` 留空即回退到它。
- `DreamerAIMoveToShotPosition` 未接入树；`InputSystem`/`EventSystem` 部分为占位。
- 大量 `GameObject.Find(...)` 取 UI/场景对象，改名易踩坑。
- 美术预制体 `Resources/Prefab/Map/CockroachesSea` 里存在**重名定位点**（2 个 `floor` / `player1position` / `dreamerposition` / `DreamerShotPosition` / `CockroachesPosition`），开局会被 `MapSceneBuilder.WarnDuplicatedMarkers` 警告。`GameObject.Find` 只会命中其中一个，目前不影响通关，但建议美术侧清理掉多余节点。
- 多米诺关卡目前用 `DominoRival` 这个轻量 AI 顶替恶魔玩家位。接入真正的双人对战后应该把它换掉（把技能路由到第二个 `ICharacter` 即可，`DominoSkillController` 已按 race 分技能）。
- 多米诺连锁演出对 120 张牌可能长达十几秒。已经加了「越倒越快」的加速度曲线（0.32s → 0.05s），若实测仍嫌长可再做分段跳过。
```
