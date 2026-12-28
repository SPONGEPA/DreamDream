using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Script.Map.Domino.Tests
{
    /// <summary>
    /// <see cref="DominoRoutePlanner"/> 的 EditMode 单测（策划案 §8「单元测试」）。
    ///
    /// 覆盖：长路线解出的 g 更小、短路线 g 触顶时正确报不可行、
    /// 末牌重量满足 w_N * pushRatio &gt;= w_T、间距始终小于牌高。
    /// </summary>
    public class DominoRoutePlannerTests
    {
        private const float FinalWeight = DominoSpec.FinalWeight; // 32
        private const float PushRatio = DominoSpec.PushRatio;     // 1.5

        private static DominoRoute StraightRoute(float length)
        {
            return new DominoRoute
            {
                routeName = $"Straight{length}",
                waypoints = new List<Vector3> { Vector3.zero, new Vector3(0f, 0f, length) },
                startWeight = 1f,
                spacingRatio = 0.9f,
                growthMax = 1.4f,
                jitter = 0f,
            };
        }

        [Test]
        public void 常规长度的路线可行()
        {
            DominoRoutePlan plan = DominoRoutePlanner.Plan(StraightRoute(32f), FinalWeight, PushRatio);

            Assert.IsTrue(plan.feasible, plan.message);
            Assert.Greater(plan.SlotCount, 1);
            Assert.LessOrEqual(plan.growth, 1.4f + 0.0001f);
            Assert.Greater(plan.growth, 1f);
        }

        [Test]
        public void 路线越长解出的g越小牌越多()
        {
            DominoRoutePlan shortPlan = DominoRoutePlanner.Plan(StraightRoute(32f), FinalWeight, PushRatio);
            DominoRoutePlan longPlan = DominoRoutePlanner.Plan(StraightRoute(55f), FinalWeight, PushRatio);

            Assert.IsTrue(shortPlan.feasible, shortPlan.message);
            Assert.IsTrue(longPlan.feasible, longPlan.message);

            Assert.Less(longPlan.growth, shortPlan.growth, "路线越长，单步增长应当越缓");
            Assert.Greater(longPlan.SlotCount, shortPlan.SlotCount, "路线越长，牌应当越多");
        }

        [Test]
        public void 路线太短时判定为不可行()
        {
            // g 到上限 1.4 时仍需要约 21 个单位才能从 w0=1 长到 21.3，
            // 只给 6 个单位塞不下足够的过渡牌。
            DominoRoutePlan plan = DominoRoutePlanner.Plan(StraightRoute(6f), FinalWeight, PushRatio);

            Assert.IsFalse(plan.feasible);
            StringAssert.Contains("路线太短", plan.message);
        }

        [Test]
        public void 末牌重量必须能推倒最终牌()
        {
            foreach (float length in new[] { 32f, 40f, 50f, 65f })
            {
                DominoRoutePlan plan = DominoRoutePlanner.Plan(StraightRoute(length), FinalWeight, PushRatio);
                Assert.IsTrue(plan.feasible, $"长度 {length} 应当可行：{plan.message}");

                float last = plan.slots[plan.SlotCount - 1].weight;
                Assert.GreaterOrEqual(last * PushRatio, FinalWeight - 0.001f,
                    $"长度 {length} 的末牌 {last} 推不倒最终牌 {FinalWeight}");
            }
        }

        [Test]
        public void 每一步的重量增长都不超过上限()
        {
            DominoRoutePlan plan = DominoRoutePlanner.Plan(StraightRoute(40f), FinalWeight, PushRatio);
            Assert.IsTrue(plan.feasible, plan.message);

            for (int i = 1; i < plan.SlotCount; i++)
            {
                float ratio = plan.slots[i].weight / plan.slots[i - 1].weight;
                Assert.LessOrEqual(ratio, 1.4f + 0.01f, $"第 {i} 步增长 {ratio} 超过 growthMax");
                Assert.LessOrEqual(ratio, PushRatio + 0.01f, $"第 {i} 步增长 {ratio} 超过 pushRatio，前一张推不动后一张");
            }
        }

        [Test]
        public void 相邻间距始终小于前一张牌高()
        {
            DominoRoutePlan plan = DominoRoutePlanner.Plan(StraightRoute(36f), FinalWeight, PushRatio);
            Assert.IsTrue(plan.feasible, plan.message);

            for (int i = 1; i < plan.SlotCount; i++)
            {
                float spacing = Vector3.Distance(plan.slots[i - 1].position, plan.slots[i].position);
                float height = DominoSpec.Height(plan.slots[i - 1].weight);
                Assert.Less(spacing, height, $"第 {i - 1} → {i} 的间距 {spacing} 不小于牌高 {height}，链条会断");
            }
        }

        [Test]
        public void 首槽位落在起点末槽位不超过终点()
        {
            DominoRoute route = StraightRoute(36f);
            DominoRoutePlan plan = DominoRoutePlanner.Plan(route, FinalWeight, PushRatio);
            Assert.IsTrue(plan.feasible, plan.message);

            Assert.Less(Vector3.Distance(plan.slots[0].position, route.StartPoint), 0.01f, "起始牌必须落在起始台座");

            DominoSlot last = plan.slots[plan.SlotCount - 1];
            float gapToEnd = Vector3.Distance(last.position, route.EndPoint);
            float lastHeight = DominoSpec.Height(last.weight);
            Assert.Less(gapToEnd, lastHeight, "末牌到最终牌台座的距离必须小于末牌牌高，否则推不到最终牌");
        }

        [Test]
        public void 无效路线返回不可行而不是崩溃()
        {
            Assert.IsFalse(DominoRoutePlanner.Plan(null, FinalWeight).feasible);
            Assert.IsFalse(DominoRoutePlanner.Plan(new DominoRoute(), FinalWeight).feasible);

            DominoRoute degenerate = new DominoRoute
            {
                waypoints = new List<Vector3> { Vector3.zero, Vector3.zero },
            };
            Assert.IsFalse(DominoRoutePlanner.Plan(degenerate, FinalWeight).feasible);
        }
    }

    /// <summary>
    /// <see cref="DominoSpec"/> 的数值换算测试：档位表必须被精确复刻，
    /// 因为链条间距、推倒半径全都建立在这张表上。
    /// </summary>
    public class DominoSpecTests
    {
        [Test]
        public void 档位表上的高度宽度厚度被精确复刻()
        {
            float[] weights = { 1f, 2f, 4f, 8f, 16f, 32f };
            float[] heights = { 0.6f, 1.0f, 1.8f, 3.0f, 5.0f, 8.0f };
            float[] widths = { 0.4f, 0.6f, 1.0f, 1.8f, 3.0f, 5.0f };
            float[] thicks = { 0.1f, 0.15f, 0.25f, 0.4f, 0.7f, 1.2f };

            for (int i = 0; i < weights.Length; i++)
            {
                Assert.AreEqual(heights[i], DominoSpec.Height(weights[i]), 0.001f);
                Assert.AreEqual(widths[i], DominoSpec.Width(weights[i]), 0.001f);
                Assert.AreEqual(thicks[i], DominoSpec.Thickness(weights[i]), 0.001f);
            }
        }

        [Test]
        public void 尺寸随重量单调递增()
        {
            float previous = 0f;
            for (float w = 0.5f; w <= 40f; w += 0.5f)
            {
                float h = DominoSpec.Height(w);
                Assert.Greater(h, previous);
                previous = h;
            }
        }

        [Test]
        public void 玩家数缩放按策划案夹在1到3之间()
        {
            Assert.AreEqual(1f, DominoSpec.PlayerScale(1), 0.001f);
            Assert.AreEqual(1f, DominoSpec.PlayerScale(2), 0.001f);
            Assert.AreEqual(2f, DominoSpec.PlayerScale(4), 0.001f);
            Assert.AreEqual(3f, DominoSpec.PlayerScale(6), 0.001f);
            Assert.AreEqual(3f, DominoSpec.PlayerScale(20), 0.001f);
        }

        [Test]
        public void 平衡值上限与回复速率符合公式()
        {
            Assert.AreEqual(80f, DominoSpec.MaxBalance(8f), 0.001f);      // k_hp = 10
            Assert.AreEqual(16f, DominoSpec.Recover(8f, 1f), 0.001f);     // k_r = 2
            Assert.AreEqual(48f, DominoSpec.Recover(8f, 3f), 0.001f);     // 人多时上限 3 倍
        }

        [Test]
        public void 紫色回响可以越级推动更重的牌()
        {
            Assert.IsFalse(DominoSpec.CanPushByWeight(4f, 12f, false));
            Assert.IsTrue(DominoSpec.CanPushByWeight(4f, 12f, false, pusherIsPurple: true));
        }
    }
}
