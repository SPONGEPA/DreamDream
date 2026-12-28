using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 扇形发射器：在 fanAngle 角度范围内、朝发射器前方均匀发射子弹（类似霰弹枪）。
    /// </summary>
    public class FanSpawner : ISpawner
    {
        [SerializeField] private float fanAngle = 60f;   // 扇形张角

        protected override void Init()
        {
        }

        protected override void FireWave(int waveIndex)
        {
            if (numberOfBullets <= 0)
            {
                return;
            }

            Vector3 origin = GetOriginPosition();
            float spin = baseAngle + spinPerWave * waveIndex;

            for (int i = 0; i < numberOfBullets; i++)
            {
                float t = numberOfBullets == 1 ? 0.5f : (float)i / (numberOfBullets - 1);
                float angle = spin - fanAngle * 0.5f + fanAngle * t;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * transform.forward;
                Vector3 pos = origin + dir * radius;
                SpawnBullet(pos, dir);
            }
        }
    }
}
