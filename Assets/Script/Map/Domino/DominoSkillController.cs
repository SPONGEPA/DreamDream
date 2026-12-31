using Script.Charactor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Script.Map.Domino
{
    /// <summary>
    /// 玩家的地图技能（策划案 §3.1）。开局由 <see cref="DominoRuleHandler"/> 挂到角色身上。
    ///
    /// 技能按**种族**分配，与策划案一致：
    ///   * 梦天使（race 1）：黄金骨牌 —— 在瞄准点生成一张中等档金色牌，用来把断开的链接上。
    ///   * 梦恶魔（race 2）：蛮力推倒 —— 靠近任意骨牌时直接推倒它，用来提前引爆关键中间牌。
    ///
    /// 输入直接读 Input System 的键盘/手柄状态，不改动 <c>InputAction.inputactions</c> 资产，
    /// 免得为了一个关卡技能去动全局输入配置。
    /// </summary>
    public class DominoSkillController : MonoBehaviour
    {
        [Tooltip("释放地图技能的按键。")]
        public Key skillKey = Key.Q;

        private DominoRuleHandler _handler;
        private ICharacter _character;
        private Transform _aimTarget;
        private float _feedbackTimer;

        /// <summary>最近一次技能反馈文案，HUD 会显示两秒。</summary>
        public string LastFeedback { get; private set; } = "";

        public void Bind(DominoRuleHandler handler, ICharacter character)
        {
            _handler = handler;
            _character = character;
            CacheAimTarget();
        }

        private void CacheAimTarget()
        {
            // PlayerInputHandler 会把鼠标射线打到地面的点写进 武器/target 这个节点。
            if (transform.childCount == 0) return;
            Transform weaponRoot = transform.GetChild(0);
            _aimTarget = weaponRoot.Find("target");
        }

        private void Update()
        {
            if (_handler == null) return;

            if (_feedbackTimer > 0f)
            {
                _feedbackTimer -= Time.deltaTime;
                if (_feedbackTimer <= 0f) LastFeedback = "";
            }

            if (_character == null || _character.IsDead || !_character.IsLocalPlayer || DreamDreamGame.Active?.Online != null) return;
            if (!WasSkillPressed()) return;
            UseSkill();
        }

        private bool WasSkillPressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard[skillKey].wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonWest.wasPressedThisFrame;
        }

        public static bool TryGroundAim(Camera camera, out Vector3 point)
        {
            point = default;
            if (camera == null) return false;
            var ray = ArenaCameraFollow.AimRay(camera, camera.pixelRect.center);
            if (ray.direction.y >= -.001f) return false;
            float distance = (DominoRuntime.TableY - ray.origin.y) / ray.direction.y;
            if (distance <= 0f || distance > camera.farClipPlane) return false;
            point = ray.GetPoint(distance);
            point.y = DominoRuntime.TableY;
            float edge = (DominoRuleHandler.Current?.Config?.arena?.fieldSize ?? 46f) * .5f - .5f;
            return Mathf.Abs(point.x) <= edge && Mathf.Abs(point.z) <= edge;
        }

        internal bool UseOnlineSkill(bool hasAim, Vector3 point)
        {
            if (_character == null || _character.IsDead || _handler.Replica) return false;
            if (_character.GetRace() == 2) return _handler.PushStanding(transform.position);
            if (!hasAim) return false;
            point.y = DominoRuntime.TableY;
            return _handler.PlaceGolden(point, ResolveGoldenForward(point));
        }

        private void UseSkill()
        {
            int race = _character != null ? _character.GetRace() : 1;
            if (race == 2)
            {
                bool ok = _handler.TryUseBrutePush(transform.position);
                Feedback(ok ? "蛮力推倒！" : $"蛮力推倒未就绪（{_handler.PushCooldownLeft:F0}s / 需靠近骨牌）");
                return;
            }

            var camera = Camera.main;
            Vector3 point;
            if (camera != null && !camera.orthographic)
            {
                if (!TryGroundAim(camera, out point))
                {
                    Feedback("请瞄准地毯内的空位");
                    return;
                }
            }
            else point = ResolveAimPoint();
            Vector3 forward = ResolveGoldenForward(point);
            bool placed = _handler.TryUseGolden(point, forward);
            Feedback(placed
                ? $"放置黄金骨牌（{_handler.GoldenAlive}/{_handler.goldenMax}）"
                : $"黄金骨牌未就绪（CD {_handler.GoldenCooldownLeft:F0}s，场上 {_handler.GoldenAlive}/{_handler.goldenMax}）");
        }

        private void Feedback(string text)
        {
            LastFeedback = text;
            _feedbackTimer = 2f;
        }

        /// <summary>取瞄准点：优先用武器的 target 节点，其次鼠标射线，最后退回角色前方。</summary>
        private Vector3 ResolveAimPoint()
        {
            if (_aimTarget == null) CacheAimTarget();
            if (_aimTarget != null && _aimTarget.position.sqrMagnitude > 0.0001f)
            {
                return _aimTarget.position;
            }

            Camera cam = Camera.main;
            Mouse mouse = Mouse.current;
            if (cam != null && mouse != null)
            {
                Ray ray = ArenaCameraFollow.AimRay(cam, mouse.position.ReadValue());
                if (Physics.Raycast(ray, out RaycastHit hit, 500f, LayerMask.GetMask("land")))
                {
                    return hit.point;
                }
            }

            return transform.position + transform.forward * 3f;
        }

        /// <summary>
        /// 金色骨牌的朝向：让它面向最近的一张直立牌，
        /// 这样「补链」时牌面天然对着链条方向，玩家不用自己调角度。
        /// </summary>
        private Vector3 ResolveGoldenForward(Vector3 point)
        {
            DominoPiece near = _handler.FindNearestStanding(point, 8f, excludeFinal: false);
            if (near != null)
            {
                Vector3 dir = near.transform.position - point;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f) return dir.normalized;
            }

            Vector3 fallback = transform.forward;
            fallback.y = 0f;
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }
    }
}
