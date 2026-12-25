using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace DreamNet
{
    public sealed class Room : IDisposable
    {
        public const int DefaultPort = 27841;
        public int Port { get; private set; }
        public int LocalId { get; private set; }
        public bool IsHost { get { return listener != null; } }
        public bool Connecting { get { return Game == null && (connecting != null || server != null); } }
        public Match Game { get; private set; }
        public Runner Me { get { return Game == null ? null : Game.Get(LocalId); } }
        public string Error { get; private set; }
        public string Address { get; private set; }

        private readonly Action<string> log;
        private readonly List<Peer> guests = new List<Peer>();
        private Socket listener, connecting;
        private IAsyncResult pending;
        private Peer server;
        private double clock, remainder, nextSend;
        private string nickname;
        private Controls previous;
        private int sentRound = -1;

        public const int FrameLimit = 58 * 1024;
        public readonly bool SceneBattle;
        public int FrameSequence { get; private set; }
        public byte[] SceneFrame { get; private set; }
        private ushort Version { get { return SceneBattle ? Peer.SceneVersion : Peer.Version; } }
        private readonly int[] loaded = new int[Match.Capacity];
        private readonly int[] inputSequence = new int[Match.Capacity];
        private readonly double[] inputAt = new double[Match.Capacity];
        private readonly BattleInput[] inputs = new BattleInput[Match.Capacity];
        private double loadDeadline, nextIntent;
        private int sequence;
        private BattleInput previousIntent;
        private bool changed;

        internal readonly Func<int, int, bool> ValidSelection;
        private int pendingCharacter, pendingWeapon;
        public bool SelectionPending { get { return pendingCharacter != 0; } }

        public Room(Action<string> logger = null, bool sceneBattle = false, Func<int, int, bool> validSelection = null)
        {
            log = logger ?? Console.WriteLine;
            SceneBattle = sceneBattle;
            ValidSelection = validSelection ?? SceneRules.StandardSelection;
            Error = "";
        }

        private Side? receivedWinner;
        private Arena resultMap;
        private RoundStats resultStats;

        public RoundStats ReceivedStats(int round, Arena map)
        {
            return ReceivedWinner(round, map).HasValue ? resultStats : null;
        }

        public Side? ReceivedWinner(int round, Arena map)
        {
            if (Game == null || Game.Round != round || resultMap != map) return null;
            return receivedWinner;
        }

        private void ResetScene(bool keepWinner = false)
        {
            pendingCharacter = pendingWeapon = 0;
            if (!keepWinner)
            {
                receivedWinner = null;
                resultStats = null;
            }
            SceneFrame = null;
            FrameSequence = sequence = 0;
            previousIntent = default(BattleInput);
            nextIntent = 0;
            Array.Clear(loaded, 0, loaded.Length);
            Array.Clear(inputs, 0, inputs.Length);
            Array.Clear(inputSequence, 0, inputSequence.Length);
        }

        public void SceneLoaded(int round)
        {
            if (!SceneBattle || Game == null || Game.State != Phase.Countdown || Game.Round != round) return;
            if (IsHost) MarkLoaded(LocalId, round);
            else Send(Packet.Loaded, w => w.Write(round));
        }

        private void MarkLoaded(int id, int round)
        {
            if (Game.State != Phase.Countdown || round != Game.Round || Game.Get(id) == null) return;
            loaded[id - 1] = round;
            foreach (Runner player in Game.Players)
                if (player != null && loaded[player.Id - 1] != round) return;
            Game.State = Phase.Playing;
            changed = true;
            log("[DreamNet] 全员已载入原战斗场景，第 " + round + " 局开始");
        }

        public void Submit(BattleInput input)
        {
            if (!SceneBattle || Game == null || Game.State != Phase.Playing) return;
            if (IsHost)
            {
                Record(LocalId, ++sequence, input);
                return;
            }
            if (clock < nextIntent && !input.Pressed && input.FireHeld == previousIntent.FireHeld &&
                input.SkillHeld == previousIntent.SkillHeld && input.X == previousIntent.X && input.Z == previousIntent.Z) return;
            nextIntent = clock + 1.0 / 40;
            previousIntent = input;
            Send(Packet.Intent, w => { w.Write(Game.Round); w.Write(++sequence); input.Write(w); });
        }

        private void Record(int id, int number, BattleInput input)
        {
            int index = id - 1;
            if (number <= inputSequence[index]) return;
            inputSequence[index] = number;
            if (clock - inputAt[index] < 0.35) input.MergePresses(inputs[index]);
            inputs[index] = input;
            inputAt[index] = clock;
        }

        public BattleInput Consume(int id)
        {
            if (!IsHost || Game.State != Phase.Playing || Game.Get(id) == null || clock - inputAt[id - 1] >= 0.35)
                return default(BattleInput);
            BattleInput value = inputs[id - 1];
            inputs[id - 1].FireTap = inputs[id - 1].SkillTap = inputs[id - 1].MapTap = false;
            return value;
        }

        public void SetSceneFrame(int round, byte[] frame)
        {
            if (!SceneBattle || !IsHost || Game.State != Phase.Playing || Game.Round != round) return;
            if (frame == null || frame.Length > FrameLimit) throw new InvalidDataException("场景快照超出限制");
            SceneFrame = frame;
            FrameSequence++;
            changed = true;
        }

        public void FinishScene(int round, Side winner)
        {
            if (!SceneBattle || !IsHost || Game.State != Phase.Playing || Game.Round != round || winner > Side.Demon) return;
            Game.Winner = winner;
            Game.State = Phase.Result;
            changed = false;
            nextSend = clock + 0.5;
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                Peer peer = guests[i];
                if (peer.Id == 0 || peer.Rejection != null) continue;
                try { peer.Publish(Game, true, FrameSequence, SceneFrame, preserve: true); }
                catch (IOException ex) { Drop(i, ex.Message); }
            }
            log("[DreamNet] 第 " + round + " 局结束，胜方 " + winner);
        }

        public void CancelScene(string message)
        {
            if (!IsHost || !SceneBattle || (Game.State != Phase.Playing && Game.State != Phase.Countdown)) return;
            Game.BackToLobby();
            ResetScene();
            Game.Notice = message;
            changed = true;
            log("[DreamNet] 对局取消：" + message);
        }

        public bool Host(string name, int port = DefaultPort, bool privateRoom = false)
        {
            Leave();
            log("[DreamNet] 创建房间");
            try
            {
                listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.ExclusiveAddressUse = true;
                listener.Bind(new IPEndPoint(privateRoom ? IPAddress.Loopback : IPAddress.Any, port));
                listener.Listen(8);
                listener.Blocking = false;
                Port = ((IPEndPoint)listener.LocalEndPoint).Port;
                Address = privateRoom ? "127.0.0.1" : LocalAddresses();
                Game = new Match(ValidSelection);
                LocalId = Game.Add(name);
                log("[DreamNet] 房间已创建，端口 " + Port);
                return true;
            }
            catch (Exception ex)
            {
                Fail("建房失败，请确认端口 " + port + " 未被其他房间占用。", ex);
                return false;
            }
        }

        private string LocalAddresses()
        {
            var addresses = new List<string>();
            try
            {
                foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip)) addresses.Add(ip.ToString());
            }
            catch (SocketException ex) { log("[DreamNet] 无法获取局域网地址：" + ex.Message); }
            return addresses.Count == 0 ? "127.0.0.1" : string.Join("  /  ", addresses.ToArray());
        }

        public bool Join(string name, string address, int port = DefaultPort)
        {
            Leave();
            Address = (address ?? "").Trim();
            if (Address == "localhost") Address = "127.0.0.1";
            IPAddress ip;
            if (Address.Split('.').Length != 4 || !IPAddress.TryParse(Address, out ip) || ip.AddressFamily != AddressFamily.InterNetwork || ip.Equals(IPAddress.Any))
            {
                Error = "请填写房主的 IPv4 地址，同机测试填 127.0.0.1。";
                return false;
            }
            nickname = Labels.CleanName(name);
            Port = port;
            log("[DreamNet] 正在加入房间");
            try
            {
                connecting = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                pending = connecting.BeginConnect(ip, port, null, null);
                return true;
            }
            catch (Exception ex)
            {
                Fail("连接失败，请检查房间和地址。", ex);
                return false;
            }
        }

        public void Choose(Side side)
        {
            if (Game == null || Game.State != Phase.Lobby || SelectionPending) return;
            if (IsHost) Game.Choose(LocalId, side);
            else Send(Packet.Choose, w => { w.Write(Game.Round); w.Write((byte)side); });
        }

        private double selectionDeadline;

        public bool SelectLoadout(int characterId, int weaponId)
        {
            if (!SceneBattle || Me == null || Game.State != Phase.Lobby || SelectionPending ||
                !ValidSelection(characterId, weaponId) || !SceneRules.CanChooseCharacter(characterId, Me.Team)) return false;
            if (Me.CharacterId == characterId && Me.WeaponId == weaponId) return true;
            if (IsHost) return ApplySelection(LocalId, Game.Round, characterId, weaponId);
            pendingCharacter = characterId;
            pendingWeapon = weaponId;
            selectionDeadline = clock + 5;
            Send(Packet.Loadout, w => { w.Write(Game.Round); w.Write(characterId); w.Write(weaponId); });
            return Game != null;
        }

        private bool ApplySelection(int id, int round, int characterId, int weaponId)
        {
            if (Game.Round != round || !Game.SelectLoadout(id, characterId, weaponId))
            {
                log("[DreamNet] 未接受 P" + id + " 的选项，请检查局号、阶段和配置。");
                return false;
            }
            changed = true;
            log("[DreamNet] P" + id + " 已确认配置 " + characterId + "/" + weaponId);
            return true;
        }

        public void SetReady(bool ready)
        {
            if (IsHost || Game == null || Game.State != Phase.Lobby || SelectionPending) return;
            Send(Packet.Ready, w => { w.Write(Game.Round); w.Write((byte)Game.Map); w.Write(ready); });
        }

        public void Pick(Arena map)
        {
            if (IsHost) Game.Pick(map);
        }

        public bool Start()
        {
            if (!IsHost || !(SceneBattle ? Game.BeginScene() : Game.Begin())) return false;
            if (SceneBattle)
            {
                ResetScene();
                loadDeadline = clock + 90;
                changed = true;
            }
            log("[DreamNet] 开始第 " + Game.Round + " 局，" + Game.Map + "，人数 " + Game.Count());
            return true;
        }

        public void Rematch()
        {
            if (!IsHost || Game.State != Phase.Result) return;
            Game.BackToLobby();
            if (SceneBattle) { ResetScene(); changed = true; }
            log("[DreamNet] 已返回房间");
        }

        private void Send(Packet kind, Action<BinaryWriter> body)
        {
            try { server.Queue(kind, body); }
            catch (IOException ex) { Fail("网络拥堵，请重新加入。", ex); }
        }

        public void Pump(double seconds, Controls input)
        {
            if (Game == null && !Connecting) return;
            double delta = Math.Min(0.5, Math.Max(0, seconds));
            clock += delta;
            try
            {
                if (IsHost) PumpHost(delta, input);
                else PumpClient(input);
            }
            catch (EndOfStreamException ex)
            {
                if (IsHost) Fail("房间数据异常，请重新创建。", ex);
                else Fail("房主已离开或连接中断，请重新加入。", null);
            }
            catch (Exception ex)
            {
                string reason = IsHost ? "房间运行中断，请重新创建。" : Connecting ? "未能加入，请确认房主已建房、IP 正确且在同一网络。" : "房主已离开或连接中断，请重新加入。";
                Fail(reason, ex);
            }
        }

        private void PumpHost(double delta, Controls input)
        {
            for (int i = 0; i < 4 && listener.Poll(0, SelectMode.SelectRead); i++)
            {
                Socket socket = listener.Accept();
                if (guests.Count >= 8) { socket.Close(); continue; }
                guests.Add(new Peer(socket, clock));
            }
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                Peer peer = guests[i];
                try
                {
                    double timeout = SceneBattle && Game.State == Phase.Countdown ? 90 : 8;
                    if (clock - peer.LastRead > (peer.Id == 0 ? 5 : timeout)) throw new TimeoutException("玩家响应超时");
                    peer.Receive(clock, (kind, reader) => Process(peer, kind, reader));
                }
                catch (Exception ex) { Drop(i, ex.Message); }
            }
            if (SceneBattle)
            {
                if (Game.State == Phase.Countdown && clock >= loadDeadline) CancelScene("场景载入超时，请重新准备。");
            }
            else Game.Control(1, Game.Round, input);
            remainder += delta;
            bool publish = changed;
            changed = false;
            while (remainder >= 1.0 / Match.Rate)
            {
                if (!SceneBattle)
                {
                    var before = Game.State;
                    Game.Step();
                    if (before != Phase.Result && Game.State == Phase.Result) log("[DreamNet] 本局结束：" + Game.Notice);
                }
                else if (Game.State == Phase.Lobby)
                {
                    foreach (Runner p in Game.Players) if (p != null && p.HintTime > 0) p.HintTime--;
                }
                remainder -= 1.0 / Match.Rate;
                if (!SceneBattle || Game.State == Phase.Lobby || clock >= nextSend) publish = true;
            }
            if (publish && SceneBattle) nextSend = clock + 0.5;
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                Peer peer = guests[i];
                try
                {
                    if (publish && peer.Id > 0 && peer.Rejection == null)
                        peer.Publish(Game, SceneBattle, FrameSequence, SceneFrame);
                    if (peer.Flush() && peer.Rejection != null) Drop(i, peer.Rejection);
                }
                catch (Exception ex) { Drop(i, ex.Message); }
            }
        }

        private void Process(Peer peer, Packet kind, BinaryReader r)
        {
            if (peer.Id == 0)
            {
                if (kind != Packet.Hello || r.ReadUInt16() != Version) { peer.Reject("联机版本不同，请使用同一版本。"); return; }
                string name = Snapshot.Text(r);
                if (Game.State != Phase.Lobby) { peer.Reject("对局已经开始，请等房主返回房间再加入。"); return; }
                peer.Id = Game.Add(name);
                if (peer.Id == 0) { peer.Reject("房间已满，最多支持 4 人。"); return; }
                log("[DreamNet] 玩家 P" + peer.Id + " 已加入");
                return;
            }
            if (kind == Packet.Ping) return;
            int round = r.ReadInt32();
            if (kind == Packet.Choose)
            {
                Side side = (Side)r.ReadByte();
                if (round == Game.Round) Game.Choose(peer.Id, side);
            }
            else if (kind == Packet.Ready)
            {
                Arena map = (Arena)r.ReadByte();
                bool ready = r.ReadBoolean();
                if (round == Game.Round && map == Game.Map) Game.Ready(peer.Id, ready);
            }
            else if (SceneBattle && kind == Packet.Loadout)
            {
                int characterId = r.ReadInt32();
                int weaponId = r.ReadInt32();
                ApplySelection(peer.Id, round, characterId, weaponId);
            }
            else if (SceneBattle && kind == Packet.Loaded) MarkLoaded(peer.Id, round);
            else if (SceneBattle && kind == Packet.Intent)
            {
                int number = r.ReadInt32();
                BattleInput intent = BattleInput.Read(r);
                if (round == Game.Round && Game.State == Phase.Playing) Record(peer.Id, number, intent);
            }
            else if (!SceneBattle && kind == Packet.Input) Game.Control(peer.Id, round, new Controls(r.ReadSByte(), r.ReadSByte(), r.ReadBoolean(), r.ReadBoolean()));
            else throw new InvalidDataException("不支持的操作");
        }

        private void Drop(int index, string reason)
        {
            Peer peer = guests[index];
            if (peer.Id > 0)
            {
                Game.Remove(peer.Id);
                if (SceneBattle && Game.State == Phase.Lobby) ResetScene();
                changed = true;
            }
            guests.RemoveAt(index);
            peer.Dispose();
            log("[DreamNet] 已关闭 P" + peer.Id + " 的连接：" + reason);
        }

        private void PumpClient(Controls input)
        {
            if (connecting != null)
            {
                if (clock > 6) throw new TimeoutException("连接超时");
                if (!pending.IsCompleted) return;
                connecting.EndConnect(pending);
                server = new Peer(connecting, clock);
                connecting = null;
                pending = null;
                server.Queue(Packet.Hello, w => { w.Write(Version); w.Write(nickname); });
            }
            server.Receive(clock, OnPacket);
            if (server.Rejection != null) { Fail(server.Rejection, null); return; }
            double timeout = SceneBattle && Game != null && Game.State == Phase.Countdown ? 90 : 8;
            if (clock - server.LastRead > timeout) throw new TimeoutException("房主响应超时");
            if (!SceneBattle && Game != null && Game.State == Phase.Playing)
            {
                if (Game.Round != sentRound || input.Skill || input.Launch || previous.X != input.X || previous.Z != input.Z || clock >= nextSend)
                {
                    server.Queue(Packet.Input, delegate(BinaryWriter w)
                    {
                        w.Write(Game.Round);
                        w.Write((sbyte)Math.Sign(input.X));
                        w.Write((sbyte)Math.Sign(input.Z));
                        w.Write(input.Skill);
                        w.Write(input.Launch);
                    });
                    nextSend = clock + 0.1;
                    previous = input;
                    sentRound = Game.Round;
                }
            }
            else if (Game != null && clock >= nextSend)
            {
                server.Queue(Packet.Ping, null);
                nextSend = clock + 1;
            }
            server.Flush();
        }

        private void OnPacket(Packet kind, BinaryReader reader)
        {
            if (kind == Packet.Rejected) { server.Rejection = Snapshot.Text(reader); return; }
            if (kind != Packet.State || reader.ReadUInt16() != Version) throw new InvalidDataException("房间版本不兼容");
            int id = reader.ReadByte();
            Match state = Snapshot.Read(reader, SceneBattle, ValidSelection);
            if (id <= 1 || state.Get(id) == null || state.Get(1) == null || (LocalId != 0 && LocalId != id)) throw new InvalidDataException("房间成员无效");
            if (SceneBattle)
            {
                int number = reader.ReadInt32();
                int size = reader.ReadUInt16();
                if (number < 0 || size > FrameLimit || size != reader.BaseStream.Length - reader.BaseStream.Position)
                    throw new InvalidDataException("无效的场景数据");
                if (Game == null || state.Round != Game.Round) ResetScene();
                else if (state.State == Phase.Lobby && Game.State != Phase.Lobby)
                    ResetScene(keepWinner: Game.State == Phase.Result);
                FrameSequence = number;
                SceneFrame = size == 0 ? null : reader.ReadBytes(size);
                if (state.State == Phase.Result && !receivedWinner.HasValue)
                {
                    receivedWinner = state.Winner;
                    resultMap = state.Map;
                    if (SceneFrame != null)
                    {
                        var finalFrame = new BattleFrame();
                        try
                        {
                            finalFrame.Decode(SceneFrame, state);
                            resultStats = RoundStats.FromFrame(finalFrame);
                        }
                        catch (InvalidDataException ex)
                        {
                            log("[DreamNet] 第 " + state.Round + " 局结算统计不可用：" + ex.Message);
                            SceneFrame = null;
                        }
                        catch (EndOfStreamException ex)
                        {
                            log("[DreamNet] 第 " + state.Round + " 局结算统计不完整：" + ex.Message);
                            SceneFrame = null;
                        }
                    }
                }
                if (SelectionPending)
                {
                    var me = state.Get(id);
                    if (state.State != Phase.Lobby || (me.CharacterId == pendingCharacter && me.WeaponId == pendingWeapon))
                        pendingCharacter = pendingWeapon = 0;
                    else if (clock >= selectionDeadline)
                    {
                        pendingCharacter = pendingWeapon = 0;
                        log("[DreamNet] 未收到配置确认，保留房主已确认的选项。");
                        me.Tell("修改未确认，请检查当前配置。");
                    }
                }
            }
            if (Game == null) log("[DreamNet] 已加入，玩家 P" + id);
            LocalId = id;
            Game = state;
        }

        private void Fail(string message, Exception cause)
        {
            log("[DreamNet] " + message + (cause == null ? "" : " " + cause));
            Leave();
            Error = message;
        }

        public void Leave()
        {
            if (IsHost || server != null || connecting != null) log("[DreamNet] 离开房间");
            if (listener != null) listener.Close();
            if (connecting != null) connecting.Close();
            if (server != null) server.Dispose();
            foreach (Peer guest in guests) guest.Dispose();
            guests.Clear();
            listener = connecting = null;
            pending = null;
            server = null;
            Game = null;
            LocalId = 0;
            sentRound = -1;
            clock = remainder = nextSend = 0;
            changed = false;
            if (SceneBattle) ResetScene();
            Error = "";
        }

        public void LeaveWithError(string message)
        {
            Fail(message, null);
        }

        public void Dispose() { Leave(); }
    }
}
