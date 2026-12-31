using Script.Charactor;
using UnityEngine;
using UnityEngine.UI;

namespace Script.Map.Domino
{
    /// <summary>
    /// 多米诺关卡的专属 HUD（策划案 §9）。
    ///
    /// 挂在 <see cref="DominoRuntimeHost"/> 上，运行时把控件加到 <c>MapSceneBuilder</c>
    /// 已经生成好的 Canvas 下，不需要任何 UI 预制体：
    ///   * 大号倒计时（&lt; 30s 变红 + 心跳缩放）
    ///   * 链条状态：当前路线、已放牌数、场上直立牌数
    ///   * 技能冷却与反馈文案
    /// </summary>
    public class DominoHud : MonoBehaviour
    {
        private DominoRuleHandler _handler;
        private Script.IManager.BattlePanel _panel;
        private Text _timerText;
        private Text _chainText;
        private Text _skillText;
        private DominoSkillController _skill;
        private float _heartbeat;
        private Image _groundAim;

        private static readonly Color Normal = new Color(1f, 0.97f, 0.9f);
        private static readonly Color Danger = new Color(1f, 0.35f, 0.3f);

        public void Bind(DominoRuleHandler handler)
        {
            _handler = handler;
            BuildUI();
        }

        private void BuildUI()
        {
            Canvas canvas = FindCanvas();
            if (canvas == null)
            {
                Debug.LogWarning("[DominoHud] 场景里没有 Canvas，跳过 HUD 生成。");
                return;
            }

            var marker = new GameObject("GoldenAim", typeof(RectTransform), typeof(Image), typeof(Outline));
            _groundAim = marker.GetComponent<Image>();
            _groundAim.raycastTarget = false;
            _groundAim.rectTransform.SetParent(canvas.transform, false);
            _groundAim.rectTransform.sizeDelta = new Vector2(6f, 6f);
            _groundAim.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            _groundAim.enabled = false;

            if (canvas.TryGetComponent<Script.IManager.BattlePanel>(out var panel))
            {
                _panel = panel;
                _timerText = panel.timer;
                _chainText = panel.chain;
                _skillText = panel.dominoSkill;
                return;
            }
            Font font = Resources.Load<Font>("UI/DreamMenu/DreamChinese");

            _timerText = CreateText(canvas.transform, "dominoTimerUI", font, 64,
                new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(520f, 90f), TextAnchor.UpperCenter);

            _chainText = CreateText(canvas.transform, "dominoChainUI", font, 22,
                new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(720f, 60f), TextAnchor.UpperCenter);

            _skillText = CreateText(canvas.transform, "dominoSkillUI", font, 22,
                new Vector2(0f, 0f), new Vector2(40f, 96f), new Vector2(760f, 70f), TextAnchor.LowerLeft);
        }

        private static Canvas FindCanvas()
        {
            GameObject go = GameObject.Find("Canvas");
            if (go != null)
            {
                Canvas c = go.GetComponent<Canvas>();
                if (c != null) return c;
            }

            return Object.FindObjectOfType<Canvas>();
        }

        private static Text CreateText(Transform parent, string objectName, Font font, int size,
            Vector2 anchor, Vector2 anchoredPosition, Vector2 sizeDelta, TextAnchor alignment)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(anchor.x, anchor.y);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            Text text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Normal;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private void OnDisable()
        {
            if (_groundAim != null) _groundAim.enabled = false;
        }

        private void OnDestroy()
        {
            if (_groundAim != null) Destroy(_groundAim.gameObject);
        }

        private void LateUpdate()
        {
            if (_handler == null) return;

            UpdateTimer();
            UpdateChain();
            UpdateSkill();

#if UNITY_EDITOR
            _handler.DebugDrawGraph();
#endif
        }

        private void UpdateTimer()
        {
            if (_timerText == null) return;

            float remain = _handler.RemainTime;
            int minutes = Mathf.FloorToInt(remain / 60f);
            int seconds = Mathf.FloorToInt(remain % 60f);
            _timerText.text = $"{minutes:00}:{seconds:00}";

            bool danger = remain < 30f;
            _timerText.color = danger ? Danger : Normal;
            if (_panel != null) _panel.clockIcon.color = danger ? new Color32(255, 128, 143, 255) : Color.white;

            // 倒计时 < 30s 时跟着心跳缩放，制造压迫感。
            if (danger)
            {
                _heartbeat += Time.deltaTime * 6f;
                float scale = 1f + Mathf.Abs(Mathf.Sin(_heartbeat)) * 0.12f;
                _timerText.transform.localScale = Vector3.one * scale;
            }
            else
            {
                _timerText.transform.localScale = Vector3.one;
            }
        }

