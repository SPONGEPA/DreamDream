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
- 全局战斗镜头参数在 [BattleCameraSettings](../Assets/Resources/Config/BattleCameraSettings.asset)。地图个别的俯角或遮挡处理用 `ArenaCameraView`，不要把地图名或节点名重新写进取景逻辑。验证四边、四角、不同长宽比和受击时的实际瞄准点。

### 角色、武器和弹幕

- 角色、武器、基础子弹分别在 [CharacterConfigTable](../Assets/Resources/Config/CharacterConfigTable.asset)、[WeaponConfigTable](../Assets/Resources/Config/WeaponConfigTable.asset)、[BulletConfigTable](../Assets/Resources/Config/BulletConfigTable.asset) 注册。保持 ID 唯一；角色 Prefab 上 `DataCharacter` 的 `_characterId`、武器上 `DataWeapon` 的 `_weaponId` 必须对应配置。`Resources.Load` 使用相对于 `Resources` 的路径，不以 `Assets/` 开头，也不带扩展名。新增 ID 后验证选装、出场和联机个人选择。
- Unity 菜单 **Tools → 弹幕编辑器 (Bullet Pattern Editor)** 打开编辑器；正式模板放在 [BulletPatterns](../Assets/Resources/BulletPatterns)，预警范围模板放在 [Ranges](../Assets/Resources/BulletPatterns/Ranges)。可以创建 `Bullet/Bullet Pattern` 或 `Bullet/Warning Range` 资产。预警攻击层支持锁定玩家、随机、固定位置，以及偏移、每波多次、间隔和特效。改预警特效后在编辑器点击保存，更新 [PatternEffects](../Assets/Resources/Config/PatternEffects.asset)。玩家组装沿用临时模板执行，不必为每套组合另外创建永久资产。
- 做梦人配合动画：参考 [MoonKeeper Prefab](../Assets/Resources/Prefab/Dreamer/MoonKeeper.prefab) 和 [Timeline 示例](../Assets/Resources/Prefab/Dreamer/MoonKeeper/MoonKeeper.playable)。在 Timeline 添加「弹幕模板轨道」，绑定发射用 Transform，再添加「弹幕模板」Clip 并指定数据资产。Clip 太短会截掉未发出的后续波次；配置 Timeline 后不再走该做梦人的默认模板轮播。中立做梦人负责场地机制，不是普通可击杀敌人。联机验证时同时观察房主与客机的预警、弹幕和结算，避免客机重复执行权威伤害。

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
