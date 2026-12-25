using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 数据驱动的通用角色组件，取代旧的「每种角色一个 ICharacter 子类」做法。
    ///
    /// 角色预制体上只需挂此组件，在 Inspector 里填 <see cref="_characterId"/>（对应
    /// CharacterConfigTable 里的 CharacterConfig.id），运行时自动从配置表解析
    /// 名称、种族、血量、速度等数值——改表即生效，无需改代码。
    ///
    /// 若角色有特殊技能逻辑，可另写独立 MonoBehaviour 挂在同一 prefab 上，
    /// 通过 GetComponent 与 DataCharacter 协作，保持本类的通用性。
    /// </summary>
    public class DataCharacter : ICharacter
    {
        [Tooltip("角色编号（对应 CharacterConfigTable 里的 CharacterConfig.id）。")]
        [SerializeField] private int _characterId = 0;

        private CharacterConfig _config;

        protected override void Awake()
        {
            base.Awake();
            ResolveConfig();
        }

        private void ResolveConfig()
        {
            if (_config != null)
            {
                return;
            }

            _config = CharacterConfigDatabase.Get(_characterId);
            if (_config == null)
            {
                Debug.LogWarning($"[DataCharacter] 找不到角色配置（characterId={_characterId}）。");
                return;
            }

            ApplyConfig();
        }

        private void ApplyConfig()
        {
            if (_config == null)
            {
                return;
            }

            name = _config.characterName;
            m_Race = _config.race;
            m_HP = _config.hp;
            m_Speed = _config.speed;

            if (!string.IsNullOrEmpty(_config.iconSpritePath))
            {
                m_IconSpriteName = _config.iconSpritePath;
            }
        }

        /// <summary>按编号注入配置（运行时换角色皮肤/数值）。</summary>
        public void SetConfigById(int characterId)
        {
            _characterId = characterId;
            _config = null;
            ResolveConfig();
        }

        public CharacterConfig GetConfig()
        {
            ResolveConfig();
            return _config;
        }

        // ── ICharacter 抽象实现 ──────────────────────────────────────────────

        public override void Attack()
        {
            WeaponAttack();
        }

        /// <summary>
        /// 技能逻辑留给挂在同一 prefab 上的独立技能组件实现。
        /// 默认无操作，避免强制每个角色都在此写 switch-case。
        /// </summary>
        public override void Skill()
        {
            ICharacterSkill skill = GetComponent<ICharacterSkill>();
            skill?.ExecuteSkill();
        }

        public override void EffectiveAttack(ICharacter target)
        {
        }

        public override void UnderAttack()
        {
        }

        public override void DamageModifiers()
        {
        }

        protected override void Destroy()
        {
            UnityEngine.Object.Destroy(gameObject);
        }

        protected override void Die()
        {
        }
    }
}
