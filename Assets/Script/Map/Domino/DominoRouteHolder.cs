using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 挂在桌面美术预制体上的路线容器（策划案 §5.1 / §8）。
    ///
    /// 策划在编辑器里拖 <see cref="routes"/> 的拐点，Gizmos 会实时画出路径、
    /// 反解出的槽位以及可行性结论（不可行时整条线画红）。
    /// 运行时 <see cref="DominoRuleHandler"/> 会自动找场景里的 Holder；
    /// 找不到就用 <see cref="DominoRouteFactory"/> 现场生成三条默认路线，
    /// 保证没有美术资源时关卡也能跑通。
    ///
    /// waypoints 用**局部坐标**，随 Holder 的 Transform 整体挪动/旋转。
    /// </summary>
    public class DominoRouteHolder : MonoBehaviour
    {
        [Tooltip("阵型资产。编辑完点 Inspector 的「保存到资产」，运行时就从这份资产重现阵型。\n" +
                 "资产必须放在 Resources 下（默认 Assets/Resources/Config/DominoRouteTable.asset）。")]
        public DominoRouteAsset routeAsset;

        [Tooltip("所有预设链条路线。做梦人同时只铺一条，铺满或判死链后换下一条。")]
        public List<DominoRoute> routes = new List<DominoRoute>();

        [Tooltip("最终牌 T 的重量，用于反解末牌重量（w_N = w_T / pushRatio）。")]
        public float finalWeight = DominoSpec.FinalWeight;

        [Tooltip("最终牌台座位置（局部坐标）。所有路线的末点都会被对齐到这里。")]
        public Vector3 finalPedestal = new Vector3(0f, 0f, 16f);

        [Tooltip("起始牌台座位置（局部坐标）。所有路线的首点都会被对齐到这里。")]
        public Vector3 startPedestal = new Vector3(0f, 0f, -14f);

        [Tooltip("编辑器里画出反解后的每个槽位。牌多时可关掉省性能。")]
        public bool drawSlots = true;

        [Tooltip("自动把每条路线的首点吸到起始台座、末点吸到最终牌台座。" +
                 "关掉后必须自己画准，否则末牌够不到最终牌，链条永远连不上。")]
        public bool alignEndpointsToPedestals = true;

        [Tooltip("把所有拐点压到台座所在的水平面。运行时骨牌一律摆在桌面高度，" +
                 "关掉后编辑器里看到的路径长度会和运行时不一致。")]
        public bool flattenToTablePlane = true;

        /// <summary>取世界坐标的路线列表。</summary>
        public List<DominoRoute> GetWorldRoutes()
        {
            List<DominoRoute> list = new List<DominoRoute>(routes.Count);
            foreach (DominoRoute route in routes)
            {
                if (route == null || !route.IsValid) continue;
                list.Add(ResolveWorldRoute(route));
            }

            return list;
        }

        /// <summary>
        /// 把一条局部路线解析成运行时真正会用的世界路线：
        /// 局部→世界、首末点吸到台座、压平到桌面高度。
        ///
        /// Gizmos、Inspector 校验、运行时铺牌全部走这个函数，
        /// 保证「编辑器里画的绿线」就是「运行时铺出来的链条」。
        /// </summary>
        public DominoRoute ResolveWorldRoute(DominoRoute route)
        {
            DominoRoute world = route.ToWorld(transform);
            List<Vector3> points = world.waypoints;

            if (alignEndpointsToPedestals && points.Count >= 2)
            {
                points[0] = WorldStartPedestal;
                points[points.Count - 1] = WorldFinalPedestal;
            }

            if (flattenToTablePlane)
            {
                float y = WorldStartPedestal.y;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 p = points[i];
                    p.y = y;
                    points[i] = p;
                }
            }

            return world;
        }

        public Vector3 WorldStartPedestal => transform.TransformPoint(startPedestal);
        public Vector3 WorldFinalPedestal => transform.TransformPoint(finalPedestal);

        /// <summary>
        /// 把当前编辑结果烘进阵型资产：路线全部转成世界坐标存下来。
        ///
        /// 存世界坐标而不是局部坐标，是为了让运行时不依赖任何 Transform——
        /// 资产读出来就能直接铺，不需要场景里还留着这个 Holder。
        /// </summary>
        public void WriteToAsset(DominoRouteAsset asset)
        {
            if (asset == null) return;

            asset.routes = GetWorldRoutes();
            asset.finalWeight = finalWeight;
            asset.startPedestal = WorldStartPedestal;
            asset.finalPedestal = WorldFinalPedestal;
        }

        /// <summary>把阵型资产读回 Holder 继续编辑：世界坐标转回本 Holder 的局部坐标。</summary>
        public void ReadFromAsset(DominoRouteAsset asset)
        {
            if (asset == null) return;

            finalWeight = asset.finalWeight;
            startPedestal = transform.InverseTransformPoint(asset.startPedestal);
            finalPedestal = transform.InverseTransformPoint(asset.finalPedestal);

            routes = asset.CloneRoutes();
            foreach (DominoRoute route in routes)
            {
                for (int i = 0; i < route.waypoints.Count; i++)
                {
                    route.waypoints[i] = transform.InverseTransformPoint(route.waypoints[i]);
                }
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 1f);
            Gizmos.DrawWireSphere(WorldStartPedestal, 0.6f);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 1f);
            Gizmos.DrawWireSphere(WorldFinalPedestal, 1.2f);

            foreach (DominoRoute route in routes)
            {
                if (route == null || !route.IsValid) continue;

                DominoRoute world = ResolveWorldRoute(route);
                DominoRoutePlan plan = DominoRoutePlanner.Plan(world, finalWeight);

                Gizmos.color = plan.feasible ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.95f, 0.2f, 0.2f);
                for (int i = 1; i < world.waypoints.Count; i++)
                {
                    Gizmos.DrawLine(world.waypoints[i - 1], world.waypoints[i]);
                }

                foreach (Vector3 p in world.waypoints)
                {
                    Gizmos.DrawWireCube(p, Vector3.one * 0.35f);
                }

                if (!drawSlots || !plan.feasible) continue;

                foreach (DominoSlot slot in plan.slots)
                {
                    float h = DominoSpec.Height(slot.weight);
                    float w = DominoSpec.Width(slot.weight);
                    float t = DominoSpec.Thickness(slot.weight);
                    Matrix4x4 old = Gizmos.matrix;
                    Gizmos.matrix = Matrix4x4.TRS(
                        slot.position + Vector3.up * h * 0.5f,
                        Quaternion.LookRotation(slot.forward, Vector3.up),
                        Vector3.one);
                    Gizmos.DrawWireCube(Vector3.zero, new Vector3(w, h, t));
                    Gizmos.matrix = old;
                }
            }
        }
