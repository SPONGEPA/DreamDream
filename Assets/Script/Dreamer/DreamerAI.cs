using System.Collections.Generic;
using BehaviorTree;
using UnityEngine;
using UnityEngine.Playables;
using Tree = BehaviorTree.Tree;

namespace Script.Dreamer
{
    public class DreamerAI:Tree
    {
        public float skillTime = 5;
        private float skillTimeCounter = 0;
        public float sanMax = 100;
        public float sanDecreaseSpeed = 2;
        public PlayableDirector playableDirector;
        public PlayableDirector playableDirectorStopAttack;
        public Material underAttactEffect;
        private float sanCurrent = 100;
        private DreamDreamGame _game;

        protected override Node SetupTree()
        {
            if (_game != null) _game.gameOverDelegate -= DreamerGameOverReset;
            _game = DreamDreamGame.Active;
            if (_game != null) _game.gameOverDelegate += DreamerGameOverReset;
            Node root = new Selector(new List<Node>
                {
                    new Sequence(new List<Node>
                    {
                        new DreamerAICheckSan(transform, sanMax, sanDecreaseSpeed, underAttactEffect, playableDirector,playableDirectorStopAttack),
                        //new DreamerAIMoveToShotPosition(transform),
                        new DreamerAILineFire(transform, sanMax, playableDirector),
                        new DreamerAIShotFire(transform, sanMax),
                        new DreamerAIRotateShotFire(transform, sanMax),
                    }),
                    new DreamerAIIdle(transform)
                }
            );
            //Node root = new DreamerAIShotFire(transform);
            root.SetData("sanCurrent", sanMax);
            root.SetData("skillTimeCounter", skillTimeCounter);
            root.SetData("skillTime", skillTime);
            root.SetData("playableDirector", playableDirector);
            root.SetData("underAttactEffect", underAttactEffect);
            
            //DreamDreamGame.Instance.SetDreamer(this);
            return root;
        }

        public void SetCurrentSan(float san)
        {
            if (_root == null) return;

            _root.SetData("sanCurrent", san);
            if (DreamDreamGame.Instance.Initialized)
            {
                DreamDreamGame.Instance.SetSan_UI((float)_root.GetData("sanCurrent"));
            }
            //sanCurrent = san;
        }
        
        public float GetCurrentSan()
        {
            if (_root == null) return sanMax;
            return (float)_root.GetData("sanCurrent");
        }
        

        public float GetSan()
        {
            return sanMax;
        }

        private void OnDestroy()
        {
            if (_game != null) _game.gameOverDelegate -= DreamerGameOverReset;
            _game = null;
        }

        private void DreamerGameOverReset()
        {
            if (!this) return;
            _root = null;
            // 立刻停机：Destroy 要到帧末才生效，期间 Update 仍会跑，靠 enabled 兜住。
            enabled = false;
            DreamerScreenEffect.SetPower(underAttactEffect, 1f);
            Destroy(this);
        }
    }

    internal static class DreamerScreenEffect
    {
        private static readonly int Power = Shader.PropertyToID("_Power");

        internal static void SetPower(Material material, float value)
        {
            if (material == null || !material.HasProperty(Power)) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) return;
            if (Original.Count == 0)
            {
                UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Restore;
            }
            if (!Original.ContainsKey(material)) Original.Add(material, material.GetFloat(Power));
#endif
            material.SetFloat(Power, Mathf.Clamp01(value));
        }

#if UNITY_EDITOR
        private static readonly Dictionary<Material, float> Original = new Dictionary<Material, float>();

        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) Restore();
        }

        private static void Restore()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Restore;
            foreach (var entry in Original)
                if (entry.Key != null) entry.Key.SetFloat(Power, entry.Value);
            Original.Clear();
        }
#endif
    }
}