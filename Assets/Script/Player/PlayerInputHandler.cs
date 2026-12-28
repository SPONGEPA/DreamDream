
using System;
using System.Collections;
using System.Collections.Generic;
using Script.Charactor;
using Script.IManager;
using Unity.VisualScripting;
#if UNITY_EDITOR
using UnityEditor.Animations;
#endif
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Interactions;

namespace Script
{
    public class PlayerInputHandler : MonoBehaviour
    {
        private DreamDreamGame m_DDGame = null;
        //public PlayerInputHandler(DreamDreamGame DDGame, ICharacter newPlayer)
        //{
        //    m_DDGame = DDGame;
        //    player = newPlayer.gameObject;
        //}
        //最大速度
        public float radius = 0.3f;
        [SerializeField, Range(0f, 10f)] private float maxSpeed = 1.7f;
        //最大加速度
        [SerializeField, Range(0f, 30f)] private float maxAcceleration = 6f;
        //速度
        private Vector3 velocity;
        //public float speed;
        private Vector3 oldDisplacement = Vector3.zero;
        
        [SerializeField, Range(0f, 1f)] private float rotateSpeed = 1f;
        
        [SerializeField] private Vector3 target;
        
        //private PlayerInput _playerInput;
        private GameObject player;

        private Vector3 movementInput = Vector3.zero;
        [SerializeField]private Vector2 aimInput = Vector2.zero;
        [SerializeField]private Vector3 mousePosition = Vector3.zero;
        private bool fired = false;
        private bool holdFired = false;

        //外部速度系数（地图效果用，例如多米诺蓝牌的「凝滞」减速）
        private float speedScale = 1f;

        private Animator _animator;
#if UNITY_EDITOR
        private AnimatorController animController;
#endif
        private AnimationClip[] _animationClips;
        private AnimationClip _walk;
        private AnimationClip _attack;

        private ICharacter _character;
        private bool _online;
        private bool _fireTap, _skillTap, _skillHeld;
        private float _attackUntil;
        public bool Walking { get; private set; }
        public bool Attacking { get; private set; }

        private void Awake()
        {
            _character = GetComponent<ICharacter>();
            _online = DreamDreamGame.Active?.Online != null;
            if (_online || DreamDreamGame.Active?.Solo != null) _animator = GetComponentInChildren<Animator>();
            DreamDreamGame.Instance.gameOverDelegate += OnGameOver;
            //_animator = transform.GetChild(0).GetComponent<Animator>();
            //animController = _animator.runtimeAnimatorController as AnimatorController;
            //if (animController)
            //{
            //    //传入layerIndex  要更改速度的状态名称和speed
            //    SetAnimatorSpeed(0, "walk", maxSpeed);
            //    SetAnimatorSpeed(0, "attack", 2f);
            //}
            
            //_animationClips = _animator.runtimeAnimatorController.animationClips;
            //foreach (AnimationClip clip in _animationClips)
            //{
            //    if (clip.name.Equals("walk"))
            //    {
            //        _walk = clip;
            //    }else if (clip.name.Equals("attack"))
            //    {
            //        _attack = clip;
            //    }
            //}
            player = this.gameObject;
        }
        
        public DreamNet.BattleInput CaptureIntent()
        {
            if (!_online || !_character.IsLocalPlayer || _character.IsDead || !Application.isFocused)
            {
                _fireTap = _skillTap = holdFired = _skillHeld = false;
                if (!Application.isFocused) movementInput = Vector3.zero;
                return default;
            }
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            Vector2 screen = mouse != null ? mouse.position.ReadValue() : aimInput;
            Camera camera = Camera.main;
            RaycastHit hit = default;
            bool valid = camera != null && Physics.Raycast(Script.Map.ArenaCameraFollow.AimRay(camera, screen), out hit,
                Mathf.Infinity, LayerMask.GetMask("land"), QueryTriggerInteraction.Ignore);
            var input = new DreamNet.BattleInput
            {
                X = movementInput.x, Z = movementInput.y,
                HasAim = valid, AimX = hit.point.x, AimY = hit.point.y, AimZ = hit.point.z,
                FireHeld = mouse != null ? mouse.leftButton.isPressed : holdFired,
                FireTap = _fireTap || (mouse != null && mouse.leftButton.wasPressedThisFrame),
                SkillHeld = _skillHeld, SkillTap = _skillTap,
                MapTap = (keyboard != null && keyboard.qKey.wasPressedThisFrame) ||
                         (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame)
            };
            _fireTap = _skillTap = false;
            return input;
        }