#endif
    }

    /// <summary>
    /// 没有美术 Holder 时的默认路线生成器：从起始台座绕出三条走向不同、长短不一的路线。
    ///
    /// 长度控制在「反解可行」的区间内：
    /// 以 w0=1、w_T=32、pushRatio=1.5、spacingRatio=0.9 为例，
    /// g=1.4（最陡）时理论长度约 21，g 逼近下界时可到 70 以上，
    /// 所以路线总长落在 24~60 之间基本都能解出来。
    /// </summary>
    public static class DominoRouteFactory
    {
        /// <summary>
        /// 生成默认路线组。
        /// </summary>
        /// <param name="start">起始台座（世界坐标）</param>
        /// <param name="end">最终牌台座（世界坐标）</param>
        /// <param name="count">路线条数</param>
        public static List<DominoRoute> BuildDefault(Vector3 start, Vector3 end, int count)
        {
            List<DominoRoute> routes = new List<DominoRoute>();
            count = Mathf.Clamp(count, 1, 6);

            // 侧向偏移量：0（直线）、+ 大弧、- 中弧、+ 小弧……交替展开，避免三条线叠在一起。
            float[] bows = { 0f, 9f, -9f, 5f, -5f, 13f };

            for (int i = 0; i < count; i++)
            {
                float bow = bows[i % bows.Length];
                routes.Add(BuildArc($"Route{i + 1}", start, end, bow, 6 + i));
            }

            return routes;
        }

        /// <summary>把起点终点用一条二次贝塞尔弧连起来，再采样成折线拐点。</summary>
        private static DominoRoute BuildArc(string routeName, Vector3 start, Vector3 end, float bow, int segments)
        {
            DominoRoute route = new DominoRoute
            {
                routeName = routeName,
                startWeight = 1f,
                spacingRatio = 0.9f,
                growthMax = 1.4f,
                jitter = 0.15f,
                waypoints = new List<Vector3>(),
            };

            Vector3 dir = end - start;
            dir.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, dir.normalized);
            Vector3 control = (start + end) * 0.5f + right * bow;

            segments = Mathf.Max(2, segments);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Quadratic(start, control, end, t);
                p.y = start.y;
                route.waypoints.Add(p);
            }

            return route;
        }

        private static Vector3 Quadratic(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }
    }
}
