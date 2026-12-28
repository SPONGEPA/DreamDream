using Script.Charactor;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Script.Map
{
    public class Cockroach : HPElement
    {
        public float moveSpeed = 3f;
        public int SceneId { get; private set; }
        private bool _consumed;
        private CockroachesSeaRuleHandler _map;

        private void Awake()
        {
            m_HP = 1;
            m_Belong = 0;
        }

        private void OnEnable()
        {
            if (DreamDreamGame.Active?.Rules is CockroachesSeaRuleHandler map) map.Register(this);
        }

        private void OnDisable()
        {
            _map?.Unregister(this);
            _map = null;
        }

        internal void Bind(CockroachesSeaRuleHandler map, int id)
        {
            _map = map;
            SceneId = id;
            _consumed = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out IBullet bullet)) TryHit(bullet);
        }

        internal void TryHit(IBullet bullet)
        {
            if (_consumed || !isActiveAndEnabled || bullet == null || !bullet.isActiveAndEnabled) return;
            var game = DreamDreamGame.Active;
            int team = bullet.GetBelong();
            if ((team != 1 && team != 2) || game == null || !game.TryConsumeMapHit(bullet)) return;
            Affect(team);
        }

        internal bool Affect(int team)
        {
            if (_consumed || !isActiveAndEnabled || DreamDreamGame.Active?.IsReplica == true) return false;
            if (team == 1)
            {
                Kill();
                return true;
            }
            if (team != 2 || _map == null || _map.CurrentNum >= _map.maxNum) return false;
            float angle = Random.Range(0f, 360f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 direction = Quaternion.Euler(0, angle + i * 45, 0) * Vector3.forward;
                if (Physics.Raycast(transform.position + Vector3.up * 0.3f, direction, 1.8f, 1 << 7)) continue;
                Object.Instantiate(gameObject, transform.position + direction * 1.5f,
                    Quaternion.Euler(0, Random.Range(0f, 360f), 0));
                return true;
            }
            return false;
        }

        private void Kill()
        {
            if (_consumed || DreamDreamGame.Active?.IsReplica == true) return;
            _consumed = true;
            var game = DreamDreamGame.Active;
            if (game != null) game.SetCurrentSan(game.GetCurrentSan() - 5f);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        protected override void Destroy() => Kill();
        protected override void Die() { }
    }
}
