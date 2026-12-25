using Script.Charactor.Bullet;
using Script.Charactor.Pattern;
using UnityEngine;

namespace Script.Charactor
{
    public class DataWeapon : IWeapon
    {
        [Tooltip("武器编号（对应 WeaponConfigTable 里的 WeaponConfig.id）。")]
        [SerializeField] private int _weaponId = 0;

        private WeaponConfig _config;
        public BulletPatternData RuntimePattern { get; private set; }

        private void Awake()
        {
            ResolveConfig();
        }

        private void ResolveConfig()
        {
            if (_config == null) SetConfigById(_weaponId);
        }

        public void SetConfigById(int weaponId)
        {
            _weaponId = weaponId;
            SetConfig(WeaponConfigDatabase.Get(weaponId));
        }

        public void SetConfig(WeaponConfig config)
        {
            _config = config;
            if (config == null)
            {
                ReleasePattern();
                return;
            }

            m_FireRate = config.fireRate;
            if (RuntimePattern == null)
            {
                RuntimePattern = ScriptableObject.CreateInstance<BulletPatternData>();
                RuntimePattern.hideFlags = HideFlags.HideAndDontSave;
            }
            RuntimePattern.name = $"玩家组装 · {config.id} / {config.bulletId}";
            RuntimePattern.delay = 0f;
            RuntimePattern.fireRate = config.fireRate > 0 ? 1f / config.fireRate : 0f;
            RuntimePattern.waveCount = 1;
            RuntimePattern.loop = false;
            RuntimePattern.layers.Clear();
            bool spread = config.fireMode == WeaponFireMode.Spread;
            RuntimePattern.layers.Add(new EmitLayer
            {
                layerName = "玩家组装",
                bulletId = config.bulletId,
                shape = spread ? EmitShape.Fan : EmitShape.Single,
                count = spread ? Mathf.Max(1, config.bulletNum) : 1,
                angleRange = spread ? config.fireAngle : 0f
            });
        }

        public WeaponConfig GetConfig()
        {
            ResolveConfig();
            return _config;
        }

        public override void Fire()
        {
            ResolveConfig();
            if (_config == null)
            {
                Debug.LogWarning($"[DataWeapon] {name} 找不到武器配置（weaponId={_weaponId}），无法开火。");
                return;
            }

            var game = DreamDreamGame.Active;
            if (game == null || game.IsReplica || m_FireTime <= _config.fireRate ||
                (game.Online != null && !game.Online.Playing)) return;

            int belong = m_WeaponOwner != null ? game.GetBelong(m_WeaponOwner) : m_Belong;
            Vector3 dir = GetDir();
            dir.y = 0f;
            Transform muzzle = GetMuzzle();
            var origin = muzzle != null ? muzzle.position : transform.position;
            var rotation = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.Euler(0, transform.eulerAngles.y, 0);
            game.Patterns.Emit(RuntimePattern, origin, rotation, 0, belong);
            m_FireTime = 0;
        }

        private void OnDestroy() => ReleasePattern();

        private void ReleasePattern()
        {
            if (RuntimePattern == null) return;
            if (Application.isPlaying) Object.Destroy(RuntimePattern);
            else Object.DestroyImmediate(RuntimePattern);
            RuntimePattern = null;
        }
    }
}
