using DreamNet;
using Script.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Script.IManager
{
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    internal sealed class BattlePanel : MonoBehaviour
    {
        [SerializeField] internal Text timer, chain, dominoSkill, progress;
        [SerializeField] internal Text status, skill, rivalName;
        [SerializeField] internal GameObject difficulty, abilityBox, dominoBox, progressBox;
        [SerializeField] internal Image emblem;
        [SerializeField] internal Sprite dawn, dusk;
        [SerializeField] internal Text hpPercent, sanPercent;
        [SerializeField] internal Image lowHealth, damageTrail;
        [SerializeField] internal Image easy, mid, hard;
        [SerializeField] internal Image skillIcon, cooldownTrack, cooldownFill, keycap, clockIcon, chainIcon;
        [SerializeField] internal Text keyLabel;
        [SerializeField] internal Sprite tileLight, tileDark, purify, split, golden, push, waypoint;
        [SerializeField] internal Image signalBox, signalIcon;
        [SerializeField] internal Sprite waiting, controls, exit;
        [System.Serializable]
        internal sealed class NamePlate
        {
            [SerializeField] internal Image background, badge;
            private bool down;
            private float revivedUntil;
            private string measured;

            internal void Place(Text label, Sprite team, bool knockedOut, Color tint)
            {
                if (down && !knockedOut) revivedUntil = Time.time + .45f;
                down = knockedOut;
                bool visible = label.isActiveAndEnabled && !string.IsNullOrEmpty(label.text);
                if (background.gameObject.activeSelf != visible) background.gameObject.SetActive(visible);
                if (!visible) return;
                bool revived = !down && Time.time < revivedUntil;
                badge.sprite = team;
                badge.color = down ? new Color32(177, 185, 206, 255) : Color.white;
                label.color = down ? new Color32(255, 224, 116, 255) : revived ? new Color32(121, 233, 192, 255) : tint;
                var plate = background.rectTransform;
                var text = label.rectTransform;
                if (measured != label.text)
                {
                    measured = label.text;
                    float width = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 56f, 114f, 354f);
                    if (plate.sizeDelta.x != width) plate.sizeDelta = new Vector2(width, 38f);
                }
                plate.anchoredPosition = text.anchoredPosition - Vector2.right * 14f;
            }
        }

        [SerializeField] internal NamePlate rivalPlate;
        [SerializeField] internal NamePlate[] onlinePlates;
        private Npc.SoloDuel solo;
        private string arena;
        private bool cooling;
        private float pulse;
        private string lastSkillText, caption;
        private UnityEngine.InputSystem.Key shownKey;
        private Camera view;
        private RectTransform screen;
        private readonly System.Collections.Generic.List<(RectTransform panel, CanvasGroup group, float alpha)> cards =
            new System.Collections.Generic.List<(RectTransform, CanvasGroup, float)>();
        private readonly Vector3[] corners = new Vector3[4];

        internal void Open(string map)
        {
            var game = DreamDreamGame.Active;
            solo = game?.Solo;
            bool online = game?.Online != null;
            arena = map;
            cooling = false;
            pulse = 0f;
            bool domino = map == "Domino";
            ShowCooldown(null, 0, 0, false);
            signalBox.gameObject.SetActive(online);
            difficulty.SetActive(false);
            abilityBox.SetActive(online || solo != null || domino);
            dominoBox.SetActive(domino);
            dominoSkill.gameObject.SetActive(domino);
            skill.gameObject.SetActive(!domino);
            progressBox.SetActive(!domino);
            progress.enabled = !domino;
            status.text = solo != null ? $"我方 · {Labels.Team((Side)solo.LocalSide)}     /     对手 · {Labels.Team((Side)(3 - solo.LocalSide))} AI" : online ? "联机对局" : "单人模式";
            if (solo != null) emblem.sprite = solo.LocalSide == 1 ? dawn : dusk;
            screen = (RectTransform)transform;
            if (cards.Count != 0) return;
            var content = progressBox.transform.parent;
            TrackCard(emblem.transform.parent);
            TrackCard(content.Find("Mission"));
            TrackCard(content.Find("onlineStatus"));
            TrackCard(signalBox.transform, content.Find("onlineStatus").gameObject);
            TrackCard(progressBox.transform);
            TrackCard(progress.transform, progressBox);
            TrackCard(dominoBox.transform);
            TrackCard(abilityBox.transform);
            TrackCard(dominoSkill.transform, abilityBox);
            TrackCard(skill.transform, abilityBox);
        }

        internal void ShowCooldown(Sprite icon, float remaining, float duration, bool available,
            UnityEngine.InputSystem.Key key = UnityEngine.InputSystem.Key.Q)
        {
            bool show = available && duration > 0 && icon != null;
            skillIcon.enabled = icon != null;
            skillIcon.sprite = icon;
            keycap.enabled = keyLabel.enabled = cooldownTrack.enabled = cooldownFill.enabled = show;
            if (show && shownKey != key)
            {
                shownKey = key;
                keyLabel.text = key.ToString();
            }
            bool active = show && remaining > 0f;
            if (!show || active) pulse = 0f;
            else if (cooling) pulse = .24f;
            else if (pulse > 0) pulse = Mathf.Max(0, pulse - Time.deltaTime);
            cooling = active;
            float fraction = show ? Mathf.Clamp01(1f - remaining / duration) : 0f;
            var bar = cooldownFill.rectTransform;
            if (bar.anchorMax.x != fraction)
            {
                bar.anchorMax = new Vector2(fraction, 1f);
                float inset = Mathf.Min(4f, cooldownTrack.rectTransform.rect.width * fraction * .5f);
                bar.sizeDelta = new Vector2(-2f * inset, bar.sizeDelta.y);
            }
            cooldownFill.color = active ? new Color32(114, 223, 255, 255) : new Color32(121, 233, 192, 255);
            skillIcon.color = active ? new Color32(176, 195, 225, 255) : Color.white;
            float scale = pulse > 0f ? 1f + .1f * Mathf.Sin(Mathf.PI * pulse / .24f) : 1f;
            if (skillIcon.transform.localScale.x != scale) skillIcon.transform.localScale = Vector3.one * scale;
        }

        internal string SkillCaption(string text)
        {
            if (text == lastSkillText) return caption;
            lastSkillText = text;
            caption = text != null && text.StartsWith("[Q] ", System.StringComparison.Ordinal)
                ? text.Substring(text.Length > 4 && text[4] == ' ' ? 5 : 4) : text;
            return caption;
        }

        private void UpdateAbility(DreamDreamGame game)
        {
            if (arena == "Domino" || !abilityBox.activeSelf) return;
            var local = game.LocalCharacter;
            if (solo != null && solo == game.Solo) skill.text = SkillCaption(solo.AbilityText);
            if (arena == "Climbing")
            {
                ShowCooldown(waypoint, 0, 0, false);
                return;
            }
            bool angel = local != null && local.GetRace() == 1;
            bool swarm = arena == "CockroachesSea";
            var icon = swarm ? (angel ? purify : split) : (angel ? tileLight : tileDark);
            var online = game.Online;
            var member = online?.GetMember(online.LocalId);
            bool playing = online != null ? online.Playing && member != null : solo != null && solo == game.Solo;
            ShowCooldown(local != null ? icon : null, member?.Cooldown ?? solo?.LocalCooldown ?? 0f,
                swarm && angel ? 10f : 8f, playing && local != null && !local.IsDead);
        }

        private void TrackCard(Transform item, GameObject area = null)
        {
            if (item == null) return;
            if (!item.TryGetComponent(out CanvasGroup group)) group = item.gameObject.AddComponent<CanvasGroup>();
            cards.Add(((RectTransform)(area != null ? area.transform : item), group, group.alpha));
        }

        private void RevealPlayer(Vector3 position)
        {
            Vector3 point = view.WorldToScreenPoint(position + Vector3.up * 0.55f);
            float halfHeight = view.orthographic ? view.orthographicSize :
                Mathf.Max(0.01f, point.z) * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float margin = view.pixelHeight * 0.45f / halfHeight;
            foreach (var card in cards)
            {
                if (!card.group.isActiveAndEnabled) continue;
                card.panel.GetWorldCorners(corners);
                bool overlap = point.z > 0 && point.x >= corners[0].x - margin && point.x <= corners[2].x + margin &&
                               point.y >= corners[0].y - margin && point.y <= corners[2].y + margin;
                float alpha = overlap ? card.alpha * 0.18f : card.alpha;
                if (card.group.alpha != alpha)
                    card.group.alpha = Mathf.MoveTowards(card.group.alpha, alpha, 10f * Time.unscaledDeltaTime);
            }
        }

        private void OnDisable()
        {
            foreach (var card in cards)
                if (card.group != null) card.group.alpha = card.alpha;
        }

        private void LateUpdate()
        {
            var game = DreamDreamGame.Active;
            if (game == null) return;
            if (view == null) view = Camera.main;
            if (game.LocalCharacter != null)
            {
                emblem.sprite = game.LocalCharacter.GetRace() == 2 ? dusk : dawn;
                if (view != null) RevealPlayer(game.LocalCharacter.transform.position);
            }
            UpdateAbility(game);
            if (solo == null || solo != game.Solo) return;
            if (view == null) return;
            var players = game.GetCharacters();
            if (players.Count < 2 || players[1] == null) return;
            var rival = players[1];
            Vector3 pos = view.WorldToScreenPoint(rival.transform.position + Vector3.up * 2.7f);
            bool visible = !rival.IsDead && pos.z > 0 && view.pixelRect.Contains(pos) &&
                global::Script.Map.ArenaCameraFollow.Visible(view, rival.transform.position);
            rivalName.enabled = visible;
            if (visible)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, pos, null, out var point);
                rivalName.rectTransform.anchoredPosition = point;
                rivalName.text = rival.name;
            }
            rivalPlate.Place(rivalName, solo.LocalSide == 1 ? dusk : dawn, rival.IsDead,
                solo.LocalSide == 1 ? new Color(1f,.65f,.78f) : new Color(.56f,.92f,1f));
        }
    }
}
