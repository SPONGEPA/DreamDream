using System;
using System.Collections.Generic;
using BehaviorTree;
using Script.Charactor;
using UnityEngine;
using UnityEngine.Playables;

namespace Script.Dreamer
{
    public class DreamerAICheckSan:Node
    {
        private Transform _transform;
        public float _sanMax = 100;
        public float _sanDecreaseSpeed = 2;
        [SerializeField]
        //private float sanCurrent = 100;
        private Collider[] onRangeCharators;
        private int _charactorLayerMask = 1 << 6;
        private Material _underAttactEffect;
        private PlayableDirector _playableDirector;
        private PlayableDirector _playableDirectorStopAttack;
        private bool isPlay = false;
        
        public DreamerAICheckSan(Transform transform, float sanMax, float sanDecreaseSpeed, Material underAttactEffect,
            PlayableDirector playableDirector, PlayableDirector playableDirectorStopAttack)
        {
            _sanMax = sanMax;
            _sanDecreaseSpeed = sanDecreaseSpeed;
            _underAttactEffect = underAttactEffect;
            //sanCurrent = sanMax;
            _transform = transform;
            //parent.parent.SetData("sanCurrent", sanMax);
            _playableDirector = playableDirector;
            _playableDirectorStopAttack = playableDirectorStopAttack;
        }
        
        public override NodeState Evaluate()
        {
            if ((float)(GetData("sanCurrent")) <= 0)
            {
                if (!_playableDirector.playOnAwake && !isPlay)
                {
                    isPlay = true;
                    _playableDirector.Play();
                }

                //if ((float)GetData("skillTimeCounter") >= 6)
                //{
                //    _playableDirector.Stop();
                //    _playableDirector.initialTime = 0;
                //}
                //else if ((float)GetData("skillTimeCounter") > 3)
                //{
                //    _playableDirector.initialTime = 1;
                //    _playableDirector.Play();
                //}
                else if ((float)GetData("skillTimeCounter") > 1 && (float)GetData("skillTimeCounter") <= 3)
                {
                    _playableDirector.Stop();
                }
                
                DreamerScreenEffect.SetPower(_underAttactEffect, 0f);
                parent.parent.SetData("skillTimeCounter", Convert.ToSingle(GetData("skillTimeCounter")) + Time.deltaTime);
                if ((float)GetData("skillTimeCounter")>(float)GetData("skillTime"))
                {
                    parent.parent.SetData("sanCurrent", _sanMax);
                    DreamDreamGame.Instance.SetSan_UI((float)(GetData("sanCurrent")));
                    parent.parent.SetData("skillTimeCounter", 0);
                    isPlay = false;
                    _playableDirectorStopAttack.Play();
                    state = NodeState.FAILURE;
                    return state;
                }
                //Debug.Log(GetData("skillTimeCounter"));
                state = NodeState.SUCCESS;
                return state;
            }
            
            onRangeCharators = Physics.OverlapSphere(_transform.position, 5, _charactorLayerMask);
            
            if (onRangeCharators.Length == 0)
            {
                ClearData("onRangeCharators0");
                ClearData("onRangeCharators1");
            }
            else
            {
                for (int i = 0; i < onRangeCharators.Length; i++)
                {
                    parent.parent.SetData("onRangeCharators"+i, onRangeCharators[i].transform);
                }
            
                SetSan();
            }
            DreamerScreenEffect.SetPower(_underAttactEffect, 2f * (float)GetData("sanCurrent") / Mathf.Max(1f, _sanMax));
            //Debug.Log(_underAttactEffect + " : "+(float)GetData("sanCurrent") / _sanMax);
            state = NodeState.FAILURE;
            return state;
        }
        
        private void SetSan()
        {
            if (onRangeCharators.Length >= 1)
            {
                //SanCurrent++;
                parent.parent.SetData("sanCurrent",Mathf.Lerp((float)(GetData("sanCurrent")), (float)(GetData("sanCurrent")) - _sanDecreaseSpeed, (float)Time.deltaTime));
                DreamDreamGame.Instance.SetSan_UI((float)(GetData("sanCurrent")));
            }
        }
    }
}