        private void UpdateChain()
        {
            if (_chainText == null) return;

            DominoDreamer dreamer = _handler.Dreamer;
            string routeInfo = _handler.ReplicaRoute ?? "路线：--";
            if (!_handler.Replica && dreamer != null && dreamer.ActiveRoute != null)
            {
                DominoRouteRuntime route = dreamer.ActiveRoute;
                int filled = 0;
                foreach (DominoPiece p in route.occupancy)
                {
                    if (p != null) filled++;
                }

                routeInfo = $"路线 {route.index + 1}/{dreamer.Routes.Count}   立牌 {filled}/{route.SlotCount}";
            }

            string status = _handler.Cascading
                ? "<链条已连通，连锁演出中>"
                : (_handler.ChainConnected ? "<链条已连通>" : "链条未连通");

            _chainText.text = $"{routeInfo}\n{status}   ·   场上直立 {_handler.StandingCount}/{_handler.dominoMax}";
            _chainText.color = _handler.Cascading ? new Color(1f, 0.9f, 0.4f) : Normal;
            if (_panel != null)
                _panel.chainIcon.color = _handler.Cascading ? new Color32(255, 224, 116, 255) :
                    _handler.ChainConnected ? new Color32(121, 233, 192, 255) : new Color32(173, 195, 225, 255);
        }

        private void UpdateSkill()
        {
            var game = DreamDreamGame.Active;
            var online = game?.Online;
            if (_groundAim != null)
            {
                var camera = Camera.main;
                var player = game?.LocalCharacter;
                _groundAim.enabled = camera != null && !camera.orthographic && player != null && !player.IsDead &&
                    player.GetRace() == 1 && (online == null || online.Playing);
                if (_groundAim.enabled)
                    _groundAim.color = DominoSkillController.TryGroundAim(camera, out _)
                        ? new Color32(255, 214, 84, 255) : new Color32(230, 235, 245, 115);
            }
            if (_skillText == null) return;
            if (_skill == null && online == null) _skill = FindSkillController();
            if (_panel != null)
            {
                var local = game?.LocalCharacter;
                bool demon = local != null && local.GetRace() == 2;
                var member = online?.GetMember(online.LocalId);
                float left = online != null ? member?.Cooldown ?? 0f :
                    demon ? _handler.PushCooldownLeft : _handler.GoldenCooldownLeft;
                bool playing = online != null ? online.Playing && member != null : _skill != null;
                _panel.ShowCooldown(local == null ? null : demon ? _panel.push : _panel.golden, left,
                    demon ? _handler.pushCD : _handler.goldenCD, playing && local != null && !local.IsDead,
                    _skill != null ? _skill.skillKey : UnityEngine.InputSystem.Key.Q);
            }
            if (online != null)
            {
                _skillText.text = _panel != null ? _panel.SkillCaption(online.SkillStatus) : online.SkillStatus;
                return;
            }

            int race = 1;
            if (_skill != null)
            {
                ICharacter owner = _skill.GetComponent<ICharacter>();
                if (owner != null) race = owner.GetRace();
            }

            float remaining = race == 2 ? _handler.PushCooldownLeft : _handler.GoldenCooldownLeft;
            string state = remaining > 0 ? $"冷却 {remaining:F1}s" : "就绪";
            string prefix = _panel == null ? "[Q] " : "";
            string line = race == 2
                ? $"{prefix}蛮力推倒　{state}　生效距离 {_handler.pushRange:F1}"
                : $"{prefix}黄金骨牌　{state}　场上 {_handler.GoldenAlive}/{_handler.goldenMax}";
            if (game?.LocalCharacter != null && game.LocalCharacter.IsDead)
            {
                _skillText.text = "已倒地";
                return;
            }

            string feedback = _skill != null ? _skill.LastFeedback : "";
            _skillText.text = string.IsNullOrEmpty(feedback) ? line : line + "\n" + feedback;
        }

        private static DominoSkillController FindSkillController()
        {
            var local = DreamDreamGame.Active?.LocalCharacter;
            return local != null ? local.GetComponent<DominoSkillController>() : null;
        }
    }
}
