using System;
using DreamNet;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    public static class WarningGeometry
    {
        private const int Steps = 128;
        private const float Epsilon = 0.00001f;

        private static Vector2 Forward(float yaw)
        {
            float radians = yaw * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        public static bool Contains(AreaRange range, float x, float z)
        {
            float squared = x * x + z * z;
            float radius = range.Radius;
            if (range.Shape == AreaShape.Circle) return squared <= radius * radius;
            if (range.Shape == AreaShape.Ring)
                return squared >= range.InnerRadius * range.InnerRadius && squared <= radius * radius;

            var forward = Forward(range.Yaw);
            float along = x * forward.x + z * forward.y;
            if (range.Shape == AreaShape.Sector)
                return squared <= (radius + Epsilon) * (radius + Epsilon) &&
                       along + Epsilon >= Mathf.Sqrt(squared) * Mathf.Cos(range.Angle * 0.5f * Mathf.Deg2Rad);

            float across = Mathf.Abs(x * forward.y - z * forward.x);
            along = Mathf.Abs(along);
            float halfWidth = range.Width * 0.5f + Epsilon, halfLength = range.Length * 0.5f + Epsilon;
            return across <= halfWidth && along <= halfLength ||
                   range.Shape == AreaShape.Cross && across <= halfLength && along <= halfWidth;
        }

        public static Rect Bounds(AreaRange range)
        {
            if (range.Shape == AreaShape.Sector && range.Angle < 360f)
            {
                float half = range.Angle * 0.5f;
                Vector2 a = Forward(range.Yaw - half), b = Forward(range.Yaw + half);
                Vector2 min = Vector2.Min(Vector2.zero, Vector2.Min(a, b));
                Vector2 max = Vector2.Max(Vector2.zero, Vector2.Max(a, b));
                if (Mathf.Abs(Mathf.DeltaAngle(range.Yaw, 0f)) <= half) max.y = 1f;
                if (Mathf.Abs(Mathf.DeltaAngle(range.Yaw, 90f)) <= half) max.x = 1f;
                if (Mathf.Abs(Mathf.DeltaAngle(range.Yaw, 180f)) <= half) min.y = -1f;
                if (Mathf.Abs(Mathf.DeltaAngle(range.Yaw, -90f)) <= half) min.x = -1f;
                return new Rect(min * range.Radius, (max - min) * range.Radius);
            }

            Vector2 size = Vector2.one * (range.Radius * 2f);
            if (range.Shape == AreaShape.Rectangle || range.Shape == AreaShape.Cross)
            {
                var f = Forward(range.Yaw);
                float s = Mathf.Abs(f.x), c = Mathf.Abs(f.y);
                size = new Vector2(c * range.Width + s * range.Length, s * range.Width + c * range.Length);
                if (range.Shape == AreaShape.Cross) size = Vector2.one * Mathf.Max(size.x, size.y);
            }
            return new Rect(-0.5f * size, size);
        }

        internal static float Stroke(AreaRange range)
        {
            float span;
            switch (range.Shape)
            {
                case AreaShape.Ring: span = range.Radius - range.InnerRadius; break;
                case AreaShape.Sector: span = range.Radius * Mathf.Min(1f, range.Angle * Mathf.Deg2Rad); break;
                default: span = Mathf.Min(range.Width, range.Length); break;
            }
            return Mathf.Min(0.13f, span * 0.22f);
        }

        internal static float ProgressScale(AreaRange range, float fill)
            => range.Shape == AreaShape.Ring ? Mathf.Lerp(range.InnerRadius / (range.Radius - Stroke(range)), 1f, fill) : fill;

        internal static int VertexCount(AreaRange range)
        {
            switch (range.Shape)
            {
                case AreaShape.Rectangle: return 4;
                case AreaShape.Cross: return range.Width < range.Length ? 12 : 4;
                case AreaShape.Sector when range.Angle < 360f:
                    return Mathf.CeilToInt(Steps * range.Angle / 360f) + 2;
                default: return Steps;
            }
        }

        internal static Vector2 Vertex(AreaRange range, int index, int count, float inset)
        {
            if (count == 4 && range.Shape != AreaShape.Sector)
            {
                float x = 0.5f * range.Width - inset, z = 0.5f * range.Length - inset;
                return new Vector2(index == 1 || index == 2 ? x : -x, index < 2 ? z : -z);
            }
            if (range.Shape == AreaShape.Cross)
            {
                float narrow = range.Width * 0.5f - inset, far = range.Length * 0.5f - inset;
                float x = index % 3 == 2 ? far : narrow, z = index % 3 == 0 ? far : narrow;
                switch (index / 3)
                {
                    case 0: return new Vector2(x, z);
                    case 1: return new Vector2(z, -x);
                    case 2: return new Vector2(-x, -z);
                    default: return new Vector2(-z, x);
                }
            }
            float radius = range.Radius - inset;
            if (range.Shape == AreaShape.Sector && range.Angle < 360f)
            {
                if (index == 0) return Vector2.zero;
                float half = range.Angle * 0.5f - Mathf.Min(range.Angle * 0.4f, Mathf.Asin(inset / radius) * Mathf.Rad2Deg);
                return Forward(Mathf.Lerp(-half, half, (index - 1f) / (count - 2))) * radius;
            }
            return Forward(360f * index / count) * radius;
        }

        public static void DrawOutline(AreaRange range, float fill, Action<Vector2, Vector2> line)
        {
            int count = VertexCount(range);
            var forward = Forward(range.Yaw);
            var right = new Vector2(forward.y, -forward.x);
            float scale = ProgressScale(range, fill);
            Trace(0f);
            if (range.Shape == AreaShape.Ring && fill >= 1f) Trace(range.Radius - range.InnerRadius);

            void Trace(float inset)
            {
                Vector2 previous = Point(count - 1);
                for (int i = 0; i < count; i++)
                {
                    Vector2 next = Point(i);
                    line(previous, next);
                    previous = next;
                }
                Vector2 Point(int i)
                {
                    var p = Vertex(range, i, count, inset);
                    return (right * p.x + forward * p.y) * scale;
                }
            }
        }
    }
}
