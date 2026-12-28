using System;
using Script.PageState;
using Unity.VisualScripting;
using UnityEngine;

namespace Script.IManager
{
    public class EventSystem : IGameSystem
    {
        private GameObject winner = null;

        //public event GameOverDelegate onGameOver;
        
        
        public EventSystem(DreamDreamGame DDGame) : base(DDGame)
        {
            DreamDreamGame.Instance.gameOverDelegate += GameOver;
            //onGameOver = GameOver;
        }

        private void GameOver()
        {
            UnityEngine.Debug.Log("这次的结束时间正常触发了油~~");
        }

        public void GameOver(int race)
        {
            switch (race)
            {
                case 0:
                    Debug.Log("你输了");
                    break;
                case 1:Debug.Log("梦天使赢了");
                    break;
                case 2:Debug.Log("梦恶魔赢了");
                    break;
            }

            if (DreamDreamGame.Instance.GetCharacters().Count > 0)
            {
                winner = DreamDreamGame.Instance.GetCharacters()[0].gameObject;
            }
        }
    }
}