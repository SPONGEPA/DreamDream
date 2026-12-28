using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 环形发射器：一波在 360° 内均匀发射 numberOfBullets 颗子弹。
    /// 配合 spinPerWave 可形成旋转/螺旋弹幕。
    /// </summary>
    public class RingSpawner : ISpawner
    {
        protected override void Init()
        {
            // 环形发射不依赖 directions 数组，运行时按角度计算方向。
        }

        protected override void FireWave(int waveIndex)
        {
            if (numberOfBullets <= 0)
            {
                return;
            }

            Vector3 origin = GetOriginPosition();
            float step = 360f / numberOfBullets;
            float startAngle = baseAngle + spinPerWave * waveIndex;

            for (int i = 0; i < numberOfBullets; i++)
            {
                float angle = startAngle + step * i;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * transform.forward;
                Vector3 pos = origin + dir * radius;
                SpawnBullet(pos, dir);
            }
        }
    }
}
