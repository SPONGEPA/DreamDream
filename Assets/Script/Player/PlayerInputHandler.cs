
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
        [SerializeField, Min(1f)] private float acceleration = 100f;
        [SerializeField, Min(1f)] private float deceleration = 200f;
        [SerializeField, Min(1f)] private float turnAcceleration = 240f;
        [SerializeField, Min(0f)] private float skinWidth = 0.02f;
        private bool reversing;
        //速度
        private Vector3 velocity;
        //public float speed;
        private Vector3 previousTarget;
        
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
            Vector2 move = Map.ArenaCameraFollow.WorldMovement(camera, movementInput);
            bool valid = Map.ArenaCameraFollow.TryAim(camera, screen, transform.position, out var point);
            var input = new DreamNet.BattleInput
            {
                X = move.x, Z = move.y,
                HasAim = valid, AimX = point.x, AimY = point.y, AimZ = point.z,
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
            if (input.HasAim) AimAt(new Vector3(input.AimX, input.AimY, input.AimZ));
            if (input.FireHeld || input.FireTap)
            {
                _attackUntil = Time.time + 0.18f;
                Fire();
            }
            _character.SetHoldSkill(input.SkillHeld);
            if (input.SkillTap) _character.Skill();
            PresentMotion(velocity.sqrMagnitude > 0.01f, Time.time < _attackUntil);
        }

        private void AimAt(Vector3 point)
        {
            target = point;
            Vector3 direction = target - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.LookRotation(direction), rotateSpeed);
            _character.GetWeapon()?.SetTarget(target);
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
            velocity = previousTarget = Vector3.zero;
            reversing = false;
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
            
            var camera = Camera.main;
            Move(Map.ArenaCameraFollow.WorldMovement(camera, movementInput));
            if (camera != null && !camera.orthographic)
            {
                Vector2 screen = Mouse.current != null ? Mouse.current.position.ReadValue() : aimInput;
                if (Map.ArenaCameraFollow.TryAim(camera, screen, transform.position, out var point))
                    AimAt(point);
            }
            else Rotate(player.gameObject.transform, aimInput.x, aimInput.y, rotateSpeed);

            if (camera != null)
            {
                aimLoc = camera.WorldToViewportPoint(camera.ScreenToWorldPoint(new Vector3(aimInput.x, aimInput.y, camera.farClipPlane)));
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
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            movement = Vector2.ClampMagnitude(movement, 1f);
            Vector3 target = new Vector3(movement.x, 0f, movement.y) * (maxSpeed * speedScale);
            bool stopping = target == Vector3.zero;
            reversing = !stopping && (Vector3.Dot(velocity, target) < 0f ||
                (reversing && Vector3.Dot(previousTarget, target) > 0f));
            previousTarget = target;
            float rate = stopping ? deceleration : reversing ? turnAcceleration : acceleration;
            Vector3 startVelocity = velocity;
            float rampTime = Mathf.Min(dt, (target - velocity).magnitude / rate);
            velocity = Vector3.MoveTowards(velocity, target, rate * dt);
            if (velocity == target) reversing = false;
            Vector3 displacement = velocity * dt + (startVelocity - velocity) * (0.5f * rampTime);
            MoveWithWalls(displacement);
        }

        internal void PushAside(Vector3 side, float distance)
        {
            float along = Vector3.Dot(velocity, side);
            if (along < 0f) velocity -= side * along;
            MoveWithWalls(side * distance);
        }

        private void MoveWithWalls(Vector3 displacement)
        {
            Vector3 position = player.transform.position;
            for (int i = 0; i < 3 && displacement.sqrMagnitude > 1e-10f; i++)
            {
                float distance = displacement.magnitude;
                Vector3 direction = displacement / distance;
                if (!Physics.SphereCast(position + Vector3.up, radius, direction, out RaycastHit hit,
                        distance + skinWidth, 1 << 7, QueryTriggerInteraction.Ignore))
                {
                    position += displacement;
                    break;
                }
                Vector3 travel = direction * Mathf.Max(0f, hit.distance - skinWidth);
                position += travel;
                Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                if (normal == Vector3.zero) break;
                displacement = Vector3.ProjectOnPlane(displacement - travel, normal);
                if (Vector3.Dot(velocity, normal) < 0f)
                    velocity = Vector3.ProjectOnPlane(velocity, normal);
            }
            player.transform.position = position;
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
            velocity = previousTarget = Vector3.zero;
            reversing = false;
            maxSpeed = 0;
        }
    }
}