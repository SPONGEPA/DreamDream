using System;
using System.Collections;
using System.Collections.Generic;
using Script;
using Script.Charactor;
using Script.Charactor.Bullet;
using Script.Dreamer;
using Script.IManager;
using Script.PageState;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

public class DreamDreamGame
{
    // Start is called before the first frame update
    private static DreamDreamGame _instance;

    public static DreamDreamGame Instance
    {
        get
        {
            if (_instance == null)
                _instance = new DreamDreamGame();
            return _instance;
        }
    }

    private BattleState m_BattleState = null;

    private CharacterSystem m_CharacterSystem = null;
    private MapSystem m_MapSystem = null;
    private BulletSystem m_BulletSystem = null;
    private DamageSystem m_DamageSystem = null;
    private DreamerSystem m_DreamerSystem = null;
    private EventSystem m_EventSystem = null;

    private PlayerInfoUI m_PlayerInfoUI = null;

    private List<PlayerInputHandler> m_PlayerInputHandlers = new List<PlayerInputHandler>();
    //private BulletPool m_BulletPool = null;

    //private string mapName = "CockroachesSea";
    private DreamDreamGame(){}

    /// <summary>战斗管线是否已初始化（Initinal 已执行）。用于发射器判断能否走对象池管线。</summary>
    public bool Initialized => m_BulletSystem != null;
    public Script.Charactor.Pattern.PatternRuntime Patterns { get; private set; }
    public ICharacter LocalCharacter => m_CharacterSystem?.LocalCharacter;
    public ICharacter Player(int id) => m_CharacterSystem?.Player(id);
    public Script.Map.MapRuleHandler Rules => m_MapSystem?.Rules;
    public DreamNet.OnlineBattle Online => m_BattleState?.Online;
    internal Script.Npc.SoloDuel Solo { get; private set; }
    public bool IsReplica => Online != null && !Online.IsHost;
    public static DreamDreamGame Active => _instance != null && _instance.Initialized ? _instance : null;

    public void Initinal(Dictionary<string,string> gameInfo, BattleState battleState)
    {
        m_BattleState = battleState;
        Solo = Online == null ? Script.Npc.SoloDuel.Create(gameInfo) : null;
        m_BulletSystem = new BulletSystem(this);
        Patterns = new Script.Charactor.Pattern.PatternRuntime(this);
        m_MapSystem = new MapSystem(this, gameInfo["mapname"]);
        m_CharacterSystem = new CharacterSystem(this, gameInfo);
        m_DamageSystem = new DamageSystem(this);
        m_DreamerSystem = new DreamerSystem(this);
        m_EventSystem = new EventSystem(this);

        m_PlayerInfoUI = new PlayerInfoUI(this);
        Debug.Log(gameInfo["mapname"]);
        //for (int i = 0; i < GetCharacters().Count; i++)
        //{
        //    m_PlayerInputHandlers.Add(new PlayerInputHandler(this,GetCharacters()[i]));
        //    //m_PlayerInputHandlers[i] = new PlayerInputHandler(this, GetCharacters()[i]);
        //}

        //Debug.Log("inity : " + m_BulletSystem);

        //m_BulletPool = new BulletPool();
    }
    
    public void Begin()
    {
        m_MapSystem.MapBegin();
        m_DreamerSystem.GetDreamer();
        m_CharacterSystem.InitCharacter();
        m_PlayerInfoUI.PlayerInfoUIBegin();
    }

    public void Update()
    {
        //m_BulletSystem.Update();
        //m_CharacterSystem.Update();
        Solo?.Tick(this);
        if (!IsReplica && (Online == null || Online.Playing))
        {
            Patterns?.Tick(Time.deltaTime);
            m_MapSystem?.Update();
        }
        
        //foreach (IBullet bullet in BulletPool.poolInstance.bulletPool)
        //{
        //    m_MapSystem.BulletUpdata(bullet);
        //}
        
        //m_DamageSystem.Update();
        //foreach (var playerInputHandler in m_PlayerInputHandlers)
        //{
        //    playerInputHandler.PlayerInputUpdate();
        //}
        if (m_PlayerInfoUI != null)
        {
            SetTaskProgressUI();
            m_PlayerInfoUI.Update();
        }
    }

