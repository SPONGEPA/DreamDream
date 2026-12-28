# Dream!Dream!! 项目结构

这是可继续编辑的 Unity 2022.3.34f1c1 俯视角 3D 弹幕工程。如何运行、测试和制作新内容见[开发指南](Development.md)。

## 正式工程目录

| 路径 | 放什么／从哪里改 |
| --- | --- |
| [`Assets/Scenes`](../Assets/Scenes) | 正式启动、菜单、选角、选武器、选图、对战、结算场景；也有调试场景。正式启动顺序以 [EditorBuildSettings](../ProjectSettings/EditorBuildSettings.asset) 为准。 |
| [`Assets/Script`](../Assets/Script) | 对局、状态机、角色、地图规则、弹幕、联机和 Unity 编辑器扩展。 |
| [`Assets/Resources/Config`](../Assets/Resources/Config) | 地图、角色、武器、子弹表，Domino 路线、镜头和弹幕特效索引。 |
| [`Assets/Resources/Prefab/Map`](../Assets/Resources/Prefab/Map) | 地图 Prefab、碰撞体与布景资产。正式三图为 Domino、CockroachesSea 与 BlackAndWhite；修改原 Prefab 可继承到场景实例。 |
| [`Assets/Resources/Prefab/Dreamer`](../Assets/Resources/Prefab/Dreamer) | 做梦人 Prefab 与相关 Timeline、动画等资产。 |
| [`Assets/Resources/BulletPatterns`](../Assets/Resources/BulletPatterns) | Bullet Pattern 模板；子目录 `Ranges` 为可复用预警范围。 |
| [`Assets/Resources/UI/DreamMenu`](../Assets/Resources/UI/DreamMenu) | `OnlineLobby`、`PersonalMenu`、`BattlePanel` 与通用 UGUI 组件。 |
| [`Assets/Tests`](../Assets/Tests) | EditMode 规则测试和 PlayMode 正式流程回归。 |
| [`Packages`](../Packages) / [`ProjectSettings`](../ProjectSettings) | 包依赖与锁文件、Unity 版本、构建场景、输入、图层和渲染等工程设置。 |
| [`Tools`](../Tools) / [`Docs`](.) | Unity 一键自检、测试、构建与项目文档。`Tools/DreamOnlineWin` 是独立工具，不是正式游戏入口。 |

工程中已有特殊拼写：角色代码目录为 `Charactor`，选角场景为 `CharactorState.unity`，但状态源码叫 `CharacterState.cs`。资源中的 `Vefects`、`MutiMoonfall` 也是现有名称。不要批量重命名，否则容易破坏资源路径、配置 ID 或场景引用。

## 运行链路

```text
StartState.unity → GameLoop → SceneStateController → StartState → MainMenuState
  单人：SelectState ⇄ 角色 / 武器 / 地图（含难度） → BattleState → GameOverState
  联机：OnlineState → 大厅 / 房间 → OnlineBattle → BattleState → GameOverState → 原房间

BattleState 先让 MapSceneBuilder 准备场地、出生点、HUD 和镜头
           再由 DreamDreamGame 初始化角色、地图规则和弹幕系统
```

`BattleState.unity` 是单人和联机共用的正式战斗场景。`LevelQuickStart`、`WhiteBoxTest`、`BattleState_test` 等不是完整流程的启动入口。联机为房主权威：按一致的地图、席位和装备配置进入同一战斗框架，房主推进规则并同步权威状态，客机应用快照和显示，结算以本局结果为准。

## 代码导航

