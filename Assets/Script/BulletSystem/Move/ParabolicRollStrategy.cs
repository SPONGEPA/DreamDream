using System.Collections.Generic;
using Script.Charactor.Pattern;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    internal sealed class RollState : IBulletMotionState
    {
        internal readonly HashSet<ICharacter> Contacts = new HashSet<ICharacter>();
        internal PlasterRollView View;
        internal EmitLayer Layer;
        internal Rect Bounds;
        internal Vector3 Start, Landing, Direction;
        internal float Time, Duration, Radius, Speed, Remaining;
        internal bool Landed;

        public void Reset()
        {
            Contacts.Clear();
            Layer = null;
            Time = 0f;
            Landed = false;
        }

        internal void Launch(DataBullet bullet, BulletShot shot, Vector3 start, Rect field, float ground)
        {
            Reset();
            Layer = shot.layer;
            Bounds = field;
            Duration = Mathf.Clamp(Layer.flightTime, .1f, DreamNet.BattleFrame.MaxAreaDuration);
            Radius = Mathf.Clamp(Layer.rollRadius, .1f,
                Mathf.Min(DreamNet.BattleFrame.MaxAreaRadius, Mathf.Min(field.width, field.height) * .5f));
            Speed = Mathf.Max(.01f, Layer.speedOverride > 0f ? Layer.speedOverride : bullet.GetSpeed());
            Start = start;
            Landing = new Vector3(Mathf.Clamp(shot.position.x, field.xMin + Radius, field.xMax - Radius),
                ground + Radius, Mathf.Clamp(shot.position.z, field.yMin + Radius, field.yMax - Radius));
            Direction = Vector3.ProjectOnPlane(Landing - Start, Vector3.up).normalized;
            if (Direction == Vector3.zero) Direction = Vector3.ProjectOnPlane(shot.direction, Vector3.up).normalized;
            if (Direction == Vector3.zero) Direction = Vector3.forward;
            Remaining = ParabolicRollStrategy.EdgeDistance(field, Landing, Direction, Radius);
            bullet.transform.SetPositionAndRotation(Start, Quaternion.LookRotation(Direction));
            View?.SetRadius(Radius);
        }
    }

    internal sealed class ParabolicRollStrategy : IBulletMoveStrategy, IPatternShotStrategy
    {
        public void Spawn(IPatternShotContext context, BulletShot shot, int team, Vector3 origin)
        {
            var layer = shot.layer;
            Rect bounds = context.Bounds ?? layer.randomBounds;
            if (bounds.width < .2f || bounds.height < .2f) return;
            if (layer.showLandingWarning && !context.CanShowWarning(layer)) return;
            var start = context.VisualOrigin(origin);
            float ground = origin.y;
            if (Physics.Raycast(shot.position + Vector3.up * 50f, Vector3.down, out var hit, 100f,
                    LayerMask.GetMask("land"), QueryTriggerInteraction.Ignore)) ground = hit.point.y;
            var bullet = context.Create(layer, start, Quaternion.identity, team);
            if (bullet == null) return;
            var roll = (RollState)bullet.MotionState;
            roll.Launch(bullet, shot, start, bounds, ground);
            if (!layer.showLandingWarning || (layer.lifetime > 0f && layer.lifetime <= roll.Duration)) return;
            var center = new Vector3(roll.Landing.x, ground, roll.Landing.z);
            context.ShowWarning(layer, center, roll.Radius, roll.Duration);
        }

        public void OnSpawn(DataBullet bullet)
        {
            var roll = bullet.MotionState as RollState ?? new RollState();
            bullet.MotionState = roll;
            roll.Reset();
            roll.View = bullet.GetComponentInChildren<PlasterRollView>(true);
            if (bullet.TryGetComponent(out Collider collider)) collider.enabled = false;
            var body = bullet.GetRigidbody();
            if (body == null) return;
            body.detectCollisions = false;
            body.useGravity = false;
            body.isKinematic = true;
        }

        internal static float EdgeDistance(Rect bounds, Vector3 point, Vector3 direction, float inset)
        {
            float x = direction.x > 0f ? bounds.xMax - inset - point.x : point.x - bounds.xMin - inset;
            float z = direction.z > 0f ? bounds.yMax - inset - point.z : point.z - bounds.yMin - inset;
            float dx = Mathf.Abs(direction.x) > .000001f ? x / Mathf.Abs(direction.x) : float.PositiveInfinity;
            float dz = Mathf.Abs(direction.z) > .000001f ? z / Mathf.Abs(direction.z) : float.PositiveInfinity;
            return Mathf.Max(0f, Mathf.Min(dx, dz));
        }

        public void Move(DataBullet bullet, float delta)
        {
            var roll = bullet.MotionState as RollState;
            var game = DreamDreamGame.Active;
            if (roll?.Layer == null || delta <= 0f || game == null || game.IsReplica) return;
            if (!roll.Landed)
            {
                roll.Time += delta;
                float t = Mathf.Clamp01(roll.Time / roll.Duration);
                bullet.transform.position = Vector3.Lerp(roll.Start, roll.Landing, t) +
                    Vector3.up * (4f * Mathf.Max(0f, roll.Layer.arcHeight) * t * (1f - t));
                if (t < 1f) return;
                roll.Landed = true;
                delta = roll.Time - roll.Duration;
                if (!Contact(game, bullet, roll.Landing, roll.Landing, roll.Layer.landingDamage)) return;
            }

            float travel = Mathf.Min(roll.Remaining, roll.Speed * delta);
            if (travel > 0f)
            {
                var from = bullet.transform.position;
                var to = from + roll.Direction * travel;
                roll.Remaining -= travel;
                bullet.transform.position = to;
                bullet.transform.Rotate(Vector3.Cross(Vector3.up, roll.Direction), travel / roll.Radius * Mathf.Rad2Deg, Space.World);
                if (!Contact(game, bullet, from, to, bullet.GetConfig().damage)) return;
            }
            if (roll.Remaining > .00001f) return;
            if (roll.Layer.shatterAtEdge && roll.View != null) roll.View.Shatter();
            game.DestroyBullet(bullet, bullet.GetBulletName());
        }

        private static bool Contact(DreamDreamGame game, DataBullet bullet, Vector3 from, Vector3 to, int damage)
        {
            var roll = (RollState)bullet.MotionState;
            bullet.ReportGroundSegment(from, to);
            var actors = game.GetCharacters();
            if (actors == null || damage <= 0) return true;
            float travel = Vector3.Distance(from, to);
            for (int i = 0; i < actors.Count; i++)
            {
                var actor = actors[i];
                if (actor == null || !actor.isActiveAndEnabled || actor.IsDead || (actor.GetRace() != 1 && actor.GetRace() != 2)) continue;
                var handler = actor.GetComponent<PlayerInputHandler>();
                float radius = handler != null ? handler.radius : .3f;
                float reach = roll.Radius + radius;
                var p = actor.transform.position;
                var offset = p - from;
                offset.y = 0f;
                float release = reach + .05f;
                if (roll.Contacts.Contains(actor))
                {
                    if (offset.sqrMagnitude <= release * release) continue;
                    roll.Contacts.Remove(actor);
                }
                float along = Vector3.Dot(offset, roll.Direction);
                var gap = offset - roll.Direction * Mathf.Clamp(along, 0f, travel);
                if (gap.sqrMagnitude > reach * reach || !roll.Contacts.Add(actor)) continue;
                int hp = actor.GetHP();
                game.Damage(actor, bullet, damage);
                if (!game.Initialized || bullet == null || !bullet.isActiveAndEnabled || roll.Layer == null) return false;
                if (actor == null || actor.IsDead || actor.GetHP() >= hp || !roll.Layer.sidePush || handler == null) continue;
                var side = Vector3.Cross(Vector3.up, roll.Direction);
                float lateral = Vector3.Dot(offset, side);
                float clearance = reach + Mathf.Max(0f, roll.Layer.pushClearance);
                float left = EdgeDistance(roll.Bounds, p, -side, radius);
                float right = EdgeDistance(roll.Bounds, p, side, radius);
                bool positive = Mathf.Abs(lateral) < .001f ? right >= left : lateral > 0f;
                if (positive && right < clearance - lateral && left >= clearance + lateral) positive = false;
                else if (!positive && left < clearance + lateral && right >= clearance - lateral) positive = true;
                float push = positive ? Mathf.Min(right, clearance - lateral) : Mathf.Min(left, clearance + lateral);
                handler.PushAside(positive ? side : -side, Mathf.Max(0f, push));
                float separation = Vector3.Dot(actor.transform.position - to, side);
                if (Mathf.Abs(separation) > release) roll.Contacts.Remove(actor);
            }
            return true;
        }
    }
}
