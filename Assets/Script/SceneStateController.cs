using System;
using System.Collections;
using System.Collections.Generic;
using Script.IManager;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Script
{
    public class SceneStateController
    {
        private ISceneState m_State;
        private bool m_bRunBegin = false;
        private AsyncOperation _asyncOperation = null;
        private Scene? _scene = null;
        public SceneStateController(){}
        
        //设置状态
        public void SetState(ISceneState State, string LoadSceneName)
        {
            m_bRunBegin = false;
            
            //载入场景
            LoadScene(LoadSceneName);
            
            //通知前一个State结束
            if (m_State != null)
            {
                m_State.StateEnd();
            }

            m_State = State;
        }

        private void LoadScene(string LoadSceneName)
        {
            if (LoadSceneName == null || LoadSceneName.Length == 0)
            {
                return;
            }
            _asyncOperation = SceneManager.LoadSceneAsync(LoadSceneName); 
            //SceneManager.LoadScene(LoadSceneName);
            //_scene = SceneManager.GetSceneByName(LoadSceneName);

        }

        public void StateUpdate()
        {
            //是否还在加载
            if (_asyncOperation != null)
            {
                if (!_asyncOperation.isDone)
                {
                    return;
                }
            }

            //通知新的State开始
            if (m_State != null && m_bRunBegin == false)
            {
                m_State.StateBegin();
                m_bRunBegin = true;
            }

            if (m_State != null)
            {
                m_State.StateUpdate();
            }
        }
    }
}