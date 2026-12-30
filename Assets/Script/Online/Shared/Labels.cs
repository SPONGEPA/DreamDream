using System;
using System.Text;

namespace DreamNet
{
    public static class Labels
    {
        public static string CleanName(string value)
        {
            var text = new StringBuilder(10);
            foreach (char c in value ?? "")
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-') text.Append(c);
                if (text.Length == 10) break;
            }
            return text.Length == 0 ? "旅梦人" : text.ToString();
        }

        public static string Team(Side side)
        {
            return side == Side.Angel ? "梦天使" : side == Side.Demon ? "梦恶魔" : "待选阵营";
        }

        public static string Title(Arena arena)
        {
            return arena == Arena.Domino ? "Domino" : arena == Arena.Swarm ? "蟑螂海" : "黑白块";
        }

        public static string Skill(Arena arena, Side side)
        {
            bool angel = side == Side.Angel;
            if (arena == Arena.Domino) return angel ? "金牌补链" : "拆除立牌";
            if (arena == Arena.Swarm) return angel ? "范围净化" : "虫群分裂";
            return angel ? "十字铺白" : "九宫染黑";
        }

        public static string Mission(Arena arena, Side side)
        {
            bool angel = side == Side.Angel;
            if (arena == Arena.Domino) return angel ? "补通一路，在 S 按空格推倒终点 T" : "拆断牌路，守住终点直到时间耗尽";
            if (arena == Arena.Swarm) return angel ? "净化虫群，连续 10 秒保持清场" : "让虫群达到 15 只，或拖到超时";
            return angel ? "最后离格翻白，时间到时白格多胜" : "最后离格翻黑，时间到时黑格多胜";
        }

        public static string How(Arena arena, Side side)
        {
            bool angel = side == Side.Angel;
            if (arena == Arena.Domino) return angel ? "补最近缺口，金牌保护 10 秒" : "拆最近立牌，保护圈消失后可拆金牌";
            if (arena == Arena.Swarm) return angel ? "清除圈内至多 4 只" : "让圈内最近一只分裂";
            return angel ? "十字范围翻白，跳过有人站立的格子" : "九格范围翻黑，跳过有人站立的格子";
        }

        public static string Clock(int ticks)
        {
            int s = (ticks + Match.Rate - 1) / Match.Rate;
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        public static string Cooldown(Runner p)
        {
            return p.Cooldown == 0 ? "就绪" : ((float)p.Cooldown / Match.Rate).ToString("0.0") + "s";
        }

        public static string Score(Match m)
        {
            if (m.Map == Arena.Tiles)
            {
                int white = m.White;
                return "白  " + white + "    :    " + (m.Tiles.Length - white) + "  黑";
            }
            if (m.Map == Arena.Swarm)
                return "虫群 " + m.Bugs.Count + "/15    待刷 " + (Board.Quota - m.Spawned) + "    清场 " + (m.ClearTicks / Match.Rate) + "/10s";
            if (m.State == Phase.Result && m.Winner == Side.Angel) return "连锁成功  ·  终点已倒";
            if (m.Reset > 0) return "连锁中断  ·  即将复位";
            if (m.Wave > 0) return "连锁进行中";
            int[] gaps = new int[Board.Lanes];
            for (int i = 0; i < m.Cards.Length; i++)
                if (m.Cards[i].Kind == CardKind.Gap || m.Cards[i].Kind == CardKind.Planned) gaps[i / Board.Length]++;
            return "上 / 中 / 下路缺牌    " + gaps[2] + "   /   " + gaps[1] + "   /   " + gaps[0];
        }

        public static string Result(Match m)
        {
            return m.Winner == Side.None ? "双方平局" : Team(m.Winner) + "获胜";
        }

        public static string Prompt(Match m, Runner p)
        {
            if (p.HintTime > 0) return p.Hint;
            if (m.Map == Arena.Domino)
            {
                if (m.Wave > 0) return "连锁期间不能改动牌路";
                if (p.Team == Side.Angel && Board.Start.DistanceSquared(p.X, p.Z) <= Board.StartReach * Board.StartReach) return "空格  ·  从 S 启动连锁";
                if (m.Dealt < Board.CardCount) return "做梦人铺牌中  ·  虚线为缺口";
            }
            if (m.Map == Arena.Swarm && m.Spawned < Board.Quota) return "每 2 秒有新虫从巢口出现";
            if (m.Count() == 3 && m.Count(p.Team) == 1) return "单人方加成  ·  移速提升，冷却缩短";
            return Mission(m.Map, p.Team);
        }
    }
}
