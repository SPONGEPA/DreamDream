using System.Collections.Generic;
using Script.Charactor;
using Script.Charactor.Bullet;
using UnityEngine;

namespace Script.IManager
{
    public class CharacterSystem : IGameSystem
    {
        private string _characterName;
        private string _weaponName;
        private string _bulletName;

        private readonly List<ICharacter> Characters = new List<ICharacter>();
        public ICharacter LocalCharacter { get; private set; }

        public ICharacter Player(int id)
        {
            foreach (var character in Characters)
                if (character != null && character.PlayerId == id) return character;
            return null;
        }

        private int angelNum = 0;
        private int demonNum = 0;

        public CharacterSystem(DreamDreamGame DDGame, Dictionary<string, string> gameInfo) : base(DDGame)
        {
            _characterName = gameInfo.TryGetValue("charactername", out string c) ? c : "";
            _weaponName    = gameInfo.TryGetValue("weaponname",    out string w) ? w : "";
            _bulletName    = gameInfo.TryGetValue("bulletname",    out string b) ? b : "";
            Initialize();
        }

        public override void Initialize()
        {
            base.Initialize();
        }

        public List<ICharacter> GetCharacters()
        {
            return Characters;
        }

        public void InitCharacter()
        {
            var game = DreamDreamGame.Instance;
            Vector3[] spawns = game.GetInitCharacterPosition();
            var battle = game.Online;
            if (battle == null)
            {
                var role = CharacterConfigDatabase.Get(_characterName);
                if (game.Solo != null && (role == null || !DreamNet.SceneRules.CanChooseCharacter(role.id, (DreamNet.Side)game.Solo.LocalSide)))
                    role = CharacterConfigDatabase.Get(DreamNet.SceneRules.LightId);
                var selection = string.IsNullOrEmpty(_weaponName) ? WeaponConfigDatabase.Get(role?.defaultWeaponId ?? 0) :
                    WeaponConfigDatabase.Get(_weaponName);
                if (game.Solo == null)
                {
                    CreatePlayer(role, selection, spawns.Length == 0 ? Vector3.zero : spawns[0], 1, 1, true, false, false);
                    return;
                }
                if (spawns.Length < 2) throw new System.InvalidOperationException("单人对战需要两个出生点");
                int side = game.Solo.LocalSide;
                var rival = CharacterConfigDatabase.Get(side == 1 ? DreamNet.SceneRules.GaleId : DreamNet.SceneRules.LightId);
                if (role == null || rival == null) throw new System.InvalidOperationException("单人对战缺少阵营角色配置");
                CreatePlayer(role, selection, spawns[side - 1], 1, side, true, false, false);
                CreatePlayer(rival, WeaponConfigDatabase.Get(rival.defaultWeaponId), spawns[2 - side], 2, 3 - side, false, false, false);
                game.Solo.Bind(LocalCharacter, Player(2));
                return;
            }

            if (spawns.Length < battle.Players.Count)
                throw new System.InvalidOperationException("场景中缺少多人出生点");
            for (int i = 0; i < battle.Players.Count; i++)
            {
                var seat = battle.Players[i];
                CreatePlayer(CharacterConfigDatabase.Get(seat.CharacterId), WeaponConfigDatabase.Get(seat.WeaponId),
                    spawns[i], seat.Id, (int)seat.Team, seat.Id == battle.LocalId, true, !battle.IsHost);
            }
        }

