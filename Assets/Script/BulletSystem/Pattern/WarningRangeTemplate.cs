using DreamNet;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    [CreateAssetMenu(fileName = "WarningRange", menuName = "Bullet/Warning Range", order = 1)]
    public sealed class WarningRangeTemplate : ScriptableObject
    {
        public AreaShape shape = AreaShape.Rectangle;
        public float width = 2f;
        public float length = 6f;
        public float radius = 3f;
        public float innerRadius = 1.5f;
        public float angle = 90f;

        private static float Limit(float value, float min, float max)
            => float.IsNaN(value) ? min : Mathf.Clamp(value, min, max);

        internal static float ClampRadius(float value) => Limit(value, 0.1f, BattleFrame.MaxAreaRadius);

        public AreaRange Resolve(float yaw = 0f)
        {
            yaw = float.IsNaN(yaw) || float.IsInfinity(yaw) ? 0f : Mathf.DeltaAngle(0f, yaw % 360f);
            float outer = ClampRadius(radius);
            float span = Limit(length, 0.2f, 2f * BattleFrame.MaxAreaRadius);
            switch (shape)
            {
                case AreaShape.Rectangle:
                    return AreaRange.Rectangle(Limit(width, 0.2f, 2f * BattleFrame.MaxAreaRadius), span, yaw);
                case AreaShape.Cross:
                    return AreaRange.Cross(Limit(width, 0.2f, span), span, yaw);
                case AreaShape.Sector:
                    return AreaRange.Sector(outer, Limit(angle, 1f, 360f), yaw);
                case AreaShape.Ring:
                    return AreaRange.Ring(outer, Limit(innerRadius, 0.05f, outer - 0.05f));
                default:
                    return AreaRange.Circle(outer);
            }
        }
    }
}
