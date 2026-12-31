using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    /// <summary>发射形状。</summary>
    public enum EmitShape
    {
        Single,   // 单发
        Ring,     // 环形（360° 均匀）
        Fan,      // 扇形（angleRange 张角内均匀）
        Line,     // 直线阵列（同方向，横向排开）
        Grid      // 矩阵阵列（rows x cols 的发射点，同方向）
    }

    public enum EmitLayerType
    {
        [InspectorName("普通弹幕")] Projectile,
        [InspectorName("预警攻击")] WarningAttack
    }

    public enum WarningAnchor
    {
        [InspectorName("锁定玩家")] LockPlayer,
        [InspectorName("随机")] Random,
        [InspectorName("固定位置")] Fixed
    }

    public interface IWarningField
    {
        Rect WarningBounds { get; }
    }

    public interface IVisualEmitter
    {
        Vector3 VisualOrigin(Vector3 origin);
    }

    public interface IPhysicalProjectileField
    {
        void GroundSegment(Vector3 from, Vector3 to, ref int lastCell);
    }

    public enum EmitAnchor
    {
        [InspectorName("发射器")] Emitter,
        [InspectorName("每位存活玩家 · 锁定落点")] EachPlayer
    }

    public readonly struct PatternArea
    {
        public readonly Vector3 Center;
        public readonly DreamNet.AreaRange Range;
        public float Radius => Range.Radius;
        public readonly float WarningSeconds, StartDelay;
        public readonly int Damage, Belong;

        public PatternArea(Vector3 center, EmitLayer layer, int sequence = 0)
            : this(center, layer, sequence, layer.ResolveRange(Quaternion.identity)) { }

        internal PatternArea(Vector3 center, EmitLayer layer, int sequence, DreamNet.AreaRange range)
        {
            Center = center;
            Range = range;
            StartDelay = sequence * Mathf.Max(0f, layer.warningInterval);
            WarningSeconds = Mathf.Clamp(layer.warningSeconds, 0.1f, DreamNet.BattleFrame.MaxAreaDuration);
            Damage = Mathf.Max(0, layer.areaDamage);
            Belong = layer.belong;
        }
    }

    /// <summary>一次发射解算出的单颗子弹：出生点 + 方向。</summary>
    public struct BulletShot
    {
        public Vector3 position;
        public Vector3 direction;

        public readonly EmitLayer layer;

        public BulletShot(Vector3 position, Vector3 direction, EmitLayer layer = null)
        {
            this.position = position;
            this.direction = direction;
            this.layer = layer;
        }
    }

    /// <summary>
    /// 弹幕层：描述“发射点、发射方向、发射矩阵、子弹数量、子弹类型”等一组可编辑数据。
    /// 一个 <see cref="BulletPatternData"/> 可以叠加多层，组合出复杂弹幕。
    /// 所有几何解算围绕 Y 轴旋转（俯视/横版通用），与项目里 AngleAxis(Vector3.up) 的约定一致。
    /// </summary>
    [System.Serializable]
    public class EmitLayer : ISerializationCallbackReceiver
    {
        private const int LegacyCircleArea = 5;
        public const int MaxWarningsPerWave = 128;

        [Tooltip("图层名称，仅用于编辑器识别")]
        public string layerName = "Layer";
        [InspectorName("图层类型")] public EmitLayerType layerType = EmitLayerType.Projectile;
        [InspectorName("普通弹幕锚点")] public EmitAnchor anchor;

        [Header("抛射滚动")]
        [Range(0.1f, DreamNet.BattleFrame.MaxAreaDuration)] public float flightTime = 1.5f;
        [Min(0f)] public float arcHeight = 2.5f;
        [Range(0.1f, DreamNet.BattleFrame.MaxAreaRadius)] public float rollRadius = 0.8f;
        [Min(0f)] public float pushClearance = 0.2f;
        [Min(0)] public int landingDamage = 1;
        public bool sidePush = true;
        public bool shatterAtEdge = true;
        public bool showLandingWarning = true;

        [Header("物理弹幕")]
        [Tooltip("允许本层物理弹幕在接地时触发地图交互。")]
        public bool interactWithGround = true;

        [Header("预警攻击")]
        [InspectorName("范围模板"), Tooltip("留空使用本图层的作用半径。指定后使用模板中的形状和尺寸。")]
        public WarningRangeTemplate rangeTemplate;
        [InspectorName("范围朝向（度）"), Range(-180f, 180f)] public float rangeYaw;
        [InspectorName("朝向相对发射器")] public bool rangeFollowsEmitter;
        [InspectorName("位置锚点")] public WarningAnchor warningAnchor;
        [InspectorName("固定位置")] public Vector3 fixedPosition;
        [InspectorName("相对发射器")] public bool relativeToEmitter;
        [InspectorName("优先使用地图边界")] public bool useMapBounds = true;
        [InspectorName("随机范围（世界 XZ）")] public Rect randomBounds = new Rect(-8f, -5f, 16f, 10f);
        [Min(0f), InspectorName("随机偏移半径")] public float randomOffsetRadius;
        [Range(1, MaxWarningsPerWave), InspectorName("每波预警攻击个数")] public int warningCount = 1;
        [Min(0f), InspectorName("多预警间隔（秒）")] public float warningInterval = 0.2f;
        [InspectorName("预警特效")] public GameObject warningEffect;
        [InspectorName("生效特效")] public GameObject impactEffect;

        public bool IsWarning => layerType == EmitLayerType.WarningAttack;
        public bool UsesPlayers => IsWarning ? warningAnchor == WarningAnchor.LockPlayer : anchor == EmitAnchor.EachPlayer;
        public int WarningCount => Mathf.Clamp(warningCount, 1, MaxWarningsPerWave);

        public void OnBeforeSerialize() { }

        public void OnAfterDeserialize()
        {
            if (warningCount <= 0)
            {
                warningCount = 1;
                warningInterval = 0.2f;
                useMapBounds = true;
                randomBounds = new Rect(-8f, -5f, 16f, 10f);
            }
            if ((int)shape != LegacyCircleArea) return;
            layerType = EmitLayerType.WarningAttack;
            warningAnchor = anchor == EmitAnchor.EachPlayer ? WarningAnchor.LockPlayer : WarningAnchor.Fixed;
            relativeToEmitter = anchor == EmitAnchor.Emitter;
            warningCount = 1;
            warningInterval = 0.2f;
            shape = EmitShape.Ring;
        }

        [Range(0.1f, DreamNet.BattleFrame.MaxAreaRadius)] public float areaRadius = 1.8f;
        [Min(0.1f)] public float warningSeconds = 1.5f;
        [Min(0)] public int areaDamage = 12;

        [Header("子弹类型")]
        [Tooltip("大于 0 使用配置表，0 使用下方预制体。")]
        [Min(0)] public int bulletId;
        [Tooltip("存续秒数，0 使用原子弹的回收规则。")]
        [Min(0f)] public float lifetime;
        [Tooltip("子弹预制体（必须是已注册到对象池的 IBullet）")]
        public IBullet bulletPrefab;
        [Tooltip("速度覆盖，<=0 时使用子弹自身速度")]
        public float speedOverride = -1f;
        [Tooltip("归属阵营")]
        public int belong = 0;

        [Header("发射形状与数量")]
        public EmitShape shape = EmitShape.Ring;
        [Tooltip("子弹数量（Single 忽略；Grid 使用 rows*cols）")]
        public int count = 8;
        [Tooltip("Grid 行数")]
        public int rows = 1;
        [Tooltip("Grid 列数")]
        public int cols = 1;

        [Header("发射点")]
        [Tooltip("相对锚点的局部偏移；玩家锚点使用玩家 XZ 和发射器高度。")]
        public Vector3 originOffset = Vector3.zero;
        [Tooltip("出生点相对基准点沿方向外扩的半径")]
        public float radius = 0f;
        [Tooltip("Line/Grid 阵列的间距")]
        public float spacing = 0.5f;

        [Header("发射方向 / 角度")]
        [Tooltip("基础朝向角（绕 Y 轴，度）")]
        public float baseAngle = 0f;
        [Tooltip("Fan 的总张角（度）")]
        public float angleRange = 60f;
        [Tooltip("每波额外旋转（度），做旋转/螺旋弹幕")]
        public float spinPerWave = 0f;

        /// <summary>
        /// 解算这一层在指定基准位姿、指定波次下要发射的所有子弹。
        /// </summary>
        public void GenerateShots(Vector3 originPos, Quaternion originRot, int waveIndex, List<BulletShot> output)
        {
            if (IsWarning) return;
            Vector3 basePos = originPos + originRot * originOffset;
            Vector3 forward = originRot * Vector3.forward;
            Vector3 right = originRot * Vector3.right;
            float spin = baseAngle + spinPerWave * waveIndex;

            switch (shape)
            {
                case EmitShape.Single:
                {
                    Vector3 dir = Quaternion.AngleAxis(spin, Vector3.up) * forward;
                    output.Add(new BulletShot(basePos + dir * radius, dir, this));
                    break;
                }

                case EmitShape.Ring:
                {
                    int n = Mathf.Max(1, count);
                    float step = 360f / n;
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 dir = Quaternion.AngleAxis(spin + step * i, Vector3.up) * forward;
                        output.Add(new BulletShot(basePos + dir * radius, dir, this));
                    }
                    break;
                }

                case EmitShape.Fan:
                {
                    int n = Mathf.Max(1, count);
                    for (int i = 0; i < n; i++)
                    {
                        float t = n == 1 ? 0.5f : (float)i / (n - 1);
                        float angle = spin - angleRange * 0.5f + angleRange * t;
                        Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                        output.Add(new BulletShot(basePos + dir * radius, dir, this));
                    }
                    break;
                }

                case EmitShape.Line:
                {
                    int n = Mathf.Max(1, count);
                    Vector3 dir = Quaternion.AngleAxis(spin, Vector3.up) * forward;
                    Vector3 sideDir = Quaternion.AngleAxis(spin, Vector3.up) * right;
                    for (int i = 0; i < n; i++)
                    {
                        float offset = (i - (n - 1) * 0.5f) * spacing;
                        Vector3 pos = basePos + sideDir * offset + dir * radius;
                        output.Add(new BulletShot(pos, dir, this));
                    }
                    break;
                }

                case EmitShape.Grid:
                {
                    int r = Mathf.Max(1, rows);
                    int c = Mathf.Max(1, cols);
                    Vector3 dir = Quaternion.AngleAxis(spin, Vector3.up) * forward;
                    Vector3 sideDir = Quaternion.AngleAxis(spin, Vector3.up) * right;
                    Vector3 fwdDir = dir;
                    for (int rr = 0; rr < r; rr++)
                    {
                        for (int cc = 0; cc < c; cc++)
                        {
                            float offX = (cc - (c - 1) * 0.5f) * spacing;
                            float offZ = (rr - (r - 1) * 0.5f) * spacing;
                            Vector3 pos = basePos + sideDir * offX + fwdDir * (offZ + radius);
                            output.Add(new BulletShot(pos, dir, this));
                        }
                    }
                    break;
                }
            }
        }

        public DreamNet.AreaRange ResolveRange(Quaternion rotation)
        {
            if (rangeTemplate == null) return DreamNet.AreaRange.Circle(WarningRangeTemplate.ClampRadius(areaRadius));
            float yaw = rangeYaw;
            if (rangeFollowsEmitter)
            {
                Vector3 forward = rotation * Vector3.forward;
                yaw += Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }
            return rangeTemplate.Resolve(yaw);
        }

        internal void GenerateWarnings(Vector3 origin, Quaternion rotation, IReadOnlyList<Vector3> players,
            Rect? field, System.Random random, int sequence, List<PatternArea> output)
        {
            var range = ResolveRange(rotation);
            Vector3 offset = rotation * originOffset;
            if (warningAnchor == WarningAnchor.LockPlayer)
            {
                if (players == null) return;
                for (int i = 0; i < players.Count; i++)
                {
                    Vector3 p = players[i];
                    p.y = origin.y;
                    output.Add(new PatternArea(p + offset + Jitter(random), this, sequence, range));
                }
                return;
            }

            Vector3 point;
            if (warningAnchor == WarningAnchor.Random)
            {
                Rect bounds = useMapBounds && field.HasValue ? field.Value : randomBounds;
                Rect footprint = WarningGeometry.Bounds(range);
                float x = Mathf.Max(0f, (Mathf.Abs(bounds.width) - footprint.width) * 0.5f);
                float z = Mathf.Max(0f, (Mathf.Abs(bounds.height) - footprint.height) * 0.5f);
                Vector2 center = bounds.center - footprint.center;
                point = new Vector3(center.x + (2f * (float)random.NextDouble() - 1f) * x, origin.y,
                    center.y + (2f * (float)random.NextDouble() - 1f) * z) + offset + Jitter(random);
                point.x = Mathf.Clamp(point.x, center.x - x, center.x + x);
                point.z = Mathf.Clamp(point.z, center.y - z, center.y + z);
            }
            else
            {
                point = relativeToEmitter ? origin + rotation * fixedPosition : fixedPosition;
                point += offset + Jitter(random);
            }
            output.Add(new PatternArea(point, this, sequence, range));
        }

        private Vector3 Jitter(System.Random random)
        {
            if (randomOffsetRadius <= 0f) return Vector3.zero;
            float angle = 2f * Mathf.PI * (float)random.NextDouble();
            float distance = randomOffsetRadius * Mathf.Sqrt((float)random.NextDouble());
            return new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
        }

        /// <summary>该层单波发射的子弹总数（用于统计/预览）。</summary>
        public int GetShotCount()
        {
            if (IsWarning) return 0;
            switch (shape)
            {
                case EmitShape.Single: return 1;
                case EmitShape.Grid: return Mathf.Max(1, rows) * Mathf.Max(1, cols);
                default: return Mathf.Max(1, count);
            }
        }

        public float GetSpeed()
        {
            if (speedOverride > 0f)
            {
                return speedOverride;
            }
            return bulletPrefab != null ? bulletPrefab.GetSpeed() : 0f;
        }
    }
}
