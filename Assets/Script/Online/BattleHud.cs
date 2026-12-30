using System;
using UnityEngine;
using UnityEngine.UI;

namespace DreamNet
{
    internal sealed class BattleHud
    {
        private readonly OnlineBattle _battle;
        private readonly RectTransform _canvas;
        private readonly Camera _camera;
        private readonly Script.Map.ArenaCameraFollow _follow;
        private readonly Font _font;
        private readonly Text _message, _skill;
        private readonly Script.IManager.BattlePanel _panel;
        private readonly Text[] _names = new Text[Match.Capacity];
        private static readonly Color Angel = new Color(0.55f, 0.94f, 1f);
        private static readonly Color Demon = new Color(1f, 0.58f, 0.73f);

        internal BattleHud(OnlineBattle battle)
        {
            _battle = battle;
            _camera = Camera.main;
            _canvas = GameObject.Find("Canvas")?.GetComponent<RectTransform>();
            if (_camera == null || _canvas == null) throw new InvalidOperationException("战斗场景缺少原摄像机或 HUD");
            _panel = _canvas.GetComponent<Script.IManager.BattlePanel>();
            _font = GameObject.Find("missionIntroduceUI")?.GetComponent<Text>()?.font;
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var topRight = new Vector2(1, 1);
            _message = Make("onlineStatus", topRight, new Vector2(-40, -36), 24, TextAnchor.UpperRight);
            if (battle.Map != Arena.Domino)
                _skill = Make("onlineSkill", Vector2.zero, new Vector2(40, 48), 23, TextAnchor.LowerLeft);
            foreach (Runner seat in battle.Players)
            {
                var name = Make("onlineName" + seat.Id, new Vector2(0.5f, 0.5f), Vector2.zero, 20, TextAnchor.MiddleCenter);
                name.color = seat.Team == Side.Angel ? Angel : Demon;
                _names[seat.Id - 1] = name;
            }
            _follow = _camera.GetComponent<Script.Map.ArenaCameraFollow>();
            if (_follow != null) _follow.AfterFollow += PositionNames;
        }

        internal void Close()
        {
            if (_follow != null) _follow.AfterFollow -= PositionNames;
        }

        private Text Make(string name, Vector2 anchor, Vector2 position, int size, TextAnchor alignment)
        {
            var saved = _canvas.Find("BattlePanel/" + name)?.GetComponent<Text>();
            if (saved != null) return saved;
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var text = go.GetComponent<Text>();
            var rect = text.rectTransform;
            rect.SetParent(_canvas, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(720, 84);
            text.font = _font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.supportRichText = false;
            text.raycastTarget = false;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.95f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        internal void Refresh(bool loading, bool confirming)
        {
            var local = _battle.GetMember(_battle.LocalId).Character;
            Side team = (Side)local.GetRace();
            _message.color = confirming ? new Color32(255, 224, 116, 255) : team == Side.Angel ? Angel : Demon;
            if (_panel != null)
                _panel.signalIcon.sprite = confirming ? _panel.exit : loading ? _panel.waiting : _panel.controls;
            string tip = loading ? "等待所有玩家载入场景…" : _camera != null && !_camera.orthographic
                ? "WASD 移动  鼠标转向瞄准  左键射击  Esc 退出"
                : "WASD 移动    鼠标瞄准    左键射击    Esc 退出";
            if (confirming) tip = _battle.IsHost ? "再按 Esc 取消本局并返回房间" : "再按 Esc 离开房间，本局将取消";
            _message.text = $"P{_battle.LocalId}  ·  {Labels.Team(team)}  /  {_battle.Players.Count} 人\n{tip}";
            if (_skill != null) _skill.text = _panel != null ? _panel.SkillCaption(_battle.SkillStatus) : _battle.SkillStatus;
            foreach (Runner seat in _battle.Players)
            {
                var player = _battle.GetMember(seat.Id).Character;
                var name = _names[seat.Id - 1];
                string id = seat.Id == _battle.LocalId ? "我" : $"P{seat.Id}  {seat.Name}";
                name.text = player.IsDead ? id + " · 倒地" : $"{id}   {Mathf.Max(0, player.GetHP())}";
            }
            if (_follow == null || !_follow.isActiveAndEnabled) PositionNames();
        }

        private void PositionNames()
        {
            foreach (Runner seat in _battle.Players)
            {
                var player = _battle.GetMember(seat.Id).Character;
                var name = _names[seat.Id - 1];
                var screen = _camera.WorldToScreenPoint(player.transform.position + Vector3.up * 2f);
                name.enabled = screen.z > 0 && _camera.pixelRect.Contains(screen) &&
                    (seat.Id == _battle.LocalId || Script.Map.ArenaCameraFollow.Visible(_camera, player.transform.position));
                if (name.enabled)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, screen, null, out Vector2 point);
                    name.rectTransform.anchoredPosition = point + Vector2.up * 16;
                }
                if (_panel != null)
                {
                    bool angel = seat.Team == Side.Angel;
                    _panel.onlinePlates[seat.Id - 1].Place(name, angel ? _panel.dawn : _panel.dusk,
                        player.IsDead, angel ? Angel : Demon);
                }
            }
        }
    }
}
