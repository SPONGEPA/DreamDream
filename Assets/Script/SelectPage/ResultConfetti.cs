using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ResultConfetti : MaskableGraphic
    {
        private const float Duration = 1.55f;
        private static readonly Color32[] Palette =
        {
            new Color32(255, 224, 116, 255), new Color32(255, 130, 180, 255),
            new Color32(114, 223, 255, 255), new Color32(121, 233, 192, 255),
            new Color32(255, 247, 238, 255)
        };

        private float elapsed;

        internal void Sample(float time)
        {
            elapsed = time;
            enabled = time >= 0 && time < Duration;
            if (enabled) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for (int i = 0; i < 48; i++)
            {
                float t = elapsed - (i * 13 % 11) * .015f;
                if (t < 0) continue;
                float direction = (i & 1) == 0 ? -1f : 1f;
                float side = 355f + (80f + i * 31 % 240) * t + Mathf.Sin(7f * t + i) * 14f;
                float height = 48f + (195f + i * 47 % 275) * t - 405f * t * t;
                if (height < -215f || side > 633f) continue;
                var center = new Vector3(direction * side, height, 0);
                float angle = i + direction * t * (6 + i % 7);
                var axis = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                var along = axis * (5 + i % 5);
                var across = new Vector3(-axis.y, axis.x, 0) * (1f + 2.8f * Mathf.Abs(Mathf.Cos(10 * t + i)));
                var tint = Palette[i % Palette.Length];
                tint.a = (byte)(255 * Mathf.Clamp01(Mathf.Min((Duration - elapsed) * 4, (height + 215) / 80)));
                int start = mesh.currentVertCount;
                mesh.AddVert(center - along - across, tint, Vector2.zero);
                mesh.AddVert(center - along + across, tint, Vector2.zero);
                mesh.AddVert(center + along + across, tint, Vector2.zero);
                mesh.AddVert(center + along - across, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
