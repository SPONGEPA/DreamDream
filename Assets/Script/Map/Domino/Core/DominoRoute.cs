using System;
using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 一条预设链条路线（策划案 §5.1）。
    ///
    /// 只有 waypoints（拐点）是手绘输入，其余四个参数是调难度的旋钮；
    /// 牌数与每张牌的重量由 <see cref="DominoRoutePlanner"/> 全自动反解，策划不需要一张张摆。
    ///
    /// 坐标是**桌面局部坐标**，由 <c>DominoRouteHolder</c> 的 Transform 转到世界空间。
    /// </summary>
    [Serializable]
    public class DominoRoute
    {
        [Tooltip("路线名，仅用于编辑器显示与日志。")]
        public string routeName = "Route";

        [Tooltip("路径拐点（桌面局部坐标）。首点 = 起始台座，末点 = 最终牌台座。至少两个点。")]
        public List<Vector3> waypoints = new List<Vector3>();

        [Tooltip("起始牌重量 w0。")]
        public float startWeight = 1f;

        [Tooltip("间距 / 牌高。必须 < 1，否则前一张牌倒下够不着后一张。")]
        [Range(0.1f, 0.99f)]
        public float spacingRatio = 0.9f;

        [Tooltip("单步重量增长上限 g_max，必须 <= pushRatio(1.5)。越大牌越少越陡。")]
        [Range(1.01f, 1.5f)]
        public float growthMax = 1.4f;

        [Tooltip("落点垂直于路径方向的随机偏移，纯观感用。")]
        public float jitter = 0.15f;

        /// <summary>路径拐点是否足以构成一条路线。</summary>
        public bool IsValid => waypoints != null && waypoints.Count >= 2;

        /// <summary>路线起点（起始台座）。</summary>
        public Vector3 StartPoint => IsValid ? waypoints[0] : Vector3.zero;

        /// <summary>路线终点（最终牌台座）。</summary>
        public Vector3 EndPoint => IsValid ? waypoints[waypoints.Count - 1] : Vector3.zero;

        /// <summary>折线总长度。</summary>
        public float TotalLength()
        {
            if (!IsValid) return 0f;

            float sum = 0f;
            for (int i = 1; i < waypoints.Count; i++)
            {
                sum += Vector3.Distance(waypoints[i - 1], waypoints[i]);
            }

            return sum;
        }

        /// <summary>
        /// 沿折线按弧长采样。
        /// </summary>
        /// <param name="distance">从起点起算的弧长</param>
        /// <param name="position">采样点位置</param>
        /// <param name="tangent">该点的前进方向（已归一化）</param>
        /// <returns>路线有效且 distance 落在 [0, TotalLength] 内则返回 true</returns>
        public bool SampleAt(float distance, out Vector3 position, out Vector3 tangent)
        {
            position = Vector3.zero;
            tangent = Vector3.forward;
            if (!IsValid) return false;

            float total = TotalLength();
            if (total < 0.0001f) return false;

            // 弧长超出路线末端必须判失败，让调用方停止铺牌。
            // 以前这里会把超出的采样统统夹到末点上，导致溢出的槽位全叠在终点穿模。
            if (distance > total + 0.001f) return false;

            float remain = Mathf.Max(0f, distance);
            for (int i = 1; i < waypoints.Count; i++)
            {
                Vector3 a = waypoints[i - 1];
                Vector3 b = waypoints[i];
                Vector3 seg = b - a;
                float len = seg.magnitude;
                if (len < 0.0001f) continue;

                if (remain <= len || i == waypoints.Count - 1)
                {
                    float t = Mathf.Clamp01(remain / len);
                    position = Vector3.Lerp(a, b, t);
                    tangent = seg / len;
                    return true;
                }

                remain -= len;
            }

            position = EndPoint;
            tangent = LastTangent();
            return true;
        }

        /// <summary>
        /// 末段前进方向。会跳过长度为 0 的退化段，永不返回零向量
        /// （零向量会让 <c>Quaternion.LookRotation</c> 报错并把牌摆成乱朝向）。
        /// </summary>
        public Vector3 LastTangent()
        {
            if (!IsValid) return Vector3.forward;

            for (int i = waypoints.Count - 1; i >= 1; i--)
            {
                Vector3 seg = waypoints[i] - waypoints[i - 1];
                if (seg.sqrMagnitude > 1e-8f) return seg.normalized;
            }

            return Vector3.forward;
        }

        /// <summary>深拷贝一份（把局部坐标转成世界坐标时用，避免改动原始资产）。</summary>
        public DominoRoute Clone()
        {
            return new DominoRoute
            {
                routeName = routeName,
                waypoints = new List<Vector3>(waypoints),
                startWeight = startWeight,
                spacingRatio = spacingRatio,
                growthMax = growthMax,
                jitter = jitter,
            };
        }

        /// <summary>把 waypoints 从局部空间转到世界空间，返回一份新的路线。</summary>
        public DominoRoute ToWorld(Transform root)
        {
            DominoRoute clone = Clone();
            if (root == null) return clone;

            for (int i = 0; i < clone.waypoints.Count; i++)
            {
                clone.waypoints[i] = root.TransformPoint(clone.waypoints[i]);
            }

            return clone;
        }
    }
}
