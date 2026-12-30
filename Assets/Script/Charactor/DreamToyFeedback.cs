using UnityEngine;
using UnityEngine.Rendering;

namespace Script.Charactor
{
    [DisallowMultipleComponent]
    public sealed class DreamToyFeedback : MonoBehaviour
    {
        [SerializeField] private Mesh quad;
        [SerializeField] private Material burst;
        private static readonly int Age = Shader.PropertyToID("_Age");
        private static readonly int Down = Shader.PropertyToID("_Down");
        private ICharacter _actor;
        private MaterialPropertyBlock _properties;
        private Vector3 _origin;
        private float _start;
        private float _duration;
        private bool _down;

        private void Awake()
        {
            _actor = GetComponent<ICharacter>();
            _properties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _actor.HitTaken += Play;
        }

        private void OnDisable()
        {
            _actor.HitTaken -= Play;
            _duration = 0f;
        }

        private void Play()
        {
            _down = _actor.GetHP() <= 0;
            _start = Time.time;
            _duration = _down ? 0.38f : 0.14f;
            _origin = transform.position + Vector3.up * 0.58f;
            _properties.SetFloat(Down, _down ? 1f : 0f);
        }

        private void LateUpdate()
        {
            if (_duration <= 0f) return;
            float t = (Time.time - _start) / _duration;
            if (t >= 1f || _down != _actor.IsDead)
            {
                _duration = 0f;
                return;
            }

            var center = _down ? _origin + Vector3.up * (0.33f * t) : transform.position + Vector3.up * 0.58f;
            var matrix = Matrix4x4.TRS(center, Quaternion.identity, Vector3.one * (_down ? 1.65f : 1.12f));
            _properties.SetFloat(Age, t);
            Graphics.DrawMesh(quad, matrix, burst, gameObject.layer, null, 0, _properties,
                ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }
    }
}
