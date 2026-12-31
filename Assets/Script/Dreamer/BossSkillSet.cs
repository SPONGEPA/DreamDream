using System;
using System.Linq;
using Script.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace Script.Dreamer
{
    public enum BossMotion : byte { PlasterRoll = 1, Moonfall, StarRing, TwinOrbit, MultiMoonfall }
    public enum CastStage { Rest, Windup, Release, Recovery }

    [CreateAssetMenu(menuName = "DreamDream/Boss Skill Set")]
    public sealed class BossSkillSet : ScriptableObject
    {
        [Serializable]
        public sealed class Skill
        {
            public BossMotion motion;
            public TimelineAsset timeline;
            [Tooltip("X 苏醒 / Y 活跃 / Z 狂欢。0 表示该阶段禁用。")]
            public Vector3 weights;
            [Min(0f)] public float cooldown;
            [Min(.1f)] public float recovery = .5f;
        }

        [Min(0f)] public float openingWait = 1.2f;
        [Min(0f)] public float activeAt = 60f, finaleAt = 20f;
        public Vector2 openingRest = new Vector2(2.5f, 4f);
        public Vector2 activeRest = new Vector2(1.5f, 3f);
        public Vector2 finaleRest = new Vector2(.8f, 2f);
        [Range(.01f, 1f)] public float recentWeight = .35f;
        public Mesh chargeMesh;
        public Material plaster;
        public Skill[] skills;

        internal sealed class Cast
        {
            internal readonly Skill Skill;
            internal readonly BulletPatternTrack Track;
            internal readonly float First, Last, Interval, End;
            internal const float Recoil = .25f;
            internal Cast(Skill skill, BulletPatternTrack track, float first, float last, float interval)
            {
                Skill = skill;
                Track = track;
                First = first;
                Last = last;
                Interval = interval;
                End = last + Recoil + Mathf.Max(.1f, skill.recovery);
            }

            internal CastStage Stage(float t) => t < First ? CastStage.Windup :
                t < Last + Recoil ? CastStage.Release : t < End ? CastStage.Recovery : CastStage.Rest;
        }

        internal Cast[] Prepare()
        {
            if (skills == null || skills.Length == 0) return null;
            var result = new Cast[skills.Length];
            for (int i = 0; i < skills.Length; i++)
            {
                var skill = skills[i];
                if (skill == null || !Enum.IsDefined(typeof(BossMotion), skill.motion) || skill.timeline == null ||
                    Array.Exists(result, c => c != null && c.Skill.motion == skill.motion)) return null;
                var tracks = skill.timeline.GetOutputTracks().ToArray();
                if (tracks.Length != 1 || !(tracks[0] is BulletPatternTrack track) || track.mutedInHierarchy) return null;
                var clips = track.GetClips().ToArray();
                if (clips.Length != 1 || !(clips[0].asset is BulletPatternClip clip)) return null;
                var pattern = clip.pattern;
                if (pattern == null || pattern.loop || !(pattern.fireRate > 0f)) return null;
                float first = (float)clips[0].start + Mathf.Max(0f, pattern.delay);
                float interval = 1f / pattern.fireRate;
                float last = first + Mathf.Max(0, pattern.waveCount - 1) * interval;
                if (!(first >= .1f && last + Cast.Recoil <= clips[0].end + .00001)) return null;
                result[i] = new Cast(skill, track, first, last, interval);
            }
            return result;
        }
    }

    internal sealed class BossDecision
    {
        private readonly BossSkillSet _set;
        private readonly BossSkillSet.Cast[] _pool;
        private readonly System.Random _random;
        private readonly float[] _ready;
        private int _last = -1, _previous = -1;
        private float _wait;
        internal float Clock { get; private set; }
        internal float Time { get; private set; }
        internal BossSkillSet.Cast Current { get; private set; }
        internal CastStage Stage => Current?.Stage(Time) ?? CastStage.Rest;

        internal BossDecision(BossSkillSet set, BossSkillSet.Cast[] pool, System.Random random)
        {
            _set = set;
            _pool = pool;
            _random = random;
            _ready = new float[pool.Length];
            _wait = Mathf.Max(0f, set.openingWait);
        }

        private float Score(int index, int phase)
        {
            if (_ready[index] > Clock) return 0f;
            if (index == _last)
                for (int i = 0; i < _pool.Length; i++)
                    if (i != index && _pool[i].Skill.weights[phase] > 0f) return 0f;
            float weight = _pool[index].Skill.weights[phase];
            return Mathf.Max(0f, weight) * (index == _previous ? Mathf.Clamp(_set.recentWeight, .01f, 1f) : 1f);
        }

        internal void Advance(float delta, float remaining)
        {
            if (delta <= 0f || remaining <= 0f) return;
            Clock += delta;
            int phase = remaining <= _set.finaleAt ? 2 : remaining <= _set.activeAt ? 1 : 0;
            if (Current != null)
            {
                Time += delta;
                if (Time < Current.End) return;
                var range = phase == 0 ? _set.openingRest : phase == 1 ? _set.activeRest : _set.finaleRest;
                _wait = Mathf.Max(.1f, Mathf.Lerp(range.x, range.y, (float)_random.NextDouble()));
                Current = null;
                Time = 0f;
                return;
            }
            _wait -= delta;
            if (_wait > 0f) return;
            float total = 0f;
            for (int i = 0; i < _pool.Length; i++) total += Score(i, phase);
            if (total <= 0f) return;
            double ticket = _random.NextDouble() * total;
            for (int i = 0; i < _pool.Length; i++)
            {
                ticket -= Score(i, phase);
                if (ticket >= 0d) continue;
                Current = _pool[i];
                _previous = _last;
                _last = i;
                _ready[i] = Clock + Mathf.Max(0f, Current.Skill.cooldown);
                return;
            }
        }
    }
}
