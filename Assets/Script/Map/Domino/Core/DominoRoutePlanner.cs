using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>路线反解出的一个槽位：放在哪、朝哪、多重。</summary>
    public struct DominoSlot
    {
        /// <summary>槽位序号，0 = 起始牌 S。</summary>
        public int index;

        /// <summary>落点（与路线同一坐标系）。</summary>
        public Vector3 position;

        /// <summary>牌面法线（= 路线切线，牌沿路线方向倒下）。</summary>
        public Vector3 forward;

        /// <summary>该槽位预设重量。</summary>
        public float weight;

        /// <summary>沿路线的弧长坐标，调试用。</summary>
        public float arcLength;
    }

    /// <summary>一条路线的反解结果。</summary>
    public class DominoRoutePlan
    {
        /// <summary>路线是否可行。不可行时 <see cref="slots"/> 为空，运行时应跳过该路线。</summary>
        public bool feasible;

        /// <summary>不可行的原因 / 可行时的摘要，供编辑器与日志显示。</summary>
        public string message = "";

        /// <summary>实际解出的单步重量增长系数 g。</summary>
        public float growth = 1f;

        /// <summary>路线总长。</summary>
        public float routeLength;

        /// <summary>最终牌所在位置（= 路线末点）。校验末牌够不够得着它时用。</summary>
        public Vector3 finalPosition;

        /// <summary>按 g 算出的理论铺设长度（未做尾部微缩放前）。</summary>
        public float plannedLength;

        /// <summary>槽位表，按从起点到终点排列。</summary>
        public readonly List<DominoSlot> slots = new List<DominoSlot>();

        public int SlotCount => slots.Count;
    }

    /// <summary>
    /// 路线反解器（策划案 §5.2）。纯 C# 类，无 MonoBehaviour，可 EditMode 单测。
    ///
    /// 输入：一条手绘路线 + 最终牌重量。
    /// 输出：这条路线上要放几张牌、每张放在哪、多重。
    ///
    /// 约束（全部必须满足）：
    ///   1. 末牌能推倒最终牌：w_N * pushRatio &gt;= w_T
    ///   2. 每步能推下一张：  w_{i+1} / w_i = g &lt;= growthMax（且 growthMax &lt;= pushRatio）
    ///   3. 间距小于前一张牌高：spacing_i = h_i * spacingRatio，spacingRatio &lt; 1
    ///   4. 间距之和正好铺满路线：Σ spacing_i = L
    ///
    /// 求解：对 g ∈ (1, growthMax] 二分。
    ///   路线越长 → g 越小 → 牌更多更密；路线越短 → g 逼近 growthMax。
    ///   若 g = growthMax 时理论长度仍大于路线长度（塞不下足够的过渡牌），判定不可行。
    ///
    /// 与策划案的一处修正：原文写 <c>N = floor(log(w_N/w0)/log g) + 1</c>，
    /// 但 floor 会让末牌重量**小于** w_T/pushRatio，直接违反约束 1。
    /// 这里改用 ceil，保证 w_N * pushRatio &gt;= w_T 严格成立。
    /// </summary>
    public static class DominoRoutePlanner
    {
        /// <summary>二分下界。g 太接近 1 会让牌数爆炸，这里兜住。</summary>
        public const float MinGrowth = 1.02f;

        /// <summary>牌数硬上限，防止路线画得离谱时把一条路线铺出上千张。</summary>
        public const int MaxSlotCount = 200;

        private const int BinarySearchIterations = 60;

        /// <summary>循环保险丝：g 逼近 1 时理论牌数会趋于无穷，这里硬截断。</summary>
        private const int HardSlotCap = 4096;

        /// <summary>
        /// 反解一条路线。
        /// </summary>
        /// <param name="route">路线（坐标系随调用方，通常已转成世界坐标）</param>
        /// <param name="finalWeight">最终牌 T 的重量</param>
        /// <param name="pushRatio">推倒的重量倍率阈值，默认 1.5</param>
        /// <param name="randomSeed">jitter 用的随机种子，同种子结果稳定可复现</param>
        public static DominoRoutePlan Plan(DominoRoute route, float finalWeight,
            float pushRatio = DominoSpec.PushRatio, int randomSeed = 0)
        {
            DominoRoutePlan plan = new DominoRoutePlan();

            if (route == null || !route.IsValid)
            {
                plan.message = "路线至少需要两个拐点。";
                return plan;
            }

            float length = route.TotalLength();
            plan.routeLength = length;
            plan.finalPosition = route.EndPoint;
            if (length <= 0.001f)
            {
                plan.message = "路线长度为 0。";
                return plan;
            }

            float w0 = Mathf.Max(0.01f, route.startWeight);
            float spacingRatio = Mathf.Clamp(route.spacingRatio, 0.05f, 0.99f);
            float growthMax = Mathf.Clamp(route.growthMax, MinGrowth + 0.001f, pushRatio);

            // 末牌重量由最终牌反推：w_N >= w_T / pushRatio
            float wN = finalWeight / Mathf.Max(0.01f, pushRatio);

            if (w0 >= wN)
            {
                // 起始牌本身就够重，一张牌直接推倒最终牌。
                plan.growth = 1f;
                float single = spacingRatio * DominoSpec.Height(w0);
                if (single < length - 0.001f)
                {
                    plan.message = $"起始牌重量({w0:F2})已足够推倒最终牌，但路线({length:F1})比单张牌的够到距离({single:F1})还长，接不上。";
                    return plan;
                }

                AppendSlots(plan, route, new[] { w0 }, length, spacingRatio, randomSeed);
                if (!VerifyChain(plan, finalWeight, out string singleBreak))
                {
                    plan.slots.Clear();
                    plan.message = singleBreak;
                    return plan;
                }

                plan.feasible = true;
                plan.plannedLength = single;
                plan.message = $"单张牌直连：w0={w0:F2}";
                return plan;
            }

            // ── 二分 g，使理论铺设长度逼近路线实际长度 ────────────────────
            float lengthAtMax = PlannedLength(w0, wN, growthMax, spacingRatio, out int nAtMax);
            if (lengthAtMax > length + 0.001f)
            {
                plan.growth = growthMax;
                plan.plannedLength = lengthAtMax;
                plan.message =
                    $"路线太短：g 已到上限 {growthMax:F2} 仍需要 {nAtMax} 张牌 / {lengthAtMax:F1} 长度，" +
                    $"而路线只有 {length:F1}。请把路线画长一点，或调高 growthMax / 调低 spacingRatio。";
                return plan;
            }

            float lo = MinGrowth;
            float hi = growthMax;
            float lengthAtMin = PlannedLength(w0, wN, lo, spacingRatio, out int nAtMin);
            if (lengthAtMin < length - 0.001f)
            {
                // 路线比最密铺法还长：牌数已到下界，只能靠尾部缩放拉开间距。
                // 缩放后若间距 >= 牌高就真的够不着了，此时判不可行。
                float scale = length / Mathf.Max(0.0001f, lengthAtMin);
                if (scale * spacingRatio >= 1f)
                {
                    plan.growth = lo;
                    plan.plannedLength = lengthAtMin;
                    plan.message =
                        $"路线太长：即使按最小增长 g={lo:F2} 铺 {nAtMin} 张牌也只够 {lengthAtMin:F1}，" +
                        $"路线 {length:F1} 需要把间距拉大 {scale:F2} 倍，超过牌高会断链。";
                    return plan;
                }
            }

            float g = growthMax;
            for (int i = 0; i < BinarySearchIterations; i++)
            {
                g = (lo + hi) * 0.5f;
                float l = PlannedLength(w0, wN, g, spacingRatio, out _);
                // L(g) 关于 g 单调递减：g 越大牌越少越短。
                if (l > length) lo = g;
                else hi = g;
            }

            g = (lo + hi) * 0.5f;
            float planned = PlannedLength(w0, wN, g, spacingRatio, out int slotCount);
            if (slotCount > MaxSlotCount)
            {
                plan.growth = g;
                plan.message = $"槽位数 {slotCount} 超过上限 {MaxSlotCount}，请把路线画短或调高 growthMax。";
                return plan;
            }

            float[] weights = new float[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                weights[i] = w0 * Mathf.Pow(g, i);
            }

            // 末牌只要「够得着最终牌」就行，没必要按 g 一路涨到超出需求：
            // ceil 取整会让 w_N 略微过冲（比如 1.4^10 = 28.9 而实际只需要 21.3），
            // 把它压回 w_N 既省一档体积，也不会破坏「单步增长 <= growthMax」——
            // 因为按 ceil 的定义，前一张 w_{N-1} 必然 <= w_N。
            if (weights[slotCount - 1] > wN) weights[slotCount - 1] = wN;
            if (weights[slotCount - 1] * pushRatio < finalWeight) weights[slotCount - 1] = wN;

            plan.growth = g;
            plan.plannedLength = planned;
            if (!AppendSlots(plan, route, weights, length, spacingRatio, randomSeed))
            {
                int placed = plan.SlotCount;
                plan.slots.Clear();
                plan.message = $"铺设中途越过了路线末端（只放下 {placed}/{slotCount} 张），路线拐点可能有重合点。";
                return plan;
            }

            // 最后一道关：拿运行时那套触碰判定把整条链走一遍。
            // 光「间距 < 牌高」不够——拐角太急时下一张牌落在倒向的侧面，
            // 图上根本不会有这条边，牌铺满了链条照样断在拐角处。
            if (!VerifyChain(plan, finalWeight, out string breakMessage))
            {
                plan.slots.Clear();
                plan.message = breakMessage;
                return plan;
            }

            plan.feasible = true;
            plan.message = $"可行：{slotCount} 张牌，g={g:F3}，末牌 w={weights[slotCount - 1]:F2}";
            return plan;
        }

        /// <summary>
        /// 逐对检查「上一张倒下能不能碰到下一张」，末槽位还要能碰到最终牌。
        /// 判定用的是 <see cref="DominoChainSolver.CanReach"/>，与运行时建边完全同一套代码。
        /// </summary>
        private static bool VerifyChain(DominoRoutePlan plan, float finalWeight, out string message)
        {
            message = "";
            List<DominoSlot> slots = plan.slots;

            for (int i = 1; i < slots.Count; i++)
            {
                DominoSlot from = slots[i - 1];
                DominoSlot to = slots[i];
                if (DominoChainSolver.CanReach(from.position, from.forward,
                        DominoSpec.Height(from.weight), DominoSpec.Width(from.weight),
                        to.position, DominoSpec.Width(to.weight)))
                {
                    continue;
                }

                float turn = Vector3.Angle(from.forward, to.forward);
                message = $"链条断在第 {i - 1} → {i} 张之间（拐角 {turn:F0}°）：" +
                          "牌倒下会擦着下一张的侧面过去，推不动。把这个拐角画圆一些，或者多加几个拐点分摊转角。";
                return false;
            }

            if (slots.Count > 0)
            {
                DominoSlot last = slots[slots.Count - 1];
                if (!DominoChainSolver.CanReach(last.position, last.forward,
                        DominoSpec.Height(last.weight), DominoSpec.Width(last.weight),
                        plan.finalPosition, DominoSpec.Width(finalWeight)))
                {
                    message = $"末牌（第 {slots.Count - 1} 张）碰不到最终牌：" +
                              "路线末端必须正对最终牌台座，别在终点前拐急弯。";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 给定 g，算出需要多少张牌以及它们铺满需要多长。
        /// N = ceil(log(w_N/w0)/log g) + 1，保证末牌重量 >= w_N。
        /// </summary>
        private static float PlannedLength(float w0, float wN, float g, float spacingRatio, out int slotCount)
        {
            float logG = Mathf.Log(g);
            int n = Mathf.CeilToInt(Mathf.Log(wN / w0) / logG) + 1;

            // 这里**不能**夹到 MaxSlotCount：夹了会让返回的长度被低估，
            // 上层拿这个低估值跟路线长度比较就会误报「路线太长」。
            // 真正的牌数上限交给 Plan 里的 slotCount > MaxSlotCount 判定，
            // HardSlotCap 只是防止 g 逼近 1 时循环炸掉的保险丝。
            slotCount = Mathf.Clamp(n, 1, HardSlotCap);

            float sum = 0f;
            float w = w0;
            for (int i = 0; i < slotCount; i++)
            {
                sum += spacingRatio * DominoSpec.Height(w);
                w *= g;
            }

            return sum;
        }

        /// <summary>
        /// 按重量表沿路线铺出槽位。
        /// 槽位 i 的弧长 = 前 i 个间距之和，最后一个间距正好把最终牌顶在路线末端，
        /// 因此这里对所有间距做一次统一缩放 k = 路线长 / 理论长。
        /// </summary>
        private static bool AppendSlots(DominoRoutePlan plan, DominoRoute route, IList<float> weights,
            float routeLength, float spacingRatio, int randomSeed)
        {
            float planned = 0f;
            for (int i = 0; i < weights.Count; i++)
            {
                planned += spacingRatio * DominoSpec.Height(weights[i]);
            }

            float scale = planned > 0.0001f ? routeLength / planned : 1f;
            System.Random rng = new System.Random(randomSeed);

            float arc = 0f;
            float prevOffset = 0f;
            for (int i = 0; i < weights.Count; i++)
            {
                if (!route.SampleAt(arc, out Vector3 pos, out Vector3 tangent))
                {
                    break;
                }

                // 侧向抖动纯观感，绕 Y 轴取切线的右手方向。
                if (route.jitter > 0.0001f && i > 0)
                {
                    Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                    float offset = (float)(rng.NextDouble() * 2.0 - 1.0) * route.jitter;

                    // 决定链条通不通的是**相邻两张的侧向差**，不是抖动本身的绝对值。
                    // 不加这个夹取，jitter 会随机把某一步的侧向差顶出「触碰条件」的余量，
                    // 整条链就断在一个纯观感参数上。这里只放 35% 的余量给抖动，剩下的留给拐角。
                    float budget = (DominoSpec.Width(weights[i - 1]) + DominoSpec.Width(weights[i])) * 0.5f * 0.35f;
                    offset = Mathf.Clamp(offset, prevOffset - budget, prevOffset + budget);

                    pos += right * offset;
                    prevOffset = offset;
                }

                plan.slots.Add(new DominoSlot
                {
                    index = i,
                    position = pos,
                    forward = tangent,
                    weight = weights[i],
                    arcLength = arc,
                });

                arc += spacingRatio * DominoSpec.Height(weights[i]) * scale;
            }

            return plan.SlotCount == weights.Count;
        }
    }
}
