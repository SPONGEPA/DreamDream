using System;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 单条任务配置，描述某个种族/角色在一张地图中的胜利/失败条件。
    /// </summary>
    [Serializable]
    public class MissionConfig
    {
        [Tooltip("目标种族（与 ICharacter.GetRace() 对应）。0 = 所有玩家共享此任务。")]
        public int race = 1;

        [Tooltip("任务描述（UI 展示文本）。")]
        [TextArea]
        public string description = "";

        [Tooltip("胜利目标类型。")]
        public MissionGoalType goalType = MissionGoalType.Custom;

        [Tooltip("胜利目标数值（例如：消灭蟑螂 0 只保持 10 秒、累计击杀数 20）。")]
        public float goalValue = 0f;

        [Tooltip("失败条件数值（例如：蟑螂超过 15 只则失败）。")]
        public float failValue = -1f;
    }

    public enum MissionGoalType
    {
        /// <summary>完全由 MapRuleHandler.CheckMission() 自定义判断。</summary>
        Custom = 0,
        /// <summary>指定计数器达到 goalValue。</summary>
        CountReach = 1,
        /// <summary>指定计数器降为 0 并维持 goalValue 秒。</summary>
        CountZeroSustain = 2,
        /// <summary>存活时间达到 goalValue 秒。</summary>
        Survive = 3,
    }
}
