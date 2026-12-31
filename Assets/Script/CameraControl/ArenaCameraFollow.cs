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
        private Transform _tileFloor;
        private int _groundMask;
        private float _yaw, _armLength, _defaultFov, _defaultNearClip;
        private bool _mouseCaptured, _cursorVisible;
        private CursorLockMode _cursorLock;

        private Quaternion Heading => _arena.Rotation * Quaternion.Euler(0f, _yaw, 0f);
        public bool Orbiting => _mouseCaptured;
        public bool ThirdPerson => _orbit != null;

        public Transform Target => _player != null ? _player.transform : null;
        internal event System.Action AfterFollow;

        private Vector3? _openingTarget;

        public void Configure(Vector3 offset, MapBoundary boundary, float fieldSize, MapArenaConfig.OrbitSettings orbit = null,
            Vector3? openingTarget = null)
        {
            Bind(null);
            _openingTarget = orbit?.faceDreamerOnStart == true ? openingTarget : null;
            _camera = GetComponent<Camera>();
            if (!ThirdPerson)
            {
                _defaultFov = _camera.fieldOfView;
                _defaultNearClip = _camera.nearClipPlane;
            }
            _orbit = orbit;
            _groundMask = ThirdPerson ? LayerMask.GetMask("land") : 0;
            _tileFloor = ThirdPerson && boundary != null ? boundary.transform.Find("lattices") : null;
            _camera.orthographic = !ThirdPerson;
            _camera.nearClipPlane = ThirdPerson ? 0.1f : _defaultNearClip;
            _camera.fieldOfView = ThirdPerson ? Mathf.Clamp(orbit.fieldOfView, 45f, 85f) : _defaultFov;
            if (settings == null) settings = Resources.Load<BattleCameraSettings>(BattleCameraSettings.ResourcePath);
            _view = boundary != null ? boundary.GetComponent<ArenaCameraView>() : null;
            _dioramaTime = 0f;
            _bounds = new ArenaCameraBounds(boundary, fieldSize);
            _arena = _bounds.Area;
            _height = offset.y;
            float originalPitch = Mathf.Clamp(transform.eulerAngles.x, 30f, 90f);
            _lookAhead = new Vector2(offset.x, offset.z + _height / Mathf.Tan(originalPitch * Mathf.Deg2Rad));
            _pitch = _view != null ? Mathf.Max(originalPitch, _view.minimumPitch) : originalPitch;
            _halfFovTangent = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _yaw = ThirdPerson ? orbit.yaw : 0f;
            if (ThirdPerson) _pitch = orbit.ClampPitch(orbit.pitch);
            transform.rotation = _arena.Rotation * Quaternion.Euler(_pitch, _yaw, 0f);
            _focus = Vector2.zero;
            if (!ThirdPerson && _view != null && _view.diorama) _snap = true;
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
                if (_openingTarget.HasValue)
                {
                    var direction = _arena.LocalPoint(_openingTarget.Value) - _arena.LocalPoint(player.transform.position);
                    if (direction.sqrMagnitude > .0001f)
                        _yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
                    _openingTarget = null;
                }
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
            _pitch = _orbit.ClampPitch(_pitch - delta.y * _orbit.sensitivity);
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
            if (_view != null && _view.diorama)
            {
                FrameDiorama(target, delta);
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

        private float _dioramaTime;

        private void FrameDiorama(Vector3 target, float delta)
        {
            var bounds = _view.dioramaBounds;
            float sine = Mathf.Max(.01f, Mathf.Sin(_pitch * Mathf.Deg2Rad));
            float cosine = Mathf.Cos(_pitch * Mathf.Deg2Rad);
            float aspect = Mathf.Max(.01f, _camera.aspect);
            float halfHeight = bounds.extents.z * sine + bounds.extents.y * cosine;
            float full = Mathf.Max(halfHeight, bounds.extents.x / aspect) * 1.055f;
            float blend = Mathf.SmoothStep(0f, 1f, (_dioramaTime - .65f) / 1.65f);
            float size = full * Mathf.Lerp(1f, Mathf.Clamp(_view.battleFraming, .65f, 1f), blend);
            _camera.orthographicSize = size;
            var center = new Vector2(bounds.center.x, bounds.center.z + bounds.center.y * cosine / sine);
            var actor = _arena.LocalPoint(target);
            var goal = Vector2.Lerp(center, actor + Vector2.up * 2f, blend * .64f);
            if (_snap || (actor - _focus).sqrMagnitude > 4f * size * size)
            {
                _focus = goal;
                _velocity = Vector2.zero;
                _snap = false;
            }
            else if (delta > 0f)
                _focus = Vector2.SmoothDamp(_focus, goal, ref _velocity, settings != null ? settings.smoothTime : .14f, Mathf.Infinity, delta);
            var safe = new Vector2(.88f * size * aspect, .9f * size / sine);
            _focus = actor + Clamp(_focus - actor, safe);
            _shake = _arena.WorldOffset(HitOffset(size, sine));
            float depth = Mathf.Max(_height, (bounds.max.y + 4f) * sine + (Mathf.Abs(_focus.y - bounds.center.z) + bounds.extents.z) * cosine);
            transform.position = _arena.Center + _arena.WorldOffset(_focus) - transform.forward * depth + _shake;
            if (_player != null && delta > 0f) _dioramaTime += delta;
        }

        private void FrameOrbit(Vector3 target, float delta)
        {
            var actor = _arena.LocalPoint(target);
            float distance = Mathf.Clamp(_orbit.distance, 4f, 18f);
            bool snap = _snap || (actor - _focus).sqrMagnitude > distance * distance * 0.25f;
            _focus = actor;
            _snap = false;

            var pivot = target + Vector3.up * Mathf.Clamp(_orbit.targetHeight, 0.5f, 2f);
            var rotation = Heading * Quaternion.Euler(_pitch, 0f, 0f);
            var back = rotation * Vector3.back;
            float allowed = _orbit.avoidObstacles ? ArmLimit(pivot, back, distance) : distance;
            if (snap || allowed < _armLength) _armLength = allowed;
            else if (delta > 0f)
            {
                float response = Mathf.Max(0.01f, _orbit.smoothTime);
                _armLength = Mathf.Lerp(_armLength, allowed, 1f - Mathf.Exp(-delta / response));
            }

            float kick = HitOffset(_armLength * _halfFovTangent, 1f).magnitude;
            _shake = -back * Mathf.Min(kick, _armLength);
            transform.SetPositionAndRotation(pivot + back * _armLength + _shake, rotation);
        }

        private float ArmLimit(Vector3 pivot, Vector3 back, float distance)
        {
            const float padding = 0.05f;
            float near = _camera.nearClipPlane;
            float halfHeight = near * _halfFovTangent;
            float halfWidth = halfHeight * _camera.aspect;
            float radius = Mathf.Max(_orbit.collisionRadius,
                Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth));
            int mask = 1 << 7;
            if (back.y < 0f) mask |= _groundMask;
            if (Physics.SphereCast(pivot, radius, back, out var hit, distance, mask, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0f, hit.distance - padding);
            var blocker = _view != null ? _view.OrbitBlocker : null;
            if (blocker != null && blocker.gameObject.activeInHierarchy)
            {
                var scale = blocker.lossyScale;
                var size = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                var box = new Bounds(Vector3.zero, size + Vector3.one * (radius * 2f));
                var inverse = Quaternion.Inverse(blocker.rotation);
                var ray = new Ray(inverse * (pivot - blocker.position), inverse * back);
                if (box.Contains(ray.origin))
                {
                    var body = new Bounds(Vector3.zero, size);
                    var outward = ray.origin - body.ClosestPoint(ray.origin);
                    if (outward.sqrMagnitude < 1e-8f || Vector3.Dot(outward, ray.direction) < 0f) return 0f;
                }
                else if (box.IntersectRay(ray, out float entry))
                    distance = Mathf.Min(distance, Mathf.Max(0f, entry - padding));
            }
            if (_orbit.confineToArena)
            {
                var origin = _arena.LocalPoint(pivot);
                var offset = _arena.LocalPoint(pivot + back * distance) - origin;
                float limitX = WallFraction(origin.x, offset.x, _arena.HalfSize.x - radius);
                float limitZ = WallFraction(origin.y, offset.y, _arena.HalfSize.y - radius);
                distance *= Mathf.Min(limitX, limitZ);
            }
            if (_tileFloor == null) return distance;
            if (back.y < 0f)
            {
                float clearance = Mathf.Max(0f, pivot.y - _tileFloor.position.y - radius);
                distance = Mathf.Min(distance, clearance / -back.y);
            }

            var actor = _arena.LocalPoint(pivot);
            var arm = _arena.LocalPoint(pivot + back * distance) - actor;
            float x = WallFraction(actor.x, arm.x, BlackAndWhite.BlackAndWhiteRuleHandler.Columns - radius);
            float z = WallFraction(actor.y, arm.y, BlackAndWhite.BlackAndWhiteRuleHandler.Rows - radius);
            return distance * Mathf.Min(x, z);
        }

        private static float WallFraction(float origin, float delta, float limit)
        {
            if (Mathf.Abs(delta) < 0.00001f) return 1f;
            float wall = delta > 0f ? limit : -limit;
            return Mathf.Clamp01((wall - origin) / delta);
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
