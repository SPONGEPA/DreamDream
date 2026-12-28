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
        [SerializeField] internal Image easy, mid, hard;
        private Npc.SoloDuel solo;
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
            bool domino = map == "Domino";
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
            TrackCard(progressBox.transform);
            TrackCard(progress.transform, progressBox);
            TrackCard(dominoBox.transform);
            TrackCard(abilityBox.transform);
            TrackCard(dominoSkill.transform, abilityBox);
            TrackCard(skill.transform, abilityBox);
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
            float margin = view.pixelHeight * 0.45f / view.orthographicSize;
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
                if (view != null && view.orthographic) RevealPlayer(game.LocalCharacter.transform.position);
            }
            if (solo == null || solo != game.Solo) return;
            if (skill.isActiveAndEnabled) skill.text = solo.AbilityText;
            if (view == null) return;
            var players = game.GetCharacters();
            if (players.Count < 2 || players[1] == null) return;
            var rival = players[1];
            Vector3 pos = view.WorldToScreenPoint(rival.transform.position + Vector3.up * 2.7f);
            bool visible = !rival.IsDead && pos.z > 0 && pos.x > 0 && pos.x < Screen.width && pos.y > 0 && pos.y < Screen.height;
            rivalName.enabled = visible;
            if (!visible) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, pos, null, out var point);
            rivalName.rectTransform.anchoredPosition = point;
            rivalName.color = solo.LocalSide == 1 ? new Color(1f,.65f,.78f) : new Color(.56f,.92f,1f);
            rivalName.text = rival.name;
        }
    }
}
