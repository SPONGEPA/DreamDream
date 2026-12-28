using UnityEngine;

namespace Script.Map
{
    internal sealed class ArenaCameraBounds
    {
        private readonly MapBoundary _source;
        private readonly float _fallbackSize;
        private int _revision = -1;
        internal MapBounds Area { get; private set; }

        internal ArenaCameraBounds(MapBoundary source, float fallbackSize)
        {
            _source = source;
            _fallbackSize = Mathf.Max(1f, fallbackSize);
            if (_source != null) _source.Refresh();
            Update();
        }

        internal bool Update()
        {
            if (_source != null)
            {
                bool valid = _source.TryGetBounds(out var value);
                if (_source.Revision == _revision) return false;
                _revision = _source.Revision;
                if (valid)
                {
                    Area = value;
                    return true;
                }
                Debug.LogWarning($"[MapBoundary] {_source.Error} 将使用地图配置尺寸。", _source);
            }
            else
            {
                if (_revision == 0) return false;
                _revision = 0;
                Debug.LogWarning("[MapBoundary] 未绑定地图边界，将使用地图配置尺寸。");
            }
            var root = _source != null ? _source.transform : null;
            Area = new MapBounds(root != null ? root.position : Vector3.zero,
                root != null ? Quaternion.Euler(0f, root.eulerAngles.y, 0f) : Quaternion.identity,
                Vector2.one * (_fallbackSize * 0.5f));
            return true;
        }
    }
}
