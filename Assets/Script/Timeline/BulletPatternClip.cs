using System;
using System.ComponentModel;
using Script.Charactor.Pattern;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Script.Timeline
{
    [DisplayName("弹幕模板")]
    public sealed class BulletPatternClip : PlayableAsset, ITimelineClipAsset
    {
        [InspectorName("弹幕模板"), Tooltip("从片段起点计算首发延时。裁短片段会截掉后续波次；勾选循环后持续到片段结束。")]
        public BulletPatternData pattern;

        public ClipCaps clipCaps => ClipCaps.None;

        public override double duration
        {
            get
            {
                if (pattern == null) return 1d;
                double span = pattern.fireRate > 0f ? Math.Max(1, pattern.waveCount) / (double)pattern.fireRate : 1d;
                return Math.Max(0f, pattern.delay) + Math.Max(0.1d, span);
            }
        }

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