    public void Release()
    {
        Patterns?.Release();
        Patterns = null;
        _activeBullets.Clear();
        _bulletSequence = 0;
        m_BulletSystem?.Release();
        m_MapSystem?.Release();
        m_CharacterSystem?.Release();
        m_DamageSystem?.Release();
        m_DreamerSystem?.Release();
        m_EventSystem?.Release();
        m_PlayerInfoUI?.Release();
        
        m_BulletSystem = null;
        m_MapSystem = null;
        m_CharacterSystem = null;
        m_DamageSystem = null;
        m_DreamerSystem = null;
        m_EventSystem = null;
        m_PlayerInfoUI = null;
        Solo = null;
        m_BattleState = null;
        if (_instance == this) _instance = null;
    }
    
    /// <summary>
    /// 造成伤害
    /// </summary>
    /// <param name="victim">被攻击的单位</param>
    /// <param name="source">伤害来源</param>
    /// <param name="damage">伤害值</param>
    public int Damage(HPElement victim, HPElement source, int damage)
    {
        if (m_DamageSystem != null && !IsReplica && (Online == null || Online.Playing))
        {
            return m_DamageSystem.Damage(victim, source, damage);
        }

        return 0;
    }
    /// <summary>
    /// 获取单位的归属
    /// </summary>
    /// <param name="hpElement">拥有归属的单位</param>
    /// <returns></returns>
    public int GetBelong(HPElement hpElement)
    {
        return hpElement.GetBelong();
    }

    public void SetBelong(HPElement hpElement, int newbelong)
    {
        hpElement.SetBelong(newbelong);
    }
    /// <summary>子弹生成通知地图（地图可在此修改子弹属性）。</summary>
    private readonly Dictionary<IBullet, int> _activeBullets = new Dictionary<IBullet, int>();
    private int _bulletSequence;
    public IReadOnlyDictionary<IBullet, int> ActiveBullets => _activeBullets;

    public void OnBulletSpawned(IBullet bullet)
    {
        if (bullet == null || !Initialized || IsReplica) return;
        _activeBullets[bullet] = ++_bulletSequence;
        m_MapSystem?.OnBulletSpawned(bullet);
    }

    internal void ForgetBullet(IBullet bullet) => _activeBullets.Remove(bullet);

    internal bool TryConsumeMapHit(IBullet bullet)
    {
        if (bullet == null || !Initialized || IsReplica || (Online != null && !Online.Playing)) return false;
        if (!_activeBullets.Remove(bullet)) return false;
        DestroyBullet(bullet, bullet.GetBulletName());
        return true;
    }

    /// <summary>
    /// 创建子弹
    /// </summary>
    /// <param name="tmp">子弹</param>
    /// <param name="postion">位置</param>
    /// <param name="quaternion">方向</param>
    /// <returns></returns>
    public IBullet CreateBullet(IBullet tmp, Vector3 postion, Quaternion quaternion, string bulletName, int belong)
    {
        if (m_BulletSystem != null && !IsReplica)
        {
            //tmp = m_MapSystem.BulletInit(tmp).GetComponent<IBullet>();
            SetBulletGameObject(tmp, m_MapSystem.BulletInit(tmp));
            IBullet bullet = m_BulletSystem.CreateBullet(tmp, postion, quaternion, bulletName, belong);
            //GameObject.Instantiate(bullet.GetBulletGameObject().gameObject, bullet.transform);
            return bullet;
        }
        return null;
    }

    /// <summary>
    /// 数据驱动：按「子弹编号」创建子弹。配置里已包含模型/特效/数值/运动方式，
    /// 无需外部持有子弹预制体，也不走地图的模型共享逻辑（模型由配置决定）。
    /// </summary>
    /// <param name="bulletId">子弹编号（BulletConfig.id）</param>
    /// <param name="position">生成位置</param>
    /// <param name="rotation">生成朝向</param>
    /// <param name="belong">阵营/归属</param>
    public IBullet CreateBullet(int bulletId, Vector3 position, Quaternion rotation, int belong)
    {
        BulletConfig config = BulletConfigDatabase.Get(bulletId);
        if (config == null)
        {
            Debug.LogError($"[DreamDreamGame] 找不到子弹配置：id={bulletId}");
            return null;
        }

        return CreateBullet(config, position, rotation, belong);
    }