        public void SimulateIntent(DreamNet.BattleInput input)
        {
            var battle = DreamDreamGame.Active?.Online;
            if (!_online || _character.IsDead || battle == null || !battle.IsHost || !battle.Playing) return;
            ApplyIntent(input);
        }

        internal void SimulateRival(DreamNet.BattleInput input)
        {
            if (_online || _character.IsLocalPlayer || _character.IsDead || DreamDreamGame.Active?.Solo == null) return;
            ApplyIntent(input);
        }

        private void ApplyIntent(DreamNet.BattleInput input)
        {
            Vector2 move = Vector2.ClampMagnitude(new Vector2(input.X, input.Z), 1f);
            Move(move);
            if (input.HasAim)
            {
                target = new Vector3(input.AimX, input.AimY, input.AimZ);
                Vector3 direction = target - transform.position;
                direction.y = 0;
                if (direction.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.LookRotation(direction), rotateSpeed);
                _character.GetWeapon()?.SetTarget(target);
            }
            if (input.FireHeld || input.FireTap)
            {
                _attackUntil = Time.time + 0.18f;
                Fire();
            }
            _character.SetHoldSkill(input.SkillHeld);
            if (input.SkillTap) _character.Skill();
            PresentMotion(velocity.sqrMagnitude > 0.01f, Time.time < _attackUntil);
        }

        public void PresentMotion(bool moving, bool attacking)
        {
            Attacking = attacking && !_character.IsDead;
            Walking = moving && !Attacking && !_character.IsDead;
            if (_animator == null) return;
            _animator.SetBool("Walking", Walking);
            _animator.SetBool("Attacking", Attacking);
        }

        public void ResetMotion()
        {
            velocity = oldDisplacement = Vector3.zero;
            _attackUntil = 0;
            _skillTap = _fireTap = holdFired = _skillHeld = false;
            PresentMotion(false, false);
        }

        public void Update()
        {
            if (_online || (_character != null && (!_character.IsLocalPlayer || _character.IsDead))) return;
            //if (player != null)
            //{
            //    Vector3 m = new Vector3(movementInput.x * speed, 0, movementInput.y * speed) * Time.deltaTime;
            //    player.GameObject().transform.Translate(m, Space.World);
            //}
            
            Move(movementInput);
            Rotate(player.gameObject.transform, aimInput.x, aimInput.y, rotateSpeed);

            if (Camera.main != null)
            {
                aimLoc = Camera.main.WorldToViewportPoint(Camera.main.ScreenToWorldPoint(new Vector3(aimInput.x, aimInput.y, Camera.main.farClipPlane)));
            }
            
            if (holdFired)
            {
                Fire();
            }
        }
        
        /// <summary>
        /// /////
        /// </summary>
        // 调试用的小图片
        public Texture2D targetAim;
        // 图片展示的位置
        private Vector2 aimLoc;
        void OnGUI()
        {
            //GUI.DrawTexture(new Rect(aimLoc.x * Screen.width - 8, Screen.height - (aimLoc.y * Screen.height) - 8, 16, 16), targetAim, ScaleMode.StretchToFill, true, 10.0f);
        }
        /// <summary>
        /// ///////////////////////////////////
        /// </summary>
        /// <param name="context"></param>

