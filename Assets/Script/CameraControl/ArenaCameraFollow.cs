using Script.Charactor;
using UnityEngine;

namespace Script.Map
{
    [DefaultExecutionOrder(-100), DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class ArenaCameraFollow : MonoBehaviour
    {
        [SerializeField] private BattleCameraSettings settings;
        private Camera _camera;
        private ICharacter _player;
        private ArenaCameraBounds _bounds;
        private MapBounds _arena;
        private readonly ArenaCameraForeground _foreground = new ArenaCameraForeground();
        private ArenaCameraView _view;
        private Vector3 _shake;
        private Vector2 _lookAhead, _focus, _velocity, _kickDirection;
        private float _height, _pitch, _halfFovTangent, _hitTime = float.NegativeInfinity;
        private bool _snap;

        public Transform Target => _player != null ? _player.transform : null;
        internal event System.Action AfterFollow;

        public void Configure(Vector3 offset, MapBoundary boundary, float fieldSize)
        {
            Bind(null);
            _camera = GetComponent<Camera>();
            if (settings == null) settings = Resources.Load<BattleCameraSettings>(BattleCameraSettings.ResourcePath);
            _view = boundary != null ? boundary.GetComponent<ArenaCameraView>() : null;
            _bounds = new ArenaCameraBounds(boundary, fieldSize);
            _arena = _bounds.Area;
            _height = offset.y;
            float originalPitch = Mathf.Clamp(transform.eulerAngles.x, 30f, 90f);
            _lookAhead = new Vector2(offset.x, offset.z + _height / Mathf.Tan(originalPitch * Mathf.Deg2Rad));
            _pitch = _view != null ? Mathf.Max(originalPitch, _view.minimumPitch) : originalPitch;
            _halfFovTangent = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _camera.orthographic = true;
            transform.rotation = _arena.Rotation * Quaternion.Euler(_pitch, 0f, 0f);
            _focus = Vector2.zero;
            Frame(_arena.Center, 0f);
        }

        private void Bind(ICharacter player)
        {
            _foreground.Unbind();
            if (_player != null) _player.HitTaken -= OnHit;
            _player = player;
            if (_player != null)
            {
                _player.HitTaken += OnHit;
                _foreground.Bind(_camera, _view, _arena, player.transform);
            }
            transform.position -= _shake;
            _shake = Vector3.zero;
            _velocity = Vector2.zero;
            _hitTime = float.NegativeInfinity;
            _snap = true;
        }

        private void OnDisable() => Bind(null);

        private void OnHit()
        {
            if (Time.timeScale <= 0f) return;
            _kickDirection = new Vector2(_focus.x > 0f ? -1f : 1f, _focus.y > 0f ? -1f : 1f);
            _hitTime = Time.time;
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            var player = DreamDreamGame.Active?.LocalCharacter;
            if (_player != player) Bind(player);
            if (_player == null) return;
            Frame(_player.transform.position, Time.deltaTime);
            AfterFollow?.Invoke();
        }

        private void Frame(Vector3 target, float delta)
        {
            if (_bounds.Update())
            {
                _arena = _bounds.Area;
                transform.rotation = _arena.Rotation * Quaternion.Euler(_pitch, 0f, 0f);
                _snap = true;
                if (_player != null)
                {
                    _foreground.Unbind();
                    _foreground.Bind(_camera, _view, _arena, _player.transform);
                }
            }
            float distanceScale = settings != null ? Mathf.Clamp(settings.distanceScale, 0.25f, 1f) : 0.55f;
            float coverage = settings != null ? Mathf.Clamp(settings.maxCoverage, 0.5f, 1f) : 0.76f;
            float aspect = Mathf.Max(0.01f, _camera.aspect);
            float sine = Mathf.Sin(_pitch * Mathf.Deg2Rad);
            float distance = Mathf.Max(1f, _height * distanceScale / sine);
            float fit = Mathf.Min(_arena.HalfSize.x / aspect, _arena.HalfSize.y * sine);
            float size = Mathf.Min(fit * coverage, distance * _halfFovTangent);
            _camera.orthographicSize = size;
            var halfView = new Vector2(size * aspect, size / sine);
            var limit = Vector2.Max(Vector2.zero, _arena.HalfSize - halfView);
            var actor = _arena.LocalPoint(target);
            var goal = Clamp(actor + _lookAhead * distanceScale, limit);
            if (_snap || Mathf.Abs(actor.x - _focus.x) > halfView.x || Mathf.Abs(actor.y - _focus.y) > halfView.y)
            {
                _focus = goal;
                _velocity = Vector2.zero;
                _snap = false;
            }
            else if (delta > 0f)
            {
                float response = settings != null ? settings.smoothTime : 0.14f;
                _focus = Vector2.SmoothDamp(_focus, goal, ref _velocity, response, Mathf.Infinity, delta);
            }
            _focus = Clamp(_focus, limit);
            var displaced = Clamp(_focus + HitOffset(size, sine), limit);
            _shake = _arena.WorldOffset(displaced - _focus);
            transform.position = _arena.Center + _arena.WorldOffset(_focus) - transform.forward * distance + _shake;
        }

        private static Vector2 Clamp(Vector2 value, Vector2 limit)
            => Vector2.Max(-limit, Vector2.Min(limit, value));

        private Vector2 HitOffset(float size, float sine)
        {
            if (Time.timeScale <= 0f) _hitTime = float.NegativeInfinity;
            float elapsed = Time.time - _hitTime;
            float duration = settings != null ? settings.hitDuration : 0.14f;
            if (elapsed >= duration) return Vector2.zero;
            float strength = settings != null ? settings.hitStrength : 0.005f;
            float t = elapsed / duration;
            float amount = 2f * size * strength * (1f - t) * (1f - t);
            return new Vector2(_kickDirection.x * Mathf.Cos(16f * t),
                _kickDirection.y * 0.65f * Mathf.Cos(22f * t) / sine) * amount;
        }

        public static Ray AimRay(Camera camera, Vector2 screen)
        {
            var ray = camera.ScreenPointToRay(screen);
            if (camera.TryGetComponent<ArenaCameraFollow>(out var follow)) ray.origin -= follow._shake;
            return ray;
        }
    }
}
