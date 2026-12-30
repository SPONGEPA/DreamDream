using System.Collections.Generic;
using Script.Charactor;
using Script.Charactor.Bullet;
using Script.Map;
using UnityEngine;

namespace Script.SelectPage
{
    internal enum Choice { Character, Weapon, Pattern, Map }

    internal sealed class MenuOption
    {
        internal readonly int Id;
        internal readonly string Key, Title, Description;
        internal readonly Motif Icon;
        private readonly Sprite sprite;

        private MenuOption(int id, string key, string title, string description, Motif icon, string path)
        {
            Id = id;
            Key = key;
            Title = title;
            Description = description ?? "";
            Icon = icon;
            string illustration = key switch
            {
                "Light" => "Dawn",
                "Gale" => "Gale",
                "CockroachesSea" => "Swarm",
                "BlackAndWhite" => "Tiles",
                "Domino" => "Domino",
                "Climbing" => "Summit",
                "NormalWeapon" => "Glyph01",
                "ShotGun3" => "Glyph02",
                "ShotGun6" => "Glyph03",
                "TrackingGun" => "Glyph04",
                "NormalBullet" => "Glyph05",
                "TrackingBullet" => "Glyph06",
                "ReboundBullet" => "Glyph07",
                "DominoWhite" => "Glyph08",
                "DominoRed" => "Glyph09",
                "DominoBlue" => "Glyph10",
                "DominoPurple" => "Glyph11",
                _ => null
            };
            if (illustration != null) sprite = Illustration(illustration);
            if (!sprite && !string.IsNullOrWhiteSpace(path)) sprite = Resources.Load<Sprite>("UI/SelectPage/" + path);
        }

        internal static Sprite Illustration(string name) => Resources.Load<Sprite>("UI/DreamMenu/Illustrations/" + name);

        internal string Summary(bool demon)
        {
            switch (Key)
            {
                case "Light": return demon ? Description.Replace("梦天使", "梦恶魔") : Description;
                case "CockroachesSea": return demon ? "分裂至 15 只，或守到超时。" : "连续清场 10 秒。";
                case "Domino": return demon ? "打断连锁，守住终点牌。" : "保护牌路，让终点牌倒下。";
                case "BlackAndWhite": return demon ? "最后离格翻黑，90 秒后黑格多胜。" : "最后离格翻白，90 秒后白格多胜。";
                case "Climbing": return "按顺序点亮星台，先抵达山顶。";
                default: return Description;
            }
        }

        internal static string CharacterTitle(CharacterConfig item) => item == null ? "" :
            item.characterName == "Light" ? "光" : item.characterName == "Gale" ? "狂风恶魔" : item.characterName;

        internal static string WeaponTitle(WeaponConfig item) => item == null ? "" : TitlePart(item.description, item.weaponName);

        internal static string MapTitle(string key)
        {
            switch (key)
            {
                case "BlackAndWhite": return "黑白块";
                case "CockroachesSea": return "蟑螂海";
                case "Domino": return "多米诺骨牌";
                default: return string.IsNullOrEmpty(key) ? "" : MapConfigDatabase.Get(key)?.displayName ?? key;
            }
        }

        private static string TitlePart(string text, string fallback)
        {
            int at = text?.IndexOf('：') ?? -1;
            return at > 0 ? text.Substring(0, at) : fallback;
        }

        private static string Details(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Substring(text.IndexOf('：') + 1);
        }

        private static string PatternTitle(BulletConfig item)
        {
            switch (item.bulletName)
            {
                case "DominoWhite": return "白牌";
                case "DominoRed": return "红牌";
                case "DominoBlue": return "蓝牌";
                case "DominoPurple": return "紫牌";
                default: return TitlePart(item.description, item.bulletName);
            }
        }

        internal Sprite IconSprite => sprite;

