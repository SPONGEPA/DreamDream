using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 骨牌数值换算表（策划案 §7.1 / 附录公式速查）。
    ///
    /// 纯静态计算，不依赖任何 MonoBehaviour，便于 EditMode 单测。
    ///
    /// 关于尺寸公式的一点说明：
    /// 策划案正文写「同密度下 h ∝ weight^(1/3)」，但 §7.1 的档位表并不满足该关系
    /// （w 从 1 涨到 32 时 h 从 0.6 涨到 8.0，指数约 0.75 而非 0.33）。
    /// 两者冲突时以**档位表为准**——因为链条间距、推倒半径全都建立在实际牌高上，
    /// 用 1/3 次方会让最终牌只有不到 2 个单位高，与「最大骨牌 8 单位」的场景尺度矛盾。
    /// 因此这里对档位表做 log-log 分段插值：档位点上精确复刻表格，档位之间平滑过渡。
    /// 路线反解（<see cref="DominoRoutePlanner"/>）也直接调用本类求高度，
    /// 用数值累加代替闭式求和，保证「规划出的间距」与「运行时真实牌高」永远一致。
    /// </summary>
    public static class DominoSpec
    {
        // ── §7.1 档位表 ────────────────────────────────────────────────────
        //            XS     S     M     L     XL    MAX
        private static readonly float[] TierWeight = { 1f, 2f, 4f, 8f, 16f, 32f };
        private static readonly float[] TierHeight = { 0.6f, 1.0f, 1.8f, 3.0f, 5.0f, 8.0f };
        private static readonly float[] TierWidth = { 0.4f, 0.6f, 1.0f, 1.8f, 3.0f, 5.0f };
        private static readonly float[] TierThick = { 0.1f, 0.15f, 0.25f, 0.4f, 0.7f, 1.2f };

        // ── §7.1 系数 ──────────────────────────────────────────────────────
        /// <summary>生命值系数：Hmax = k_hp * weight。</summary>
        public const float KHp = 10f;

        /// <summary>回复系数：R = k_r * weight * playerScale。</summary>
        public const float KRecover = 2f;

        /// <summary>倒地伤害系数：dmg = k_dmg * weight。</summary>
        public const float KDamage = 1f;

        /// <summary>最终牌（MAX 档）的倒地伤害额外加成，让 32 重量落在策划表的 30 附近。</summary>
        public const float MaxTierDamageBonus = 1f;

        /// <summary>推倒的重量倍率阈值：weight_i * PushRatio >= weight_j 才推得动。</summary>
        public const float PushRatio = 1.5f;

        /// <summary>回复速率缩放的玩家数基准（1v1 为基准）。</summary>
        public const float PlayerBase = 2f;

        /// <summary>回复速率缩放上限，防止人数极多时骨牌变成铁板。</summary>
        public const float PlayerScaleMax = 3f;

        /// <summary>金色骨牌固定档位重量（Medium）。</summary>
        public const float GoldenWeight = 4f;

        /// <summary>最终牌（MAX 档）重量。</summary>
        public const float FinalWeight = 32f;

        /// <summary>最大牌高，用作空间网格的 cellSize 与查询半径上界。</summary>
        public static float MaxHeight => TierHeight[TierHeight.Length - 1];

        /// <summary>最大牌宽。</summary>
        public static float MaxWidth => TierWidth[TierWidth.Length - 1];

        // ── 尺寸 ───────────────────────────────────────────────────────────

        /// <summary>按重量求牌高（档位表 log-log 插值）。</summary>
        public static float Height(float weight) => Interpolate(TierHeight, weight);

        /// <summary>按重量求牌宽。</summary>
        public static float Width(float weight) => Interpolate(TierWidth, weight);

        /// <summary>按重量求牌厚。</summary>
        public static float Thickness(float weight) => Interpolate(TierThick, weight);

        // ── 数值 ───────────────────────────────────────────────────────────

        /// <summary>平衡值上限 Hmax = k_hp * weight（正负区间的半宽）。</summary>
        public static float MaxBalance(float weight) => KHp * Mathf.Max(0.0001f, weight);

        /// <summary>每秒回复量 R_eff = k_r * weight * playerScale。</summary>
        public static float Recover(float weight, float playerScale)
            => KRecover * Mathf.Max(0.0001f, weight) * playerScale;

        /// <summary>倒地范围伤害 = k_dmg * weight（MAX 档额外加成）。</summary>
        public static int FallDamage(float weight)
        {
            float dmg = KDamage * weight;
            if (weight >= TierWeight[TierWeight.Length - 1] - 0.001f)
            {
                dmg -= MaxTierDamageBonus; // 32 → 31 → 与策划表 30 同量级
            }

            return Mathf.Max(1, Mathf.RoundToInt(dmg));
        }

        /// <summary>
        /// 回复速率的玩家数缩放：clamp(playerCount / playerBase, 1, playerScaleMax)。
        /// </summary>
        /// <param name="alivePlayerCount">场上存活的梦精灵总数（双方合计）</param>
        public static float PlayerScale(int alivePlayerCount)
            => Mathf.Clamp(alivePlayerCount / PlayerBase, 1f, PlayerScaleMax);

        /// <summary>
        /// 单步可推的**重量条件**：weight_i * PushRatio &gt;= weight_j。
        /// 金色骨牌作为被推方时无条件通过（策划案 §6.2 / §4.5）。
        /// </summary>
        /// <param name="pusherWeight">推的那张牌的重量</param>
        /// <param name="targetWeight">被推的那张牌的重量</param>
        /// <param name="targetIsGolden">被推方是否是金色骨牌</param>
        /// <param name="pusherIsPurple">推方是否是紫色（回响：可越级推动重一档）</param>
        public static bool CanPushByWeight(float pusherWeight, float targetWeight,
            bool targetIsGolden, bool pusherIsPurple = false)
        {
            if (targetIsGolden) return true;

            float ratio = pusherIsPurple ? PushRatio * 2f : PushRatio;
            return pusherWeight * ratio >= targetWeight - 0.0001f;
        }

        // ── 内部：档位表插值 ───────────────────────────────────────────────

        /// <summary>
        /// 在 log(weight)-log(value) 空间对档位表做分段线性插值。
        /// 档位点上精确等于表格值；超出表格范围时按最近的一段外推，保证单调递增。
        /// </summary>
        private static float Interpolate(float[] table, float weight)
        {
            float w = Mathf.Max(0.0001f, weight);

            if (w <= TierWeight[0]) return ExtrapolateSegment(table, 0, 1, w);

            int last = TierWeight.Length - 1;
            if (w >= TierWeight[last]) return ExtrapolateSegment(table, last - 1, last, w);

            for (int i = 0; i < last; i++)
            {
                if (w <= TierWeight[i + 1])
                {
                    return ExtrapolateSegment(table, i, i + 1, w);
                }
            }

            return table[last];
        }

        private static float ExtrapolateSegment(float[] table, int a, int b, float w)
        {
            float logWa = Mathf.Log(TierWeight[a]);
            float logWb = Mathf.Log(TierWeight[b]);
            float t = (Mathf.Log(w) - logWa) / (logWb - logWa);
            float logVa = Mathf.Log(table[a]);
            float logVb = Mathf.Log(table[b]);
            // 必须用 LerpUnclamped：t 落在 [0,1] 之外就是「超出档位表范围」，
            // 这时要按最近一段的斜率外推。用会夹紧的 Mathf.Lerp 会让所有
            // 小于 XS / 大于 MAX 的重量都退化成同一个尺寸，尺寸就不再单调了。
            return Mathf.Exp(Mathf.LerpUnclamped(logVa, logVb, t));
        }
    }
}
