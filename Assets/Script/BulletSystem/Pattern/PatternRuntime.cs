using System.Collections.Generic;
using DreamNet;
using Script.Charactor.Bullet;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    public interface IPatternShotStrategy
    {
        void Spawn(IPatternShotContext context, BulletShot shot, int team, Vector3 origin);
    }

    public interface IPatternShotContext
    {
        Rect? Bounds { get; }
        Vector3 VisualOrigin(Vector3 origin);
        DataBullet Create(EmitLayer layer, Vector3 position, Quaternion rotation, int team);
        bool CanShowWarning(EmitLayer layer);
        void ShowWarning(EmitLayer layer, Vector3 center, float radius, float duration);
    }

    public sealed class PatternRuntime : IPatternShotContext
    {
        private const float ImpactSeconds = 0.25f;

        private struct TimedShot
        {
            public IBullet Bullet;
            public int SpawnId;
            public float Expires;
        }

        private struct Zone
        {
            public BattleFrame.Area State;
            public int Group, Damage, Belong;
            public float Time;
        }

        private struct Burst
        {
            public EmitLayer Layer;
            public UnityEngine.Playables.PlayableGraph? Graph;
            public Vector3 Origin;
            public Quaternion Rotation;
            public int Team, WarningEffect, ImpactEffect, Next, Count;
            public float Start, Interval;
        }

        internal event System.Action Releasing;

        private readonly DreamDreamGame _game;
        private readonly PatternEffects.Resolver _effects = new PatternEffects.Resolver();
        private readonly System.Random _random = new System.Random();
        private readonly List<Burst> _pending = new List<Burst>();
        private readonly List<Vector3> _players = new List<Vector3>(Match.Capacity);
        private readonly List<BulletShot> _shots = new List<BulletShot>(64);
        private readonly List<PatternArea> _areas = new List<PatternArea>();
        private readonly List<Zone> _zones = new List<Zone>();
        private readonly List<PatternAreaView> _views = new List<PatternAreaView>();
        private readonly List<TimedShot> _timed = new List<TimedShot>();
        private readonly HashSet<ICharacter> _hit = new HashSet<ICharacter>();
        private PatternAreaView _prefab;
        private int _nextId;
        private float _time;
        private bool _released, _overflow;

        internal PatternRuntime(DreamDreamGame game) => _game = game;

        private bool CanRun => !_released && _game.Initialized && !_game.IsReplica &&
                               (_game.Online == null || _game.Online.Playing);

        private static bool Alive(ICharacter actor) => actor != null && actor.isActiveAndEnabled &&
            !actor.IsDead && (actor.GetRace() == 1 || actor.GetRace() == 2);

        public void Emit(BulletPatternData pattern, Vector3 origin, Quaternion rotation, int waveIndex, int? belong = null)
            => Emit(pattern, origin, rotation, waveIndex, belong, null);

        internal void Emit(BulletPatternData pattern, Vector3 origin, Quaternion rotation, int waveIndex,
            int? belong, UnityEngine.Playables.PlayableGraph? graph)
        {
            if (!CanRun || pattern == null || pattern.layers == null) return;
            if (pattern.UsesPlayers) CollectPlayers(origin.y);
            _shots.Clear();
            pattern.GenerateWave(origin, rotation, waveIndex, _players, _shots, null);
            foreach (var shot in _shots) Spawn(shot, Mathf.Clamp(belong ?? shot.layer.belong, 0, 2), origin);

            foreach (var layer in pattern.layers)
            {
                if (layer == null || !layer.IsWarning) continue;
                var burst = new Burst
                {
                    Layer = layer, Graph = graph, Origin = origin, Rotation = rotation, Start = _time,
                    Team = Mathf.Clamp(belong ?? layer.belong, 0, 2),
                    WarningEffect = _effects.Register(layer.warningEffect, _game.Online != null),
                    ImpactEffect = _effects.Register(layer.impactEffect, _game.Online != null),
                    Count = layer.WarningCount, Interval = Mathf.Max(0f, layer.warningInterval)
                };
                FireDue(ref burst);
                if (burst.Next < burst.Count) _pending.Add(burst);
            }
        }

        private void CollectPlayers(float height)
        {
            _players.Clear();
            var actors = _game.GetCharacters();
            if (actors == null) return;
            foreach (var actor in actors)
            {
                if (!Alive(actor)) continue;
                Vector3 p = actor.transform.position;
                _players.Add(new Vector3(p.x, height, p.z));
            }
        }

        private void FireDue(ref Burst burst)
        {
            Rect? field = (_game.Rules as IWarningField)?.WarningBounds;
            while (burst.Next < burst.Count && burst.Start + burst.Next * burst.Interval <= _time + 0.00001f)
            {
                _areas.Clear();
                burst.Layer.GenerateWarnings(burst.Origin, burst.Rotation, _players, field, _random, burst.Next++, _areas);
                int group = _nextId + 1;
                foreach (var area in _areas)
                {
                    if (_zones.Count >= BattleFrame.MaxAreas)
                    {
                        if (!_overflow) Debug.LogWarning($"[Bullet Pattern] {burst.Layer.layerName} 超过 {BattleFrame.MaxAreas} 个同时预警，未显示的区域不结算。");
                        _overflow = true;
                        break;
                    }
                    var zone = new Zone
                    {
                        State = new BattleFrame.Area
                        {
                            Id = ++_nextId, X = area.Center.x, Y = area.Center.y, Z = area.Center.z,
                            Range = area.Range, Duration = area.WarningSeconds, Remaining = area.WarningSeconds,
                            WarningEffect = burst.WarningEffect, ImpactEffect = burst.ImpactEffect
                        },
                        Group = group, Damage = area.Damage, Belong = burst.Team, Time = _time + area.WarningSeconds
                    };
                    Present(_zones.Count, zone.State);
                    _zones.Add(zone);
                }
            }
        }

        private void Spawn(BulletShot shot, int team, Vector3 origin)
        {
            var layer = shot.layer;
            var config = layer.bulletId > 0 ? BulletConfigDatabase.Get(layer.bulletId) : null;
            if (config != null && BulletMoveStrategyFactory.Get(config.moveType) is IPatternShotStrategy strategy)
            {
                strategy.Spawn(this, shot, team, origin);
                return;
            }
            var rotation = shot.direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(shot.direction) : Quaternion.identity;
            IBullet bullet;
            if (layer.bulletId > 0)
                bullet = _game.CreateBullet(layer.bulletId, shot.position, rotation, team);
            else if (layer.bulletPrefab != null)
                bullet = _game.CreateBullet(layer.bulletPrefab, shot.position, rotation, _game.GetBulletName(layer.bulletPrefab), team);
            else return;

            if (bullet == null) return;
            if (bullet is DataBullet data) data.BindPattern(layer);
            if (bullet.TryGetComponent(out Rigidbody body))
            {
                float speed = layer.speedOverride > 0 ? layer.speedOverride : bullet.GetSpeed();
                body.velocity = bullet.transform.forward * speed;
            }
            if (layer.lifetime > 0 && _game.ActiveBullets.TryGetValue(bullet, out int id))
                _timed.Add(new TimedShot { Bullet = bullet, SpawnId = id, Expires = _time + layer.lifetime });
        }

        Rect? IPatternShotContext.Bounds => (_game.Rules as IWarningField)?.WarningBounds;

        Vector3 IPatternShotContext.VisualOrigin(Vector3 origin) =>
            _game.Rules is IVisualEmitter emitter ? emitter.VisualOrigin(origin) : origin;

        DataBullet IPatternShotContext.Create(EmitLayer layer, Vector3 position, Quaternion rotation, int team)
        {
            if (!CanRun) return null;
            var bullet = _game.CreateBullet(layer.bulletId, position, rotation, team) as DataBullet;
            if (bullet == null || !_game.ActiveBullets.TryGetValue(bullet, out int id)) return null;
            bullet.BindPattern(layer);
            _timed.Add(new TimedShot
            {
                Bullet = bullet, SpawnId = id,
                Expires = layer.lifetime > 0f ? _time + layer.lifetime : float.PositiveInfinity
            });
            return bullet;
        }

        bool IPatternShotContext.CanShowWarning(EmitLayer layer)
        {
            if (!CanRun) return false;
            if (_zones.Count < BattleFrame.MaxAreas) return true;
            if (!_overflow) Debug.LogWarning($"[Bullet Pattern] {layer.layerName} 预警已满，跳过本次发射。");
            _overflow = true;
            return false;
        }

        void IPatternShotContext.ShowWarning(EmitLayer layer, Vector3 center, float radius, float duration)
        {
            if (!CanRun || _zones.Count >= BattleFrame.MaxAreas) return;
            duration = Mathf.Clamp(duration, .1f, BattleFrame.MaxAreaDuration);
            var zone = new Zone
            {
                State = new BattleFrame.Area
                {
                    Id = ++_nextId, X = center.x, Y = center.y, Z = center.z,
                    Radius = Mathf.Clamp(radius, .1f, BattleFrame.MaxAreaRadius), Duration = duration, Remaining = duration,
                    WarningEffect = _effects.Register(layer.warningEffect, _game.Online != null),
                    ImpactEffect = _effects.Register(layer.impactEffect, _game.Online != null)
                },
                Time = _time + duration
            };
            Present(_zones.Count, zone.State);
            _zones.Add(zone);
        }

        internal void Tick(float delta)
        {
            if (!CanRun || delta <= 0f) return;
            _time += delta;
            for (int i = _timed.Count - 1; i >= 0; i--)
            {
                var shot = _timed[i];
                if (Current(shot))
                {
                    if (shot.Expires > _time)
                    {
                        if (!(shot.Bullet is DataBullet data) || !data.PatternDriven) continue;
                        data.AdvancePattern(delta);
                        if (_released) return;
                        if (Current(shot)) continue;
                    }
                    else _game.DestroyBullet(shot.Bullet, shot.Bullet.GetBulletName());
                }
                _timed.RemoveAt(i);
            }

            int group = 0;
            for (int i = 0; i < _zones.Count; i++)
            {
                var zone = _zones[i];
                if (zone.State.Impact && _time >= zone.Time)
                {
                    _zones.RemoveAt(i--);
                    continue;
                }
                bool resolve = !zone.State.Impact && _time >= zone.Time;
                if (!zone.State.Impact)
                {
                    zone.State.Remaining = Mathf.Clamp(zone.Time - _time, 0f, zone.State.Duration);
                    if (resolve) zone.Time = _time + ImpactSeconds;
                    _zones[i] = zone;
                }
                var view = Present(i, zone.State);
                if (!resolve || zone.Damage <= 0) continue;
                if (group != zone.Group)
                {
                    group = zone.Group;
                    _hit.Clear();
                }
                view.SetBelong(zone.Belong);
                var actors = _game.GetCharacters();
                if (actors == null) continue;
                for (int a = 0; a < actors.Count; a++)
                {
                    var actor = actors[a];
                    if (!Alive(actor)) continue;
                    var p = actor.transform.position;
                    float x = p.x - zone.State.X, z = p.z - zone.State.Z;
                    if (!WarningGeometry.Contains(zone.State.Range, x, z) || !_hit.Add(actor)) continue;
                    _game.Damage(actor, view, zone.Damage);
                    if (_released) return;
                }
            }
            for (int i = 0; i < _pending.Count; i++)
            {
                var burst = _pending[i];
                if (burst.Graph.HasValue && !burst.Graph.Value.IsValid())
                {
                    _pending.RemoveAt(i--);
                    continue;
                }
                if (burst.Graph.HasValue && !burst.Graph.Value.IsPlaying())
                {
                    burst.Start += delta;
                    _pending[i] = burst;
                    continue;
                }
                if (burst.Start + burst.Next * burst.Interval > _time + 0.00001f) continue;
                if (burst.Layer.UsesPlayers) CollectPlayers(burst.Origin.y);
                FireDue(ref burst);
                if (burst.Next >= burst.Count) _pending.RemoveAt(i--);
                else _pending[i] = burst;
            }
            HideUnused(_zones.Count);
        }

        private bool Current(TimedShot shot) => shot.Bullet != null &&
            _game.ActiveBullets.TryGetValue(shot.Bullet, out int id) && id == shot.SpawnId;

        private PatternAreaView Present(int index, BattleFrame.Area state)
        {
            if (index == _views.Count)
            {
                if (_prefab == null) _prefab = Resources.Load<PatternAreaView>("Prefab/Bullet/PatternArea");
                if (_prefab == null) throw new System.InvalidOperationException("缺少预警攻击预制体 Prefab/Bullet/PatternArea");
                _views.Add(Object.Instantiate(_prefab));
            }
            if (_views[index].State.Id != state.Id)
            {
                for (int j = index + 1; j < _views.Count; j++)
                {
                    if (_views[j].State.Id != state.Id) continue;
                    var free = _views[index];
                    _views[index] = _views[j];
                    _views[j] = free;
                    break;
                }
            }
            var view = _views[index];
            if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
            view.Present(state, _effects.Resolve(state.Impact ? state.ImpactEffect : state.WarningEffect));
            return view;
        }

        private void HideUnused(int count)
        {
            for (int i = count; i < _views.Count; i++)
                if (_views[i].gameObject.activeSelf) _views[i].gameObject.SetActive(false);
        }

        internal void Capture(List<BattleFrame.Area> output)
        {
            foreach (var zone in _zones) output.Add(zone.State);
        }

        internal void ApplyReplica(IReadOnlyList<BattleFrame.Area> states)
        {
            if (_released || !_game.IsReplica) return;
            for (int i = 0; i < states.Count; i++) Present(i, states[i]);
            HideUnused(states.Count);
        }

        internal void Release()
        {
            _released = true;
            _pending.Clear();
            var stop = Releasing;
            Releasing = null;
            stop?.Invoke();
            foreach (var view in _views)
                if (view != null)
                {
                    view.gameObject.SetActive(false);
                    Object.Destroy(view.gameObject);
                }
            foreach (var shot in _timed)
                if (Current(shot)) _game.DestroyBullet(shot.Bullet, shot.Bullet.GetBulletName());
            _views.Clear();
            _zones.Clear();
            _timed.Clear();
            _hit.Clear();
        }
    }
}
