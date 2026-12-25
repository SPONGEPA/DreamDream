using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 子弹工厂：按「子弹编号」构建并缓存一个 <see cref="DataBullet"/> 模板对象，
    /// 供对象池（BulletPool）作为 Instantiate 的原型使用。
    ///
    /// 为什么需要模板：BulletPool 在池空时会 <c>Instantiate(template.gameObject)</c>。
    /// 我们先在模板上 <see cref="DataBullet.Configure"/> 好配置（含加载好的模型引用），
    /// 这样池里克隆出来的每颗子弹都会自动带上正确的配置与表现。
    ///
    /// 模板对象常驻（DontDestroyOnLoad）且保持 inactive，避免自身参与游戏逻辑。
    /// </summary>
    public static class BulletFactory
    {
        /// <summary>配置未指定 basePrefabPath 时使用的默认基础预制体路径。</summary>
        public const string DefaultBasePrefabPath = "Prefab/Bullet/DataBulletBase";

        private static readonly Dictionary<int, DataBullet> _templates = new Dictionary<int, DataBullet>();

        /// <summary>获取（或首次构建）指定配置对应的子弹模板。</summary>
        public static DataBullet GetTemplate(BulletConfig config)
        {
            if (config == null)
            {
                return null;
            }

            if (_templates.TryGetValue(config.id, out DataBullet cached) && cached != null)
            {
                return cached;
            }

            string basePath = string.IsNullOrEmpty(config.basePrefabPath)
                ? DefaultBasePrefabPath
                : config.basePrefabPath;

            GameObject basePrefab = Resources.Load<GameObject>(basePath);
            if (basePrefab == null)
            {
                Debug.LogError($"[BulletFactory] 找不到子弹基础预制体：Resources/{basePath}（bulletName={config.bulletName}）");
                return null;
            }

            GameObject templateGo = Object.Instantiate(basePrefab);
            templateGo.name = $"[BulletTemplate] {config.bulletName}";
            Object.DontDestroyOnLoad(templateGo);
            templateGo.SetActive(false);

            DataBullet template = templateGo.GetComponent<DataBullet>();
            if (template == null)
            {
                Debug.LogError($"[BulletFactory] 基础预制体 {basePath} 上缺少 DataBullet 组件。");
                Object.Destroy(templateGo);
                return null;
            }

            template.Configure(config);
            _templates[config.id] = template;
            return template;
        }

        /// <summary>清空模板缓存（战斗结束/切场景时调用，避免持有已销毁对象）。</summary>
        public static void Clear()
        {
            foreach (KeyValuePair<int, DataBullet> pair in _templates)
            {
                if (pair.Value != null)
                {
                    Object.Destroy(pair.Value.gameObject);
                }
            }

            _templates.Clear();
        }
    }
}
