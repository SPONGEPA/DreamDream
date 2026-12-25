using System;
using System.Collections.Generic;
using Script.Charactor;
using Script.Dreamer;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 地图基类（薄壳）。持有配置 + Handler，自身只做路由。
    /// 规则逻辑全部在 <see cref="MapRuleHandler"/> 子类实现。
    ///
    /// 接入数据驱动后，一般直接用 <see cref="DataMap"/> 实例即可，
    /// 无需再为每张地图写一个 IMap 子类。
    /// </summary>
    public class IMap
    {
        protected MapConfig     _config;
        protected MapRuleHandler _handler;
        public MapRuleHandler Rules => _handler;
        protected DreamerAI     m_Dreamer;

        protected Vector3[]     initCharacterPosition = new Vector3[0];
        protected Vector3       initDreamerPosition;

        // 子弹外观（保留旧接口兼容）
        protected BulletGameObject map_Bullet_GameObject;

        // ── 任务追踪器（按 race 索引）──────────────────────────────────────
        private Dictionary<int, MissionTracker> _missionTrackers = new Dictionary<int, MissionTracker>();

        public IMap() { }

        public IMap(MapConfig config, MapRuleHandler handler)
        {
            _config  = config;
            _handler = handler;
            if (_handler != null)
            {
                _handler.Config = config;
                _handler.Owner = this;
                // 必须在 OnMapInit 之前：handler 的初始化逻辑要读到已经被表覆盖过的值。
                _handler.ApplyConfigParams();
            }

            if (config != null)
            {
                foreach (MissionConfig mc in config.missions)
                {
                    if (!_missionTrackers.ContainsKey(mc.race))
                        _missionTrackers[mc.race] = new MissionTracker(mc);
                }
            }
        }

        // ── 旧委托事件（保留，避免其他地方编译报错）───────────────────────
        public delegate void FireAction();
        public static event FireAction FireEvents;
        public static void Fire() { FireEvents?.Invoke(); }

        // ── Dreamer ───────────────────────────────────────────────────────
        public void SetDreamer(DreamerAI dreamer) { m_Dreamer = dreamer; }
        public DreamerAI GetDreamer() { return m_Dreamer; }

        // ── 配置读取 ──────────────────────────────────────────────────────
        public string GetMapIntroduce()
        {
            if (_handler is Climbing.ClimbingRuleHandler climb && climb.Racing) return "依次登上星台，金环标记你的下一站。";
            if (_handler is BlackAndWhite.BlackAndWhiteRuleHandler) return "双方均能覆盖，争夺同一格时保留原色。";
            if (_handler is CockroachesSeaRuleHandler) return "弹幕命中蟑螂：天使消灭，恶魔分裂。";
            if (_handler is Domino.DominoRuleHandler) return "做梦人铺牌，保护或打断通往终点的连锁。";
            return _config?.description ?? "";
        }
        public string GetMapName()       => _config?.displayName ?? "";
        public MapConfig GetConfig()     => _config;

        // ── 任务进度 ──────────────────────────────────────────────────────
        public string GetTaskProgress()
        {
            if (_handler is BlackAndWhite.BlackAndWhiteRuleHandler tiles) return tiles.Progress;
            if (_handler is CockroachesSeaRuleHandler swarm) return swarm.Progress;
            if (_handler is Climbing.ClimbingRuleHandler climb && climb.Racing) return climb.Progress;
            if (_handler is Domino.DominoRuleHandler domino && (DreamDreamGame.Active?.Online != null || DreamDreamGame.Active?.Solo != null))
                return $"终点牌：{(domino.FinalPiece == null || domino.FinalPiece.State == Domino.DominoState.Standing ? "直立" : "倒下")}    黄金骨牌 {domino.GoldenAlive}/{domino.goldenMax}";
            if (_missionTrackers.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var kv in _missionTrackers)
                sb.AppendLine(kv.Value.GetProgressText());
            return sb.ToString().TrimEnd();
        }

        public virtual string SetTaskProgress(string _) => GetTaskProgress();

        public MissionTracker GetMissionTracker(int race)
        {
            _missionTrackers.TryGetValue(race, out MissionTracker t);
            return t;
        }

        public string GetMission(ICharacter character)
        {
            int race = character.GetRace();
            var online = DreamDreamGame.Active?.Online;
            if (online != null) return DreamNet.SceneRules.Mission(online.Map, (DreamNet.Side)race);
            if (DreamDreamGame.Active?.Solo != null)
            {
                if (_handler is Climbing.ClimbingRuleHandler) return "依次通过全部星台，先到终点或超时领先即胜。";
                if (_handler is Domino.DominoRuleHandler) return DreamNet.SceneRules.Mission(DreamNet.Arena.Domino, (DreamNet.Side)race);
                if (_handler is CockroachesSeaRuleHandler) return DreamNet.SceneRules.Mission(DreamNet.Arena.Swarm, (DreamNet.Side)race);
            }
            if (_handler is BlackAndWhite.BlackAndWhiteRuleHandler)
                return DreamNet.SceneRules.Mission(DreamNet.Arena.Tiles, (DreamNet.Side)race);
            if (_handler is CockroachesSeaRuleHandler)
                return race == 1 ? "消灭蟑螂，连续清场 10 秒。" : "使场上蟑螂达到 15 只。";
            if (_config == null) return "";
            foreach (MissionConfig mc in _config.missions)
                if (mc.race == race || mc.race == 0) return mc.description;
            return "";
        }

        // ── 位置 ──────────────────────────────────────────────────────────
        public Vector3[] GetInitCharacterPosition() => initCharacterPosition;
        public Vector3   GetInitDreamerPosition()    => initDreamerPosition;
        public GameObject GetMapGameObject()         => null;

        // ── 旧子弹初始化接口（兼容 NormalWeapon 等旧路径） ──────────────
        public BulletGameObject BulletInit(IBullet bullet)
        {
            if (map_Bullet_GameObject == null)
                map_Bullet_GameObject = DreamDreamGame.Instance.GetBulletGameObject(bullet);
            return map_Bullet_GameObject;
        }

        // ── 生命周期（路由到 Handler）────────────────────────────────────
        public virtual void MapInit()
        {
            _handler?.OnMapInit();
        }

        public virtual void MapBegin()
        {
            CreateDreamer();
            if (m_Dreamer != null && DreamDreamGame.Active?.IsReplica == true)
                m_Dreamer.enabled = false;
            FindPlayersPosition();
            _handler?.OnMapBegin();
        }

        public virtual void MapUpdata()
        {
            _handler?.OnMapUpdate();

            // 每帧刷新任务追踪器（Survive / Sustain 类型）
            foreach (var kv in _missionTrackers)
            {
                kv.Value.TickSustain(Time.deltaTime);
                kv.Value.TickSurvive(Time.deltaTime);
            }

            MissionCheck();
        }

        /// <summary>
        /// 子弹生成钩子。由 BulletSystem 在创建子弹后调用。
        /// 地图可在此修改子弹初速、方向、属性等。
        /// </summary>
        public virtual void OnBulletSpawned(IBullet bullet)
        {
            _handler?.OnBulletSpawned(bullet);
        }

        /// <summary>每帧对活跃子弹施加持续地图效果。</summary>
        public virtual void BulletUpdata(IBullet bullet)
        {
            _handler?.OnBulletUpdate(bullet);
        }

        public virtual void MissionCheck()
        {
            if (_handler == null) return;
            int result = _handler.CheckMission();
            if (result != 0 && DreamDreamGame.Instance.Initialized)
                DreamDreamGame.Instance.GameOver(result);
        }

        // ── 难度 ─────────────────────────────────────────────────────────
        public virtual void hard() { _handler?.SetDifficulty(MapDifficulty.Hard); }
        public virtual void mid()  { _handler?.SetDifficulty(MapDifficulty.Mid);  }
        public virtual void easy() { _handler?.SetDifficulty(MapDifficulty.Easy); }

        // ── 内部辅助 ──────────────────────────────────────────────────────
        protected virtual void CreateDreamer()
        {
            GameObject go = GameObject.Find("dreamerposition");
            if (go != null) initDreamerPosition = go.transform.position;

            if (_config != null && !string.IsNullOrEmpty(_config.dreamerPrefabPath))
            {
                DreamerAI prefab = Resources.Load<DreamerAI>(_config.dreamerPrefabPath);
                if (prefab != null)
                    m_Dreamer = GameObject.Instantiate(prefab, initDreamerPosition, Quaternion.identity);
                else
                    Debug.LogWarning($"[IMap] 找不到 Dreamer 预制体：{_config.dreamerPrefabPath}");
            }
            else if (m_Dreamer != null)
            {
                m_Dreamer = GameObject.Instantiate(m_Dreamer, initDreamerPosition, Quaternion.identity);
            }
        }

        protected virtual void FindPlayersPosition()
        {
            var positions = new System.Collections.Generic.List<Vector3>();
            int i = 1;
            while (true)
            {
                GameObject p = GameObject.Find($"player{i}position");
                if (p == null) break;
                positions.Add(p.transform.position);
                i++;
            }
            initCharacterPosition = positions.ToArray();
        }
    }
}
