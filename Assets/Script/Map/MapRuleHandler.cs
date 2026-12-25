using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Script.Charactor;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 地图规则处理器抽象基类。
    ///
    /// 每张地图的独特逻辑（弹幕影响、胜负检查、环境更新）都继承此类实现。
    /// <see cref="IMap"/> 持有一个 Handler 实例，负责路由调用，本身保持轻薄。
    ///
    /// 弹幕影响分两个钩子：
    ///   <see cref="OnBulletSpawned"/> — 子弹刚生成时（修改初速/属性/外观）
    ///   <see cref="OnBulletUpdate"/>  — 每帧对活跃子弹施加持续效果（重力/折射/减速）
    /// </summary>
    public abstract class MapRuleHandler
    {
        /// <summary>当前地图配置，由 IMap 在构造后注入。</summary>
        public MapConfig Config { get; set; }

        /// <summary>所属地图，由 IMap 在构造后注入。用于回写任务进度。</summary>
        public IMap Owner { get; set; }

        /// <summary>把计数同步给所有任务追踪器，供 HUD 显示进度。</summary>
        /// <param name="count">当前计数（如场上蟑螂数量）</param>
        protected void SyncMissionCount(float count)
        {
            if (Config == null || Owner == null) return;

            foreach (MissionConfig mc in Config.missions)
            {
                Owner.GetMissionTracker(mc.race)?.SetCount(count);
            }
        }

        /// <summary>地图初始化（MapInit 阶段，场景尚未激活）。</summary>
        public virtual void OnMapInit() { }

        /// <summary>地图开始（MapBegin 阶段，所有 GameObject 已在场景中）。</summary>
        public virtual void OnMapBegin() { }

        /// <summary>每帧更新（地图逻辑帧，非 Unity Update，由 MapSystem 驱动）。</summary>
        public abstract void OnMapUpdate();

        /// <summary>
        /// 子弹刚生成时的钩子。可修改速度、方向、属性等。
        /// 默认不做任何处理。
        /// </summary>
        public virtual void OnBulletSpawned(IBullet bullet) { }

        /// <summary>
        /// 每帧对活跃子弹施加持续地图效果（重力/减速/折射等）。
        /// 默认不做任何处理。
        /// </summary>
        public virtual void OnBulletUpdate(IBullet bullet) { }

        /// <summary>
        /// 胜负检查。返回 0 表示对局继续，
        /// 返回正整数代表该种族获胜（与 DreamDreamGame.GameOver(race) 一致）。
        /// </summary>
        public abstract int CheckMission();

        /// <summary>难度设置。</summary>
        public virtual void SetDifficulty(MapDifficulty difficulty) { }

        // ── 玩法参数（MapConfigTable → handler 字段）──────────────────────

        /// <summary>
        /// 把 <see cref="MapConfig.parameters"/> 里配的值反射写回自己的 public 字段。
        /// 由 <see cref="IMap"/> 在注入 Config 之后、<see cref="OnMapInit"/> 之前调用一次。
        ///
        /// handler 没有 Inspector，这是策划能改到关卡数值的唯一入口，所以每条都打日志：
        /// 关卡表现和代码默认值不一致时，Console 里一眼能看出是哪一行改的。
        /// </summary>
        public void ApplyConfigParams()
        {
            if (Config?.parameters == null || Config.parameters.Count == 0) return;

            Type self = GetType();
            foreach (MapParam p in Config.parameters)
            {
                if (p == null || string.IsNullOrEmpty(p.field)) continue;

                FieldInfo f = self.GetField(p.field, BindingFlags.Public | BindingFlags.Instance);
                if (f == null)
                {
                    Debug.LogWarning($"[MapRuleHandler] {self.Name} 上没有名为 {p.field} 的 public 字段，" +
                                     "这条玩法参数被忽略。字段名请在 MapConfigTable 的下拉列表里选。");
                    continue;
                }

                if (!TryParseParam(p.value, f.FieldType, out object parsed))
                {
                    Debug.LogWarning($"[MapRuleHandler] {self.Name}.{p.field} 的值「{p.value}」" +
                                     $"解析不成 {f.FieldType.Name}，这条玩法参数被忽略。");
                    continue;
                }

                f.SetValue(this, parsed);
                Debug.Log($"[MapRuleHandler] {self.Name}.{p.field} = {p.value}（来自 MapConfigTable）");
            }
        }

        /// <summary>按目标类型解析参数文本。支持 float / int / bool / string / enum。</summary>
        public static bool TryParseParam(string text, Type type, out object value)
        {
            value = null;
            if (type == null) return false;
            text = text?.Trim() ?? "";

            if (type == typeof(string))
            {
                value = text;
                return true;
            }

            if (type == typeof(float))
            {
                bool ok = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f);
                value = f;
                return ok;
            }

            if (type == typeof(int))
            {
                bool ok = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i);
                value = i;
                return ok;
            }

            if (type == typeof(bool))
            {
                // 顺手认 1/0，策划表里这么填的很常见。
                if (text == "1") { value = true; return true; }
                if (text == "0") { value = false; return true; }
                bool ok = bool.TryParse(text, out bool b);
                value = b;
                return ok;
            }

            if (type.IsEnum)
            {
                try
                {
                    value = Enum.Parse(type, text, true);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// 列出某个 handler 类型上可配的字段：public 实例字段，且类型是参数系统认得的那几种。
        /// 编辑器的字段名下拉就是拿它生成的。
        /// </summary>
        public static List<FieldInfo> ListTunableFields(Type handlerType)
        {
            List<FieldInfo> result = new List<FieldInfo>();
            if (handlerType == null) return result;

            foreach (FieldInfo f in handlerType.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsInitOnly || f.IsLiteral) continue;
                Type t = f.FieldType;
                if (t == typeof(float) || t == typeof(int) || t == typeof(bool) || t == typeof(string) || t.IsEnum)
                {
                    result.Add(f);
                }
            }

            result.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        /// <summary>
        /// 按类全名找 handler 类型。<see cref="Type.GetType"/> 只认当前程序集，
        /// 所以找不到时要把所有已加载程序集扫一遍（handler 分散在 Runtime / 各地图程序集里）。
        /// 运行时与编辑器共用同一套解析，避免两边行为不一致。
        /// </summary>
        public static Type ResolveHandlerType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;

            Type t = Type.GetType(typeName);
            if (t != null) return t;

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = asm.GetType(typeName);
                if (t != null) return t;
            }

            return null;
        }
    }

    public enum MapDifficulty { Easy, Mid, Hard }
}
