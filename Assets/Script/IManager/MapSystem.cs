using System;
using System.Collections.Generic;
using Script.Charactor;
using Script.Dreamer;
using Script.Map;
using UnityEngine;

namespace Script.IManager
{
    public class MapSystem : IGameSystem
    {
        private IMap m_Map;
        private readonly List<IBullet> _active = new List<IBullet>();
        public MapRuleHandler Rules => m_Map?.Rules;

        public MapSystem(DreamDreamGame DDGame, string mapName) : base(DDGame)
        {
            base.Initialize();
            Initialize(mapName);
        }

        public void Initialize(string mapName)
        {
            // ── 从配置表取地图配置 ─────────────────────────────────────────
            MapConfig config = MapConfigDatabase.Get(mapName);
            if (config == null)
            {
                Debug.LogError($"[MapSystem] 找不到地图配置：{mapName}，请检查 MapConfigTable。");
                return;
            }

            // ── 通过反射实例化 RuleHandler ────────────────────────────────
            MapRuleHandler handler = CreateHandler(config.ruleHandlerTypeName);

            m_Map = new IMap(config, handler);
            m_Map.MapInit();
        }

        private static MapRuleHandler CreateHandler(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;

            Type t = MapRuleHandler.ResolveHandlerType(typeName);
            if (t == null)
            {
                Debug.LogError($"[MapSystem] 找不到 RuleHandler 类型：{typeName}");
                return null;
            }

            return (MapRuleHandler)Activator.CreateInstance(t);
        }

        public override void Update()
        {
            base.Update();
            if (m_Map == null) return;

            MapUpdata();

            var game = DreamDreamGame.Active;
            if (game == null || game.ActiveBullets.Count == 0) return;
            _active.Clear();
            foreach (var bullet in game.ActiveBullets.Keys) _active.Add(bullet);
            foreach (var bullet in _active)
                if (bullet != null && bullet.isActiveAndEnabled) BulletUpdata(bullet);
        }

        public void MapInit()  => m_Map?.MapInit();
        public void MapBegin() => m_Map?.MapBegin();
        public void MapUpdata() => m_Map?.MapUpdata();

        public BulletGameObject BulletInit(IBullet bullet) => m_Map?.BulletInit(bullet);

        /// <summary>通知地图：子弹刚生成。</summary>
        public void OnBulletSpawned(IBullet bullet) => m_Map?.OnBulletSpawned(bullet);

        public void BulletUpdata(IBullet bullet) => m_Map?.BulletUpdata(bullet);

        public string GetMission(ICharacter character)  => m_Map?.GetMission(character) ?? "";
        public string GetMapIntroduce()                 => m_Map?.GetMapIntroduce() ?? "";
        public string GetTaskProgress()                 => m_Map?.GetTaskProgress() ?? "";
        public string SetTaskProgress(string v)         => m_Map?.SetTaskProgress(v) ?? "";
        public string GetMapName()                      => m_Map?.GetMapName() ?? "";
        public Vector3[] GetInitCharacterPosition()     => m_Map?.GetInitCharacterPosition() ?? new Vector3[0];
        public Vector3   GetInitDreamerPosition()       => m_Map?.GetInitDreamerPosition() ?? Vector3.zero;
        public DreamerAI GetDreamer()                   => m_Map?.GetDreamer();

        public void hard() => m_Map?.hard();
        public void mid()  => m_Map?.mid();
        public void easy() => m_Map?.easy();

        public override string ToString() => "This is MAPSYSTEM!!";
    }
}
