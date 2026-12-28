using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 多米诺阵型资产：一张关卡的所有路线 + 两个台座，纯数据、纯文本。
    ///
    /// 为什么用 ScriptableObject 而不是预制体：
    /// 阵型本质上只是「几十个 Vector3 + 四个旋钮」，用不着 GameObject / Transform / 组件那一整套。
    /// 存成 .asset 只有几 KB 的 YAML，diff 友好，也和工程里 <c>MapConfigTable</c> 的做法一致。
    ///
    /// 坐标是**世界坐标**（准确说是场地坐标，原点 = 地图原点）。
    /// 保存时由 <c>DominoRouteHolder</c> 把它自己的局部坐标烘成世界坐标，
    /// 因此运行时不需要任何 Transform 就能原样重现——这正是「存数据、不存物体」的关键。
    /// </summary>
    [CreateAssetMenu(
        fileName = "DominoRouteTable",
        menuName = "DreamDream/多米诺阵型资产",
        order = 120)]
    public class DominoRouteAsset : ScriptableObject
    {
        /// <summary>运行时默认读取的路径（相对 Resources）。</summary>
        public const string DefaultResourcePath = "Config/DominoRouteTable";

        [Tooltip("所有预设链条路线（世界坐标）。做梦人同时只铺一条，铺满或判死链后换下一条。")]
        public List<DominoRoute> routes = new List<DominoRoute>();

        [Tooltip("最终牌 T 的重量。")]
        public float finalWeight = DominoSpec.FinalWeight;

        [Tooltip("起始牌台座（世界坐标）。")]
        public Vector3 startPedestal = new Vector3(0f, 0f, -14f);

        [Tooltip("最终牌台座（世界坐标）。")]
        public Vector3 finalPedestal = new Vector3(0f, 0f, 16f);

        /// <summary>至少有一条画得起来的路线。</summary>
        public bool HasRoutes
        {
            get
            {
                if (routes == null) return false;
                foreach (DominoRoute route in routes)
                {
                    if (route != null && route.IsValid) return true;
                }

                return false;
            }
        }

        /// <summary>拷一份路线出来给运行时用，避免运行中改动污染资产。</summary>
        public List<DominoRoute> CloneRoutes()
        {
            List<DominoRoute> list = new List<DominoRoute>();
            if (routes == null) return list;

            foreach (DominoRoute route in routes)
            {
                if (route == null || !route.IsValid) continue;
                list.Add(route.Clone());
            }

            return list;
        }

        /// <summary>从 Resources 加载默认阵型资产，没有就返回 null（运行时退回代码生成的默认路线）。</summary>
        public static DominoRouteAsset LoadDefault()
        {
            return Resources.Load<DominoRouteAsset>(DefaultResourcePath);
        }
    }
}
