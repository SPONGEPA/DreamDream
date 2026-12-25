using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Script.Map.Domino.Tests
{
    /// <summary>
    /// <see cref="DominoChainSolver"/> 的 EditMode 单测（策划案 §8「单元测试」）。
    ///
    /// 覆盖：1.5 倍重量边界、断链插牌后连通、删节点后不误判连通。
    /// </summary>
    public class DominoChainSolverTests
    {
        /// <summary>沿 +Z 摆一张牌：牌面法线也朝 +Z，倒下方向就是 ±Z。</summary>
        private static DominoChainSolver.Node Place(DominoChainSolver solver, int id, float z, float weight,
            bool golden = false)
        {
            return solver.AddNode(id, new Vector3(0f, 0f, z), Vector3.forward, weight,
                DominoSpec.Height(weight), DominoSpec.Width(weight), golden);
        }

        [Test]
        public void 重量条件_刚好1点5倍时可推_超过则不可推()
        {
            DominoChainSolver solver = new DominoChainSolver();

            // 距离取得足够近，把变量固定在重量上。
            DominoChainSolver.Node a = Place(solver, 1, 0f, 10f);
            DominoChainSolver.Node b = Place(solver, 2, 0.5f, 15f);   // 10 * 1.5 = 15，边界内
            DominoChainSolver.Node c = Place(solver, 3, -0.5f, 15.5f); // 超过阈值

            Assert.IsTrue(solver.CanPush(a, b), "重量刚好 1.5 倍应当可推");
            Assert.IsFalse(solver.CanPush(a, c), "超过 1.5 倍不应可推");
        }

        [Test]
        public void 金色骨牌作为被推方时无视重量规则()
        {
            DominoChainSolver solver = new DominoChainSolver();

            DominoChainSolver.Node small = Place(solver, 1, 0f, 1f);
            DominoChainSolver.Node golden = Place(solver, 2, 0.4f, 4f, golden: true);

            Assert.IsFalse(DominoSpec.CanPushByWeight(1f, 4f, false), "普通牌 1 推不动 4");
            Assert.IsTrue(solver.CanPush(small, golden), "金色骨牌应当无条件被推倒");
        }

        [Test]
        public void 触碰条件_超出牌高够不着()
        {
            DominoChainSolver solver = new DominoChainSolver();

            float weight = 8f;
            float height = DominoSpec.Height(weight); // 3.0

            DominoChainSolver.Node a = Place(solver, 1, 0f, weight);
            DominoChainSolver.Node near = Place(solver, 2, height * 0.8f, weight);
            DominoChainSolver.Node far = Place(solver, 3, -(height * 3f), weight);

            Assert.IsTrue(solver.CanPush(a, near), "间距小于牌高应当够得着");
            Assert.IsFalse(solver.CanPush(a, far), "间距远大于牌高应当够不着");
        }

        [Test]
        public void 触碰条件_侧向偏太多不算命中()
        {
            DominoChainSolver solver = new DominoChainSolver();

            float weight = 8f;
            solver.AddNode(1, Vector3.zero, Vector3.forward, weight,
                DominoSpec.Height(weight), DominoSpec.Width(weight));

            // 正前方 2 个单位，但侧向偏了 5 个单位，倒下的矩形扫不到。
            solver.AddNode(2, new Vector3(5f, 0f, 2f), Vector3.forward, weight,
                DominoSpec.Height(weight), DominoSpec.Width(weight));

            Assert.IsFalse(solver.CanPush(solver.GetNode(1), solver.GetNode(2)));
        }

        [Test]
        public void 断链插牌后立刻判定为连通()
        {
            DominoChainSolver solver = new DominoChainSolver();

            // S(z=0) …… 缺口 …… T(z=4)，两者间距 4，超过 S 的牌高，本来不通。
            DominoChainSolver.Node s = Place(solver, 1, 0f, 4f);
            DominoChainSolver.Node t = Place(solver, 2, 4f, 4f);
            solver.SetStart(s.id);
            solver.SetTarget(t.id);

            Assert.IsFalse(solver.IsConnected, "中间有缺口时不应连通");

            // 补一张中继牌：重量 6 卡在 4*1.5 的边界内（S 推得动它），
            // 它自己的牌高 2.4 又足够够到 T，于是 S → 中继 → T 立刻贯通。
            Place(solver, 3, 2f, 6f);
            Assert.IsTrue(solver.IsConnected, "插入中继牌后应当立刻连通");

            List<int> path = solver.FindPath();
            Assert.IsNotNull(path);
            Assert.AreEqual(1, path[0]);
            Assert.AreEqual(2, path[path.Count - 1]);
        }

        [Test]
        public void 删除中继牌后不再误判连通()
        {
            DominoChainSolver solver = new DominoChainSolver();

            DominoChainSolver.Node s = Place(solver, 1, 0f, 4f);
            DominoChainSolver.Node t = Place(solver, 2, 4f, 4f);
            solver.SetStart(s.id);
            solver.SetTarget(t.id);
            Place(solver, 3, 2f, 6f);
            Assert.IsTrue(solver.IsConnected);

            solver.RemoveNode(3);
            Assert.IsFalse(solver.IsConnected, "删掉中继牌后可达集必须重建，不能残留旧的连通结论");
            Assert.IsNull(solver.FindPath());
        }

        [Test]
        public void 长链条能一路可达()
        {
            DominoChainSolver solver = new DominoChainSolver();

            // 用等间距等重量的一串牌，间距取牌高的 0.8 倍。
            float weight = 8f;
            float step = DominoSpec.Height(weight) * 0.8f;
            const int count = 30;

            for (int i = 0; i < count; i++)
            {
                Place(solver, i + 1, i * step, weight);
                if (i == 0) solver.SetStart(1);
            }

            solver.SetTarget(count);
            Assert.IsTrue(solver.IsConnected);

            List<int> path = solver.FindPath();
            Assert.IsNotNull(path);
            Assert.AreEqual(1, path[0]);
            Assert.AreEqual(count, path[path.Count - 1]);
        }
    }
}
