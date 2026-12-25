using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 单个角色/种族的任务进度追踪器。
    /// MapRuleHandler 在 OnMapUpdate / 事件里调用 <see cref="AddCount"/> / <see cref="AddSustainTime"/>
    /// 来推进进度，再通过 <see cref="Evaluate"/> 判断胜败。
    /// </summary>
    public class MissionTracker
    {
        public MissionConfig Config { get; }

        private float _count       = 0f;
        private float _sustainTime = 0f;
        private float _surviveTime = 0f;

        public float Count       => _count;
        public float SustainTime => _sustainTime;
        public float SurviveTime => _surviveTime;

        public MissionTracker(MissionConfig config)
        {
            Config = config;
        }

        /// <summary>修改计数器（击杀、收集、蟑螂数量等）。</summary>
        public void SetCount(float value)
        {
            _count = value;
            if (_count > 0f) _sustainTime = 0f; // 计数器不为零时重置维持时间
        }

        public void AddCount(float delta) => SetCount(_count + delta);

        /// <summary>每帧推进维持时间（计数器为 0 时才有意义）。</summary>
        public void TickSustain(float deltaTime)
        {
            if (_count <= 0f) _sustainTime += deltaTime;
        }

        /// <summary>每帧推进存活时间。</summary>
        public void TickSurvive(float deltaTime) => _surviveTime += deltaTime;

        /// <summary>
        /// 评估当前进度。
        /// 返回 1 = 该种族胜利，-1 = 该种族失败，0 = 继续。
        /// </summary>
        public int Evaluate()
        {
            // 失败条件优先
            if (Config.failValue >= 0f && _count >= Config.failValue)
                return -1;

            switch (Config.goalType)
            {
                case MissionGoalType.CountReach:
                    return _count >= Config.goalValue ? 1 : 0;

                case MissionGoalType.CountZeroSustain:
                    return (_count <= 0f && _sustainTime >= Config.goalValue) ? 1 : 0;

                case MissionGoalType.Survive:
                    return _surviveTime >= Config.goalValue ? 1 : 0;

                default:
                    return 0; // Custom 完全交给 Handler
            }
        }

        public string GetProgressText()
        {
            switch (Config.goalType)
            {
                case MissionGoalType.CountReach:
                    return $"{Config.description}：{_count} / {Config.goalValue}";
                case MissionGoalType.CountZeroSustain:
                    return $"{Config.description}：数量={_count}  清屏保持={_sustainTime:F1}s / {Config.goalValue}s";
                case MissionGoalType.Survive:
                    return $"{Config.description}：存活={_surviveTime:F1}s / {Config.goalValue}s";
                default:
                    return Config.description;
            }
        }
    }
}
