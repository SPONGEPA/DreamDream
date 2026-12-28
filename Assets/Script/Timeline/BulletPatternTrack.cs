using System;
using System.ComponentModel;
using System.Linq;
using Script.Charactor.Pattern;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Script.Timeline
{
    [DisplayName("弹幕模板轨道")]
    [TrackColor(0.31f, 0.67f, 0.85f)]
    [TrackClipType(typeof(BulletPatternClip))]
    [TrackBindingType(typeof(Transform))]
    public sealed class BulletPatternTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            var playable = ScriptPlayable<BulletPatternMixer>.Create(graph, inputCount);
            playable.GetBehaviour().Bind(this, graph.GetResolver() as PlayableDirector);
            return playable;
        }
    }

    internal sealed class BulletPatternMixer : PlayableBehaviour
    {
        private const int MaxSteps = 1024;
        private readonly BulletPatternOrigin _origin = new BulletPatternOrigin();
        private PlayableDirector _director;
        private BulletPatternTrack _track;
        private TimelineClip[] _clips;
        private int[] _frameWaves;
        private double _previous;
        private bool _includeStart, _overflow;

        public override void OnPlayableDestroy(Playable playable) => _origin.Release();

        internal void Bind(BulletPatternTrack track, PlayableDirector director)
        {
            _director = director;
            _track = track;
            _clips = track.GetClips().OrderBy(clip => clip.start).ToArray();
            _frameWaves = new int[_clips.Length];
            _previous = director != null ? director.time : 0d;
            _includeStart = _previous == 0d;
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (!Application.isPlaying || _director == null || _track == null) return;
            var graph = playable.GetGraph();
            double now = graph.GetRootPlayable(0).GetTime();
            double previous = _previous;
            _previous = now;
            var game = DreamDreamGame.Active;
            var source = playerData as Transform;
            if (source == null) source = _director.GetGenericBinding(_track) as Transform;
            if (game == null || !game.Initialized || game.IsReplica || game.Patterns == null || source == null) return;
            _origin.BeginFrame(_director, source);
            bool startingAtZero = _includeStart && previous == 0d && now == 0d;
            if ((game.Online != null && !game.Online.Playing) || !source.gameObject.activeInHierarchy ||
                _track.mutedInHierarchy || Time.timeScale <= 0f || _director.state != PlayState.Playing ||
                info.deltaTime <= 0f || info.effectiveSpeed <= 0f || info.evaluationType != FrameData.EvaluationType.Playback ||
                (info.seekOccurred && !info.timeLooped && !startingAtZero))
            {
                if (now != previous)
                {
                    _includeStart = now == 0d;
                    Array.Clear(_frameWaves, 0, _frameWaves.Length);
                }
                return;
            }

            double duration = _director.duration;
            int loops = 0;
            if (_director.extrapolationMode == DirectorWrapMode.Loop && duration > 0d && !double.IsInfinity(duration) && !startingAtZero)
            {
                double elapsed = (double)info.deltaTime * info.effectiveSpeed;
                double turns = Math.Round((previous + elapsed - now) / duration);
                if (turns > MaxSteps) WarnOverflow();
                loops = Math.Max(now < previous || info.timeLooped ? 1 : 0, (int)Math.Min(MaxSteps, turns));
            }
            if (loops == 0 && now <= previous && !_includeStart) return;
            double step = now - previous + loops * duration;
            int remaining = MaxSteps;
            for (int turn = 0; turn <= loops; turn++)
            {
                if (turn > 0)
                {
                    Array.Clear(_frameWaves, 0, _frameWaves.Length);
                    _includeStart = true;
                }
                Fire(game.Patterns, graph, turn == 0 ? previous : 0d, turn == loops ? now : duration,
                    previous - turn * duration, step, ref remaining);
                _includeStart = false;
            }
        }

        private void Fire(PatternRuntime runtime, PlayableGraph graph, double from, double to, double frameStart,
            double step, ref int remaining)
        {
            for (int i = 0; i < _clips.Length; i++)
            {
                var clip = _clips[i];
                var data = (clip.asset as BulletPatternClip)?.pattern;
                if (data == null || clip.start > to || clip.end <= from) continue;
                double first = clip.start + Math.Max(0d, data.delay);
                if (!(first <= to && first < clip.end)) continue;
                int waves = Math.Max(1, data.waveCount);
                double rate = data.fireRate;
                if (rate <= 0d)
                {
                    if (!data.loop && _frameWaves[i] >= waves) continue;
                    if (remaining-- <= 0) { WarnOverflow(); return; }
                    var pose = _origin.At(Math.Min(to, clip.end), 1f);
                    runtime.Emit(data, pose.position, pose.rotation, _frameWaves[i]++ % waves, 0, graph);
                    continue;
                }
                if (double.IsNaN(rate) || double.IsInfinity(rate)) continue;
                double index = Math.Max(0d, Math.Floor((from - first) * rate));
                if (!data.loop && index >= waves) continue;
                if (index > int.MaxValue) { WarnOverflow(); continue; }
                for (long k = (long)index; data.loop || k < waves; k++)
                {
                    double at = first + k / rate;
                    if (at > to || at >= clip.end) break;
                    if (at < from || (at == from && !_includeStart)) continue;
                    if (remaining-- <= 0) { WarnOverflow(); return; }
                    float fraction = step > 0d ? (float)((at - frameStart) / step) : 1f;
                    var pose = _origin.At(at, fraction);
                    runtime.Emit(data, pose.position, pose.rotation, (int)(k % waves), 0, graph);
                }
            }
        }

        private void WarnOverflow()
        {
            if (_overflow) return;
            _overflow = true;
            Debug.LogWarning($"[Bullet Pattern] 轨道 {_track.name} 单帧超过 {MaxSteps} 波或循环，请检查模板频率与片段时长。", _director);
        }
    }
}
