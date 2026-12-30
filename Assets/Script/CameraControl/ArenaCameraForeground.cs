using System.Collections.Generic;
using Script.Map.Domino;
using UnityEngine;
using UnityEngine.Rendering;

namespace Script.Map
{
    internal sealed class ArenaCameraForeground
    {
        private readonly List<Renderer> _foreground = new List<Renderer>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private Camera _camera;
        private MapBounds _arena;
        private Transform _player, _model;
        private Bounds? _cabinet;
        private int _obstacleCount;
        private Vector3 _modelPose, _center;
        private float _radius;
        private bool _waitingForDreamer, _shifted;

        internal void Bind(Camera camera, ArenaCameraView view, MapBounds arena, Transform player)
        {
            _camera = camera;
            _arena = arena;
            _player = player;
            if (player.TryGetComponent(out CapsuleCollider body))
            {
                _model = player.Find("CharacterAnimator");
                _center = body.center;
                _radius = body.radius * Mathf.Abs(player.lossyScale.x);
            }
            if (view != null)
            {
                _waitingForDreamer = view.hideOutsideDealer;
                if (view.obstacle != null) view.obstacle.GetComponentsInChildren(false, _foreground);
                _obstacleCount = _foreground.Count;
                if (_obstacleCount > 0)
                {
                    var bounds = _foreground[0].bounds;
                    foreach (var piece in _foreground) bounds.Encapsulate(piece.bounds);
                    _cabinet = bounds;
                }
                if (view.frontWall != null) _foreground.Add(view.frontWall);
            }
            RenderPipelineManager.beginCameraRendering += BeforeDraw;
            RenderPipelineManager.endCameraRendering += AfterDraw;
        }

        private void FindDreamer()
        {
            var sleeper = DominoRuleHandler.Current?.Dreamer;
            if (sleeper == null) return;
            _waitingForDreamer = false;
            var forward = _arena.Rotation * Vector3.forward;
            foreach (var body in sleeper.GetComponentsInChildren<Renderer>(true))
            {
                var bounds = body.bounds;
                float depth = Mathf.Abs(forward.x) * bounds.extents.x + Mathf.Abs(forward.z) * bounds.extents.z;
                if (_arena.LocalPoint(bounds.center).y + depth < -_arena.HalfSize.y) _foreground.Add(body);
            }
        }

        private void FitSilhouette(Camera camera, Vector3 center)
        {
            Vector3 screen = camera.WorldToViewportPoint(center);
            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * camera.aspect;
            float inset = Mathf.Min(_radius * 1.6f, Mathf.Min(halfWidth, halfHeight));
            float x = (2f * screen.x - 1f) * halfWidth;
            float y = (2f * screen.y - 1f) * halfHeight;
            float dx = Mathf.Clamp(x, inset - halfWidth, halfWidth - inset) - x;
            float dy = Mathf.Clamp(y, inset - halfHeight, halfHeight - inset) - y;
            if (dx == 0f && dy == 0f) return;
            var offset = Vector2.ClampMagnitude(new Vector2(dx, dy / -camera.transform.forward.y), _radius);
            _modelPose = _model.localPosition;
            _shifted = true;
            _model.position += _arena.WorldOffset(offset);
        }

        private void BeforeDraw(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _player == null) return;
            Vector3 center = _player.TransformPoint(_center);
            if (camera.orthographic && _model != null) FitSilhouette(camera, center);
            int start = 0;
            if (_cabinet.HasValue)
            {
                var direction = camera.transform.position - center;
                var sight = new Ray(center, camera.orthographic ? -camera.transform.forward : direction.normalized);
                if (!_cabinet.Value.Contains(center) && (!_cabinet.Value.IntersectRay(sight, out float hit) ||
                    (!camera.orthographic && hit > direction.magnitude))) start = _obstacleCount;
            }
            if (_waitingForDreamer) FindDreamer();
            for (int i = start; i < _foreground.Count; i++)
            {
                var value = _foreground[i];
                if (value == null || value.forceRenderingOff) continue;
                value.forceRenderingOff = true;
                _hidden.Add(value);
            }
        }

        private void AfterDraw(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) Restore();
        }

        private void Restore()
        {
            if (_shifted && _model != null) _model.localPosition = _modelPose;
            _shifted = false;
            foreach (var value in _hidden)
                if (value != null) value.forceRenderingOff = false;
            _hidden.Clear();
        }

        internal void Unbind()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeDraw;
            RenderPipelineManager.endCameraRendering -= AfterDraw;
            Restore();
            _foreground.Clear();
            _waitingForDreamer = false;
            _cabinet = null;
            _model = null;
            _player = null;
            _camera = null;
        }
    }
}