        public void OnMove(InputAction.CallbackContext context)
        {
            if (_online && (_character == null || !_character.IsLocalPlayer)) return;
            movementInput = context.ReadValue<Vector2>();
            if (_online) return;
            if ((Mathf.Abs(movementInput.x) + Mathf.Abs(movementInput.y))  == 0)
            {
                if (_animator)
                    _animator.SetBool("Walking", false);
            }else if(!holdFired && !fired)
                if (_animator)
                    _animator.SetBool("Walking", true);
        }
        /// <summary>
        /// 设置外部速度系数（地图效果专用）。1 = 原速，0.5 = 移速减半。
        /// 只影响期望速度，不改动 maxSpeed 本身，效果结束后传 1 即可还原。
        /// </summary>
        /// <param name="scale">速度系数，会被夹到 [0,3]</param>
        public void SetSpeedScale(float scale)
        {
            speedScale = Mathf.Clamp(scale, 0f, 3f);
        }

        private void Move(Vector2 movement)
        {
            //期望速度
            Vector3 desiredVelocity = new Vector3(movement.x, 0, movement.y) * maxSpeed * speedScale;
            //计算这一帧的最大速度
            float maxSpeedChanged = maxAcceleration * Time.deltaTime;
            
            //限制当前速度为最大速度
            if (velocity.x < desiredVelocity.x)
            {
                velocity.x = Mathf.Min(velocity.x + maxSpeedChanged, desiredVelocity.x);
            }
            else if (velocity.x > desiredVelocity.x)
            {
                velocity.x = Mathf.Max(velocity.x - maxSpeedChanged, desiredVelocity.x);
            }
 
            if (velocity.z < desiredVelocity.z)
            {
                velocity.z = Mathf.Min(velocity.z + maxSpeedChanged, desiredVelocity.z);
            }
            else if (velocity.z > desiredVelocity.z)
            {
                velocity.z = Mathf.Max(velocity.z - maxSpeedChanged, desiredVelocity.z);
            }
            // 得到了当前速度，就可以计算当前这一帧的位移
            Vector3 displacement = velocity * Time.deltaTime;

            Ray ray = new Ray(transform.position + new Vector3(0,1,0), displacement.normalized);
            //Debug.DrawRay(transform.position, displacement.normalized, Color.magenta, 1);
            RaycastHit hit;
            //if (Physics.SphereCast(transform.position + new Vector3(0, 1, 0), radius, displacement.normalized,out hit, 3, 1<<7))
            //{
            //    if (Mathf.Abs((hit.point - transform.position).x) <= radius)
            //    {
            //        if ((hit.point - transform.position).x < 0 == displacement.x < 0)
            //        {
            //            displacement.x -= hit.normal.normalized.x * displacement.x;
            //        }
            //    }
            //    if (Mathf.Abs((hit.point - transform.position).z) <= radius)
            //    {
            //        if ((hit.point - transform.position).z < 0 == displacement.z < 0)
            //        {
            //            displacement.z -= hit.normal.normalized.z * displacement.z;
            //        }
            //    }
            //    Debug.DrawRay(hit.point, (hit.point - transform.position).normalized * 5, Color.yellow, 1);
            //}
            
            if (Physics.Raycast(ray,out hit, 3, 1<<7))
            {
                if (Mathf.Abs((hit.point - transform.position).x) <= radius)
                {
                    if ((hit.point - transform.position).x < 0 == displacement.x < 0)
                    {
                        displacement.x = 0;
                    }
                }
                if (Mathf.Abs((hit.point - transform.position).z) <= radius)
                {
                    if ((hit.point - transform.position).z < 0 == displacement.z < 0)
                    {
                        displacement.z = 0;
                    }
                }
                //Debug.DrawRay(hit.point, hit.normal.normalized * 5, Color.green, 1);
            }
            
            //Ray oldray = new Ray(transform.position, oldDisplacement.normalized);
            //Debug.DrawRay(transform.position, oldDisplacement.normalized, Color.magenta, 1);
            //RaycastHit oldhit;
            //if (Physics.SphereCast(transform.position - displacement.normalized * radius, radius, oldDisplacement.normalized,out oldhit, 3, 1<<7))
            //{
            //    if (Mathf.Abs((oldhit.point - transform.position).x) <= radius)
            //    {
            //        if ((oldhit.point - transform.position).x < 0 == oldDisplacement.x < 0)
            //        {
            //            oldDisplacement.x -= (hit.normal * 100).normalized.x * oldDisplacement.x;
            //        }
            //    }
            //    if (Mathf.Abs((oldhit.point - transform.position).z) <= radius)
            //    {
            //        if ((oldhit.point - transform.position).z < 0 == oldDisplacement.z < 0)
            //        {
            //            oldDisplacement.z -= (hit.normal * 100).normalized.z * oldDisplacement.z;
            //        }
            //    }
            //    Debug.DrawRay(oldhit.point, (hit.normal * 100).normalized * 5, Color.green, 1);
            //}
            
            //Ray rayforward = new Ray(transform.position, Vector3.forward);
            //Ray rayback = new Ray(transform.position, Vector3.back);
            //Ray rayleft = new Ray(transform.position, Vector3.left);
            //Ray rayright = new Ray(transform.position, Vector3.right);
            //Ray[] rays = new[] { rayforward, rayback, rayleft, rayright };
            //RaycastHit hits;
            //for (int i = 0; i < 4; i++)
            //{
            //    if (Physics.Raycast(rays[i],out hits, radius))
            //    {
            //        Debug.DrawRay(hits.point, hits.normal.normalized * 5, Color.green, 1);
            //        displacement -= new Vector3(hits.normal.normalized.x * displacement.x, 
            //            hits.normal.normalized.y * displacement.y,
            //            hits.normal.normalized.z * displacement.z);
            //    }
            //}
            // 将物体的当前位置，累加上这一帧的位移，就是最终的移动
            player.transform.position += displacement;
            //player.GetComponent<Rigidbody>().velocity = velocity;
            //player.gameObject.transform.localPosition += displacement;
            oldDisplacement = displacement;
        }
        
