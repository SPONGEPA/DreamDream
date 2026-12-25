using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Script.Timeline
{
    internal sealed class BulletPatternOrigin
    {
        private Transform _source;
        private AnimationTrack _animation;
        private TimelineClip[] _clips;
        private Transform[] _path, _sample;
        private Pose _from, _to;

        internal void BeginFrame(PlayableDirector director, Transform source)
        {
            _from = _to;
            _to = new Pose(source.position, source.rotation);
            if (_source == source) return;
            Release();
            _source = source;
            _from = _to;
            if (!(director.playableAsset is TimelineAsset timeline)) return;
            foreach (var output in timeline.GetOutputTracks())
            {
                if (!(output is AnimationTrack track) || track.mutedInHierarchy) continue;
                var binding = director.GetGenericBinding(track);
                Transform root = binding is GameObject go ? go.transform : (binding as Animator)?.transform;
                if (root == null || !source.IsChildOf(root)) continue;
                _animation = track;
                _clips = track.GetClips().ToArray();
                var path = new List<Transform>();
                for (Transform t = source; t != root; t = t.parent) path.Add(t);
                path.Add(root);
                path.Reverse();
                _path = path.ToArray();
                break;
            }
        }

        internal Pose At(double time, float frameFraction)
        {
            if (_animation == null || _animation.mutedInHierarchy) return Blend(_from, _to, frameFraction);
            if (_clips.Length == 0 && _animation.infiniteClip != null)
                return Sample(_animation.infiniteClip, time);
            Pose result = _to;
            float total = 0f;
            foreach (var clip in _clips)
            {
                if (time < clip.extrapolatedStart || time >= clip.extrapolatedStart + clip.extrapolatedDuration ||
                    !(clip.asset is AnimationPlayableAsset motion) || motion.clip == null) continue;
                float weight = time < clip.start ? clip.EvaluateMixIn(clip.start) :
                    time >= clip.end ? clip.EvaluateMixOut(clip.end) : clip.EvaluateMixIn(time) * clip.EvaluateMixOut(time);
                if (weight <= 0f) continue;
                double local = clip.ToLocalTime(time);
                if (motion.clip.length > 0f && (motion.loop == AnimationPlayableAsset.LoopMode.On ||
                    (motion.loop == AnimationPlayableAsset.LoopMode.UseSourceAsset && motion.clip.isLooping)))
                    local %= motion.clip.length;
                total += weight;
                result = Blend(result, Sample(motion.clip, local), weight / total);
            }
            return total < 1f ? Blend(_to, result, total) : result;
        }

        private static Pose Blend(Pose a, Pose b, float weight) => new Pose(
            Vector3.Lerp(a.position, b.position, weight), Quaternion.Slerp(a.rotation, b.rotation, weight));

        private Pose Sample(AnimationClip clip, double time)
        {
            if (clip.humanMotion) return _to;
            if (_sample == null)
            {
                _sample = new Transform[_path.Length];
                for (int i = 0; i < _path.Length; i++)
                {
                    var node = new GameObject(_path[i].name) { hideFlags = HideFlags.HideAndDontSave };
                    _sample[i] = node.transform;
                    if (i > 0) _sample[i].SetParent(_sample[i - 1], false);
                }
            }
            for (int i = 0; i < _path.Length; i++)
            {
                _sample[i].SetLocalPositionAndRotation(_path[i].localPosition, _path[i].localRotation);
                _sample[i].localScale = _path[i].localScale;
            }
            clip.SampleAnimation(_sample[0].gameObject, Mathf.Clamp((float)time, 0f, clip.length));
            Transform end = _sample[_sample.Length - 1];
            Transform parent = _path[0].parent;
            return parent != null ? new Pose(parent.TransformPoint(end.position), parent.rotation * end.rotation) :
                new Pose(end.position, end.rotation);
        }

        internal void Release()
        {
            if (_sample != null && _sample[0] != null) Object.Destroy(_sample[0].gameObject);
            _sample = null;
            _path = null;
            _source = null;
            _animation = null;
            _clips = null;
        }
    }
}
