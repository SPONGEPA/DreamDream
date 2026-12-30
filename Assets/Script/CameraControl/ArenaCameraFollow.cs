using Script.Charactor;
using UnityEngine;
using UnityEngine.InputSystem;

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
        private MapArenaConfig.OrbitSettings _orbit;
        private Transform _cutawayWall;
        private float _yaw, _armFraction, _defaultFov;
        private bool _mouseCaptured, _cursorVisible;
        private CursorLockMode _cursorLock;

        private Quaternion Heading => _arena.Rotation * Quaternion.Euler(0f, _yaw, 0f);
        public bool Orbiting => _mouseCaptured;
        public bool ThirdPerson => _orbit != null;

        public Transform Target => _player != null ? _player.transform : null;
        internal event System.Action AfterFollow;

        public void Configure(Vector3 offset, MapBoundary boundary, float fieldSize, MapArenaConfig.OrbitSettings orbit = null)
        {
            Bind(null);
            _camera = GetComponent<Camera>();
            if (_orbit == null) _defaultFov = _camera.fieldOfView;
            _orbit = orbit;
            _cutawayWall = ThirdPerson && boundary != null && boundary.transform.Find("lattices") != null
                ? boundary.transform.Find("wall") : null;
            _camera.orthographic = !ThirdPerson;
            _camera.fieldOfView = ThirdPerson ? Mathf.Clamp(orbit.fieldOfView, 45f, 85f) : _defaultFov;
            if (settings == null) settings = Resources.Load<BattleCameraSettings>(BattleCameraSettings.ResourcePath);
            _view = boundary != null ? boundary.GetComponent<ArenaCameraView>() : null;
            _bounds = new ArenaCameraBounds(boundary, fieldSize);
            _arena = _bounds.Area;
            _height = offset.y;
            float originalPitch = Mathf.Clamp(transform.eulerAngles.x, 30f, 90f);
            _lookAhead = new Vector2(offset.x, offset.z + _height / Mathf.Tan(originalPitch * Mathf.Deg2Rad));
            _pitch = _view != null ? Mathf.Max(originalPitch, _view.minimumPitch) : originalPitch;
            _halfFovTangent = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _yaw = ThirdPerson ? orbit.yaw : 0f;
            if (ThirdPerson) _pitch = Mathf.Clamp(orbit.pitch, 18f, 60f);
            transform.rotation = _arena.Rotation * Quaternion.Euler(_pitch, _yaw, 0f);
            _focus = Vector2.zero;
            Frame(_arena.Center, 0f);
        }

        private void Bind(ICharacter player)
        {
            ReleaseMouse();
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

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseMouse();
        }

        private void ReleaseMouse()
        {
            if (!_mouseCaptured) return;
            _mouseCaptured = false;
            Cursor.lockState = _cursorLock;
            Cursor.visible = _cursorVisible;
        }

        private void Update()
        {
            if (!ThirdPerson) return;
            var game = DreamDreamGame.Active;
            var online = game?.Online;
            var mouse = Mouse.current;
            if (mouse == null || !Application.isFocused || Time.timeScale <= 0f || !_camera.isActiveAndEnabled ||
                _player == null || _player.IsDead || game?.LocalCharacter != _player ||
                (online != null && (!online.Playing || online.ConfirmingExit)) ||
                (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                ReleaseMouse();
                return;
            }
            if (!_mouseCaptured)
            {
                _cursorLock = Cursor.lockState;
                _cursorVisible = Cursor.visible;
                _mouseCaptured = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                return;
            }
            RotateOrbit(mouse.delta.ReadValue());
        }

        private void RotateOrbit(Vector2 delta)
        {
            _yaw = Mathf.Repeat(_yaw + delta.x * _orbit.sensitivity, 360f);
            _pitch = Mathf.Clamp(_pitch - delta.y * _orbit.sensitivity, 18f, 60f);
        }

        public static Vector2 WorldMovement(Camera camera, Vector2 input)
        {
            if (camera == null || camera.orthographic) return input;
            var right = camera.TryGetComponent<ArenaCameraFollow>(out var follow) && follow.ThirdPerson
                ? follow.Heading * Vector3.right : camera.transform.right;
            var axis = new Vector2(right.x, right.z).normalized;
            return axis * input.x + new Vector2(-axis.y, axis.x) * input.y;
        }

        private static int _landMask;

        public static bool TryAim(Camera camera, Vector2 screen, Vector3 actor, out Vector3 point)
        {
            point = default;
            if (camera == null) return false;
            if (!camera.orthographic && camera.TryGetComponent<ArenaCameraFollow>(out var follow) && follow.ThirdPerson)
            {
                point = actor + follow.Heading * Vector3.forward * 50f;
                return true;
            }
            var ray = AimRay(camera, screen);
            if (_landMask == 0) _landMask = LayerMask.GetMask("land");
            if (Physics.Raycast(ray, out var hit, Mathf.Infinity, _landMask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                return true;
            }
            if (camera.orthographic) return false;
            var direction = new Vector3(ray.direction.x, 0f, ray.direction.z);
            if (direction.sqrMagnitude < 0.0001f) return false;
            float travel = ray.direction.y < -0.001f ? (actor.y - ray.origin.y) / ray.direction.y : 50f;
            point = ray.GetPoint(Mathf.Clamp(travel, 0f, 50f));
            point.y = actor.y;
            return true;
        }

        public static bool Visible(Camera camera, Vector3 feet)
        {
            return camera.orthographic || !Physics.Linecast(feet + Vector3.up, camera.transform.position,
                1 << 7, QueryTriggerInteraction.Ignore);
        }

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
            if (ThirdPerson)
            {
                FrameOrbit(target, delta);
                return;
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

        private void FrameOrbit(Vector3 target, float delta)
        {
            var actor = _arena.LocalPoint(target);
            float distance = Mathf.Clamp(_orbit.distance, 4f, 18f);
            float response = Mathf.Max(0.01f, _orbit.smoothTime);
            bool snap = _snap || (actor - _focus).sqrMagnitude > distance * distance * 0.25f;
            if (snap)
            {
                _focus = actor;
                _velocity = Vector2.zero;
                _snap = false;
            }
            else if (delta > 0f)
                _focus = Vector2.SmoothDamp(_focus, actor, ref _velocity, response, Mathf.Infinity, delta);

            var heading = Heading;
            var forward = heading * Vector3.forward;
            float height = Mathf.Clamp(_orbit.targetHeight, 0.5f, 2f);
            var pivot = target + Vector3.up * height;
            float ahead = Mathf.Clamp(_orbit.lookAhead, 0f, distance * 0.32f);
            float radians = _pitch * Mathf.Deg2Rad;
            float rise = distance * Mathf.Sin(radians);
            float reach = distance * Mathf.Cos(radians) - ahead;
            var lag = Vector2.ClampMagnitude(_focus - actor, Mathf.Min(reach * 0.15f, 0.9f));
            var horizontal = _arena.WorldOffset(lag) - forward * reach;
            float length = horizontal.magnitude;
            float allowed = 1f;
            if (_orbit.avoidObstacles && Physics.CapsuleCast(pivot, pivot + Vector3.up * rise,
                    _orbit.collisionRadius, horizontal / length, out var hit, length, 1 << 7, QueryTriggerInteraction.Ignore))
            {
                allowed = Mathf.Clamp01((hit.distance - 0.05f) / length);
                if (_cutawayWall != null && hit.collider.transform.IsChildOf(_cutawayWall))
                {
                    float lowerAngle = Mathf.Min(89f, _pitch + _camera.fieldOfView * 0.5f * 0.72f);
                    float feetDepth = (height + rise) / Mathf.Tan(lowerAngle * Mathf.Deg2Rad);
                    float depth = -Vector3.Dot(horizontal, forward);
                    float minFraction = Mathf.Clamp01(Mathf.Max(_orbit.minDistance, feetDepth) / depth);
                    allowed = Mathf.Max(allowed, minFraction);
                }
            }
            if (snap || allowed < _armFraction) _armFraction = allowed;
            else if (delta > 0f) _armFraction = Mathf.Lerp(_armFraction, allowed, 1f - Mathf.Exp(-delta / response));

            var offset = horizontal * _armFraction + Vector3.up * rise;
            float size = offset.magnitude * _halfFovTangent;
            _shake = _arena.WorldOffset(HitOffset(size, Mathf.Max(0.65f, rise / offset.magnitude)));
            transform.SetPositionAndRotation(pivot + offset + _shake, heading * Quaternion.Euler(_pitch, 0f, 0f));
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
