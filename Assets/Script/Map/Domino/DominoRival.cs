using Script.Npc;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 恶魔方 AI 对手 = 通用对抗 NPC（<see cref="RivalNpc{TTarget}"/>）+ 多米诺玩法。
    ///
    /// 策划案里恶魔是**玩家**，但本工程一局只实例化一个角色，
    /// 没有对手的话天使只要站着等做梦人铺完就赢了，双向平衡值这套拉锯机制根本用不上。
    ///
    /// 通用部分（出生/重生、选目标节流、走站位点、面向目标、被打死后假死）在基类里。
    /// 这里只写多米诺自己的三件事：
    ///   * 挑目标：优先拆靠后的大牌（做梦人会回头补最前面的缺口，拆后段收益最高，§5.3 注）；
    ///   * 施压：站在牌的正/背面持续「射击」，把该牌的平衡值 B 往自己这侧压——
    ///     天使可以从另一侧对射把 B 拉回来，形成策划案 §4.2 想要的拉锯；
    ///   * 技能：走到 pushRange 内且冷却就绪时，直接用「蛮力推倒」引爆关键牌。
    /// </summary>
    public class DominoRival : RivalNpc<DominoPiece>
    {
        [Tooltip("每秒对目标骨牌施加的平衡值压力。")]
        public float pressurePerSecond = 26f;

        private static readonly NpcVisualSpec DemonLook = new NpcVisualSpec
        {
            bodyColor = new Color(0.75f, 0.2f, 0.35f),
            markColor = new Color(0.2f, 0.05f, 0.1f),
        };

        private DominoRuleHandler _handler;

        public void Bind(DominoRuleHandler handler, Vector3 spawnPoint)
        {
            _handler = handler;
            // 恶魔阵营：天使子弹打得动它，它的存在也计入玩家数缩放。
            Spawn(spawnPoint, 2, DemonLook);
        }

        /// <summary>连锁已锁定结果，恶魔不用再挣扎。</summary>
        protected override bool IsSuspended => _handler == null || _handler.Cascading;

        protected override DominoPiece AcquireTarget()
        {
            return _handler != null ? _handler.PickSabotageTarget() : null;
        }

        protected override bool IsTargetValid(DominoPiece target)
        {
            return target != null && target.State == DominoState.Standing;
        }

        protected override void OnEngage(DominoPiece target, float planarDistance, float deltaTime)
        {
            // 靠得够近就直接用技能引爆，否则持续施压。
            if (planarDistance <= _handler.pushRange && _handler.PushCooldownLeft <= 0f)
            {
                _handler.TryUseBrutePush(transform.position);
                DropTarget();
                return;
            }

            if (planarDistance > fireRange) return;

            Vector3 dir = target.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                target.ApplyImpulse(dir.normalized, pressurePerSecond * deltaTime);
            }
        }

        protected override void OnDefeated()
        {
            Debug.Log("[DominoRival] 恶魔被击退，稍后重整旗鼓。");
        }
    }
}
