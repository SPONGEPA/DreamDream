using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    public sealed class PatternEffects : ScriptableObject
    {
        public const string ResourcePath = "Config/PatternEffects";
        [SerializeField, HideInInspector] private List<GameObject> prefabs = new List<GameObject>();

        public int IdOf(GameObject prefab) => prefab == null ? 0 : prefabs.IndexOf(prefab) + 1;

        public static bool IsVisual(GameObject prefab)
        {
            if (prefab == null || prefab.scene.IsValid() || prefab.transform.parent != null) return false;
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
            {
                if (component is Transform || component is Renderer || component is MeshFilter ||
                    component is ParticleSystem || component is Light || component is Animator || component is Animation)
                    continue;
                return false;
            }
            return true;
        }

#if UNITY_EDITOR
        public bool Include(GameObject prefab)
        {
            if (prefab == null || IdOf(prefab) != 0 || !IsVisual(prefab)) return false;
            prefabs.Add(prefab);
            return true;
        }
#endif

        internal sealed class Resolver
        {
            private PatternEffects _library;
            private readonly Dictionary<GameObject, int> _ids = new Dictionary<GameObject, int>();
            private readonly Dictionary<int, GameObject> _visuals = new Dictionary<int, GameObject>();

            public int Register(GameObject prefab, bool online)
            {
                if (prefab == null) return 0;
                if (_ids.TryGetValue(prefab, out int id)) return id;
                if (_library == null) _library = Resources.Load<PatternEffects>(ResourcePath);
                if (IsVisual(prefab))
                {
                    id = _library != null ? _library.IdOf(prefab) : 0;
                    if (id == 0 && !online) id = int.MaxValue - _ids.Count;
                }
                if (id == 0)
                    Debug.LogWarning($"[Bullet Pattern] {prefab.name} 不是已登记的纯表现特效，使用基础提示。请在弹幕编辑器检查并保存模板。");
                else _visuals[id] = prefab;
                _ids[prefab] = id;
                return id;
            }

            public GameObject Resolve(int id)
            {
                if (id <= 0) return null;
                if (_visuals.TryGetValue(id, out var prefab)) return prefab;
                if (_library == null) _library = Resources.Load<PatternEffects>(ResourcePath);
                if (_library == null || id > _library.prefabs.Count) return null;
                prefab = _library.prefabs[id - 1];
                return _visuals[id] = IsVisual(prefab) ? prefab : null;
            }
        }
    }
}
