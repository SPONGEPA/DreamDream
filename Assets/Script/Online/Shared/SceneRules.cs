namespace DreamNet
{
    public static class SceneRules
    {
        public const int TileColumns = 12, TileRows = 8, TileCount = TileColumns * TileRows;
        public const int TileSeconds = 90;
        public const int SwarmSeconds = 120;

        public const int LightId = 1, GaleId = 2;

        public static bool CanChooseCharacter(int characterId, Side side)
        {
            return characterId != GaleId || side == Side.Demon;
        }

        internal static bool StandardSelection(int characterId, int weaponId)
        {
            return (characterId == LightId || characterId == GaleId) && (weaponId == 1 || weaponId == 2 || weaponId == 3 || weaponId == 4);
        }

        public static string MapName(Arena map)
        {
            switch (map)
            {
                case Arena.Domino: return "Domino";
                case Arena.Swarm: return "CockroachesSea";
                default: return "BlackAndWhite";
            }
        }

        public static void Spawn(Arena map, System.Collections.Generic.IReadOnlyList<Runner> players, int index, out float x, out float z)
        {
            Side team = players[index].Team;
            bool second = false;
            for (int i = 0; i < index; i++)
                if (players[i].Team == team) second = true;
            bool angel = team == Side.Angel;
            if (map == Arena.Tiles)
            {
                x = angel ? -9 : 9;
                z = angel == second ? 7 : -3;
            }
            else if (map == Arena.Domino)
            {
                x = (angel ? -7 : 7) * (second ? -1 : 1);
                z = angel ? -12 : 8.5f;
            }
            else
            {
                x = angel ? -6.202f : 7.053f;
                z = second ? 1.667f : 3.667f;
            }
        }

        public static string Duration(Arena map)
        {
            int seconds = map == Arena.Tiles ? TileSeconds : map == Arena.Swarm ? SwarmSeconds : 240;
            return seconds + " 秒 / 局";
        }

        public static string Skill(Arena map, Side side)
        {
            bool angel = side == Side.Angel;
            if (map == Arena.Domino) return angel ? "黄金骨牌" : "蛮力推倒";
            if (map == Arena.Swarm) return angel ? "净化光环" : "分裂催化";
            return angel ? "十字铺白" : "九格染黑";
        }

        public static string Mission(Arena map, Side side)
        {
            bool angel = side == Side.Angel;
            if (map == Arena.Domino) return angel ? "保护牌路，让连锁推倒终点牌。" : "破坏中间牌，守住终点直到时间耗尽。";
            if (map == Arena.Swarm) return angel ? "命中消灭蟑螂，连续清场 10 秒。" : "命中使蟑螂分裂，达到 15 只或守到超时。";
            return angel ? "最后离格翻白，时间到时白格多胜。" : "最后离格翻黑，时间到时黑格多胜。";
        }

        public static string How(Arena map, Side side)
        {
            bool angel = side == Side.Angel;
            if (map == Arena.Domino) return angel ? "在瞄准点补牌，场上最多 3 张金牌。" : "靠近立牌后推倒，不能直接推终点牌。";
            if (map == Arena.Swarm) return angel ? "清除自身附近的蟑螂。" : "让附近一只蟑螂额外分裂。";
            return angel ? "十字向四方各延伸两格，只翻无人站立的格子。" : "九格范围内翻黑，跳过有人站立的格子。";
        }
    }
}
