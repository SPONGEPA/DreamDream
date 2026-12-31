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
        [Tooltip("技能池为空时播放原整场 Timeline。")]
        public PlayableDirector director;
        public BossSkillSet skillSet;
        private BossPerformance _performance;
        public byte SkillId => _performance?.SkillId ?? 0;
        public float SkillTime => _performance?.SkillTime ?? 0f;
        public CastStage Stage => _performance?.Stage ?? CastStage.Rest;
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
        internal float TimelineTime => _performance?.Clock ?? (_timeline && director != null ? (float)director.time : 0f);

        internal void Begin(DreamDreamGame game)
        {
            StopTimeline();
            _timeline = director != null && director.playableAsset is TimelineAsset;
            if (director != null && skillSet != null)
            {
                var casts = skillSet.Prepare();
                if (casts != null && sleeper != null && orbit != null)
                    _performance = new BossPerformance(this, casts, game.IsReplica);
                else Debug.LogError($"[Boss] {name} 技能池、片段时长或动作绑定无效，回退到原编排。", this);
            }
            if (_timeline || _performance != null)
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
            _performance?.Release();
            _performance = null;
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

        internal void Tick(DreamDreamGame game, float delta, float remaining = 90f)
        {
            if (!isActiveAndEnabled || game.IsReplica || delta <= 0f) return;
            if (_performance != null)
            {
                if (_runtime != null && _runtime == game.Patterns && (game.Online == null || game.Online.Playing))
                    _performance.Tick(delta, remaining);
                return;
            }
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

        internal void Present(float remaining, float? patternTime = null, byte skillId = 0, float skillTime = 0f)
        {
            if (_performance != null)
            {
                if (patternTime.HasValue) _performance.Sample(patternTime.Value, skillId, skillTime);
                return;
            }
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
