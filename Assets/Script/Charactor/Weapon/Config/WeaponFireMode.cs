namespace Script.Charactor
{
    /// <summary>
    /// 武器开火模式。数据驱动地表达不同武器的发射形态，
    /// 取代旧的「每种武器一个 IWeapon 子类」（NormalWeapon/ShotGun）。
    /// </summary>
    public enum WeaponFireMode
    {
        /// <summary>单发，沿瞄准方向。等价于旧的 NormalWeapon。</summary>
        Single = 0,

        /// <summary>扇形散射，按 bulletNum 发、fireAngle 张角均匀分布。等价于旧的 ShotGun。</summary>
        Spread = 1,
    }
}
