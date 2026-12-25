using UnityEngine;
using BehaviorTree;
using Tree = BehaviorTree.Tree;

namespace Script.Map
{
    public class CockroachAI: Tree
    {
        public float speed = 4f;
        
        public float _waitTime = 2;
        protected override Node SetupTree()
        {
            Node root = new CockroachAIMove(transform, speed, _waitTime);
            return root;
        }
    }
}