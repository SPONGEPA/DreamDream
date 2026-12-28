using System;

namespace DreamNet
{
    public sealed class PlaySession : IDisposable
    {
        public readonly Room Local;
        public bool Duo { get { return partner != null && !Local.SceneBattle; } }
        public bool Practicing { get { return partner != null && Local.SceneBattle; } }
        public bool LocalWindow { get; private set; }

        public bool OpenLocalWindow(string name, int hostPort)
        {
            if (!Local.SceneBattle || Local.Game != null || Local.Connecting || hostPort < 0 || hostPort > 65535)
                return false;
            Leave();
            LocalWindow = hostPort == 0 ? Local.Host(name, 0, true) : Local.Join(name, "127.0.0.1", hostPort);
            return LocalWindow;
        }

#if UNITY_EDITOR || DREAMNET_CHECK
        private PracticeGuest practice;

        public void OpenPractice(string name)
        {
            if (!Local.SceneBattle || Local.Game != null || Local.Connecting) return;
            Leave();
            if (!Local.Host(name, 0, true)) return;
            partner = new Room(logger, true, Local.ValidSelection);
            practice = new PracticeGuest();
            if (!partner.Join("本机陪练", "127.0.0.1", Local.Port)) ClosePair(partner.Error);
        }
#endif
        public string Error { get { return pairError.Length > 0 ? pairError : Local.Error; } }
        private readonly Action<string> logger;
        private Room partner;
        private string pairError = "";
        private double retry;

        public PlaySession(Action<string> logger = null, bool sceneBattle = false, Func<int, int, bool> validSelection = null)
        {
            this.logger = logger;
            Local = new Room(logger, sceneBattle, validSelection);
        }

        public void Host(string name)
        {
            Leave();
            Local.Host(name);
        }

        public void Join(string name, string ip)
        {
            Leave();
            Local.Join(name, ip);
        }

        public void OpenDuo(string name)
        {
            if (Local.SceneBattle) return;
            Leave();
            if (!Local.Host(name, 0, true)) return;
            Local.Choose(Side.Angel);
            partner = new Room(logger);
            partner.Join("同屏玩家", "127.0.0.1", Local.Port);
        }

        public void Pump(double seconds, Controls first, Controls second)
        {
            Local.Pump(seconds, first);
            if (partner == null) return;
            partner.Pump(seconds, second);
            if (Local.Game == null || (!partner.Connecting && partner.Game == null))
            {
                ClosePair(Local.Error.Length > 0 ? Local.Error : partner.Error);
                return;
            }
            if (partner.Game == null) return;
#if UNITY_EDITOR || DREAMNET_CHECK
            if (practice != null)
            {
                try { practice.Pump(partner, seconds); }
                catch (System.IO.InvalidDataException error) { PracticeFailed(error); return; }
                catch (System.IO.IOException error) { PracticeFailed(error); return; }
            }
#endif
            retry -= seconds;
            if (retry > 0 || partner.Game.State != Phase.Lobby || Local.Game.State != Phase.Lobby) return;
            if (partner.Game.Round != Local.Game.Round || partner.Game.Map != Local.Game.Map) return;
            Side wanted = Local.Me.Team == Side.None ? Side.None : Local.Me.Team == Side.Angel ? Side.Demon : Side.Angel;
            if (partner.Me.Team != wanted) partner.Choose(wanted);
            else if (wanted != Side.None && !partner.Me.Ready) partner.SetReady(true);
            else return;
            retry = 0.15;
        }

#if UNITY_EDITOR || DREAMNET_CHECK
        private void PracticeFailed(Exception error)
        {
            if (logger != null) logger("[DreamNet] 陪练读取战斗状态失败：" + error.Message);
            ClosePair("陪练无法读取战斗状态，请重新进入。");
        }
#endif

        private void ClosePair(string error)
        {
            Leave();
            pairError = string.IsNullOrEmpty(error) ? "本机连接已断开，请重新进入。" : error;
        }

        public void Leave()
        {
            if (partner != null) partner.Dispose();
            partner = null;
#if UNITY_EDITOR || DREAMNET_CHECK
            practice = null;
#endif
            Local.Leave();
            LocalWindow = false;
            pairError = "";
            retry = 0;
        }

        public void Dispose() { Leave(); }
    }
}