        private void CreatePlayer(CharacterConfig charConfig, WeaponConfig weaponConfig, Vector3 position,
            int id, int race, bool local, bool online, bool replica)
        {
            if (charConfig == null)
            {
                Debug.LogError($"[CharacterSystem] 找不到 P{id} 的角色配置");
                return;
            }

            // ── 2. 实例化角色 prefab ─────────────────────────────────────────
            GameObject charPrefab = Resources.Load<GameObject>(charConfig.prefabPath);
            if (charPrefab == null)
            {
                Debug.LogError($"[CharacterSystem] 找不到角色预制体：Resources/{charConfig.prefabPath}");
                return;
            }

            if (charPrefab.GetComponent<ICharacter>() == null)
            {
                Debug.LogError($"[CharacterSystem] 角色预制体上缺少 ICharacter 组件：{charConfig.prefabPath}");
                return;
            }

            if (weaponConfig == null)
            {
                Debug.LogError($"[CharacterSystem] 找不到 P{id} 的武器配置");
                return;
            }

            // ── 4. 实例化 DataWeapon prefab 并注入配置 ───────────────────────
            string weaponPrefabPath = !string.IsNullOrEmpty(weaponConfig.modelPrefabPath)
                ? weaponConfig.modelPrefabPath
                : "Prefab/Weapon/DataWeapon";

            GameObject weaponPrefab = Resources.Load<GameObject>(weaponPrefabPath);
            if (weaponPrefab == null)
            {
                Debug.LogError($"[CharacterSystem] 找不到武器预制体：Resources/{weaponPrefabPath}");
                return;
            }

            GameObject staging = null;
            if (!local)
            {
                staging = new GameObject("Remote player setup");
                staging.SetActive(false);
            }
            var obj = Object.Instantiate(charPrefab, position, charPrefab.transform.rotation,
                staging == null ? null : staging.transform);
            if (staging != null)
            {
                foreach (var input in obj.GetComponentsInChildren<UnityEngine.InputSystem.PlayerInput>(true))
                    input.enabled = false;
                obj.transform.SetParent(null, true);
                Object.Destroy(staging);
            }
            ICharacter newCharacter = obj.GetComponent<ICharacter>();
            if (!online && DreamDreamGame.Instance.Solo == null) race = newCharacter.GetRace();
            newCharacter.BindPlayer(id, race, local, online, replica);
            if (online) obj.name = $"{charPrefab.name} P{id}";
            IWeapon weapon = Object.Instantiate(weaponPrefab, newCharacter.transform).GetComponent<IWeapon>();
            weapon.transform.SetAsFirstSibling();

            // 注入武器配置（如果是 DataWeapon）
            if (weapon is DataWeapon dataWeapon)
            {
                dataWeapon.SetConfigById(weaponConfig.id);
                if (!online && local) ApplySelectedBullet(dataWeapon, weaponConfig);
            }

            newCharacter.SetWeapon(weapon);

            // ── 5. 子弹通过 weaponConfig.bulletId 已绑定，无需再单独 Load ─────
            //    旧路径：newCharacter.GetWeapon().SetBullet(Resources.Load<IBullet>(bulletPath));
            //    DataWeapon.Fire() 直接从 BulletConfigDatabase 取 bulletId 创建子弹。
            //    若仍需覆盖子弹，可按 bulletName 查表并调用 dataWeapon 的相关方法。

            AddCharacter(newCharacter, race);
            if (local) LocalCharacter = newCharacter;
        }

        /// <summary>
        /// 把选弹页面选中的子弹应用到武器上。
        /// 为避免改动配置表原始数据，这里拷贝一份武器配置再替换 bulletId。
        /// </summary>
        /// <param name="dataWeapon">已实例化的数据驱动武器</param>
        /// <param name="weaponConfig">武器表里的原始配置</param>
        private void ApplySelectedBullet(DataWeapon dataWeapon, WeaponConfig weaponConfig)
        {
            if (string.IsNullOrEmpty(_bulletName))
            {
                return;
            }

            BulletConfig bulletConfig = BulletConfigDatabase.Get(_bulletName);
            if (bulletConfig == null)
            {
                Debug.LogWarning($"[CharacterSystem] 找不到子弹配置：name={_bulletName}，沿用武器默认子弹。");
                return;
            }

            if (bulletConfig.id == weaponConfig.bulletId)
            {
                return;
            }

            WeaponConfig runtimeConfig = new WeaponConfig
            {
                id               = weaponConfig.id,
                weaponName       = weaponConfig.weaponName,
                description      = weaponConfig.description,
                bulletId         = bulletConfig.id,
                fireRate         = weaponConfig.fireRate,
                fireMode         = weaponConfig.fireMode,
                bulletNum        = weaponConfig.bulletNum,
                fireAngle        = weaponConfig.fireAngle,
                modelPrefabPath  = weaponConfig.modelPrefabPath,
                muzzleEffectPath = weaponConfig.muzzleEffectPath,
                iconSpritePath   = weaponConfig.iconSpritePath
            };

            dataWeapon.SetConfig(runtimeConfig);
        }

        public void AddCharacter(ICharacter newCharacter, int newbelong)
        {
            switch (DreamDreamGame.Instance.GetRace(newCharacter))
            {
                case 1: angelNum++; break;
                case 2: demonNum++; break;
            }
            DreamDreamGame.Instance.SetBelong(newCharacter, newbelong);
            Characters.Add(newCharacter);
        }

        public void RemoveCharacter(ICharacter character)
        {
            if (DreamDreamGame.Active?.Online != null || !Characters.Remove(character)) return;
            switch (DreamDreamGame.Instance.GetRace(character))
            {
                case 1: angelNum--; break;
                case 2: demonNum--; break;
            }

            if (angelNum == 0)
            {
                DreamDreamGame.Instance.GameOver(2);
            }
            else if (demonNum == 0)
            {
                DreamDreamGame.Instance.GameOver(1);
            }
        }

        public int GetRace(ICharacter character)
        {
            return character.GetRace();
        }

        public int GetHP()
        {
            if (LocalCharacter != null) return LocalCharacter.GetHP();
            return Characters.Count > 0 && Characters[0] != null ? Characters[0].GetHP() : 0;
        }
    }
}
