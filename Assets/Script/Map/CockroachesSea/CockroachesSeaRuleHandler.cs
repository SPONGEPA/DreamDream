using System.Collections.Generic;
using DreamNet;
using Script.Charactor;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Script.Map
{
    public class CockroachesSeaRuleHandler : MapRuleHandler
    {
        public float createRate = 2f;
        public float winSustainTime = 10f;
        public int maxNum = 15;
        public int totalSpawnLimit = 20;

        private readonly List<Vector3> _spawnPositions = new List<Vector3>();
        private readonly List<Cockroach> _live = new List<Cockroach>();
        private float _passedTime;
        private bool _started, _timed, _replica, _reachedLimit;
        private int _nextId;
        private GameObject _prefab;

        public int CurrentNum { get; private set; }
        public float SafeTime { get; private set; }
        public int SpawnedTotal { get; private set; }
        public float Remaining { get; private set; }
        public IReadOnlyList<Cockroach> Live => _live;
        public string Progress => (_timed ? $"{Mathf.CeilToInt(Remaining)} 秒   " : "") +
            $"蟑螂 {CurrentNum}/{maxNum}   刷新 {SpawnedTotal}/{totalSpawnLimit}   清场 {SafeTime:F1}/{winSustainTime:F0} 秒";

        public static void ChangeCount(int delta)
        {
            if (!(DreamDreamGame.Active?.Rules is CockroachesSeaRuleHandler map) || map._replica) return;
            map.RefreshCount();
        }

        internal void Register(Cockroach bug)
        {
            if (!_started || _replica || _live.Contains(bug)) return;
            bug.Bind(this, ++_nextId);
            _live.Add(bug);
            RefreshCount();
        }

        internal void Unregister(Cockroach bug)
        {
            if (_live.Remove(bug)) RefreshCount();
        }

        private void RefreshCount()
        {
            CurrentNum = _live.Count;
            if (CurrentNum > 0) SafeTime = 0;
            if (CurrentNum >= maxNum) _reachedLimit = true;
            SyncMissionCount(CurrentNum);
        }

        public override void OnMapBegin()
        {
            _timed = DreamDreamGame.Active?.Online != null || DreamDreamGame.Active?.Solo != null;
            _replica = DreamDreamGame.Active?.IsReplica == true;
            _started = true;
            _reachedLimit = false;
            _passedTime = SafeTime = 0;
            Remaining = SceneRules.SwarmSeconds;
            SpawnedTotal = _nextId = 0;
            _live.Clear();
            _spawnPositions.Clear();
            _prefab = Resources.Load<GameObject>("Prefab/Map/Cockroach");
            foreach (var bug in Object.FindObjectsOfType<Cockroach>())
            {
                if (_replica) bug.gameObject.SetActive(false);
                else Register(bug);
            }
            RefreshCount();
            var positions = GameObject.Find("CockroachesPosition");
            if (positions != null)
                foreach (Transform point in positions.transform) _spawnPositions.Add(point.position);
            if (_spawnPositions.Count == 0)
                Debug.LogWarning("[CockroachesSea] 未找到刷新点，改用场地中心区域。");
        }

        public override void OnMapUpdate()
        {
            if (_replica || !_started) return;
            if (_timed) Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
            if (!_reachedLimit && SpawnedTotal < totalSpawnLimit)
            {
                _passedTime += Time.deltaTime;
                if (_passedTime >= createRate)
                {
                    _passedTime = 0;
                    SpawnCockroach();
                }
            }
            if (CurrentNum == 0) SafeTime += Time.deltaTime;
        }

        public override void OnBulletSpawned(IBullet bullet) { }
        public override void OnBulletUpdate(IBullet bullet) { }

        public override int CheckMission()
        {
            if (!_started || _replica) return 0;
            if (_reachedLimit) return 2;
            if (CurrentNum == 0 && SafeTime >= winSustainTime) return 1;
            return _timed && Remaining <= 0 ? 2 : 0;
        }

        internal bool UseAbility(ICharacter player)
        {
            if (_replica || player == null || player.IsDead || _reachedLimit) return false;
            int team = player.GetRace();
            float nearest = 4.5f * 4.5f;
            Cockroach target = null;
            bool used = false;
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Cockroach bug = _live[i];
                if (bug == null) continue;
                Vector3 delta = bug.transform.position - player.transform.position;
                delta.y = 0;
                if (delta.sqrMagnitude > nearest) continue;
                if (team == 1) used |= bug.Affect(team);
                else
                {
                    target = bug;
                    nearest = delta.sqrMagnitude;
                }
            }
            return used || (target != null && target.Affect(team));
        }

        internal void ApplyReplica(float remaining, int count, int spawned, float safe)
        {
            if (!_replica) return;
            Remaining = remaining;
            CurrentNum = count;
            SpawnedTotal = spawned;
            SafeTime = safe;
            SyncMissionCount(count);
        }

        public override void SetDifficulty(MapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MapDifficulty.Hard: createRate = 1f; break;
                case MapDifficulty.Mid: createRate = 2f; break;
                case MapDifficulty.Easy: createRate = 3f; break;
            }
        }

        private void SpawnCockroach()
        {
            Vector3 pos = _spawnPositions.Count > 0
                ? _spawnPositions[Random.Range(0, _spawnPositions.Count)]
                : new Vector3(Random.Range(-8f, 8f), 0, Random.Range(-8f, 8f));
            if (_prefab != null) Object.Instantiate(_prefab, pos, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
            else CockroachFactory.Spawn(pos);
            SpawnedTotal++;
            var game = DreamDreamGame.Active;
            if (game != null) game.SetCurrentSan(game.GetCurrentSan() - 5f);
        }
    }
}
