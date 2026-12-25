using UnityEngine;

namespace Script
{
    internal static class WhiteBoxPrimitive
    {
        private const string MaterialPath = "Prefab/Map/WhiteBoxSurface";
        private static Material surface;

        internal static GameObject Create(PrimitiveType type, Color? color = null)
        {
            if (surface == null) surface = Resources.Load<Material>(MaterialPath);
            if (surface == null) throw new System.InvalidOperationException($"缺少白模材质 Resources/{MaterialPath}");

            var go = GameObject.CreatePrimitive(type);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = surface;
            if (color.HasValue)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor(surface.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", color.Value);
                renderer.SetPropertyBlock(properties);
            }
            return go;
        }
    }
}
