using System;
using UnityEngine;
using UnityEngine.UI;

namespace DreamNet
{
    public sealed class LobbySeat : MonoBehaviour
    {
        public GameObject Occupied;
        public Text Empty, Number, Nickname, Summary, Team, Status;
        public Color Angel, Demon, Gold, Muted;

        private int id, character, weapon;
        private bool mine, ready;
        private string nickname;
        private Side team;

        internal void Refresh(Runner player, int localId, Func<Runner, string> describe)
        {
            bool filled = player != null;
            if (Occupied.activeSelf != filled) Occupied.SetActive(filled);
            if (Empty.gameObject.activeSelf == filled) Empty.gameObject.SetActive(!filled);
            if (!filled)
            {
                id = 0;
                return;
            }

            // Snapshots may replace Runner even if nothing visible changed.
            bool local = player.Id == localId;
            if (id == player.Id && nickname == player.Name && mine == local && team == player.Team &&
                ready == player.Ready && character == player.CharacterId && weapon == player.WeaponId) return;
            id = player.Id;
            nickname = player.Name;
            mine = local;
            team = player.Team;
            ready = player.Ready;
            character = player.CharacterId;
            weapon = player.WeaponId;

            Number.text = "P" + id;
            Nickname.text = nickname + (mine ? "  ·  我" : "");
            Summary.text = describe(player);
            Team.text = Labels.Team(team);
            Number.color = Team.color = team == Side.Angel ? Angel : team == Side.Demon ? Demon : Muted;
            Status.text = id == 1 ? "房主" : ready ? "已准备" : "未准备";
            Status.color = id == 1 ? Gold : ready ? Angel : Muted;
        }
    }
}