    /// <summary>数据驱动：按子弹配置对象创建子弹。</summary>
    public IBullet CreateBullet(BulletConfig config, Vector3 position, Quaternion rotation, int belong)
    {
        if (m_BulletSystem == null || config == null || IsReplica)
        {
            return null;
        }

        return m_BulletSystem.CreateBulletByConfig(config, position, rotation, belong);
    }
    /// <summary>
    /// 销毁子弹
    /// </summary>
    /// <param name="bullet">子弹</param>
    public void DestroyBullet(IBullet bullet, string bulletName)
    {
        // 结算后子弹系统已被 Release，但场景里的子弹这一帧还在飞、还会触发碰撞。
        // 此时没有池可回收，直接关掉表现体即可。
        if (m_BulletSystem == null)
        {
            if (bullet != null) bullet.gameObject.SetActive(false);
            return;
        }

        if (bullet == null || !bullet.gameObject.activeSelf) return;
        _activeBullets.Remove(bullet);
        m_BulletSystem.DestroyBullet(bullet, bulletName);
    }
    /// <summary>
    /// 获取bullet名称
    /// </summary>
    /// <param name="bullet"></param>
    /// <returns></returns>
    public string GetBulletName(IBullet bullet)
    {
        if (m_BulletSystem == null) return null;
        return m_BulletSystem.GetBulletName(bullet);
    }
    /// <summary>
    /// 获得子弹的0模型信息、1拖尾特效、2击中爆炸特效
    /// </summary>
    /// <param name="bullet">子弹</param>
    /// <returns></returns>
    public BulletGameObject GetBulletGameObject(IBullet bullet)
    {
        if (m_BulletSystem == null) return null;
        return m_BulletSystem.GetBulletGameObject(bullet);
    }
    
    public BulletGameObject SetBulletGameObject(IBullet bullet, BulletGameObject new_gameObject)
    {
        if (m_BulletSystem == null) return null;
        return m_BulletSystem.SetBulletGameObject(bullet, new_gameObject);
    }
    /// <summary>
    /// 初始化场景中的角色（实例化预制体中的角色）
    /// </summary>
    public void InitCharacter()
    {
        m_CharacterSystem.InitCharacter();
    }
    /// <summary>
    /// 获得角色初始化位置
    /// </summary>
    /// <returns></returns>
    public Vector3[] GetInitCharacterPosition()
    {
        return m_MapSystem.GetInitCharacterPosition();
    }
    /// <summary>
    /// 获得Dreamer初始化位置
    /// </summary>
    /// <returns></returns>
    public Vector3 GetInitDreamerPosition()
    {
        return m_MapSystem.GetInitDreamerPosition();
    }
    /// <summary>
    /// 获取场景中的角色列表
    /// </summary>
    /// <returns></returns>
    public List<ICharacter> GetCharacters()
    {
        if (m_CharacterSystem == null) return null;
        return m_CharacterSystem.GetCharacters();
    }
    /// <summary>
    /// 添加角色进入场景角色列表
    /// </summary>
    /// <param name="newCharacter">角色</param>
    public void AddCharacter(ICharacter newCharacter, int belong)
    {
        if (m_CharacterSystem == null) return;
        m_CharacterSystem.AddCharacter(newCharacter, belong);
    }
    /// <summary>
    /// 获取角色种族
    /// </summary>
    /// <param name="character">角色</param>
    /// <returns></returns>
    public int GetRace(ICharacter character)
    {
        return character.GetRace();
    }
    /// <summary>
    /// 获取玩家血量
    /// </summary>
    /// <returns></returns>
    public int GetHP()
    {
        return m_CharacterSystem.GetHP();
    }
    /// <summary>
    /// 从角色列表中删除角色
    /// </summary>
    /// <param name="character">需要被删除的角色</param>
    public void RemoveCharacter(ICharacter character)
    {
        if (m_CharacterSystem == null) return;
        m_CharacterSystem.RemoveCharacter(character);
    }

    public DreamerAI GetDreamer()
    {
        return m_MapSystem.GetDreamer();
    }
    
    public void SetDreamer(DreamerAI dreamerAI)
    {
        m_DreamerSystem.SetDreamer(dreamerAI);
    }
    
    public float GetSan()
    {
        return m_DreamerSystem.GetSan();
    }
    
    public float GetCurrentSan()
    {
        return IsReplica ? Online.ReplicatedSan : m_DreamerSystem.GetCurrentSan();
    }

    public void SetCurrentSan(float san)
    {
        if (!IsReplica) m_DreamerSystem?.SetCurrentSan(san);
    }
        
