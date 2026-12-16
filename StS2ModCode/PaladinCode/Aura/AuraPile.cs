using BaseLib.Abstracts;
using BaseLib.Patches.Content;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 光环牌堆：打出的光环牌在本场战斗内实际存放的地方（每位玩家一个）。
///
/// 做法与 TrainerMod 的 <c>CommandPile</c> 同源：
///   · `[CustomEnum]` 静态 PileType 由 BaseLib 在 `ModelDb.Init` 自动生成并注册；
///   · `NeedsCustomTransitionVisual = true`：入堆时按 <see cref="GetTargetPosition"/> 飞向光环球；
///   · `CardShouldBeVisible = false`：牌堆里不显示常驻卡面；
///   · 卡牌在 `OnPlay` 里搬进本堆之后，`CardModel.OnPlayWrapper` 收尾时看到
///     `Pile.Type != Play`，就不会再把它塞进弃牌堆/消耗堆——所以光环能留在堆里。
///   · 效果结束/被替换时由 <see cref="PaladinAuraCard"/> 主动搬出；本体
///     `CardPileCmd.Add` 会以“当前所在堆（光环堆）”的 `GetTargetPosition` 为起点
///     创建卡面并飞向弃牌堆/消耗堆，所以搬出也有动画，不需要额外的 NCard。
/// </summary>
public sealed class AuraPile : CustomPile
{
    [CustomEnum(null)]
    public static PileType Aura;

    public AuraPile() : base(Aura)
    {
    }

    public override bool CardShouldBeVisible(CardModel card) => false;

    public override bool NeedsCustomTransitionVisual => true;

    /// <summary>
    /// 牌飞向光环球中心。BaseLib 传进来的 `size` 是**视口尺寸**，不是卡牌尺寸。
    /// UI 还没建好时退回左侧固定位置（x=50、y=视口高度-240，即 80×80 小球的中心）。
    /// </summary>
    public override Vector2 GetTargetPosition(CardModel card, Vector2 size)
        => NAuraPileButton.OrbPosition(card.Owner) ?? new Vector2(50f, size.Y - 240f);
}
