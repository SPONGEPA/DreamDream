# Dream!Dream!! 开发指南

本工程是俯视角 3D 弹幕游戏。文档以正式 Unity 工程为准，不以历史试玩包或验证副本为准。目录、程序集和入口参见[项目结构](ProjectStructure.md)。

## 1. 打开与运行

1. Unity Hub 中添加工程根目录（同一级包含 `Assets`、`Packages`、`ProjectSettings`），使用 [ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt) 指定的 **Unity 2022.3.34f1c1**。工程使用 URP、Input System、Timeline 与 Unity Test Framework，依赖以 [包清单](../Packages/manifest.json)和锁文件为准。首次导入需要等待资源导入及脚本编译。
2. 打开 [StartState](../Assets/Scenes/StartState.unity) 并 Play。从这里验证完整菜单、选图、对战和结算；不要用直接打开 `BattleState` 代替完整流程，因为那样不一定有本局选择和初始化状态。
3. **单人**：开始游戏 → 出发准备 → 选择阵营、角色和武器 → 地图。地图页同时选择简单／普通／困难，默认普通；点确定才保存地图和难度，返回则放弃本页未确认的修改。难度开局应用给单人 AI 和支持难度的地图规则，其余地图仍有 AI 难度区别。再来一局沿用上次选择；返回主菜单后开始新流程不视为全局存档。战斗界面不提供难度切换。
4. **联机**：两个实例中打开联机大厅，房主创建房间并选图，客机按界面输入地址加入。各席位选择阵营、角色、武器并准备，房主开局。正式联机支持 2–4 人与 Domino、蟑螂海、黑白块，Climbing 是单人地图。单人难度不影响联机；联机双方应使用同一工程版本。

## 2. 常见开发流程

### 地图、胜负和镜头

- 在 [地图配置表](../Assets/Resources/Config/MapConfigTable.asset) 为地图配置唯一 `mapName`、双方任务、规则类全名、场地与镜头参数。规则类型和参数参考 [MapConfig](../Assets/Script/Map/Config/MapConfig.cs)。地图任务文案不自动等于胜负逻辑，调整后检查对应规则处理器和结算。联机要另外核对房主选图、同步及房间回流。
- 三张正式联机地图由 [BattleState 场景](../Assets/Scenes/BattleState.unity) 中的 `DreamArenaSet` 选择已有地图实例。共用布景改源 Prefab；只针对本场景的调整做实例覆盖。Climbing 的当前正式路径由 `MapSceneBuilder` 按场地配置生成白盒，改同名素材不会自动改变这条生成路径。Domino 路线可参考[专门文档](Level_Domino.md)。
- 地图 Prefab 根上的 `MapBoundary` 提供镜头边界：可选地面 Collider、合并子节点 Collider、外围墙体内沿或自定义矩形。Scene 打开 Gizmos 可看绿色范围，`padding` 每侧正值外扩、负值内缩；自定义模式可拖拽。运行时修改来源子物体或 Collider 后调用 `Refresh()`，或调用 `Invalidate()` 让下一次查询重算。它描述可绕 Y 轴旋转的**矩形取景范围**，不改变角色碰撞、AI 可达区域或占格判定。
- 全局战斗镜头参数在 [BattleCameraSettings](../Assets/Resources/Config/BattleCameraSettings.asset)。俯视地图个别的俯角或遮挡处理用 `ArenaCameraView`，不要把地图名或节点名重新写进取景逻辑。验证四边、四角、不同长宽比和受击时的实际瞄准点。

- 第三人称镜头在 `MapConfigTable → BlackAndWhite → Arena → Third Person` 调整。`Pitch` 是初始角度，`Min Pitch` 控制抬头，`Max Pitch` 控制低头。0° 为平视，负数向上。黑白块初始 30°、范围 −5°～60°；新配置默认 18°～60°。上下限填反时按数值排序，最终限制在 ±89° 内。俯视地图不使用这组参数。

### 多米诺卧室箱庭

