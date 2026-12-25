using UnityEngine;

namespace Script.Map
{
    public readonly struct MapBounds
    {
        public readonly Vector3 Center;
        public readonly Quaternion Rotation;
        public readonly Vector2 HalfSize;
        public Vector2 Size => 2f * HalfSize;

        internal MapBounds(Vector3 center, Quaternion rotation, Vector2 halfSize)
        {
            Center = center;
            Rotation = rotation;
            HalfSize = halfSize;
        }

        public Vector2 LocalPoint(Vector3 world)
        {
            var p = Quaternion.Inverse(Rotation) * (world - Center);
            return new Vector2(p.x, p.z);
        }

        public Vector3 WorldOffset(Vector2 offset) => Rotation * new Vector3(offset.x, 0f, offset.y);

        public bool Contains(Vector3 world)
        {
            var p = LocalPoint(world);
            float tolerance = 0.000001f * (1f + Mathf.Abs(Center.x) + Mathf.Abs(Center.z) + HalfSize.x + HalfSize.y);
            return Mathf.Abs(p.x) <= HalfSize.x + tolerance && Mathf.Abs(p.y) <= HalfSize.y + tolerance;
        }

        public Vector3 Clamp(Vector3 world)
        {
            var p = Vector2.Max(-HalfSize, Vector2.Min(HalfSize, LocalPoint(world)));
            return Center + WorldOffset(p);
        }
    }

    [DisallowMultipleComponent, AddComponentMenu("Dream/地图边界 Map Boundary")]
    public sealed class MapBoundary : MonoBehaviour
    {
        public enum Mode
        {
            [InspectorName("地面碰撞体")] Ground,
            [InspectorName("合并子节点碰撞体")] Children,
            [InspectorName("外围墙体内沿")] Walls,
            [InspectorName("自定义矩形")] Custom
        }

        [InspectorName("计算模式")] public Mode mode;
        [InspectorName("地面碰撞体")] public Collider ground;
        [InspectorName("来源根节点")] public Transform source;
        [InspectorName("参与计算的层")] public LayerMask layers = ~0;
        [InspectorName("局部中心")] public Vector3 customCenter;
        [InspectorName("局部宽度与深度")] public Vector2 customSize = Vector2.one;
        [InspectorName("边距 X / Z"), Tooltip("世界单位，每侧正值外扩、负值内缩。")]
        public Vector2 padding;

        private MapBounds _cached;
        private Matrix4x4 _rootMatrix;
        private bool _valid, _calculated;
        public string Error { get; private set; }
        public int Revision { get; private set; }

        public void Invalidate() => _calculated = false;
        private void OnValidate() => Invalidate();
        private void OnEnable() => Invalidate();
        private void OnTransformChildrenChanged() => Invalidate();

        public bool TryGetBounds(out MapBounds bounds)
        {
            if (!_calculated || !_rootMatrix.Equals(transform.localToWorldMatrix)) Refresh();
            bounds = _cached;
            return _valid;
        }

        public bool Refresh()
        {
            _rootMatrix = transform.localToWorldMatrix;
            _valid = Calculate(out _cached, out string error);
            Error = error;
            _calculated = true;
            Revision++;
            return _valid;
        }

