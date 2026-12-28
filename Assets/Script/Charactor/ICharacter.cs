using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor
{
    public abstract class ICharacter : HPElement
    {
        [SerializeField]protected string name = "";//名称
        protected GameObject m_GameObject = null;//gameobject
        protected AudioSource m_Audio = null;//音频
        protected string m_IconSpriteName = null;//图标名称
        
        [SerializeField]protected int m_Race;//种族 1代表梦天使 2代表梦恶魔

        [SerializeField]protected float m_Speed;//速度
        [SerializeField]protected IWeapon m_Weapon = null;//武器

        protected bool m_bKilled = false;//是否被杀死
        protected bool m_IsHoldSkill = false;
        public int PlayerId { get; private set; }
        public bool IsLocalPlayer { get; private set; } = true;
        public bool IsDead => m_bKilled;
        public Vector3 SpawnPoint { get; private set; }
        private int _spawnHP;
        private bool _online;
        private bool _replica;
        [SerializeField] private bool preserveModelColors;

        public void BindPlayer(int id, int race, bool local, bool online, bool replica)
        {
            PlayerId = id;
            IsLocalPlayer = local;
            m_Race = race;
            SetBelong(race);
            SpawnPoint = transform.position;
            _spawnHP = Mathf.Max(1, m_HP);
            _online = online;
            _replica = replica;
            if (!online && DreamDreamGame.Active?.Solo == null) return;
            if (!preserveModelColors)
            {
                var tint = race == 1 ? new Color(0.58f, 0.91f, 1f) : new Color(1f, 0.46f, 0.67f);
                for (int i = 0; i < m_HitOriginColors.Count; i++)
                    m_HitOriginColors[i] *= tint;
                ApplyHitColor(false);
            }
            if (replica && TryGetComponent(out Rigidbody body))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
        }

        protected Animator _animator;

        [Header("受击反馈")]
        [SerializeField]protected Color m_HitFlashColor = new Color(1f, 0.3f, 0.3f, 1f);//受击闪光颜色
        [SerializeField]protected float m_HitFlashDuration = 0.12f;//受击闪光持续时间
        [SerializeField]protected AudioClip m_HitAudioClip = null;//受击音效

        private static readonly int HitBaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int HitColorId     = Shader.PropertyToID("_Color");

        private readonly List<Renderer> m_HitRenderers    = new List<Renderer>();
        private readonly List<int>      m_HitColorIds     = new List<int>();
        private readonly List<Color>    m_HitOriginColors = new List<Color>();
        private MaterialPropertyBlock   m_HitPropertyBlock;
        private Coroutine               m_HitFlashRoutine;
        private bool                    m_HasHitTrigger;

        /// <summary>
        /// 下列为统计
        /// </summary>
        /// <returns></returns>
        protected int fireBulletsNum;

        protected int EffectiveHitsNum;

        protected virtual void Awake()
        {
            if (transform.childCount > 0)
            {
                _animator = transform.GetChild(0).GetComponent<Animator>();
            }

            CacheHitFeedback();
        }


        public void SetGameObject(GameObject theGameObject)
        {
            m_GameObject = theGameObject;
            m_Audio = m_GameObject.GetComponent<AudioSource>();
        }

        public GameObject GetGameObject()
        {
            return m_GameObject;
        }

        public void Release()
        {
            if (m_GameObject != null)
            {
                GameObject.Destroy(m_GameObject);
            }
        }

        public string GetName()
        {
            return name;
        }
        
        public int GetRace()
        {
            return m_Race;
        }

        public void SetIconSpriteName(string SpriteName)
        {
            m_IconSpriteName = SpriteName;
        }

        public string GetIconSpriteName()
        {
            return m_IconSpriteName;
        }
        
        //设置使用的武器
        public void SetWeapon(IWeapon weapon)
        {
            if (m_Weapon!=null)
            {
                m_Weapon.Release();
                m_Weapon = weapon;
                
                //设置武器拥有者
                m_Weapon.SetOwner(this);
                
                //设置层级
                //还未实现
            }
            else
            {
                m_Weapon = weapon;
                
                //设置武器拥有者
                m_Weapon.SetOwner(this);
            }

            PlayerInputHandler inputHandler = transform.GetComponent<PlayerInputHandler>();
            if (inputHandler != null)
            {
                inputHandler.SetAnimatorSpeed(0, "attack", 1 / m_Weapon.GetRate());
            }

            if (transform.Find("Muzzle"))
            {
                m_Weapon.SetMuzzle(transform.Find("Muzzle"));
            }
        }

        public IWeapon GetWeapon()
        {
            return m_Weapon;
        }

        protected void WeaponAttack()
        {
            m_Weapon.Fire();
        }

        public abstract void Attack();

        public abstract void Skill();

        public bool SetHoldSkill(bool isit)
        {
            m_IsHoldSkill = isit;
            return m_IsHoldSkill;
        }
        
        public abstract void EffectiveAttack(ICharacter Target);

        public abstract void UnderAttack();

        public abstract void DamageModifiers();

        public event System.Action HitTaken;

        public override int SetHP(int value)
        {
            // 已经进入死亡流程就不再重复扣血：同一帧多发子弹命中会启动多个 CharacterDie 协程。
            if (m_bKilled || _replica || (_online && DreamDreamGame.Active?.Online?.Playing != true))
                return 0;

            int previousHp = m_HP;
            if (value < 0)
            {
                UnderAttack();
                PlayHitFeedback();
            }
            
            DamageModifiers();
            m_HP += value;
            if (_online && m_HP < 0) m_HP = 0;
            if (previousHp > 0 && m_HP < previousHp) HitTaken?.Invoke();
            if (IsLocalPlayer) DreamDreamGame.Active?.SetHP_UI(Mathf.Max(0, m_HP));
            if (m_HP <= 0)
            {
                if (_online || DreamDreamGame.Active?.Solo != null)
                {
                    m_HP = 0;
                    SetKnockedOut(true);
                    StartCoroutine(ReturnToBattle());
                }
                else
                {
                    m_bKilled = true;
                    StartCoroutine(CharacterDie());
                }
            }
            return value;
        }

        public void ApplyReplicaHealth(int hp, bool snap = false)
        {
            if (!_replica || hp == m_HP) return;
            bool hit = !snap && hp < m_HP;
            if (hp < m_HP) PlayHitFeedback();
            m_HP = hp;
            if (hit) HitTaken?.Invoke();
            if (m_bKilled != (hp <= 0)) SetKnockedOut(hp <= 0);
            if (IsLocalPlayer) DreamDreamGame.Active?.SetHP_UI(hp);
        }

        private void SetKnockedOut(bool down)
        {
            m_bKilled = down;
            m_IsHoldSkill = false;
            if (down) StopHitFlash();
            if (TryGetComponent(out PlayerInputHandler input)) input.ResetMotion();
            if (_animator != null)
            {
                _animator.SetBool("Die", down);
                if (!down) _animator.Play("Base Layer.idle", 0, 0f);
            }
            if (!_replica && TryGetComponent(out CapsuleCollider capsule)) capsule.enabled = !down;
            if (!_replica && TryGetComponent(out Rigidbody body))
            {
                if (!body.isKinematic) body.velocity = Vector3.zero;
                body.detectCollisions = !down;
            }
        }

        private IEnumerator ReturnToBattle()
        {
            var game = DreamDreamGame.Active;
            yield return new WaitForSeconds(2f);
            if (game == null || game != DreamDreamGame.Active || (game.Solo == null && game.Online?.Playing != true)) yield break;
            transform.position = SpawnPoint;
            m_HP = _spawnHP;
            SetKnockedOut(false);
            if (IsLocalPlayer) game.SetHP_UI(m_HP);
        }

        private IEnumerator CharacterDie()
        {
            var inputHandler = transform.GetComponent<PlayerInputHandler>();
            if (inputHandler != null) inputHandler.enabled = false;

            StopHitFlash();

            if (_animator != null)
                _animator.SetBool("Die", true);

            yield return new WaitForSeconds(2);

            // 先通知游戏结束再销毁自己：Destroy 之后本协程所在对象即将失效，
            // 把跳转放在后面容易被后续改动漏掉。
            if (DreamDreamGame.Instance.Initialized)
                DreamDreamGame.Instance.GameOver(0);

            Destroy(this.gameObject);
        }

        // ── 受击反馈 ────────────────────────────────────────────────────────

        /// <summary>
        /// 缓存受击闪光需要的渲染器与原始颜色。用 MaterialPropertyBlock 改色，
        /// 不会实例化材质，也就不需要在销毁时回收。
        /// </summary>
        private void CacheHitFeedback()
        {
            m_HitPropertyBlock = new MaterialPropertyBlock();

            // m_Audio 只在 SetGameObject 里赋值，走数据驱动路径时通常是空的，这里兜一次。
            if (m_Audio == null) m_Audio = GetComponent<AudioSource>();

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;

                Material material = renderer.sharedMaterial;
                if (material == null) continue;

                // URP 用 _BaseColor，内置管线/老 shader 用 _Color，都没有就跳过这个渲染器。
                // 必须用 HasColor 而不是 HasProperty：有些特效 shader 里 _Color 是
                // Vector/Float 类型，HasProperty 会返回 true，随后 GetColor 就会
                // 每次生成角色都刷一条 "doesn't have a color property '_Color'" 错误。
                int colorId;
                if (material.HasColor(HitBaseColorId)) colorId = HitBaseColorId;
                else if (material.HasColor(HitColorId)) colorId = HitColorId;
                else continue;

                m_HitRenderers.Add(renderer);
                m_HitColorIds.Add(colorId);
                m_HitOriginColors.Add(material.GetColor(colorId));
            }

            m_HasHitTrigger = HasAnimatorTrigger("Hit");
        }

        private bool HasAnimatorTrigger(string parameterName)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return false;

            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == parameterName)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>播放一次受击反馈：模型闪红 + 受击动画 + 受击音效。</summary>
        protected void PlayHitFeedback()
        {
            if (m_bKilled || !gameObject.activeInHierarchy) return;

            if (m_HasHitTrigger) _animator.SetTrigger("Hit");

            if (m_Audio != null && m_HitAudioClip != null)
            {
                m_Audio.PlayOneShot(m_HitAudioClip);
            }

            if (m_HitRenderers.Count == 0) return;

            // 连续被打时重新计时，而不是叠加多个协程。
            if (m_HitFlashRoutine != null) StopCoroutine(m_HitFlashRoutine);
            m_HitFlashRoutine = StartCoroutine(HitFlash());
        }

        private IEnumerator HitFlash()
        {
            ApplyHitColor(true);
            yield return new WaitForSeconds(m_HitFlashDuration);
            ApplyHitColor(false);
            m_HitFlashRoutine = null;
        }

        private void StopHitFlash()
        {
            if (m_HitFlashRoutine != null)
            {
                StopCoroutine(m_HitFlashRoutine);
                m_HitFlashRoutine = null;
            }

            ApplyHitColor(false);
        }

        /// <summary>切换受击闪光颜色。</summary>
        /// <param name="flashing">true 染成受击色，false 还原原色</param>
        private void ApplyHitColor(bool flashing)
        {
            for (int i = 0; i < m_HitRenderers.Count; i++)
            {
                Renderer renderer = m_HitRenderers[i];
                if (renderer == null) continue;

                renderer.GetPropertyBlock(m_HitPropertyBlock);
                m_HitPropertyBlock.SetColor(m_HitColorIds[i], flashing ? m_HitFlashColor : m_HitOriginColors[i]);
                renderer.SetPropertyBlock(m_HitPropertyBlock);
            }
        }
    }
}