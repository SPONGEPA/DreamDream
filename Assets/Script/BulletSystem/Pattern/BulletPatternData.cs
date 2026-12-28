using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    /// <summary>
    /// 弹幕数据资产：把一整套弹幕（发射点、方向、矩阵、数量、类型、波次节奏等）
    /// 以数据形式保存下来，供 <see cref="PatternSpawner"/> 运行时读取，或供弹幕编辑器编辑。
    /// 可在 Project 面板右键 Create/Bullet/Bullet Pattern 创建，也可从弹幕编辑器窗口创建。
    /// </summary>
    [CreateAssetMenu(fileName = "BulletPattern", menuName = "Bullet/Bullet Pattern", order = 0)]
    public class BulletPatternData : ScriptableObject
    {
        [Header("整体节奏")]
        [Tooltip("首次发射延时（秒）")]
        public float delay = 0f;
        [Tooltip("发射频率（每秒几波）")]
        public float fireRate = 2f;
        [Tooltip("总波次")]
        public int waveCount = 1;
        [Tooltip("发射完是否循环")]
        public bool loop = false;

        [Header("弹幕图层（可叠加）")]
        public List<EmitLayer> layers = new List<EmitLayer>();

        public bool UsesPlayers
        {
            get
            {
                if (layers != null)
                    foreach (var layer in layers)
                        if (layer != null && layer.UsesPlayers) return true;
                return false;
            }
        }

        /// <summary>
        /// 解算某一波的所有子弹（合并所有图层）。
        /// </summary>
        public void GenerateWave(Vector3 originPos, Quaternion originRot, int waveIndex, List<BulletShot> output)
        {
            GenerateWave(originPos, originRot, waveIndex, null, output, null);
        }

        public void GenerateWave(Vector3 origin, Quaternion rotation, int waveIndex,
            IReadOnlyList<Vector3> players, List<BulletShot> shots, List<PatternArea> areas)
        {
            GenerateWave(origin, rotation, waveIndex, players, shots, areas, 0, null);
        }

        public void GenerateWave(Vector3 origin, Quaternion rotation, int waveIndex,
            IReadOnlyList<Vector3> players, List<BulletShot> shots, List<PatternArea> areas, int seed, Rect? field)
        {
            if (layers == null) return;
            System.Random random = null;
            foreach (var layer in layers)
            {
                if (layer == null) continue;
                if (layer.IsWarning)
                {
                    if (areas == null) continue;
                    random ??= new System.Random(unchecked(seed + 397 * waveIndex));
                    for (int i = 0; i < layer.WarningCount; i++)
                        layer.GenerateWarnings(origin, rotation, players, field, random, i, areas);
                }
                else if (layer.UsesPlayers)
                {
                    if (players == null) continue;
                    foreach (var player in players) layer.GenerateShots(player, rotation, waveIndex, shots);
                }
                else layer.GenerateShots(origin, rotation, waveIndex, shots);
            }
        }

        /// <summary>单波子弹总数（所有图层求和）。</summary>
        public int GetShotCountPerWave()
        {
            int total = 0;
            if (layers != null)
            {
                for (int i = 0; i < layers.Count; i++)
                {
                    if (layers[i] != null)
                    {
                        total += layers[i].GetShotCount();
                    }
                }
            }
            return total;
        }
    }
}
