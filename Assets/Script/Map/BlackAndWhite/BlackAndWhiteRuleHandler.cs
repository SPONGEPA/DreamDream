using System;
using DreamNet;
using Script.Charactor;
using UnityEngine;

namespace Script.Map.BlackAndWhite
{
    public class BlackAndWhiteRuleHandler : MapRuleHandler, Script.Charactor.Pattern.IWarningField
    {
        public Rect WarningBounds => new Rect(_corner.x, _corner.y, Columns * Step, Rows * Step);
        public const int Columns = SceneRules.TileColumns, Rows = SceneRules.TileRows, CellCount = SceneRules.TileCount;
        private const float Step = 2f;
        private readonly Renderer[] _cells = new Renderer[CellCount];
        private BlackAndWhiteScore _score;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private Vector2 _corner;
        private bool _ready;
        private bool _replica;
        private Script.Dreamer.PatternDreamer _dreamer;
        internal float PatternTime => _dreamer != null ? _dreamer.TimelineTime : 0f;

        public int White => _score?.White ?? 0;
        public int Black => _score?.Black ?? 0;
        public float Remaining
        {
            get => _score?.Remaining ?? 0f;
            private set => _score.Remaining = value;
        }
        public string Progress => $"剩余 {Mathf.CeilToInt(Remaining)} 秒    白 {White}    黑 {Black}    未占 {CellCount - White - Black}";
        public int OwnerAt(int index) => _score?.OwnerAt(index) ?? 0;
        internal Vector3 CenterOf(int index) => _cells[index].transform.position;

        public override void OnMapBegin()
        {
            _ready = false;
            _replica = DreamDreamGame.Active?.IsReplica == true;
            var root = GameObject.Find("lattices")?.transform;
            if (root == null || root.childCount != CellCount)
                throw new InvalidOperationException($"黑白块场地需要 {CellCount} 个原始格子，实际 {root?.childCount ?? 0}");
            Vector2 first = Vector2.positiveInfinity;
            Array.Clear(_cells, 0, CellCount);
            _score = new BlackAndWhiteScore(Paint);
            for (int i = 0; i < CellCount; i++)
            {
                var center = root.GetChild(i).position;
                first = Vector2.Min(first, new Vector2(center.x, center.z));
            }
            _corner = first - Vector2.one * (Step / 2);
            for (int i = 0; i < CellCount; i++)
            {
                Transform cell = root.GetChild(i);
                int index = CellAt(cell.position);
                if (index < 0 || _cells[index] != null || !cell.TryGetComponent(out Renderer renderer))
                    throw new InvalidOperationException($"黑白块格子布局异常：{cell.name} @ {cell.position}");
                _cells[index] = renderer;
                Paint(index, 0);
            }
            _dreamer = root.root.GetComponentInChildren<Script.Dreamer.PatternDreamer>();
            if (_dreamer != null)
            {
                _dreamer.Begin(DreamDreamGame.Active);
                _dreamer.Present(Remaining);
            }
            _ready = true;
        }

        public int CellAt(Vector3 world)
        {
            int x = Mathf.FloorToInt((world.x - _corner.x) / Step);
            int z = Mathf.FloorToInt((world.z - _corner.y) / Step);
            return x >= 0 && x < Columns && z >= 0 && z < Rows ? z * Columns + x : -1;
        }

        internal bool ClaimArea(ICharacter player)
        {
            if (!_ready || _replica || player == null || player.IsDead) return false;
            return _score.Claim(CellAt(player.transform.position), player.GetRace(), true);
        }

        public override void OnMapUpdate()
        {
            if (!_ready || _replica || Remaining <= 0) return;
            var game = DreamDreamGame.Active;
            var characters = game?.GetCharacters();
            if (characters == null) return;
            foreach (var player in characters)
            {
                if (player == null || player.IsDead) continue;
                _score.Claim(CellAt(player.transform.position), player.GetRace());
            }
            _score.Advance(Time.deltaTime);
            if (_dreamer != null && Remaining > 0f && characters.Count > 0)
            {
                _dreamer.Present(Remaining);
                _dreamer.Tick(game, Time.deltaTime);
            }
        }

        private void Paint(int index, byte side)
        {
            var renderer = _cells[index];
            var color = side == 1 ? Color.white : side == 2 ? new Color(0.045f, 0.05f, 0.08f) :
                ((index % Columns + index / Columns) % 2 == 0 ? new Color(0.31f, 0.45f, 0.66f) : new Color(0.41f, 0.56f, 0.77f));
            renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, color);
            _block.SetColor(Tint, color);
            renderer.SetPropertyBlock(_block);
        }

        internal void ApplyReplica(float remaining, byte[] owners, float patternTime = 0f)
        {
            if (!_replica || !_ready) return;
            Remaining = remaining;
            if (_dreamer != null) _dreamer.Present(remaining, patternTime);
            for (int i = 0; i < CellCount; i++) _score.SetOwner(i, owners[i]);
        }

        public override int CheckMission()
        {
            return _ready && !_replica ? _score.CheckMission() : 0;
        }
    }
}
