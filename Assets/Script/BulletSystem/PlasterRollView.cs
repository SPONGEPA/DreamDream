using UnityEngine;
using UnityEngine.Rendering;

namespace Script.Charactor.Bullet
{
    /// <summary>球心和滚动姿态直接继承逻辑弹或客机快照；表现不参与碰撞。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class PlasterRollView : MonoBehaviour
    {
        [SerializeField] private Material dustMaterial = null;
        private const float DustStep = .48f;
        private float _radius = .8f;
        private MeshRenderer _shell;
        private ParticleSystem _dust, _chips;
        private Mesh _chipMesh;
        private Vector3 _lastContact;
        private bool _landed;

        private void Awake() => _shell = GetComponent<MeshRenderer>();

        private void OnEnable()
        {
            _shell.enabled = true;
            _landed = false;
        }

        public void SetRadius(float radius)
        {
            _radius = radius;
            var parent = transform.parent;
            var scale = parent != null ? parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z) * (2f * radius);
        }

        private void LateUpdate()
        {
            var center = transform.position;
            if (!_shell.enabled || center.y > _radius + .02f) return;
            var contact = new Vector3(center.x, .06f, center.z);
            if (_landed && (contact - _lastContact).sqrMagnitude < DustStep * DustStep) return;
            if (_dust == null)
            {
                _dust = MakeEmitter("Plaster dust", dustMaterial, .28f);
                var fade = _dust.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(.58f, 0), new GradientAlphaKey(0, 1) });
                fade.color = gradient;
            }
            int count = _landed ? 1 : 6;
            _dust.gameObject.SetActive(true);
            _dust.Play();
            for (int i = 0; i < count; i++)
            {
                Vector3 outward = Quaternion.Euler(0, i * 60f + center.x * 31f, 0) * Vector3.forward;
                _dust.Emit(new ParticleSystem.EmitParams
                {
                    position = contact + outward * (_landed ? .12f : .32f),
                    velocity = outward * (_landed ? .4f : 2f) + Vector3.up * .55f,
                    startSize = _landed ? .24f : .42f
                }, 1);
            }
            _landed = true;
            _lastContact = contact;
        }

        // 客机只有上一帧的插值位置，给快照间隔和插值滞后留出一小段距离。
        internal bool NearEdge(Rect field)
        {
            var p = transform.position;
            float margin = _radius + .7f;
            return p.y <= _radius + .15f && (p.x <= field.xMin + margin || p.x >= field.xMax - margin ||
                p.z <= field.yMin + margin || p.z >= field.yMax - margin);
        }

        public void Shatter()
        {
            if (!isActiveAndEnabled || !_shell.enabled) return;
            _shell.enabled = false;
            if (_chips == null)
            {
                _chipMesh = CreateChip();
                _chips = MakeEmitter("Plaster chips", _shell.sharedMaterial, .5f);
                var renderer = _chips.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = _chipMesh;
                var main = _chips.main;
                main.gravityModifier = 1.85f;
                var spin = _chips.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
                var shrink = _chips.sizeOverLifetime;
                shrink.enabled = true;
                shrink.size = new ParticleSystem.MinMaxCurve(1f,
                    new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.48f, .9f), new Keyframe(1f, 0f)));
            }
            _chips.gameObject.SetActive(true);
            _chips.Play();
            for (int i = 0; i < 10; i++)
            {
                Vector3 outward = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward;
                _chips.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.position + _radius * (.43f * outward + Vector3.up * ((i % 3 - 1) * .4f)),
                    velocity = outward * (1.45f + i % 4 * .48f) + Vector3.up * (1.5f + i % 3 * .8f),
                    startSize = _radius * (.54f + i % 4 * .15f), rotation3D = new Vector3(i * 59f, i * 17f, i * 31f)
                }, 1);
            }
        }

        // 独立的世界空间发射器：球立即回池，已发出的碎片仍播放完；下次出池复用。
        private ParticleSystem MakeEmitter(string label, Material material, float lifetime)
        {
            var root = new GameObject(label) { layer = gameObject.layer };
            root.SetActive(false);
            var system = root.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.stopAction = ParticleSystemStopAction.Disable;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }

        // 断口不共享顶点，保留硬边。
        private static Mesh CreateChip()
        {
            var ring = new[] { new Vector3(-.52f, 0, -.21f), new Vector3(-.22f, 0, .34f),
                new Vector3(.49f, 0, .22f), new Vector3(.28f, 0, -.4f) };
            var vertices = new Vector3[24];
            var indices = new int[24];
            for (int i = 0; i < 4; i++)
            {
                int j = i * 6;
                vertices[j] = new Vector3(.08f, .39f, -.11f);
                vertices[j + 1] = vertices[j + 5] = ring[i];
                vertices[j + 2] = vertices[j + 4] = ring[(i + 1) % 4];
                vertices[j + 3] = new Vector3(-.2f, -.32f, .07f);
            }
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = "Plaster chip", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            if (_dust != null) Destroy(_dust.gameObject);
            if (_chips != null) Destroy(_chips.gameObject);
            if (_chipMesh != null) Destroy(_chipMesh);
        }
    }
}
