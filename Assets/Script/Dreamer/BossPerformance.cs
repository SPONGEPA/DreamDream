using UnityEngine;
using UnityEngine.Playables;
using Cast = Script.Dreamer.BossSkillSet.Cast;

namespace Script.Dreamer
{
    internal sealed class BossPerformance
    {
        private readonly PatternDreamer _boss;
        private readonly PlayableDirector _director;
        private readonly PlayableAsset _original;
        private readonly DirectorWrapMode _wrap;
        private readonly Cast[] _pool;
        private readonly BossDecision _decision;
        private readonly Vector3 _rest, _scale, _ringScale;
        private readonly Quaternion _ringRotation;
        private Transform _charge;
        private Cast _current;
        internal float Clock { get; private set; }
        internal float SkillTime { get; private set; }
        internal byte SkillId => _current == null ? (byte)0 : (byte)_current.Skill.motion;
        internal CastStage Stage => _current?.Stage(SkillTime) ?? CastStage.Rest;

        internal BossPerformance(PatternDreamer boss, Cast[] pool, bool replica)
        {
            _boss = boss;
            _pool = pool;
            _director = boss.director;
            _original = _director.playableAsset;
            _wrap = _director.extrapolationMode;
            _director.extrapolationMode = DirectorWrapMode.Hold;
            if (!replica) _decision = new BossDecision(boss.skillSet, pool, new System.Random());
            _rest = boss.sleeper.localPosition;
            _scale = boss.sleeper.localScale;
            _ringRotation = boss.orbit.localRotation;
            _ringScale = boss.orbit.localScale;
        }

        internal void Tick(float delta, float remaining)
        {
            if (_decision == null || _director == null || !_director.isActiveAndEnabled || delta <= 0f || Time.timeScale <= 0f) return;
            if (_current != null && _director.state != PlayState.Playing) return;
            if (_current != null && SkillTime < _current.Last + Cast.Recoil && SkillTime + delta >= _current.End)
                delta = _current.Last + Cast.Recoil - SkillTime;
            _decision.Advance(delta, remaining);
            Clock = _decision.Clock;
            var cast = _decision.Current;
            if (_current != cast)
            {
                StopCast();
                _current = cast;
                if (cast != null)
                {
                    _director.playableAsset = cast.Skill.timeline;
                    _director.SetGenericBinding(cast.Track, _boss.transform);
                    _director.time = 0d;
                    _director.Play();
                    _director.Evaluate();
                }
            }
            float previous = SkillTime;
            SkillTime = _decision.Time;
            Pose();
            if (cast == null || !_director.playableGraph.IsValid()) return;
            float end = cast.Last + Cast.Recoil;
            float step = Mathf.Min(SkillTime, end) - previous;
            if (step > 0f) _director.playableGraph.Evaluate(step);
        }

        internal void Sample(float clock, byte id, float time)
        {
            if (_decision != null) return;
            Clock = clock;
            _current = null;
            foreach (var cast in _pool)
                if ((byte)cast.Skill.motion == id) { _current = cast; break; }
            SkillTime = _current == null ? 0f : Mathf.Min(_current.End, time);
            Pose();
        }

