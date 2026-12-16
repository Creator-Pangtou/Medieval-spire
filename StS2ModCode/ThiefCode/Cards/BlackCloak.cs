using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 黑色斗篷（Black Cloak）——稀有能力（2026-10-10 从罕见上调）：**每当预谋值变化时，获得 1（2）点格挡**。
///
/// 卡本身只是壳，逻辑在 <see cref="BlackCloakPower"/>。层数 = 每次触发的格挡量，
/// 所以把卡里那个 2（升级 3）作为**层数**传过去，打出两张就是每次 2+2=4 点。
///
/// 注意"变化"包含**减少**：打出攻击牌把预谋清空的那一下也会给格挡（而且给得最多）。
/// 这是设计稿的原意（写的是"变化"而不是"增加"），详见 power 的注释。
/// </summary>
public sealed class BlackCloak : ThiefCard
{
    /// <summary>
    /// **本牌不"获得格挡"**：格挡由它挂上的 <see cref="BlackCloakPower"/> 在预谋变化时发（`cardSource = null`）。
    /// BaseLib 的 `CustomCardModel` 把"带 BlockVar 的卡"自动判成 `GainsBlock = true`，而这里的 BlockVar
    /// 只是**每次触发给多少格挡的倍率**。不覆写成 false 的话：菲涅耳透镜会把「灵巧」附上来、卡面变大，
    /// 但 power 发的格挡不经过附魔（2026-10-22 玩家报"卡面变了、实际不变"）；多重抵御的熟练判定也会误算。
    /// </summary>
    public override bool GainsBlock => false;

    public BlackCloak()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        //格挡来自 power 而不是卡本身 → 用 Unpowered（不额外吃敏捷之外的倍率口径）。
        new BlockVar(1m, ValueProp.Unpowered)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂，只有 CanonicalVars 里的才会）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BlackCloakPower>(
            choiceContext, Owner.Creature, DynamicVars.Block.BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：每次触发的格挡 1 → 2（设计稿的 `1（2）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
