using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 多米诺关卡的协程宿主。
    ///
    /// <see cref="DominoRuleHandler"/> 是纯 C# 类（<see cref="MapRuleHandler"/> 的子类），
    /// 不能自己开协程；连锁演出、延迟链式推倒这类需要「等一会儿」的逻辑都挂到本组件上。
    /// 项目约定只用协程、不引入 Job System（策划案 §6.5.5）。
    /// </summary>
    public class DominoRuntimeHost : MonoBehaviour
    {
        /// <summary>场景里的唯一实例，由规则处理器在 OnMapBegin 创建。</summary>
        public static DominoRuntimeHost Instance { get; private set; }

        public static DominoRuntimeHost Create()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("DominoRuntimeHost");
            Instance = go.AddComponent<DominoRuntimeHost>();
            return Instance;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
