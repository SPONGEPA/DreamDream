using Script.Timeline;
using UnityEditor.Timeline;
using UnityEngine.Timeline;

namespace Script.BulletSystemEditor
{
    [CustomTimelineEditor(typeof(BulletPatternClip))]
    public sealed class BulletPatternClipEditor : ClipEditor
    {
        public override void OnCreate(TimelineClip clip, TrackAsset track, TimelineClip clonedFrom)
        {
            base.OnCreate(clip, track, clonedFrom);
            if (clonedFrom != null || !(clip.asset is BulletPatternClip item)) return;
            clip.displayName = item.pattern == null ? "弹幕模板" : item.pattern.name;
            clip.duration = item.duration;
        }

        public override ClipDrawOptions GetClipOptions(TimelineClip clip)
        {
            var options = base.GetClipOptions(clip);
            var data = ((BulletPatternClip)clip.asset).pattern;
            if (data == null) options.errorText = "请选择弹幕模板，或将模板资产拖到轨道中。";
            else if (data.delay >= clip.duration) options.errorText = "片段在首波出现前结束，请拉长片段。";
            else options.tooltip = $"{data.name} · {data.waveCount} 波{(data.loop ? " · 循环" : "")} · 首发延时 {data.delay:0.###} 秒";
            return options;
        }
    }
}
