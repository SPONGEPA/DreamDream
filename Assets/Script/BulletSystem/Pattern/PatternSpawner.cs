using System.Collections;
using System.Collections.Generic;
using Script.Charactor.Pattern;
using UnityEngine;

namespace Script.Charactor
{
    public class PatternSpawner : ISpawner
    {
        [Header("弹幕数据")]
        [SerializeField] private BulletPatternData pattern;
        [Tooltip("仅供场景预览，正式对局在每波开始时读取存活角色的位置。")]
        [SerializeField] private Transform previewPlayer;

        private readonly List<BulletShot> m_ShotBuffer = new List<BulletShot>(256);
        private readonly Vector3[] m_PreviewTargets = new Vector3[1];
        private DreamDreamGame m_Battle;

        public BulletPatternData Pattern
        {
            get => pattern;
            set
            {
                bool restart = m_IsSpawning;
                if (restart) StopSpawn();
                pattern = value;
                Init();
                if (restart && pattern != null && isActiveAndEnabled) BeginSpawn();
            }
        }

        protected override void Init()
        {
            if (pattern == null) return;
            Delay = pattern.delay;
            fireRate = pattern.fireRate;
            waveNum = Mathf.Max(1, pattern.waveCount);
            loop = pattern.loop;
        }

        protected override IEnumerator SpawnRoutine()
        {
            Init();
            m_Battle = standaloneTest ? null : DreamDreamGame.Active;
            return m_Battle == null ? base.SpawnRoutine() : PlayInBattle();
        }

        private IEnumerator PlayInBattle()
        {
            m_IsSpawning = true;
            var clock = new PatternClock();
            clock.Begin(pattern);
            while (clock.Playing && m_Battle.Initialized && !m_Battle.IsReplica)
            {
                if ((m_Battle.Online == null || m_Battle.Online.Playing) && clock.Next(Time.deltaTime, out int wave))
                    FireWave(wave);
                yield return null;
            }
            m_IsSpawning = false;
            m_SpawnRoutine = null;
            if (!clock.Playing) OnFinished?.Invoke();
        }

        private void OnDisable()
        {
            StopSpawn();
            m_Battle = null;
        }

        private Vector3[] PreviewTargets()
        {
            var p = previewPlayer == null ? transform.position + transform.right * 3f : previewPlayer.position;
            p.y = transform.position.y;
            m_PreviewTargets[0] = p;
            return m_PreviewTargets;
        }

        protected override void FireWave(int waveIndex)
        {
            if (pattern == null) return;
            if (m_Battle != null)
            {
                m_Battle.Patterns?.Emit(pattern, transform.position, transform.rotation, waveIndex);
                return;
            }

            m_ShotBuffer.Clear();
            pattern.GenerateWave(transform.position, transform.rotation, waveIndex, PreviewTargets(), m_ShotBuffer, null);
            foreach (var shot in m_ShotBuffer)
            {
                var layer = shot.layer;
                if (layer.bulletId == 0 && layer.bulletPrefab != null)
                    SpawnBulletWith(layer.bulletPrefab, shot.position, shot.direction, layer.GetSpeed(), layer.belong);
            }
        }

#if UNITY_EDITOR
        private readonly List<PatternArea> m_GizmoAreas = new List<PatternArea>();
        private readonly List<BulletShot> m_GizmoBuffer = new List<BulletShot>(256);

        private void OnDrawGizmosSelected()
        {
            if (pattern == null) return;
            m_GizmoBuffer.Clear();
            m_GizmoAreas.Clear();
            pattern.GenerateWave(transform.position, transform.rotation, 0, PreviewTargets(), m_GizmoBuffer, m_GizmoAreas);
            Gizmos.color = Color.cyan;
            foreach (var shot in m_GizmoBuffer)
            {
                Gizmos.DrawSphere(shot.position, 0.12f);
                Gizmos.DrawLine(shot.position, shot.position + shot.direction.normalized * 0.8f);
            }
            using (new UnityEditor.Handles.DrawingScope(new Color(1f, 0.5f, 0.1f)))
                foreach (var area in m_GizmoAreas)
                    WarningGeometry.DrawOutline(area.Range, 1f, (a, b) =>
                        UnityEditor.Handles.DrawLine(area.Center + new Vector3(a.x, 0f, a.y),
                            area.Center + new Vector3(b.x, 0f, b.y)));
        }
#endif
    }
}