| 想改什么 | 入口与关联 |
| --- | --- |
| 启动、切换场景 | [GameLoop](../Assets/Script/GameLoop.cs)、[SceneStateController](../Assets/Script/SceneStateController.cs)、`PageState/`。 |
| 单人选装、难度、结算 | [SelectState](../Assets/Script/PageState/SelectState.cs)、[MapState](../Assets/Script/PageState/MapState.cs)、[SelectionMenu](../Assets/Script/SelectPage/SelectionMenu.cs)、[SoloDuel](../Assets/Script/Npc/SoloDuel.cs)、[BattleState](../Assets/Script/PageState/BattleState.cs)、[GameOverState](../Assets/Script/PageState/GameOverState.cs)。难度是本次出发准备的选项，不是联机房间字段。 |
| 对局生命周期、角色与操作 | [DreamDreamGame](../Assets/Script/DreamDreamGame.cs)、[CharacterSystem](../Assets/Script/IManager/CharacterSystem.cs)、[PlayerInputHandler](../Assets/Script/Player/PlayerInputHandler.cs)、`Charactor/` 与 `Npc/`。 |
| 地图、技能、胜负 | [MapSceneBuilder](../Assets/Script/Map/MapSceneBuilder.cs)、[DreamArenaSet](../Assets/Script/Map/DreamArenaSet.cs)、[MapRuleHandler](../Assets/Script/Map/MapRuleHandler.cs) 及 `Map/` 下各关卡目录。地图场景与美术归地图，胜负条件归规则处理器。 |
| 镜头和边界 | [MapBoundary](../Assets/Script/Map/MapBoundary.cs) 提供地图的边界，[ArenaCameraFollow](../Assets/Script/CameraControl/ArenaCameraFollow.cs) 按本机角色和边界决定视野；可视化编辑在 [MapBoundaryEditor](../Assets/Script/Map/Editor/MapBoundaryEditor.cs)。 |
| 弹幕与场地演出 | [Bullet Pattern 数据](../Assets/Script/BulletSystem/Pattern/BulletPatternData.cs)、[PatternRuntime](../Assets/Script/BulletSystem/Pattern/PatternRuntime.cs)、[弹幕编辑器](../Assets/Script/BulletSystem/Editor/BulletPatternEditorWindow.cs)、[PatternDreamer](../Assets/Script/Dreamer/PatternDreamer.cs) 和 [Timeline 轨道](../Assets/Script/Timeline/BulletPatternTrack.cs)。实际目录是 `BulletSystem/Pattern`，部分类型的命名空间仍为 `Script.Charactor.Pattern`。 |
| 联机大厅、战斗同步 | [OnlineState](../Assets/Script/PageState/OnlineState.cs)、[OnlineView](../Assets/Script/Online/OnlineView.cs)、[OnlineBattle](../Assets/Script/Online/OnlineBattle.cs)、[BattleSync](../Assets/Script/Online/BattleSync.cs)、`Online/Shared/` 的房间、对局、连接和快照。 |
| 对战 HUD | [BattlePanel](../Assets/Script/IManager/BattlePanel.cs) 和 [BattlePanel Prefab](../Assets/Resources/UI/DreamMenu/BattlePanel.prefab)。地图结算文案与 HUD 不是胜负判定来源。 |

## 地图职责

| 地图 | 玩法和胜负入口 | 镜头边界来源 |
| --- | --- | --- |
| Domino | 梦天使补齐牌路并推倒终点，梦恶魔阻断牌路并拖到时限；参见 [DominoRuleHandler](../Assets/Script/Map/Domino/DominoRuleHandler.cs)。 | 地面碰撞体。 |
| 蟑螂海 | 双方围绕蟑螂数量对抗：天使清场并维持，恶魔让数量达到阈值；参见 [CockroachesSeaRuleHandler](../Assets/Script/Map/CockroachesSea/CockroachesSeaRuleHandler.cs)。 | 外围墙体内沿，可用地面限幅。 |
| 黑白块 | 天使踩白、恶魔踩黑，结算比较占格数；中立做梦人按时间轴干扰双方。参见 [BlackAndWhiteRuleHandler](../Assets/Script/Map/BlackAndWhite/BlackAndWhiteRuleHandler.cs)。 | 合并格子 Collider，保留 Prefab 自己设置的图层和边距。 |
| Climbing | 单人对抗地图，目标是击败对手。参见 [ClimbingRuleHandler](../Assets/Script/Map/Climbing/ClimbingRuleHandler.cs)。 | 白盒生成时直接绑定生成的地面 Collider。 |

## 程序集边界

- `DreamDream.Runtime`：正式运行时代码；Editor 工具不要被该程序集反向引用。
- `DreamDream.Domino.Core`：Domino 核心规则；`DreamDream.Domino.Editor`、`DreamDream.Map.Editor`、`DreamDream.BulletSystem.Editor` 对应路线、地图及弹幕工具。
- `DreamDream.Domino.Tests` 与 `DreamDream.PlayMode.Tests` 分别对应 EditMode、PlayMode。更改通用流程优先补 PlayMode；规则与几何计算优先补最小、可复现的断言。

## 版本控制边界

- **应提交**：`Assets/`（包含 `.meta`）、`Packages/`、`ProjectSettings/`、项目用 `Tools/`、`Docs/`、根目录启动脚本和版本控制规则。移动 Asset 时同步带上 `.meta`，否则其 GUID 变化会让 Prefab、场景和配置丢引用。
- **不提交**：`Library/`、`Temp/`、`Logs/`、`obj/`、`Builds/`、`UserSettings/`、`.vs/`、`.wuzu/`、`.codemaker/`、`UIElementsSchema/`、自动生成的 `.sln` / `.csproj`、升级日志及任何凭据。不能把存在于这些目录当作可以删除原件的依据。
- **迁移到已有 Git 仓库**：先确认目标分支和旧工作区改动，保留目标 `.git` 与仍有用的 Git 规则。复制正式内容并检查新增／替换／删除，再在新目录打开 Unity 验证。不要直接覆盖 `.git` 或将 `git add -A`、提交、推送与复制混为一步。
