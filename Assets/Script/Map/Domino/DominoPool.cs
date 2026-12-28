using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 全场共用的运行时上下文。
    ///
    /// <see cref="PlayerScale"/> 是回复速率的玩家数缩放（策划案 §4.6）：
    /// 有玩家死亡/复活时由规则处理器重算一次并缓存在这里，
    /// **不要每帧对每张牌重新求值**——全场共用同一个值。
    /// </summary>
    public static class DominoRuntime
    {
        private static float _playerScale = 1f;

        /// <summary>当前回复速率缩放系数，clamp(存活梦精灵数 / 2, 1, 3)。</summary>
        public static float PlayerScale => _playerScale;

        /// <summary>桌面高度（骨牌底面所在的 Y）。</summary>
        public static float TableY { get; set; }

        public static void RecomputePlayerScale(int alivePlayerCount)
        {
            _playerScale = DominoSpec.PlayerScale(alivePlayerCount);
        }

        public static void Reset()
        {
            _playerScale = 1f;
            TableY = 0f;
        }
    }

    /// <summary>
    /// 骨牌对象池 + 工厂（策划案 §6.5.6：倒下的牌回收复用，不 Destroy）。
    ///
    /// 骨牌本体完全由代码搭出来，不依赖任何美术资源：
    ///   root  ── Rigidbody + BoxCollider + DominoPiece
    ///     └ Visual  ── 摇摆枢轴（绕底边转）
    ///          └ Body ── Cube 网格 + 颜色材质（碰撞体已删，碰撞交给 root 的 BoxCollider）
    ///
    /// 若以后接了美术，把 <see cref="prefabPath"/> 指到带同样结构的预制体即可。
    /// </summary>
    public class DominoPool
    {
        /// <summary>可选的美术预制体路径（Resources 相对路径）。留空则用代码白盒。</summary>
        public string prefabPath = "Prefab/Map/DominoMaterials/Clockwork/Ivory";

        private readonly Transform _root;
        private readonly Stack<DominoPiece> _idle = new Stack<DominoPiece>();
        private readonly List<DominoPiece> _all = new List<DominoPiece>();
        private GameObject _prefab;
        private int _createdCount;

        public DominoPool(Transform root)
        {
            _root = root;
        }

        public int TotalCreated => _createdCount;
        public IReadOnlyList<DominoPiece> All => _all;

        /// <summary>从池里取一张牌（不够就新建）。</summary>
        public DominoPiece Rent(Vector3 basePosition, Vector3 forward)
        {
            DominoPiece piece = null;
            while (_idle.Count > 0 && piece == null)
            {
                piece = _idle.Pop();
            }

            if (piece == null)
            {
                piece = Create();
                _all.Add(piece);
            }

            piece.transform.SetPositionAndRotation(basePosition, LookAlong(forward));
            piece.gameObject.SetActive(true);
            return piece;
        }

        /// <summary>回收一张牌。</summary>
        public void Return(DominoPiece piece)
        {
            if (piece == null) return;
            piece.ResetForPool();
            if (!_idle.Contains(piece)) _idle.Push(piece);
        }

        public void Clear()
        {
            foreach (DominoPiece piece in _all)
            {
                if (piece != null) Object.Destroy(piece.gameObject);
            }

            _all.Clear();
            _idle.Clear();
            _createdCount = 0;
        }

        private static Quaternion LookAlong(Vector3 forward)
        {
            Vector3 f = new Vector3(forward.x, 0f, forward.z);
            if (f.sqrMagnitude < 0.000001f) f = Vector3.forward;
            return Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        private DominoPiece Create()
        {
            _createdCount++;

            GameObject go = TryInstantiatePrefab();
            if (go == null) go = BuildWhiteBox();

            go.name = $"Domino_{_createdCount}";
            if (_root != null) go.transform.SetParent(_root, true);

            DominoPiece piece = go.GetComponent<DominoPiece>();
            if (piece == null) piece = go.AddComponent<DominoPiece>();

            Transform visual = go.transform.Find("Visual");
            Transform body = visual != null ? visual.Find("Body") : null;
            Renderer renderer = body != null ? body.GetComponent<Renderer>() : go.GetComponentInChildren<Renderer>();

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();

            piece.Bind(visual, body, renderer, rb, box);
            return piece;
        }

        private GameObject TryInstantiatePrefab()
        {
            if (string.IsNullOrEmpty(prefabPath)) return null;

            if (_prefab == null)
            {
                _prefab = Resources.Load<GameObject>(prefabPath);
                if (_prefab == null)
                {
                    Debug.LogWarning($"[DominoPool] 找不到骨牌预制体：Resources/{prefabPath}，退回代码白盒。");
                    prefabPath = "";
                    return null;
                }
            }

            return Object.Instantiate(_prefab);
        }

        /// <summary>纯代码搭出骨牌，零美术依赖。</summary>
        private static GameObject BuildWhiteBox()
        {
            GameObject root = new GameObject("Domino");

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            GameObject body = WhiteBoxPrimitive.Create(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(visual.transform, false);
            // 网格用 Body，碰撞统一交给 root 上的 BoxCollider，避免复合碰撞体来回 cook。
            Object.Destroy(body.GetComponent<Collider>());

            return root;
        }
    }
}