        internal static List<MenuOption> Options(Choice kind, bool online)
        {
            var list = new List<MenuOption>();
            var seen = new HashSet<int>();
            switch (kind)
            {
                case Choice.Character:
                    foreach (var row in CharacterConfigDatabase.All)
                    {
                        if (row == null || row.id <= 0 || string.IsNullOrEmpty(row.characterName)) continue;
                        var item = CharacterConfigDatabase.Get(row.id);
                        if (item?.characterName != row.characterName || CharacterConfigDatabase.Get(row.characterName)?.id != row.id ||
                            string.IsNullOrEmpty(item.prefabPath) || !seen.Add(row.id)) continue;
                        var prefab = Resources.Load<GameObject>(item.prefabPath);
                        if (prefab == null || !prefab.GetComponent<ICharacter>() || (online && !prefab.GetComponent<PlayerInputHandler>()))
                        {
                            Debug.LogWarning($"[DreamMenu] 角色 {row.id} 缺少预制体或必要组件。");
                            continue;
                        }
                        list.Add(new MenuOption(item.id, item.characterName, CharacterTitle(item), Details(item.description), Motif.Light, item.iconSpritePath));
                    }
                    break;
                case Choice.Weapon:
                    foreach (var row in WeaponConfigDatabase.AllOrdered)
                    {
                        if (row == null || row.id <= 0 || string.IsNullOrEmpty(row.weaponName)) continue;
                        var item = WeaponConfigDatabase.Get(row.id);
                        if (item?.weaponName != row.weaponName || WeaponConfigDatabase.Get(row.weaponName)?.id != row.id || !seen.Add(row.id)) continue;
                        string path = string.IsNullOrEmpty(item.modelPrefabPath) ? "Prefab/Weapon/DataWeapon" : item.modelPrefabPath;
                        var prefab = Resources.Load<GameObject>(path);
                        if (prefab == null || prefab.GetComponent<IWeapon>() == null)
                        {
                            Debug.LogWarning($"[DreamMenu] 装备 {row.id} 缺少预制体或必要组件。");
                            continue;
                        }
                        list.Add(new MenuOption(item.id, item.weaponName, WeaponTitle(item), Details(item.description), Motif.Orbit, item.iconSpritePath));
                    }
                    break;
                case Choice.Pattern:
                    foreach (var row in BulletConfigDatabase.AllOrdered)
                    {
                        if (row == null || row.patternOnly || row.id <= 0 || string.IsNullOrEmpty(row.bulletName)) continue;
                        var item = BulletConfigDatabase.Get(row.id);
                        if (item?.bulletName != row.bulletName || BulletConfigDatabase.Get(row.bulletName)?.id != row.id || !seen.Add(row.id)) continue;
                        list.Add(new MenuOption(item.id, item.bulletName, PatternTitle(item), Details(item.description), Motif.Orbit, item.iconSpritePath));
                    }
                    break;
                case Choice.Map:
                    foreach (var item in MapConfigDatabase.AllOrdered)
                    {
                        if (item == null || string.IsNullOrEmpty(item.mapName) || MapConfigDatabase.Get(item.mapName)?.id != item.id || !seen.Add(item.id)) continue;
                        var icon = Motif.Summit;
                        string details = item.description;
                        switch (item.mapName)
                        {
                            case "CockroachesSea": icon = Motif.Swarm; details = "清空虫群，连续保持 10 秒。"; break;
                            case "Domino": icon = Motif.Domino; details = "保护牌路，让连锁抵达终点。"; break;
                            case "BlackAndWhite": icon = Motif.Tiles; details = "最后离格决定颜色，90 秒后比较格数。"; break;
                        }
                        list.Add(new MenuOption(item.id, item.mapName, MapTitle(item.mapName), details, icon, item.iconSpritePath));
                    }
                    break;
            }
            return list;
        }
    }

    internal sealed class ChoiceRow
    {
        internal readonly Choice Kind;
        internal readonly List<MenuOption> Items;
        internal int Index;
        internal bool Demon;
        internal MenuOption Current => Items.Count == 0 ? null : Items[Index];
        internal string Label => Kind == Choice.Character ? "角色" : Kind == Choice.Map ? "地图" : Kind == Choice.Pattern ? "弹幕" : "武器";
        private string Field => Kind == Choice.Character ? "charactername" : Kind == Choice.Map ? "mapname" : Kind == Choice.Pattern ? "bulletname" : "weaponname";

        internal ChoiceRow(Choice kind, Dictionary<string, string> info)
        {
            Kind = kind;
            Demon = info.TryGetValue("soloRace", out string race) && race == "2";
            Items = Available(MenuOption.Options(kind, false));
            info.TryGetValue(Field, out var key);
            Index = Mathf.Max(0, Items.FindIndex(x => x.Key == key));
        }

        internal ChoiceRow(Choice kind, List<MenuOption> options, int id, bool demon = false)
        {
            Kind = kind;
            Demon = demon;
            Items = Available(options);
            Index = Mathf.Max(0, Items.FindIndex(x => x.Id == id));
        }

        private List<MenuOption> Available(List<MenuOption> options)
        {
            if (Kind != Choice.Character) return options;
            var side = Demon ? DreamNet.Side.Demon : DreamNet.Side.Angel;
            return options.FindAll(item => DreamNet.SceneRules.CanChooseCharacter(item.Id, side));
        }

        internal void Apply(Dictionary<string, string> info)
        {
            if (Current != null) info[Field] = Current.Key;
        }
    }
}
