# dream_ClaudeOpus5

`Dream!Dream!!` 的 Unity 工程：**Unity 2022.3.34f1c1 + URP 14.0.11**，支持单人对抗与 2–4 人联机对局。

- [开发指南](Docs/Development.md)：运行、测试、出包、地图、角色、弹幕和 Timeline 制作。
- [项目结构](Docs/ProjectStructure.md)：正式入口、资产目录、各模块职责和 Git 提交范围。
- [Domino 关卡专题](Docs/Level_Domino.md)：多米诺骨牌玩法与相关配置。

---

## 怎么跑

### 方式一：走完整流程（正式路径）

打开 `Assets/Scenes/StartState.unity` → Play。

```
StartState → MainMenuState → SelectState ⇄ {CharactorState / MapState / WeaponState}
           → BattleState → GameOverState
```

单人在 **地图选择**页用鼠标或 `A` / `D` 选图，可选蟑螂海、Domino、黑白块和 Climbing。难度也在这一页设置，默认普通；点「确定」保存地图与难度，点「返回」放弃未确认的修改。回到出发准备后再开战。

### 方式二：直接进关卡（调试路径，推荐）

打开 `Assets/Scenes/LevelQuickStart.unity`，在 Inspector 把 `Map Name` 改成
`CockroachesSea` 或 `Domino`，Play 即可。它走的是同一条真实管线，只是省掉了菜单。

### 操作

| 输入 | 行为 |
|---|---|
| `WASD` | 移动 |
| 鼠标 | 瞄准（射线打到 `land` 层的地面） |
| 鼠标左键（点按 / 长按） | 开火 |
| `空格` | 角色技能 |
| `Q` | **地图技能**（多米诺关卡：天使=黄金骨牌，恶魔=蛮力推倒） |

---

## 两个关卡

### 1. 蟑螂海 `CockroachesSea`

按原工程逻辑复刻，规则在 `Assets/Script/Map/CockroachesSea/CockroachesSeaRuleHandler.cs`：

- 每 `createRate` 秒刷一只蟑螂（难度按钮切 1 / 2 / 3 秒），**本局总量上限 20 只**；
- 天使子弹打中 → 蟑螂消失；恶魔子弹打中 → 蟑螂分裂；
- 场上蟑螂 ≥ 15 只 → 梦恶魔胜；
- 场上清零并保持 10 秒 → 梦天使胜。

> 总量上限是通关的前提：无限刷时「清零保持 10 秒」永远达不成。

### 2. 多米诺骨牌 `Domino`

策划案：`Docs/Level_Domino.md`；实现说明：`Assets/Script/ARCHITECTURE.md` §9.4。

- **开局场上只有最终牌 T**（重量 32，全场最大），起始牌都得做梦人现摆；
- 做梦人沿预设路线铺牌，牌数与每张牌的重量由 `DominoRoutePlanner` 从「路线长度」自动反解；
- 骨牌不是「血条清零就死」，而是**天平**：正面挨打平衡值 `B` 增、反面挨打 `B` 减，
  `|B|` 触顶才倒，倒向**输出较低**的一侧 —— 两人对射同一张牌就变成拉锯；
- 单次命中 `ΔB = -damage × dot(子弹方向, 牌面法线)`：正对牌面 100%，45° 约 71%，擦侧边 0；
- 每放一张牌跑一次链条连通判定（空间网格 + 增量建边 + 双向可达集）；
- **链条从 S 连通到 T 的瞬间锁定结果**，播放连锁演出 → 最终牌倒下 → 梦天使胜；
- **240 秒耗尽仍没倒 → 梦恶魔胜**。

关卡数值集中在 `DominoRuleHandler` 顶部；骨牌档位表在 `Core/DominoSpec.cs`。

---

## 工程结构

```
Assets/
  Script/                     游戏代码（asmdef: DreamDream.Runtime）
    Map/Domino/               多米诺关卡
      Core/                   纯逻辑（asmdef: DreamDream.Domino.Core，可单测）
      Editor/                 路线可行性校验 Inspector
    ARCHITECTURE.md           框架总览，改代码前先读这个
  Tests/
    EditMode/                 纯逻辑单测（20 条）
    PlayMode/                 整关冒烟测试（3 条）
  Resources/Config/           四张配置表：Bullet / Weapon / Character / Map
Docs/
  Level_Domino.md             多米诺关卡策划案
```

数据驱动：加子弹 / 武器 / 角色 / 地图都是在 `Resources/Config/*ConfigTable.asset` 里加一行，
地图再配一个 `MapRuleHandler` 子类即可，不用改框架。

---

## 测试

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\2022.3.34f1c1\Editor\Unity.exe"

# 纯逻辑单测：档位表 / 路线反解 / 链条判定
& $unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults edit.xml

# 整关冒烟测试：两个关卡从开局跑到结算
& $unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml
```

PlayMode 用例覆盖：

| 用例 | 验证内容 |
|---|---|
| 蟑螂海关卡能从开局跑到结算 | 刷怪 → 计数 → 胜负判定整条链路 |
| 多米诺关卡能铺牌并在链条连通后判定天使胜利 | 路线反解可行 → 做梦人铺牌 → 链条连通 → 连锁 → T 倒下 |
| 多米诺关卡时间耗尽时判定恶魔胜利 | 倒计时归零的失败分支 |
