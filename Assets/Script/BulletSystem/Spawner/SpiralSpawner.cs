using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 螺旋发射器：每波发射 arms 条“旋臂”，并随波次持续旋转，形成螺旋弹幕。
    /// 本质是带自旋的多路环形发射，通过 spinPerWave 控制旋转速度。
    /// </summary>
    public class SpiralSpawner : ISpawner
    {
        [SerializeField] private int arms = 1;   // 旋臂数量（同时喷出的方向数）

        protected override void Init()
        {
            if (arms < 1)
            {
                arms = 1;
            }
        }

        protected override void FireWave(int waveIndex)
        {
            Vector3 origin = GetOriginPosition();
            float spin = baseAngle + spinPerWave * waveIndex;
            float armStep = 360f / arms;

            for (int a = 0; a < arms; a++)
            {
                float angle = spin + armStep * a;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * transform.forward;
                Vector3 pos = origin + dir * radius;
                SpawnBullet(pos, dir);
            }
        }
    }
}