    //public int GetFaver()
    //{
    //    return m_DreamerSystem.GetFavor();
    //}
    /// <summary>
    /// 根据梦精灵获取任务
    /// </summary>
    /// <param name="character"></param>
    public string GetMission(ICharacter character)
    {
        return m_MapSystem.GetMission(character);
    }
    /// <summary>
    /// 获取地图介绍
    /// </summary>
    /// <returns></returns>
    public string GetMapIntroduce()
    {
        return m_MapSystem.GetMapIntroduce();
    }
    /// <summary>
    /// 获取地图任务进度
    /// </summary>
    /// <returns></returns>
    public string GetTaskProgress()
    {
        return m_MapSystem.GetTaskProgress();
    }
    /// <summary>
    /// 获取地图名称
    /// </summary>
    /// <returns></returns>
    public string GetMapName()
    {
        return m_MapSystem.GetMapName();
    }
    
    public void MapHard()
    {
        m_MapSystem.hard();
    }
        
    public void MapMid()
    {
        m_MapSystem.mid();
    }
        
    public void MapEasy()
    {
        m_MapSystem.easy();
    }

    internal void CancelBattle()
    {
        if (!Initialized) return;
        var callback = gameOverDelegate;
        Release();
        callback?.Invoke();
    }

    public void GameOver(int race)
    {
        //m_EventSystem.GameOver(race);
        // 已经结束过一次就不再重复走流程（Release 后 m_BulletSystem 为 null）。
        if (!Initialized)
        {
            return;
        }

        bool missionDraw = race == -1;
        if (missionDraw) race = 0;
        if (Online != null && !Online.AcceptResult(this, race)) return;

        BattleState battleState = m_BattleState;
        if (battleState != null)
        {
            battleState.MissionDraw = missionDraw;
            battleState.CaptureResult(this);
        }
        GameOverDelegate callback = gameOverDelegate;

        Release();

        // 先发起结算跳转再广播清理：LoadSceneAsync 是异步的，本帧不会真的切场景，
        // 但可以保证即便某个 gameOverDelegate 订阅者抛异常，也不会把跳转吞掉。
        battleState?.ChangeToGameOverState(race);
        callback?.Invoke();
    }
    
    public delegate void GameOverDelegate();
    
    public GameOverDelegate gameOverDelegate;
    //public GameOverDelegate GetGameOverDelegate()
    //{
    //    return m_EventSystem.gameOverDelegate;
    //}
    //////////////--------------------------UI----------------------------------------//////////
    /// <summary>
    /// 修改血量ui
    /// </summary>
    /// <returns></returns>
    public void SetHP_UI(int newHP)
    {
        if (m_PlayerInfoUI == null) return;
        m_PlayerInfoUI.SetHP_UI(newHP);
    }
    /// <summary>
    /// 修改san值ui
    /// </summary>
    /// <param name="newSan"></param>
    public void SetSan_UI(float newSan)
    {
        if (m_PlayerInfoUI == null) return;
        m_PlayerInfoUI.SetSan_UI(newSan);
    }
    
    public void SetTaskProgressUI()
    {
        if (m_PlayerInfoUI == null) return;
        m_PlayerInfoUI.SetTaskProgressUI();
    }
    
    public void SetMapNameUI()
    {
        if (m_PlayerInfoUI == null) return;
        m_PlayerInfoUI.SetMapNameUI();
    }
    
    public void SetMapIntroduceUI()
    {
        if (m_PlayerInfoUI == null) return;
        m_PlayerInfoUI.SetMapIntroduceUI();
    }
    
    public void SetMissionIntroduceUI(ICharacter character)
    {
        if (m_PlayerInfoUI == null) return;
        m_PlayerInfoUI.SetMissionIntroduceUI(character);
    }
    /// <summary>
    /// 游戏结束
    /// </summary>
    /// <param name="race">获胜的种族</param>
    //public void GameOver(int race)
    //{
    //    switch (race)
    //    {
    //        case 1:Debug.Log("梦天使赢了");
    //            break;
    //        case 2:Debug.Log("梦恶魔赢了");
    //            break;
    //    }
    //}
    /// <summary>
    /// 杂项
    /// </summary>
    /// <returns></returns>
    public override string ToString()
    {
        return $"This is DreamDreamGame!!";
    }
}
