using System;
using System.Collections.Generic;

namespace DreamNet
{
    public sealed partial class Match
    {
        public const int Rate = 20, Capacity = 4, PulseTicks = 10;
        public readonly Runner[] Players = new Runner[Capacity];
        public Arena Map = Arena.Tiles;
        public Phase State;
        public int Round, Tick, Remaining;
        public Side Winner;
        public string Notice = "";
        public readonly Side[] Tiles = new Side[Board.Rows * Board.Columns];
        public readonly Card[] Cards = new Card[Board.CardCount];
        public readonly List<Bug> Bugs = new List<Bug>(Board.Limit);
        public int Dealt, Wave, LiveLanes, Reset, Spawned, ClearTicks;

        private readonly byte[] paint = new byte[Board.Rows * Board.Columns];
        private Random random;
        private int nextBug;
        private Side solo;

        public Runner Get(int id)
        {
            return id > 0 && id <= Capacity ? Players[id - 1] : null;
        }

        public int Count(Side side = Side.None)
        {
            int total = 0;
            foreach (Runner p in Players)
                if (p != null && (side == Side.None || p.Team == side)) total++;
            return total;
        }

        public int White
        {
            get
            {
                int count = 0;
                foreach (Side cell in Tiles) if (cell == Side.Angel) count++;
                return count;
            }
        }

        public int Add(string name)
        {
            if (State != Phase.Lobby) return 0;
            for (int i = 0; i < Capacity; i++)
            {
                if (Players[i] != null) continue;
                Players[i] = new Runner { Id = (byte)(i + 1), Name = Labels.CleanName(name) };
                Notice = "";
                return i + 1;
            }
            return 0;
        }

        public void Remove(int id)
        {
            Runner p = Get(id);
            if (p == null) return;
            Players[id - 1] = null;
            if (State == Phase.Countdown || State == Phase.Playing)
            {
                BackToLobby();
                Notice = p.Name + " 离开了对局，本局取消，请重新准备。";
            }
            else if (State == Phase.Lobby) Notice = p.Name + " 已离开房间。";
        }

        public void Choose(int id, Side side)
        {
            Runner p = Get(id);
            if (State != Phase.Lobby || p == null || side > Side.Demon || p.Team == side) return;
            if (side != Side.None && Count(side) >= 2)
            {
                p.Tell("这一方已满 2 人，换个阵营吧");
                return;
            }
            p.Team = side;
            if (!SceneRules.CanChooseCharacter(p.CharacterId, side)) p.CharacterId = SceneRules.LightId;
            p.Ready = false;
            p.HintTime = 0;
            Notice = "";
        }

        private readonly Func<int, int, bool> validSelection;

        public Match(Func<int, int, bool> validSelection = null)
        {
            this.validSelection = validSelection ?? SceneRules.StandardSelection;
        }

        public bool SelectLoadout(int id, int characterId, int weaponId)
        {
            Runner player = Get(id);
            if (State != Phase.Lobby || player == null || !validSelection(characterId, weaponId) ||
                !SceneRules.CanChooseCharacter(characterId, player.Team)) return false;
            if (player.CharacterId == characterId && player.WeaponId == weaponId) return true;
            player.CharacterId = characterId;
            player.WeaponId = weaponId;
            player.Ready = false;
            player.HintTime = 0;
            return true;
        }

        public void Ready(int id, bool ready)
        {
            Runner p = Get(id);
            if (id != 1 && State == Phase.Lobby && p != null && p.Team != Side.None) p.Ready = ready;
        }

        public void Pick(Arena map)
        {
            if (State != Phase.Lobby || Map == map || map > Arena.Tiles) return;
            Map = map;
            Notice = "地图已切换，请重新准备。";
            foreach (Runner p in Players) if (p != null) p.Ready = false;
        }