- [Blender 源场景](../ArtSource/DominoBedroom/Sunroom.blend) 保留分件、程序材质、灯光和正交相机。[分组 FBX](../ArtSource/DominoBedroom/DominoBedroom.fbx) 供模型交换，不带背景底板，也不负责复现 Cycles 的光照。[预览](../ArtSource/DominoBedroom/Preview.jpg) 不含游戏动态对象。
- 正式入口是 [Domino.prefab](../Assets/Resources/Prefab/Map/Domino.prefab) 下的 `DominoBedroom`。Unity 使用 [DominoRoom](../Assets/Resources/Prefab/Map/DominoRoom/) 内的原生 Mesh 和共享材质，替换 FBX 不会自动更新游戏。地毯对应原场地；不要给家具加碰撞，不要把整组挂到相机避障引用。
- 在 `MapConfigTable → Domino → arena.thirdPerson` 调整第三人称参数。开局以 `dreamerSpawnPosition` 为水平朝向目标，只在本地角色首次绑定时生效。`confineToArena` 防止越过矮墙穿入家具。正交箱庭开关默认关闭。详见[渲染说明](Rendering.md#多米诺卧室箱庭)。
- 多米诺第三人称天使按 Q 时，`BattleInput` 仍为 5 个 float 和 1 个标志字节。`0x40` 表示 XZ 是地面落点，瞄准 Y 通道携带武器水平角（弧度）；房主用本局桌面高度还原落点。合并输入时保留 Q 按下时的落点，武器用最新瞄准。未标记包仍按原坐标读取；要同时保留两种瞄准，主客机需使用同版。
- 替换模型时优先改 `DominoDealerView`：保留 `DominoDreamer` 下的 `GripTarget`，让新模型的捏合点跟随其世界位姿，手掌在其上方，手指沿局部前后轴夹牌。不要用动画反写目标、生成真牌或重置放牌计时。客机只插值外观，目标来自 `BattleFrame.Hand`。
- 从 `StartState` 进入单人多米诺，检查开场朝向、旋转、沿墙收臂和手指落点。用天使瞄地按 Q，再在联机客机重复，同时检查普通射击和恶魔推倒。PlayMode 运行 `CameraDominoBounds` 和多米诺胜负、联机冒烟用例。

### 角色、武器和弹幕

- 基础弹外观由 `BulletConfigTable.modelPrefabPath` 指向 `Prefab/Bullet/` 下的表现预制体。果冻 `FireBall` / `JellyLarge`、硬糖 `HardCandy` / `HardCandyLarge`、星光糖 `DreamStar`。`DreamToyCore` 使用无碰撞的单位球，等比 Scale 直接对应球体直径（不再按旧 Quad 边长折半）。批量微调同类外壳用 `Assets/Material/DreamToyCombat/` 对应的 Danger / Friendly 材质对，保持两者的 Bullet Size Multiplier 一致。不要缩放 `DataBulletBase` 或修改发射半径。

- 角色、武器、基础子弹分别在 [CharacterConfigTable](../Assets/Resources/Config/CharacterConfigTable.asset)、[WeaponConfigTable](../Assets/Resources/Config/WeaponConfigTable.asset)、[BulletConfigTable](../Assets/Resources/Config/BulletConfigTable.asset) 注册。保持 ID 唯一；角色 Prefab 上 `DataCharacter` 的 `_characterId`、武器上 `DataWeapon` 的 `_weaponId` 必须对应配置。`Resources.Load` 使用相对于 `Resources` 的路径，不以 `Assets/` 开头，也不带扩展名。新增 ID 后验证选装、出场和联机个人选择。
- Unity 菜单 **Tools → 弹幕编辑器 (Bullet Pattern Editor)** 打开编辑器；正式模板放在 [BulletPatterns](../Assets/Resources/BulletPatterns)，预警范围模板放在 [Ranges](../Assets/Resources/BulletPatterns/Ranges)。可以创建 `Bullet/Bullet Pattern` 或 `Bullet/Warning Range` 资产。预警攻击层支持锁定玩家、随机、固定位置，以及偏移、每波多次、间隔和特效。改预警特效后在编辑器点击保存，更新 [PatternEffects](../Assets/Resources/Config/PatternEffects.asset)。玩家组装沿用临时模板执行，不必为每套组合另外创建永久资产。
- 做梦人配合动画：参考 [MoonKeeper Prefab](../Assets/Resources/Prefab/Dreamer/MoonKeeper.prefab) 和 [Timeline 示例](../Assets/Resources/Prefab/Dreamer/MoonKeeper/MoonKeeper.playable)。在 Timeline 添加「弹幕模板轨道」，绑定发射用 Transform，再添加「弹幕模板」Clip 并指定数据资产。Clip 太短会截掉未发出的后续波次；配置 Timeline 后不再走该做梦人的默认模板轮播。中立做梦人负责场地机制，不是普通可击杀敌人。联机验证时同时观察房主与客机的预警、弹幕和结算，避免客机重复执行权威伤害。

- 抛射滚动：在弹幕编辑器打开 [PlasterRoll](../Assets/Resources/BulletPatterns/PlasterRoll.asset)，使用实体弹幕层、`EachPlayer` 和配置 21（`ParabolicRoll`）。每个生成点代表锁定落点，不是空中起点。飞行时间、弧高、半径、落地伤害、侧推及地面交互在层上配置，滚动伤害、默认速度和外观来自子弹表。预警由同一层生成，勿另加伤害圈。用已有 Timeline 片段控制出招时间；地图仅提供起点、边界和轨迹交互。联机默认半径 0.8，调整尺寸需同时核对客机模型。

- 扩展特殊弹幕：在 `BulletMoveStrategyFactory` 注册无状态运动策略，同时实现 `IPatternShotStrategy.Spawn`。通过 `IPatternShotContext` 获取场地边界、解析视觉起点、检查预警容量、调用 `Create` 和 `ShowWarning`。`Create` 自动登记战斗时钟与寿命；每弹状态放在 `DataBullet.MotionState`，实现 `IBulletMotionState.Reset` 清理池复用状态。普通策略不实现发射扩展，仍由原更新流程驱动。
- 地面交互：在 `BulletConfigTable` 勾选 `Is Physical`（默认仅 21），模板层 `interactWithGround` 可单独关闭。策略在真正落地时调用 `bullet.ReportGroundSegment(p, p)`，之后只报告贴地运动段 `(from, to)`，不要在空中报告。地图按需实现 `IPhysicalProjectileField.GroundSegment`，自行决定经过地块的效果。标记不启用 Unity 刚体动力学，也不根据高度猜测接地。

### 黑白块 Boss 调参

在 [MoonKeeperSkills](../Assets/Resources/Prefab/Dreamer/MoonKeeper/MoonKeeperSkills.asset) 的 Inspector 调节开场等待、阶段分界、随机休息区间以及各技能的权重、冷却与收势。`Weights` 的 X/Y/Z 分别是剩余 >60 秒、20–60 秒和最后 20 秒的相对分数；0 禁用。开局等待 1.2 秒后选招，结束后依阶段休息 2.5–4、1.5–3、0.8–2 秒。冷却从起手计算；有多招开放时禁止连选上一招，隔一招再选按 35% 权重计。全在冷却时等待，不会强行释放。当前不根据玩家位置选招，不编排连招。

每招使用同目录下的独立 `Cast*.playable`，只放一个弹幕轨和一个非循环正频率模板片段。前摇 = 片段起点 + 模板 delay，双轨为 0.45 + 0.35 秒。片段须覆盖末波并再留至少 0.25 秒，收势时长单独配置。`Motion` 是唯一动作编号，勿重复。技能池无效时记录错误并回退；在 MoonKeeper 实例清空 `Skill Set` 后重新开局即可使用原固定 Timeline。修改后验证完整波次、暂停、重开和客机中途收到状态，主客版本保持一致。

### 界面

- 正式主菜单、出发准备、三个选择页和结算在 `Assets/Scenes` 编辑；大厅、个人选装覆盖层和战斗 HUD 在 [DreamMenu](../Assets/Resources/UI/DreamMenu) 的 Prefab 中编辑。尽量保留原有 `MenuPage`、`SelectionView` 与按钮引用；改名或重建节点后检查序列化引用、点击、返回和确认取消逻辑。
- 难度按钮是 [MapState](../Assets/Scenes/MapState.unity) 内 `DifficultySettings` 的三个可编辑按钮，按 Easy／Mid／Hard 顺序绑定给 `SelectionView.DifficultyButtons`，共用正常／紧凑布局。旧战斗 HUD 的难度控件保留为禁用对象，不从地图配置重新启用。

## 3. 验证与出包

- 编辑器内可以用 **Window → General → Test Runner** 运行 EditMode 和 PlayMode；地图和 HUD 的显示效果再用正常窗口和小窗口手工检查。当前难度改动在 Unity 2022.3.34f1c1 完整回归：**EditMode 20/20，PlayMode 40/40**，包含两边单人难度、确认／取消、再战、HUD 隐藏和原联机路径。
- 批处理跑同一工程前，保存并关闭它的编辑器；不要让两个 Unity 编辑器同时打开同一个项目目录，也不要删锁绕过占用。从工程根目录运行：

```powershell
powershell.exe -NoProfile -File .\Tools\UnityPlaytest.ps1 -CheckOnly
powershell.exe -NoProfile -File .\Tools\UnityPlaytest.ps1 -TestsOnly
```

- 有多套 Unity 时可用 `-EditorPath`，或设置 `UNITY_EDITOR_PATH`。不加 `-TestsOnly` 时，脚本会在测试通过后构建 Win64。日志在 `Logs/DreamOnline3D/<运行编号>`，构建在 `Builds/DreamOnline3D/<运行编号>`；构建目录中的 `PlayTwo.cmd` 用于本机双窗口联机试玩。`Tools/DreamOnlineWin` 是独立工具，不替代正式 Unity 对局验收。
- 发布或迁移时，保持 `.meta` 与资产同行。检查 Unity Console 的编译错误、Missing Script、失效 Prefab 引用，并从启动场景跑至少一次单人和双窗口联机。提交范围和不应提交的内容见[项目结构：版本控制边界](ProjectStructure.md#版本控制边界)。
