using Script.Charactor.Pattern;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Script.Dreamer
{
    [DisallowMultipleComponent]
    public sealed class PatternDreamer : MonoBehaviour
    {
        [Header("做梦人 · 中立")]
        [Tooltip("配置 Timeline 时按轨道播放动画和弹幕，不再同时轮播下方模板。")]
        public PlayableDirector director;
        [Header("未配置 Timeline 时轮播")]
        [Min(0f), Tooltip("对局正式开始到首个模板的等待秒数")]
        public float openingDelay = 4f;
        [Min(0.1f), Tooltip("上一个模板末波到下一个模板开始的间隔（秒）")]
        public float interval = 4f;
        [Tooltip("按顺序轮播。模板的首发延时会额外生效；勾选循环会持续播放该模板。")]
        public BulletPatternData[] patterns;
        public Transform sleeper;
        public Transform orbit;

        private readonly PatternClock _clock = new PatternClock();
        private int _next;
        private BulletPatternData _current;
        private Vector3 _rest;

        private PatternRuntime _runtime;
        private bool _timeline, _started;
        internal float TimelineTime => _timeline && director != null ? (float)director.time : 0f;

        internal void Begin(DreamDreamGame game)
        {
            StopTimeline();
            _timeline = director != null && director.playableAsset is TimelineAsset;
            if (_timeline)
            {
                _runtime = game.Patterns;
                _runtime.Releasing += StopTimeline;
                director.playOnAwake = false;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                director.time = 0d;
                _started = false;
                return;
            }
            if (sleeper != null) _rest = sleeper.localPosition;
            _next = 0;
            _clock.Begin(null);
            Queue(openingDelay);
        }

        private void StopTimeline()
        {
            if (_runtime != null) _runtime.Releasing -= StopTimeline;
            _runtime = null;
            if (_timeline && director != null && director.playableGraph.IsValid()) director.Stop();
        }

        private void OnDestroy() => StopTimeline();

        private void Queue(float wait)
        {
            if (patterns == null || patterns.Length == 0) return;
            for (int i = 0; i < patterns.Length; i++)
            {
                _next %= patterns.Length;
                _current = patterns[_next++];
                if (_current == null) continue;
                _clock.Begin(_current, wait);
                return;
            }
        }

        internal void Tick(DreamDreamGame game, float delta)
        {
            if (!isActiveAndEnabled || game.IsReplica || delta <= 0f) return;
            if (_timeline)
            {
                if (_runtime == null || _runtime != game.Patterns || director == null || !director.isActiveAndEnabled) return;
                if (!_started)
                {
                    _started = true;
                    director.Play();
                    director.Evaluate();
                }
                if (director.state == PlayState.Playing && director.playableGraph.IsValid())
                    director.playableGraph.Evaluate(delta);
                return;
            }
            if (!_clock.Next(delta, out int wave)) return;
            game.Patterns.Emit(_current, transform.position, transform.rotation, wave, 0);
            if (!_clock.Playing) Queue(Mathf.Max(0.1f, interval));
        }

        internal void Present(float remaining, float? patternTime = null)
        {
            if (_timeline)
            {
                if (patternTime.HasValue && _runtime != null && director != null && director.isActiveAndEnabled)
                {
                    director.time = patternTime.Value;
                    director.Evaluate();
                }
                return;
            }
            if (sleeper != null) sleeper.localPosition = _rest + Vector3.up * (0.085f * Mathf.Sin(remaining * 2.2f));
            if (orbit != null) orbit.localRotation = Quaternion.Euler(0f, -remaining * 23f, 0f);
        }
    }
}