        public string StartBlock
        {
            get
            {
                if (State != Phase.Lobby) return "对局已经开始";
                if (Count() < 2) return "等待至少 2 人加入";
                foreach (Runner p in Players)
                    if (p != null && (!validSelection(p.CharacterId, p.WeaponId) || !SceneRules.CanChooseCharacter(p.CharacterId, p.Team)))
                        return "请确认 P" + p.Id + " 的角色与武器";
                foreach (Runner p in Players) if (p != null && p.Team == Side.None) return "等待所有玩家选择阵营";
                if (Count(Side.Angel) == 0 || Count(Side.Demon) == 0) return "两方都要有人才能开始";
                foreach (Runner p in Players) if (p != null && p.Id != 1 && !p.Ready) return "等待其他玩家准备";
                return "";
            }
        }

        public void BackToLobby()
        {
            State = Phase.Lobby;
            Notice = "";
            Winner = Side.None;
            foreach (Runner p in Players)
            {
                if (p == null) continue;
                p.Ready = false;
                p.HintTime = p.Cooldown = p.Pulse = 0;
                p.Input = new Controls();
            }
        }

        internal bool BeginScene()
        {
            if (StartBlock.Length != 0) return false;
            Round++;
            State = Phase.Countdown;
            Tick = Remaining = 0;
            Winner = Side.None;
            Notice = "";
            foreach (Runner player in Players) if (player != null) player.HintTime = 0;
            return true;
        }

        public bool Begin()
        {
            if (!BeginScene()) return false;
            Remaining = 3 * Rate;
            Tick = Dealt = Wave = Reset = LiveLanes = ClearTicks = Spawned = nextBug = 0;
            random = new Random(193 * Round + 31);
            Bugs.Clear();
            for (int i = 0; i < Cards.Length; i++)
                Cards[i] = new Card { Kind = Board.Missing(i) ? CardKind.Gap : CardKind.Planned };
            for (int i = 0; i < Tiles.Length; i++)
                Tiles[i] = (i % Board.Columns + i / Board.Columns) % 2 == 0 ? Side.Angel : Side.Demon;
            if (Map == Arena.Swarm) for (int i = 0; i < Board.Nests.Length; i++) Hatch();
            if (Map == Arena.Domino) for (int i = 0; i < 6; i++) Deal();
            int angels = 0, demons = 0;
            foreach (Runner p in Players)
            {
                if (p == null) continue;
                bool angel = p.Team == Side.Angel;
                int position = angel ? angels++ : demons++;
                p.X = angel ? 3 : 21;
                p.Z = position == 0 ? 7 : 11;
                p.Input = new Controls();
                p.LastCell = -1;
                p.HintTime = p.Silence = p.Cooldown = p.Pulse = 0;
            }
            solo = angels == demons ? Side.None : (angels == 1 ? Side.Angel : Side.Demon);
            return true;
        }

        public void Control(int id, int round, Controls input)
        {
            Runner p = Get(id);
            if (State != Phase.Playing || p == null || Round != round) return;
            p.Silence = 0;
            p.Input = new Controls(input.X, input.Z, input.Skill || p.Input.Skill, input.Launch || p.Input.Launch);
        }

        public void Step()
        {
            if (State == Phase.Lobby)
            {
                foreach (Runner p in Players) if (p != null && p.HintTime > 0) p.HintTime--;
                return;
            }
            if (State == Phase.Result) return;
            if (State == Phase.Countdown)
            {
                if (--Remaining <= 0)
                {
                    State = Phase.Playing;
                    Remaining = Board.Duration(Map) * Rate;
                }
                return;
            }
            Tick++;
            if (Remaining > 0) Remaining--;
            foreach (Runner p in Players)
                if (p != null) p.Move(Map, p.Team == solo ? 8.1f : 6.5f);
            if (Map == Arena.Tiles) PlayTiles();
            else if (Map == Arena.Domino) PlayDomino();
            else PlaySwarm();
            foreach (Runner p in Players)
            {
                if (p == null) continue;
                p.Input.Skill = false;
                p.Input.Launch = false;
            }
        }

        private void Used(Runner p, float seconds, float x, float z)
        {
            p.Cooldown = (int)Math.Ceiling(seconds * Rate * (p.Team == solo ? 0.7f : 1f));
            p.Pulse = PulseTicks;
            p.CastX = x;
            p.CastZ = z;
            p.HintTime = 0;
        }