        public bool Calculate(out MapBounds result, out string error)
        {
            result = default;
            var rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            var frame = Matrix4x4.TRS(transform.position, rotation, Vector3.one).inverse;
            Bounds field = default;
            error = "请指定启用的非触发地面碰撞体。";
            switch (mode)
            {
                case Mode.Ground:
                    if (!ReadShape(ground, frame, out field)) return false;
                    break;
                case Mode.Children:
                    error = "请指定来源根节点，并检查子节点碰撞体和图层。";
                    if (source == null) return false;
                    bool found = false;
                    foreach (var collider in source.GetComponentsInChildren<Collider>(true))
                    {
                        if (!Included(collider) || !ReadShape(collider, frame, out var bounds)) continue;
                        if (found) field.Encapsulate(bounds);
                        else field = bounds;
                        found = true;
                    }
                    if (!found) return false;
                    break;
                case Mode.Walls:
                    bool hasFloor = ground != null;
                    if (hasFloor && !ReadShape(ground, frame, out field)) return false;
                    error = "请指定外围墙体父节点，确保四侧均有有效碰撞体。地面可留空，留空使用组件高度。";
                    if (source == null || !Interior(frame, hasFloor, ref field)) return false;
                    break;
                case Mode.Custom:
                    error = "自定义宽度和深度均须大于零。";
                    if (!(customSize.x > 0f && customSize.y > 0f)) return false;
                    field = Project(new Bounds(customCenter, new Vector3(customSize.x, 0f, customSize.y)),
                        frame * transform.localToWorldMatrix);
                    break;
                default: error = "无效的边界模式。"; return false;
            }
            var half = new Vector2(field.extents.x, field.extents.z) + padding;
            error = "边界为空或内缩过大，请检查来源、缩放及边距。";
            if (!(field.size.x > 0f && field.size.z > 0f && half.x > 0f && half.y > 0f) ||
                float.IsInfinity(half.x) || float.IsInfinity(half.y)) return false;
            var center = field.center;
            center.y = field.max.y;
            result = new MapBounds(transform.position + rotation * center, rotation, half);
            error = null;
            return true;
        }

        private bool Included(Collider value)
        {
            if ((layers.value & (1 << value.gameObject.layer)) == 0) return false;
            for (var item = value.transform; item != null && item != source; item = item.parent)
                if (!item.gameObject.activeSelf) return false;
            return true;
        }

        private bool Interior(Matrix4x4 frame, bool hasFloor, ref Bounds floor)
        {
            float y = hasFloor ? floor.max.y : 0f;
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            foreach (var wall in source.GetComponentsInChildren<Collider>(true))
            {
                if (wall == ground || !Included(wall) || !ReadShape(wall, frame, out var b)) continue;
                if (b.min.y > y + 0.001f || b.max.y < y - 0.001f) continue;
                if (b.size.z > b.size.x)
                {
                    left = Mathf.Min(left, b.max.x);
                    right = Mathf.Max(right, b.min.x);
                }
                else if (b.size.x > b.size.z)
                {
                    bottom = Mathf.Min(bottom, b.max.z);
                    top = Mathf.Max(top, b.min.z);
                }
            }
            if (hasFloor)
            {
                left = Mathf.Max(left, floor.min.x);
                right = Mathf.Min(right, floor.max.x);
                bottom = Mathf.Max(bottom, floor.min.z);
                top = Mathf.Min(top, floor.max.z);
            }
            if (!(left < right && bottom < top)) return false;
            floor.SetMinMax(new Vector3(left, y, bottom), new Vector3(right, y, top));
            return true;
        }

        private static bool ReadShape(Collider collider, Matrix4x4 frame, out Bounds bounds)
        {
            bounds = default;
            if (collider == null || !collider.enabled || collider.isTrigger) return false;
            var matrix = frame * collider.transform.localToWorldMatrix;
            switch (collider)
            {
                case MeshCollider mesh when mesh.sharedMesh != null:
                    bounds = Project(mesh.sharedMesh.bounds, matrix);
                    break;
                case SphereCollider sphere:
                    var scale = Abs(sphere.transform.lossyScale);
                    float radius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                    bounds = new Bounds(matrix.MultiplyPoint3x4(sphere.center), Vector3.one * (2f * radius));
                    break;
                case BoxCollider box:
                    bounds = Project(new Bounds(box.center, box.size), matrix);
                    break;
                default:
                    if (!collider.gameObject.activeInHierarchy) return false;
                    bounds = Project(collider.bounds, frame);
                    break;
            }
            return bounds.size.x > 0f && bounds.size.z > 0f;
        }

        private static Bounds Project(Bounds source, Matrix4x4 matrix)
        {
            var x = matrix.MultiplyVector(Vector3.right * source.extents.x);
            var y = matrix.MultiplyVector(Vector3.up * source.extents.y);
            var z = matrix.MultiplyVector(Vector3.forward * source.extents.z);
            return new Bounds(matrix.MultiplyPoint3x4(source.center), 2f * (Abs(x) + Abs(y) + Abs(z)));
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
