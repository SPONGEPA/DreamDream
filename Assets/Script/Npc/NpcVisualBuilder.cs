using UnityEngine;

namespace Script.Npc
{
    /// <summary>
    /// 无美术资源时用代码搭出来的 NPC 白盒外观参数。
    /// 身体 + 一个辨识用的标记 + 一个胶囊碰撞体，够玩法验证用。
    /// 有美术之后把 <see cref="buildPrimitives"/> 关掉，直接在 NPC 物体下挂模型即可。
    /// </summary>
    [System.Serializable]
    public class NpcVisualSpec
    {
        [Tooltip("是否用代码生成白盒外观。挂了美术模型就关掉。")]
        public bool buildPrimitives = true;

        public PrimitiveType bodyShape = PrimitiveType.Capsule;
        public Vector3 bodyOffset = new Vector3(0f, 0.9f, 0f);
        public Vector3 bodyScale = new Vector3(0.8f, 0.9f, 0.8f);
        public Color bodyColor = new Color(0.75f, 0.2f, 0.35f);

        [Tooltip("头顶的辨识标记（角/冠/箭头之类）。不需要就关掉。")]
        public bool hasMark = true;

        public PrimitiveType markShape = PrimitiveType.Cube;
        public Vector3 markOffset = new Vector3(0f, 2.05f, 0f);
        public Vector3 markScale = new Vector3(0.25f, 0.5f, 0.25f);
        public Color markColor = new Color(0.2f, 0.05f, 0.1f);

        [Tooltip("碰撞体高度。<= 0 表示不加碰撞体（那样就打不到它了）。")]
        public float colliderHeight = 1.8f;

        public float colliderRadius = 0.4f;
    }

    /// <summary>按 <see cref="NpcVisualSpec"/> 拼装白盒外观。纯静态，任何 NPC 都能复用。</summary>
    public static class NpcVisualBuilder
    {
        public static void Build(Transform root, NpcVisualSpec spec)
        {
            if (root == null || spec == null) return;

            if (spec.buildPrimitives)
            {
                CreatePart(root, "NpcBody", spec.bodyShape, spec.bodyOffset, spec.bodyScale, spec.bodyColor);
                if (spec.hasMark)
                {
                    CreatePart(root, "NpcMark", spec.markShape, spec.markOffset, spec.markScale, spec.markColor);
                }
            }

            if (spec.colliderHeight > 0f && root.GetComponent<Collider>() == null)
            {
                CapsuleCollider capsule = root.gameObject.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, spec.colliderHeight * 0.5f, 0f);
                capsule.height = spec.colliderHeight;
                capsule.radius = spec.colliderRadius;
            }
        }

        /// <summary>整体隐显。死亡假死期用，比 SetActive 温和：协程与逻辑帧照常跑。</summary>
        public static void SetVisible(Transform root, bool visible)
        {
            if (root == null) return;

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = visible;
            }

            Collider c = root.GetComponent<Collider>();
            if (c != null) c.enabled = visible;
        }

        private static void CreatePart(Transform root, string name, PrimitiveType shape,
            Vector3 offset, Vector3 scale, Color color)
        {
            GameObject part = WhiteBoxPrimitive.Create(shape, color);
            part.name = name;
            part.transform.SetParent(root, false);
            part.transform.localPosition = offset;
            part.transform.localScale = scale;

            Collider c = part.GetComponent<Collider>();
            // 子件不留碰撞体：命中判定统一走根节点那一个，避免一次射击打中两层。
            if (c != null) Object.Destroy(c);
        }
    }
}
