namespace Script.Charactor
{
    /// <summary>
    /// 角色技能接口。将技能逻辑从 DataCharacter 解耦出去：
    /// 在角色 prefab 上额外挂一个实现此接口的 MonoBehaviour，
    /// DataCharacter.Skill() 会自动调用 ExecuteSkill()。
    /// </summary>
    public interface ICharacterSkill
    {
        void ExecuteSkill();
    }
}
