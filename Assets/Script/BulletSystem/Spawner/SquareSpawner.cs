using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 四方向发射器：沿右/左/上/下四条边均匀排布子弹（原始示例的重构版）。
    /// 现在复用 ISpawner 的发射循环，只需实现 Init 与 FireWave。
    /// </summary>
    public class SquareSpawner : ISpawner
    {
        [SerializeField] private float spacing = 0.5f;  // 同一条边上相邻子弹的间隔

        protected override void Init()
        {
            // 初始化四个发射方向
            directions = new[]
            {
                Vector3.right,   // 右
                Vector3.left,    // 左
                Vector3.forward, // 前
                Vector3.back     // 后
            };
        }

        protected override void FireWave(int waveIndex)
        {
            Vector3 origin = GetOriginPosition();
            for (int i = 0; i < numberOfBullets; i++)
            {
                for (int j = 0; j < directions.Length; j++)
                {
                    Vector3 dir = directions[j];
                    Vector3 pos = origin + dir * (radius + i * spacing);
                    SpawnBullet(pos, dir);
                }
            }
        }
    }
}
