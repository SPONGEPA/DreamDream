using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Script.Map.BlackAndWhite
{
    internal sealed class PorcelainReflection : MonoBehaviour
    {
        private const int Columns = BlackAndWhiteRuleHandler.Columns;
        private const int Rows = BlackAndWhiteRuleHandler.Rows;
        private static readonly int BoundsId = Shader.PropertyToID("_GlazeBounds");
        private static readonly int SlopeId = Shader.PropertyToID("_MirrorSlope");
        private static readonly int ActorsId = Shader.PropertyToID("_ReflectedActors");
        private static readonly int TilesId = Shader.PropertyToID("_ReflectedTiles");
        private readonly Color32[] colors = new Color32[Columns * Rows];
        private readonly Dictionary<Transform, SkinnedMeshRenderer[]> skins = new Dictionary<Transform, SkinnedMeshRenderer[]>();
        private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        private readonly List<Material> slots = new List<Material>();
        private Texture2D floor;
        private RenderTexture actors;
        private CommandBuffer buffer;
        private MaterialPropertyBlock properties;
        private Material source;
        private Vector4 bounds;
        private int mirrorPass;
        private bool dirty;
        private readonly List<Renderer> surfaces = new List<Renderer>();
        private const int MaxPanels = 8;
        private static readonly int PanelCountId = Shader.PropertyToID("_PanelCount");
        private static readonly int PosesId = Shader.PropertyToID("_PanelPoses");
        private static readonly int AxesId = Shader.PropertyToID("_PanelAxes");
        private static readonly int TintsId = Shader.PropertyToID("_PanelTints");
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private readonly List<MeshRenderer> panels = new List<MeshRenderer>(MaxPanels);
        private readonly Vector4[] poses = new Vector4[MaxPanels];
        private readonly Vector4[] axes = new Vector4[MaxPanels];
        private readonly Vector4[] tints = new Vector4[MaxPanels];
        private Transform panelRoot;
        private Shader panelShader;
        private int panelCount = -1;
        private bool overflow;

        private void UpdatePanels()
        {
            if (panelRoot == null) panelRoot = transform.parent.Find("LightPanels");
            panels.Clear();
            if (panelRoot != null && panelRoot.gameObject.activeInHierarchy)
                panelRoot.GetComponentsInChildren(false, panels);

            int count = 0;
            bool changed = false, exceeded = false;
            foreach (var renderer in panels)
            {
                if (!renderer.enabled) continue;
                var material = renderer.sharedMaterial;
                if (material == null || material.shader != panelShader) continue;
                float intensity = Mathf.Clamp(material.GetFloat(IntensityId), 0f, 5f);
                var card = renderer.transform;
                var size = card.lossyScale;
                if (intensity <= 0f || Mathf.Abs(size.x * size.y) < .0001f) continue;
                if (count == MaxPanels)
                {
                    exceeded = true;
                    break;
                }
                var right = card.right;
                Vector4 pose = card.position;
                pose.w = intensity;
                var axis = new Vector4(right.x, right.z, Mathf.Abs(size.x) * .5f, Mathf.Abs(size.y) * .5f);
                Vector4 tint = material.GetColor(ColorId).linear;
                tint.w = Mathf.Clamp01(material.GetFloat(SoftnessId));
                if (pose != poses[count] || axis != axes[count] || tint != tints[count])
                {
                    poses[count] = pose;
                    axes[count] = axis;
                    tints[count] = tint;
                    changed = true;
                }
                count++;
            }
            if (exceeded && !overflow)
                Debug.LogWarning($"[PorcelainReflection] 灯板超过 {MaxPanels} 块，仅按层级顺序使用前 {MaxPanels} 块有效灯板。", panelRoot);
            overflow = exceeded;
            if (!changed && count == panelCount) return;
            panelCount = count;
            properties.SetFloat(PanelCountId, count);
            properties.SetVectorArray(PosesId, poses);
            properties.SetVectorArray(AxesId, axes);
            properties.SetVectorArray(TintsId, tints);
            foreach (var surface in surfaces)
                if (surface != null) surface.SetPropertyBlock(properties);
        }

        internal void Initialize(Vector3 center, Material glaze)
        {
            source = glaze;
            mirrorPass = glaze.FindPass("ActorMirror");
            bounds = new Vector4(center.x - Columns, center.z - Rows, .5f / Columns, .5f / Rows);
            floor = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false, true)
            {
                name = "Porcelain floor colors", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            actors = new RenderTexture(Columns * 32, Rows * 32, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Porcelain silhouettes", useMipMap = true, autoGenerateMips = false,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            actors.Create();
            buffer = new CommandBuffer { name = "Porcelain actor reflections" };
            properties = new MaterialPropertyBlock();
            properties.SetVector(BoundsId, bounds);
            properties.SetTexture(TilesId, floor);
            properties.SetTexture(ActorsId, actors);
            panelShader = Shader.Find("MyShader/LightPanel");
            UpdatePanels();
        }

        private Renderer left, right, front, back;

        internal void Bind(Renderer surface)
        {
            switch (surface.name)
            {
                case "Left": left = surface; break;
                case "Right": right = surface; break;
                case "Back": back = surface; break;
                case "Front": front = surface; break;
            }
            surfaces.Add(surface);
            surface.SetPropertyBlock(properties);
        }

        internal void SetFace(int index, Material face)
        {
            Color32 next = face.GetColor("_BaseColor").linear;
            if (colors[index].r == next.r && colors[index].g == next.g &&
                colors[index].b == next.b && colors[index].a == next.a) return;
            colors[index] = next;
            dirty = true;
        }

        private readonly List<Renderer> hidden = new List<Renderer>();
        private Camera hiddenFor;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Draw;
            RenderPipelineManager.endCameraRendering += Restore;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            RenderPipelineManager.endCameraRendering -= Restore;
            Restore(default, null);
        }

        private void Restore(ScriptableRenderContext context, Camera camera)
        {
            if (camera != null && camera != hiddenFor) return;
            foreach (var renderer in hidden)
                if (renderer != null) renderer.forceRenderingOff = false;
            hidden.Clear();
            hiddenFor = null;
        }

        private void Hide(Renderer renderer)
        {
            if (renderer == null || renderer.forceRenderingOff) return;
            renderer.forceRenderingOff = true;
            hidden.Add(renderer);
        }

        private void HideForeground(Camera camera)
        {
            hiddenFor = camera;
            foreach (var panel in panels)
                if (panel.sharedMaterial != null && panel.sharedMaterial.shader == panelShader) Hide(panel);
            var eye = camera.transform.position;
            const float inset = 0.35f;
            if (eye.x < bounds.x + inset) Hide(left);
            if (eye.x > bounds.x + 2 * Columns - inset) Hide(right);
            if (eye.z < bounds.y + inset) Hide(front);
            if (eye.z > bounds.y + 2 * Rows - inset) Hide(back);
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (buffer == null || camera.cameraType != CameraType.Game || camera != Camera.main) return;
            UpdatePanels();
            if (!camera.orthographic) HideForeground(camera);
            if (dirty)
            {
                floor.SetPixels32(colors);
                floor.Apply(false);
                dirty = false;
            }
            if (!actors.IsCreated()) actors.Create();
            buffer.Clear();
            buffer.SetRenderTarget(actors);
            buffer.ClearRenderTarget(true, true, Color.clear);
            var forward = camera.transform.forward;
            var players = DreamDreamGame.Active?.GetCharacters();
            if (players != null && forward.y < -.01f && mirrorPass >= 0)
            {
                var eye = camera.transform.position;
                var slope = camera.orthographic
                    ? new Vector4(forward.x, forward.z, 0f, 0f) / -forward.y
                    : new Vector4(eye.x, eye.z, eye.y, 1f);
                foreach (var player in players)
                {
                    if (player == null || player.IsDead || player.transform == null) continue;
                    var root = player.transform;
                    if (!skins.TryGetValue(root, out var renderers))
                    {
                        var model = root.Find("CharacterAnimator");
                        renderers = (model != null ? model : root).GetComponentsInChildren<SkinnedMeshRenderer>(true);
                        skins.Add(root, renderers);
                    }
                    foreach (var skin in renderers)
                    {
                        if (skin == null || !skin.enabled || !skin.gameObject.activeInHierarchy || skin.sharedMesh == null) continue;
                        skin.GetSharedMaterials(slots);
                        int count = Mathf.Min(slots.Count, skin.sharedMesh.subMeshCount);
                        for (int part = 0; part < count; part++)
                        {
                            var original = slots[part];
                            if (original == null) continue;
                            if (!copies.TryGetValue(original, out var copy))
                            {
                                copy = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
                                copy.SetVector(BoundsId, bounds);
                                copy.SetColor("_BaseColor", original.HasColor("_BaseColor") ? original.GetColor("_BaseColor") : Color.white);
                                if (original.HasTexture("_BaseMap")) copy.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                                copies.Add(original, copy);
                            }
                            copy.SetVector(SlopeId, slope);
                            buffer.DrawRenderer(skin, copy, part, mirrorPass);
                        }
                    }
                }
            }
            buffer.GenerateMips(actors);
            context.ExecuteCommandBuffer(buffer);
        }

        private void OnDestroy()
        {
            buffer?.Release();
            if (actors != null) actors.Release();
            Destroy(actors);
            Destroy(floor);
            foreach (var material in copies.Values) Destroy(material);
        }
    }
}
