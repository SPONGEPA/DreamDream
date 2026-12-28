using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Script.Map.Climbing
{
    public class ClimbingRuleHandler : MapRuleHandler
    {
        private readonly int[] completed = new int[3];
        private Transform trail, highlight;
        private float left;
        public bool Racing => trail != null;
        public int Total => trail.childCount;
        public int Reached(int race) => completed[race];
        public Vector3 Next(int race) => trail.GetChild(Mathf.Min(completed[race], Total - 1)).position;
        public string Progress => $"剩余 {Mathf.CeilToInt(left)} 秒   天使 {completed[1]}/{Total}   恶魔 {completed[2]}/{Total}";

        public override void OnMapBegin()
        {
            if (DreamDreamGame.Active?.Solo == null) return;
            var prefab = Resources.Load<GameObject>("Prefab/Map/Climbing/SummitTrail");
            if (prefab == null) throw new InvalidOperationException("攀爬地图缺少星台路线");
            var course = Object.Instantiate(prefab).transform;
            trail = course.Find("Trail");
            highlight = course.Find("NextRing");
            if (trail == null || trail.childCount == 0 || highlight == null) throw new InvalidOperationException("星台或指引光环未绑定");
            completed[1] = completed[2] = 0;
            left = 90f;
            highlight.position = Next(1);
        }

        public override void OnMapUpdate()
        {
            if (!Racing || left <= 0) return;
            left = Mathf.Max(0, left - Time.deltaTime);
            foreach (var player in DreamDreamGame.Active.GetCharacters())
            {
                if (player == null || player.IsDead) continue;
                int race = player.GetRace();
                if (completed[race] >= Total) continue;
                var delta = player.transform.position - Next(race);
                delta.y = 0;
                if (delta.sqrMagnitude > 1.8f * 1.8f) continue;
                completed[race]++;
                if (player.IsLocalPlayer) highlight.position = Next(race);
            }
        }

        public override int CheckMission()
        {
            if (!Racing || (left > 0 && completed[1] < Total && completed[2] < Total)) return 0;
            return completed[1] == completed[2] ? -1 : completed[1] > completed[2] ? 1 : 2;
        }
    }
}