        private void Pose()
        {
            float lift = 0f, stretch = 1f, ring = 1f, turn = 0f, charge = 0f;
            if (_current != null)
            {
                float t = SkillTime;
                float wind = Mathf.SmoothStep(0f, 1f, t / _current.First);
                float release = Mathf.Max(0f, t - _current.First);
                float recoil = Mathf.SmoothStep(0f, 1f, release / .16f);
                float settle = Mathf.SmoothStep(0f, 1f, (t - _current.Last - Cast.Recoil) / (_current.End - _current.Last - Cast.Recoil));
                float hold = 1f - settle;
                float prep = wind * (1f - recoil);
                float wave = Mathf.Min(Mathf.Floor(release / _current.Interval), Mathf.Round((_current.Last - _current.First) / _current.Interval));
                float beat = Mathf.Sin(Mathf.PI * Mathf.Clamp01((release - wave * _current.Interval) / Cast.Recoil));
                switch (_current.Skill.motion)
                {
                    case BossMotion.PlasterRoll:
                        lift = -.38f * prep + .28f * recoil * hold;
                        stretch = 1f - .16f * prep + .14f * beat;
                        ring = 1f - .2f * prep + .18f * beat;
                        charge = t < _current.First ? wind : 0f;
                        break;
                    case BossMotion.Moonfall:
                    case BossMotion.MultiMoonfall:
                        bool multi = _current.Skill.motion == BossMotion.MultiMoonfall;
                        lift = (multi ? .56f : .4f) * wind * hold - .48f * beat;
                        stretch = 1f + .09f * wind * hold - .2f * beat;
                        ring = 1f - .24f * wind * hold + .32f * beat;
                        if (multi) turn = 360f * Mathf.SmoothStep(0f, 1f, t / _current.End);
                        break;
                    case BossMotion.StarRing:
                        stretch = 1f + .2f * prep - .16f * beat;
                        ring = 1f - .32f * prep + .5f * recoil * hold;
                        lift = .18f * prep - .15f * beat;
                        break;
                    case BossMotion.TwinOrbit:
                        turn = 1080f * Mathf.SmoothStep(0f, 1f, t / _current.End);
                        ring = 1f + .24f * wind * hold + .14f * beat;
                        lift = .3f * wind * hold - .12f * beat;
                        stretch = 1f - .1f * beat;
                        break;
                }
            }
            _boss.sleeper.localPosition = _rest + Vector3.up * lift;
            float width = _current?.Skill.motion == BossMotion.StarRing ? stretch : 1f / Mathf.Sqrt(stretch);
            _boss.sleeper.localScale = Vector3.Scale(_scale, new Vector3(width, stretch, width));
            _boss.orbit.localScale = _ringScale * ring;
            _boss.orbit.localRotation = _ringRotation * Quaternion.Euler(0f, Clock * 20f + turn, 0f);
            PresentCharge(charge);
        }

        private void PresentCharge(float amount)
        {
            if (amount <= 0f)
            {
                if (_charge != null && _charge.gameObject.activeSelf) _charge.gameObject.SetActive(false);
                return;
            }
            if (_charge == null)
            {
                if (_boss.skillSet.plaster == null || _boss.skillSet.chargeMesh == null) return;
                var ball = new GameObject("Plaster windup", typeof(MeshFilter), typeof(MeshRenderer));
                ball.GetComponent<MeshFilter>().sharedMesh = _boss.skillSet.chargeMesh;
                ball.GetComponent<MeshRenderer>().sharedMaterial = _boss.skillSet.plaster;
                _charge = ball.transform;
                _charge.SetParent(_boss.sleeper, false);
            }
            _charge.gameObject.SetActive(true);
            _charge.position = _boss.sleeper.position + Vector3.up * (1.4f * (1f - Mathf.SmoothStep(0f, 1f, (amount - .8f) * 5f)));
            _charge.localScale = Vector3.one * (amount * 1.6f);
        }

        private void StopCast()
        {
            if (_current != null && _decision != null && _director != null)
            {
                if (_director.playableGraph.IsValid()) _director.Stop();
                _director.ClearGenericBinding(_current.Track);
            }
            _current = null;
            SkillTime = 0f;
        }

        internal void Release()
        {
            StopCast();
            if (_director != null)
            {
                _director.playableAsset = _original;
                _director.extrapolationMode = _wrap;
            }
            if (_boss.sleeper != null)
            {
                _boss.sleeper.localPosition = _rest;
                _boss.sleeper.localScale = _scale;
            }
            if (_boss.orbit != null)
            {
                _boss.orbit.localRotation = _ringRotation;
                _boss.orbit.localScale = _ringScale;
            }
            if (_charge != null)
            {
                _charge.gameObject.SetActive(false);
                Object.Destroy(_charge.gameObject);
            }
        }
    }
}
