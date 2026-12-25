using UnityEngine;
using UnityEngine.Playables;

namespace Script.Timeline
{
    public class ShaderControlAsset : PlayableAsset
    {
        public float FloatVal = 0;
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<ShaderPlayable>.Create(graph);

            ShaderPlayable runtimePlayable = playable.GetBehaviour();
            runtimePlayable.FloatVal = FloatVal;

            return playable;
        }
    }
}