using BehaviorTree;
using Script.Charactor;
using UnityEngine;

namespace Script.Dreamer
{
    public class DreamerAIIdle:Node
    {
        private Transform _transform;
        
        public DreamerAIIdle(Transform transform)
        {
            _transform = transform;
        }
        
        public override NodeState Evaluate()
        {
            //Debug.Log("sanCurrent = " + (float)GetData("sanCurrent"));
            state = NodeState.RUNNING;
            return state;
        }
    }
}