        private void Finish(Side side, string reason)
        {
            State = Phase.Result;
            Winner = side;
            Notice = reason;
        }

        private readonly byte[] previousSides = new byte[Board.Rows * Board.Columns];
        private readonly bool[] occupied = new bool[Board.Rows * Board.Columns];

        private void PlayTiles()
        {
            Array.Clear(previousSides, 0, previousSides.Length);
            Array.Clear(occupied, 0, occupied.Length);
            Array.Clear(paint, 0, paint.Length);
            foreach (Runner p in Players)
            {
                if (p == null) continue;
                int cell = Board.Cell(p.X, p.Z);
                if (p.LastCell >= 0) previousSides[p.LastCell] |= (byte)p.Team;
                occupied[cell] = true;
                p.LastCell = cell;
                if (!p.Input.Skill || p.Cooldown > 0) continue;
                for (int i = 0; i < paint.Length; i++)
                    if (Board.InStamp(p.Team, cell, i)) paint[i] |= (byte)p.Team;
                Used(p, 6, p.X, p.Z);
            }
            for (int i = 0; i < paint.Length; i++)
            {
                if (occupied[i]) continue;
                byte side = previousSides[i] != 0 ? previousSides[i] : paint[i];
                if (side == 1 || side == 2) Tiles[i] = (Side)side;
            }
            if (Remaining > 0) return;
            int white = White, black = Tiles.Length - white;
            Finish(white == black ? Side.None : white > black ? Side.Angel : Side.Demon, "时间到  ·  白格 " + white + "    黑格 " + black);
        }

        public int NextCard
        {
            get { return (Dealt % Board.Lanes) * Board.Length + Dealt / Board.Lanes; }
        }

        private void Deal()
        {
            if (Dealt >= Cards.Length) return;
            int slot = NextCard;
            Dealt++;
            if (Cards[slot].Kind == CardKind.Planned) Cards[slot].Kind = CardKind.Normal;
        }

        public int FindCard(Runner p)
        {
            float best = Board.CardReach * Board.CardReach;
            int target = -1;
            for (int i = 0; i < Cards.Length; i++)
            {
                Card c = Cards[i];
                if (c.Down || c.Shield > 0 || c.Kind == CardKind.Planned || (p.Team == Side.Angel) != (c.Kind == CardKind.Gap)) continue;
                float d = Board.Slot(i).DistanceSquared(p.X, p.Z);
                if (d > best) continue;
                target = i;
                best = d;
            }
            return target;
        }

        private void PlayDomino()
        {
            for (int i = 0; i < Cards.Length; i++) if (Cards[i].Shield > 0) Cards[i].Shield--;
            if (Wave != 0) AdvanceWave();
            else
            {
                if (Tick % 8 == 0) Deal();
                foreach (Runner p in Players)
                {
                    if (p == null || !p.Input.Skill || p.Cooldown > 0) continue;
                    int target = FindCard(p);
                    bool angel = p.Team == Side.Angel;
                    if (target < 0)
                    {
                        p.Tell(angel ? "靠近虚线缺口再补牌" : "靠近没有保护圈的立牌");
                        continue;
                    }
                    Cards[target].Kind = angel ? CardKind.Gold : CardKind.Gap;
                    Cards[target].Shield = angel ? Rate * 10 : 0;
                    Point slot = Board.Slot(target);
                    Used(p, angel ? 2.4f : 5.5f, slot.X, slot.Z);
                }
                foreach (Runner p in Players)
                {
                    if (p == null || !p.Input.Launch || p.Team != Side.Angel) continue;
                    if (Board.Start.DistanceSquared(p.X, p.Z) > Board.StartReach * Board.StartReach)
                    {
                        p.Tell("回左侧 S 起点再发动连锁");
                        continue;
                    }
                    Wave = 1;
                    LiveLanes = (1 << Board.Lanes) - 1;
                    break;
                }
            }
            if (Remaining <= 0 && LiveLanes == 0 && State == Phase.Playing) Finish(Side.Demon, "时间到，终点牌仍然站立");
        }