        /// <summary>
        /// 以下为瞄准目标
        /// </summary>
        /// <param name="context"></param>
        public void OnAim(InputAction.CallbackContext context)
        {
            if (_online && (_character == null || !_character.IsLocalPlayer)) return;
            aimInput = context.ReadValue<Vector2>();
        }

        public void GetMousePosition(float horizontal , float vertical)
        {
            if (Camera.main == null || player.transform.childCount == 0)
            {
                return;
            }

            Transform weaponRoot = player.transform.GetChild(0);
            Transform targetPoint = weaponRoot.Find("target");
            if (targetPoint == null)
            {
                return;
            }

            Ray ray = Script.Map.ArenaCameraFollow.AimRay(Camera.main, new Vector2(horizontal, vertical));
            RaycastHit[] hits = Physics.RaycastAll(ray, Mathf.Infinity, LayerMask.GetMask("land"));
            if (hits.Length > 0)
            { 
                target = hits[0].point;
                targetPoint.position = target;
            }
            Debug.DrawRay(ray.origin, ray.direction * 100, Color.blue);

            IWeapon weapon = weaponRoot.GetComponent<IWeapon>();
            Transform muzzle = weaponRoot.Find("muzzle");
            if (weapon != null && muzzle != null)
            {
                Debug.DrawRay(muzzle.position, weapon.GetDir() * 100, Color.red);
            }
        }
        public void Rotate(Transform transform,float horizontal , float vertical , float fRotateSpeed)
        {
            GetMousePosition(horizontal, vertical);
            if (target == Vector3.zero || player.transform.childCount == 0)
            {
                return;
            }

            Transform targetPoint = player.transform.GetChild(0).Find("target");
            if (targetPoint == null)
            {
                return;
            }

            Quaternion targetRotation = Quaternion.LookRotation(
                new Vector3(targetPoint.position.x - player.transform.position.x, 0, targetPoint.position.z - player.transform.position.z),
                Vector3.up);
            transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, fRotateSpeed);
        }
        
