using System;
using Script.PageState;
using UnityEngine;

namespace Script
{
    public class GameLoop : MonoBehaviour
    {
        SceneStateController m_SceneStateController = new SceneStateController();

        private void Awake()
        {
            GameObject.DontDestroyOnLoad( this.gameObject );

            UnityEngine.Random.seed = (int)DateTime.Now.Ticks;
        }

        private void Start()
        {
            m_SceneStateController.SetState(
                new StartState(m_SceneStateController),"");
        }

        private void Update()
        {
            InputProcess();
            m_SceneStateController.StateUpdate();
        }

        private void InputProcess()
        {
            if (Input.GetMouseButtonUp(0) && Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                RaycastHit[] hits = Physics.RaycastAll(ray);

                foreach (RaycastHit hit in hits)
                {
                    
                }
            }else if (Input.GetMouseButtonUp(0))
            {
                
            }
        }
    }
}