using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 玩家与骨牌的物理交互（策划案 §4.7）。开局由规则处理器挂到角色身上。
    ///
    /// 三件事：
    ///   1. **被顶开**：倒下的牌压到玩家时把玩家推出碰撞体，形成走位压力。
    ///   2. **防卡缝**：玩家被夹在两张牌之间且持续动不了时，沿最空旷的方向强制位移一小段。
    ///      宁可轻微穿模，也不能卡死。
    ///   3. **凝滞减速**：蓝牌倒下时给玩家挂一个限时减速。
    ///
    /// 玩家是 transform 驱动、没有 Rigidbody 的，所以推挤必须自己算——
    /// 这也顺带满足了「玩家不能推动直立的骨牌」（直立牌是 Kinematic，物理上互不影响）。
    /// </summary>
    public class DominoPlayerBody : MonoBehaviour
    {
        [Tooltip("玩家的近似碰撞半径。")]
        public float radius = 0.45f;

        [Tooltip("判定被卡住需要持续多久。")]
        public float stuckThreshold = 0.5f;

        [Tooltip("解卡时的强制位移距离。")]
        public float unstuckDistance = 1.2f;

        private DominoRuleHandler _handler;
        private PlayerInputHandler _input;
        private Vector3 _lastPosition;
        private float _stuckTimer;
        private float _slowTimer;
        private float _slowScale = 1f;

        private static readonly Vector3[] EscapeDirections =
        {
            new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f),
            new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -1f),
            new Vector3(0.707f, 0f, 0.707f), new Vector3(-0.707f, 0f, 0.707f),
            new Vector3(0.707f, 0f, -0.707f), new Vector3(-0.707f, 0f, -0.707f),
        };

        public void Bind(DominoRuleHandler handler)
        {
            _handler = handler;
            _input = GetComponent<PlayerInputHandler>();
            _lastPosition = transform.position;
        }

        /// <summary>施加一次限时减速（蓝牌「凝滞」）。</summary>
        /// <param name="scale">速度系数，0.5 = 移速减半</param>
        /// <param name="duration">持续秒数</param>
        public void ApplySlow(float scale, float duration)
        {
            _slowScale = Mathf.Clamp(scale, 0.1f, 1f);
            _slowTimer = Mathf.Max(_slowTimer, duration);
            _input?.SetSpeedScale(_slowScale);
        }

        private void Update()
        {
            if (DreamDreamGame.Active?.Online != null &&
                (!DreamDreamGame.Active.Online.Playing || GetComponent<Script.Charactor.ICharacter>().IsDead)) return;
            TickSlow();
            TickPush();
        }

        private void TickSlow()
        {
            if (_slowTimer <= 0f) return;

            _slowTimer -= Time.deltaTime;
            if (_slowTimer <= 0f)
            {
                _slowScale = 1f;
                _input?.SetSpeedScale(1f);
            }
        }

        private void TickPush()
        {
            if (_handler == null) return;

            Vector3 center = transform.position + Vector3.up * 0.6f;
            Collider[] hits = Physics.OverlapSphere(center, radius + 0.2f);

            int overlapCount = 0;
            Vector3 push = Vector3.zero;

            foreach (Collider hit in hits)
            {
                if (hit == null) continue;

                DominoPiece piece = hit.GetComponentInParent<DominoPiece>();
                if (piece == null) continue;

                Vector3 closest = hit.ClosestPoint(center);
                Vector3 delta = center - closest;
                delta.y = 0f;

                float dist = delta.magnitude;
                if (dist > radius) continue;

                overlapCount++;
                // 完全陷进碰撞体内部时 ClosestPoint 会返回 center 本身，此时用牌面法线兜底。
                Vector3 dir = dist > 0.0001f ? delta / dist : piece.transform.forward;
                push += dir * (radius - dist + 0.02f);
            }

            if (overlapCount > 0)
            {
                transform.position += new Vector3(push.x, 0f, push.z);
            }

            UpdateStuckState(overlapCount);
        }

        /// <summary>被两张以上的牌夹住且几乎没有位移时，判定为卡缝并强制脱困。</summary>
        private void UpdateStuckState(int overlapCount)
        {
            Vector3 moved = transform.position - _lastPosition;
            moved.y = 0f;
            _lastPosition = transform.position;

            if (overlapCount < 2 || moved.sqrMagnitude > 0.0004f)
            {
                _stuckTimer = 0f;
                return;
            }

            _stuckTimer += Time.deltaTime;
            if (_stuckTimer < stuckThreshold) return;

            _stuckTimer = 0f;
            Escape();
        }

        private void Escape()
        {
            Vector3 center = transform.position + Vector3.up * 0.6f;
            Vector3 best = Vector3.zero;
            float bestClearance = -1f;

            foreach (Vector3 dir in EscapeDirections)
            {
                float clearance = Physics.Raycast(center, dir, out RaycastHit hit, unstuckDistance * 2f)
                    ? hit.distance
                    : unstuckDistance * 2f;

                if (clearance > bestClearance)
                {
                    bestClearance = clearance;
                    best = dir;
                }
            }

            if (best == Vector3.zero) return;

            transform.position += best * unstuckDistance;
            _lastPosition = transform.position;
        }

        /// <summary>调试用：当前是否处于减速状态。</summary>
        public bool IsSlowed => _slowTimer > 0f;
    }
}