        /// <summary>
        /// 以下是射击
        /// </summary>
        /// <param name="context"></param>
        public void OnFire(InputAction.CallbackContext context)
        {
            if (!_online && _character != null && (_character.IsDead || !_character.IsLocalPlayer)) return;
            if (_online)
            {
                if (_character == null || !_character.IsLocalPlayer) return;
                _fireTap |= context.started && !holdFired;
                holdFired = !context.canceled && context.ReadValueAsButton();
                return;
            }
            if (context.performed)
            {
                if (_animator)
                {
                    _animator.SetBool("Walking", false);
                    _animator.SetBool("Attacking", true);   
                }
                if (context.interaction is MultiTapInteraction)
                {
                }else if (context.interaction is HoldInteraction)
                {
                    holdFired = true;
                }
            } else if (context.canceled && context.interaction is MultiTapInteraction)
            {
                fired = true;
                if (_animator)
                {
                    _animator.SetBool("Walking", false);
                    _animator.SetBool("Attacking", true);
                }

                Invoke("FireMultiTapAniStop", 0.3f);
                Fire();
            } else if (context.canceled)
            {
                if (_animator)
                    _animator.SetBool("Attacking", false);
                fired = false;
                holdFired = false;
            }
            
            //Debug.Log("FIRE" + fired + "hold" + holdFired);
        }

        private void FireMultiTapAniStop()
        {
            fired = false;
            if (_animator)
                _animator.SetBool("Attacking", false);
        }

        public void Fire()
        {
            if (player.transform.childCount == 0)
            {
                return;
            }

            IWeapon weapon = player.transform.GetChild(0).GetComponent<IWeapon>();
            if (weapon == null)
            {
                return;
            }

            weapon.Fire();
        }

        public void OnSkill(InputAction.CallbackContext context)
        {
            if (!_online && _character != null && (_character.IsDead || !_character.IsLocalPlayer)) return;
            if (_online)
            {
                if (_character == null || !_character.IsLocalPlayer) return;
                _skillTap |= context.started && !_skillHeld;
                _skillHeld = !context.canceled && context.ReadValueAsButton();
                return;
            }
            if (context.performed)
            {
                if (context.interaction is MultiTapInteraction)//双击
                {
                }else if (context.interaction is HoldInteraction)//长按
                {
                    player.GetComponent<ICharacter>().SetHoldSkill(true);
                }
            } else if (context.canceled && context.interaction is MultiTapInteraction)//单机
            {
                player.GetComponent<ICharacter>().Skill();
            } else if (context.canceled)
            {
                player.GetComponent<ICharacter>().SetHoldSkill(false);
            }
        }
        /// <summary>
        /// 在运行时更改Speed 运行结束时不会恢复到之前的Speed 对文件进行了更改  
        /// 如果要恢复 在需要的时机再调用一次方法
        /// </summary>
        public void SetAnimatorSpeed(int _layer, string _stateName, float _speed)
        {
#if UNITY_EDITOR
            if (animController == null || _layer >= animController.layers.Length)
            {
                return;
            }

            for (int i = 0; i < animController.layers[_layer].stateMachine.states.Length; i++)
            {
                if (animController.layers[_layer].stateMachine.states[i].state.name == _stateName)
                {
                    animController.layers[_layer].stateMachine.states[i].state.speed = _speed;
                }
            }
#endif
        }

        public void OnGameOver()
        {
            velocity = Vector3.zero;
            maxAcceleration = 0;
            maxSpeed = 0;
        }
    }
}