namespace Script.Map.Domino
{
    /// <summary>
    /// 骨牌颜色。决定倒下时的附加效果与弹幕形态（策划案 §4.5）。
    /// </summary>
    public enum DominoColor
    {
        /// <summary>白（普通）：无附加效果，8 向散射低速弹幕。</summary>
        White = 0,

        /// <summary>红（爆裂）：范围伤害 ×2，判定区扩大 30%，环形爆发弹幕。</summary>
        Red = 1,

        /// <summary>蓝（凝滞）：区域内梦精灵移速 -50% 持续 3 秒，慢速大弹幕。</summary>
        Blue = 2,

        /// <summary>绿（滋养）：半径内所有未倒骨牌平衡值归零，无弹幕。</summary>
        Green = 3,

        /// <summary>紫（回响）：冲击波强度 ×2，可越级推动比自己重一档的牌，双层旋转弹幕。</summary>
        Purple = 4,

        /// <summary>金（天使技能）：无附加伤害，但必定成功推倒下一张牌（无视 1.5 倍规则）。</summary>
        Gold = 5,
    }
}
