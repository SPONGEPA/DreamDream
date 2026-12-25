using System;
using System.Collections.Generic;
using Script.Charactor;
using Script.PageState;
using UnityEngine;

namespace Script
{
    public class test : MonoBehaviour
    {
        //private string mapName = "CockroachesSea";
        //private string mapName = "Climbing";
        private static Dictionary<string, string> gameInfo = new Dictionary<string, string>();
        private static SceneStateController sceneStateController = new SceneStateController();
        private BattleState m_BattleState = new BattleState(sceneStateController , gameInfo);
        private void Awake()
        {
            gameInfo.Add("mapname", "BlackAndWhite");
            gameInfo.Add("charactername", "Light");
            gameInfo.Add("weaponname", "ShotGun6");
            gameInfo.Add("bulletname", "NormalBullet");
            //DreamDreamGame.Instance.Initinal(mapName, characterInfo);
            m_BattleState = new BattleState(sceneStateController , gameInfo);
            DreamDreamGame.Instance.Initinal(gameInfo, m_BattleState);
            DreamDreamGame.Instance.Begin();
        }

        private void Update()
        {
            DreamDreamGame.Instance.Update();
        }

        public void GameOver(ICharacter winner)
        {
            //DreamDreamGame.Instance.Initinal();
        }
    }
}