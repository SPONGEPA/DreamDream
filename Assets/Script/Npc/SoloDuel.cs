using System;
using System.Collections.Generic;
using DreamNet;
using Script.Charactor;
using Script.Map;
using Script.Map.BlackAndWhite;
using Script.Map.Climbing;
using Script.Map.Domino;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Script.Npc
{
    internal sealed class SoloDuel
    {
        internal int LocalSide { get; }
        internal MapDifficulty Difficulty { get; private set; } = MapDifficulty.Mid;
        private readonly string map;
        private ICharacter human, rival;
        private PlayerInputHandler controller;
        private float clock, localReady, rivalReady, nextDecision, nextPulse, lastMiss;
        private float pace, decisionDelay, pulseDelay;
        private int tileGoal = -1;
        private Vector3 destination, focus, lastPosition, sidestep;
        private float sampleAt, steerUntil;
        private bool aiming;

        internal static SoloDuel Create(Dictionary<string, string> info)
        {
            if (!info.TryGetValue("soloRace", out var side) || (side != "1" && side != "2")) return null;
            string key = info["mapname"];
            if (key != "Domino" && key != "BlackAndWhite" && key != "CockroachesSea" && key != "Climbing") return null;
            return new SoloDuel(key, side == "1" ? 1 : 2, ReadDifficulty(info));
        }

        internal const string DifficultyKey = "soloDifficulty";

        internal static MapDifficulty ReadDifficulty(Dictionary<string, string> info)
        {
            info.TryGetValue(DifficultyKey, out var value);
            return value switch
            {
                nameof(MapDifficulty.Easy) => MapDifficulty.Easy,
                nameof(MapDifficulty.Hard) => MapDifficulty.Hard,
                _ => MapDifficulty.Mid
            };
        }

        private SoloDuel(string key, int side, MapDifficulty difficulty)
        {
            map = key;
            LocalSide = side;
            SetDifficulty(difficulty);
        }

        internal void PrepareSpawns()
        {
            var first = GameObject.Find("player1position").transform;
            var other = GameObject.Find("player2position");
            if (map == "Climbing") first.position = new Vector3(-2, 0, -15);
            if (other != null && (other.transform.position - first.position).sqrMagnitude > 1f) return;
            if (other == null) other = new GameObject("player2position");
            other.transform.position = map switch
            {
                "BlackAndWhite" => new Vector3(9, 0, 7),
                "CockroachesSea" => new Vector3(7.053f, first.position.y, 3.667f),
                "Domino" => new Vector3(7, first.position.y, 8.5f),
                _ => new Vector3(2, 0, -15)
            };
        }

        internal void Bind(ICharacter player, ICharacter opponent)
        {
            if (player == null || opponent == null || !opponent.TryGetComponent(out controller) ||
                player.GetRace() != LocalSide || opponent.GetRace() != 3 - LocalSide || opponent.IsLocalPlayer)
                throw new InvalidOperationException("单人对战的双方角色或控制器未正确绑定");
            human = player;
            rival = opponent;
            rival.name = "AI · " + Labels.Team((Side)rival.GetRace());
            lastPosition = destination = rival.transform.position;
            sampleAt = .95f;
            rivalReady = 2.2f;
            nextPulse = 1.35f;
            Debug.Log($"[Solo] {map} 玩家 {LocalSide} / AI {rival.GetRace()}");
        }

        private void SetDifficulty(MapDifficulty value)
        {
            Difficulty = value;
            bool hard = value == MapDifficulty.Hard, easy = value == MapDifficulty.Easy;
            pace = hard ? .83f : easy ? .38f : .58f;
            decisionDelay = hard ? .11f : easy ? .31f : .18f;
            pulseDelay = hard ? .95f : easy ? 2.65f : 1.65f;
        }

        internal float LocalCooldown => Mathf.Max(0f, localReady - clock);

        internal string AbilityText
        {
            get
            {
                if (human == null || human.IsDead) return "倒地后 2 秒回到出生点";
                if (map == "Climbing") return "循金色星环前进    /    依次点亮星台";
                var arena = map == "BlackAndWhite" ? Arena.Tiles : Arena.Swarm;
                string state = localReady > clock ? $"{localReady-clock:0.0} 秒" : lastMiss > clock ? "附近没有可作用的目标" : "就绪";
                return $"[Q]  {SceneRules.Skill(arena, (Side)LocalSide)}   ·   {state}\n{SceneRules.How(arena, (Side)LocalSide)}";
            }
        }

        internal void Tick(DreamDreamGame game)
        {
            if (game.Solo != this || game.Online != null || human == null || rival == null || Time.deltaTime <= 0) return;
            clock += Time.deltaTime;
            var rules = game.Rules;
            if (!human.IsDead && clock >= localReady && (rules is BlackAndWhiteRuleHandler || rules is CockroachesSeaRuleHandler) &&
                (Keyboard.current?.qKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true))
            {
                float used = Ability(rules, human);
                if (used > 0) localReady = clock + used;
                else lastMiss = clock + 1.2f;
            }
            if (rival.IsDead)
            {
                nextDecision = 0;
                tileGoal = -1;
                steerUntil = 0;
                sampleAt = clock + .7f;
                return;
            }
            Vector3 here = rival.transform.position;
            if (clock >= nextDecision)
            {
                nextDecision = clock + decisionDelay;
                focus = human.transform.position;
                aiming = !human.IsDead;
                if (rules is BlackAndWhiteRuleHandler tiles) PickTile(tiles, here);
                else if (rules is CockroachesSeaRuleHandler swarm) PickBug(swarm, here);
                else if (rules is DominoRuleHandler domino) FollowRoute(domino, here);
                else if (rules is ClimbingRuleHandler climb) destination = climb.Next(rival.GetRace());
                if (clock >= rivalReady && (rules is BlackAndWhiteRuleHandler || rules is CockroachesSeaRuleHandler))
                {
                    float used = Ability(rules, rival);
                    rivalReady = clock + (used > 0 ? used + decisionDelay : .45f);
                }
            }
            Vector3 delta = Flat(destination - here);
            if (clock >= sampleAt)
            {
                if (delta.sqrMagnitude > 2.25f && Flat(here - lastPosition).sqrMagnitude < .09f)
                {
                    sidestep = Vector3.Cross(Vector3.up, delta).normalized * (Mathf.Sin(clock * 2f) < 0 ? -1f : 1f);
                    steerUntil = clock + .42f;
                    tileGoal = -1;
                }
                lastPosition = here;
                sampleAt = clock + .7f;
            }
            Vector3 move = clock < steerUntil ? sidestep : Vector3.ClampMagnitude(delta * 1.15f, 1f);
            move *= pace;
            if (rules is BlackAndWhiteRuleHandler field && field.CellAt(here + move * 1.2f) < 0)
                move = Vector3.ClampMagnitude(delta, pace);
            bool pulse = aiming && clock >= nextPulse && Flat(focus - here).sqrMagnitude < 225;
            if (pulse) nextPulse = clock + pulseDelay;
            controller.SimulateRival(new BattleInput
            {
                X = move.x, Z = move.z, HasAim = aiming,
                AimX = focus.x, AimY = focus.y, AimZ = focus.z, FireTap = pulse
            });
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        private static float Ability(MapRuleHandler rules, ICharacter actor)
        {
            if (rules is BlackAndWhiteRuleHandler tiles && tiles.ClaimArea(actor)) return 8;
            if (rules is CockroachesSeaRuleHandler swarm && swarm.UseAbility(actor)) return actor.GetRace() == 1 ? 10 : 8;
            return 0;
        }

        private void PickTile(BlackAndWhiteRuleHandler tiles, Vector3 here)
        {
            int side = rival.GetRace();
            int current = tiles.CellAt(here);
            if (tileGoal >= 0 && tiles.OwnerAt(tileGoal) != side && current != tileGoal) return;
            float best = float.PositiveInfinity;
            tileGoal = -1;
            for (int i = 0; i < BlackAndWhiteRuleHandler.CellCount; i++)
            {
                if (i == current || tiles.OwnerAt(i) == side) continue;
                var center = tiles.CenterOf(i);
                float cost = Flat(center - here).sqrMagnitude;
                if (cost >= best) continue;
                best = cost;
                tileGoal = i;
                destination = center;
            }
            if (tileGoal < 0) destination = tiles.CenterOf(current == 42 ? 43 : 42);
        }

        private void PickBug(CockroachesSeaRuleHandler swarm, Vector3 here)
        {
            float best = float.PositiveInfinity;
            destination = new Vector3(0, 0, -1);
            foreach (var bug in swarm.Live)
            {
                if (bug == null || !bug.gameObject.activeInHierarchy) continue;
                Vector3 pos = bug.transform.position;
                float cost = Flat(pos - here).sqrMagnitude;
                if (cost >= best) continue;
                best = cost;
                aiming = true;
                focus = pos;
                destination = pos;
            }
        }

        private void FollowRoute(DominoRuleHandler table, Vector3 here)
        {
            var route = table.Dreamer?.ActiveRoute;
            if (table.Cascading || route == null || !route.Feasible || route.SlotCount == 0)
            {
                destination = rival.SpawnPoint;
                aiming = false;
                return;
            }
            if (rival.GetRace() == 2)
            {
                var piece = table.PickSabotageTarget();
                destination = piece == null ? route.plan.slots[0].position + Vector3.right * 2.5f : piece.transform.position;
                if (piece != null && Flat(here - destination).sqrMagnitude < table.pushRange * table.pushRange)
                    table.TryUseBrutePush(here);
                return;
            }
            int last = 0;
            for (int i = route.SlotCount - 1; i >= 0; i--)
                if (route.occupancy[i] != null) { last = i; break; }
            destination = route.plan.slots[last].position + Vector3.left * 2.6f;
            for (int i = 1; i < last; i++)
            {
                if (route.occupancy[i] != null || route.occupancy[i-1] == null || route.occupancy[i+1] == null) continue;
                var slot = route.plan.slots[i];
                destination = slot.position + Vector3.left * 2.6f;
                if (Flat(here - slot.position).sqrMagnitude <= 25) table.TryUseGolden(slot.position, slot.forward);
                break;
            }
        }
    }
}