        private void AdvanceWave()
        {
            if (Reset > 0)
            {
                if (--Reset > 0) return;
                for (int i = 0; i < Cards.Length; i++) Cards[i].Down = false;
                Wave = 0;
                return;
            }
            if (++Wave % 5 != 0) return;
            int step = Wave / 5 - 1;
            if (step == Board.Length)
            {
                Finish(Side.Angel, "连锁抵达终点，最后一张牌倒下了");
                return;
            }
            for (int lane = 0; lane < Board.Lanes; lane++)
            {
                if ((LiveLanes & (1 << lane)) == 0) continue;
                int index = lane * Board.Length + step;
                if (Cards[index].Kind == CardKind.Normal || Cards[index].Kind == CardKind.Gold) Cards[index].Down = true;
                else LiveLanes &= ~(1 << lane);
            }
            if (LiveLanes == 0) Reset = Rate * 2;
        }

        private void Hatch()
        {
            Point nest = Board.Nests[Spawned % Board.Nests.Length];
            Spawned++;
            SpawnBug(nest.X, nest.Z);
        }

        private void SpawnBug(float x, float z)
        {
            double heading = random.NextDouble() * 2 * Math.PI;
            Bugs.Add(new Bug { Id = ++nextBug, X = x, Z = z, Dx = (float)Math.Cos(heading) * 1.5f, Dz = (float)Math.Sin(heading) * 1.5f });
            if (Bugs.Count >= Board.Limit) Finish(Side.Demon, "虫群达到 15 只，梦境被占领");
        }

        private Bug Closest(Runner p)
        {
            float best = Board.BugReach * Board.BugReach;
            Bug target = null;
            foreach (Bug b in Bugs)
            {
                float d = (b.X - p.X) * (b.X - p.X) + (b.Z - p.Z) * (b.Z - p.Z);
                if (d > best) continue;
                best = d;
                target = b;
            }
            return target;
        }

        private void PlaySwarm()
        {
            if (Tick % (Rate * 2) == 0 && Spawned < Board.Quota) Hatch();
            if (State == Phase.Result) return;
            foreach (Bug b in Bugs)
            {
                float x = b.X + b.Dx / Rate, z = b.Z + b.Dz / Rate;
                if (Board.Walkable(Map, x, b.Z, 0.28f)) b.X = x; else b.Dx = -b.Dx;
                if (Board.Walkable(Map, b.X, z, 0.28f)) b.Z = z; else b.Dz = -b.Dz;
            }
            for (int team = 1; team <= 2; team++)
            {
                foreach (Runner p in Players)
                {
                    if (p == null || (int)p.Team != team || !p.Input.Skill || p.Cooldown > 0) continue;
                    Bug target = Closest(p);
                    if (target == null)
                    {
                        p.Tell("靠近虫群，让它进入技能圈");
                        continue;
                    }
                    if (p.Team == Side.Angel)
                    {
                        for (int n = 0; n < 4 && target != null; n++)
                        {
                            Bugs.Remove(target);
                            target = Closest(p);
                        }
                        Used(p, 1.6f, p.X, p.Z);
                    }
                    else
                    {
                        float x = target.X - target.Dz * 0.65f, z = target.Z + target.Dx * 0.65f;
                        if (!Board.Walkable(Map, x, z, 0.28f)) { x = target.X; z = target.Z; }
                        Used(p, 4, target.X, target.Z);
                        SpawnBug(x, z);
                        if (State == Phase.Result) return;
                    }
                }
            }
            ClearTicks = Bugs.Count == 0 ? ClearTicks + 1 : 0;
            if (ClearTicks >= Rate * Board.ClearSeconds) Finish(Side.Angel, "连续 10 秒保持清场，梦境恢复了平静");
            else if (Remaining == 0) Finish(Side.Demon, "时间到，天使未完成连续清场");
        }
    }
}
