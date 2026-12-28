using BehaviorTree;
using Script.Charactor;
using UnityEngine;

namespace Script.Dreamer
{
    public class DreamerAIMoveToShotPosition:Node
    {
        private Transform _transform;
        private float moveTime = 3;
        private float timeCounter = 0;
        
        public DreamerAIMoveToShotPosition(Transform transform)
        {
            _transform = transform;
        }
        
        public override NodeState Evaluate()
        {
            timeCounter += Time.deltaTime;
            _transform.position = Vector3.Lerp(_transform.position, GameObject.Find("DreamerShotPosition").transform.position, moveTime);
            if (moveTime < timeCounter)
            {
                timeCounter = 0;
                state = NodeState.SUCCESS;
                return state;
            }
            //Debug.Log("sanCurrent = " + (float)GetData("sanCurrent"));
            state = NodeState.RUNNING;
            return state;
        }
    }
}