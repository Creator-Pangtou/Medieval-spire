using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 谨慎（Wary）——普通技能：获得 5（7）点格挡。**这张牌会被预谋值加成，打出后清空预谋值。**
///
/// 全模组唯一的"防御型预谋消耗"：把攒的预谋一次换成格挡，而不是换成伤害。
///
/// ## 加成口径：与攻击**完全一致**
/// 格挡 `×（1 + 0.25 × 预谋层数）` —— 4 点预谋就是 ×2.0（5 → 10，升级 7 → 14）。
/// 倍率写在 <see cref="Powers.PremeditationPower.ModifyBlockMultiplicative"/> 里而不是本卡内：
///  · 倍率钩子对**每个监听者**各乘一次（牌堆里每张牌都在名单里），挂卡上要靠早退才安全；
///  · "预谋的规则持有方"本来就是那个 power，两条倍率（伤害/格挡）放在一起口径不会走散。
/// **卡面数字会自动跟着变**（`BlockVar` 的预览走同一条 `Hook.ModifyBlock`），
/// 所以 `OnPlay` 里只传基础值 —— 千万别自己乘一遍（那样卡面永远显示基础值）。
///
/// ## 它是技能，但会清空预谋
/// 覆写 `ClearsPremeditation => true`（默认只有攻击牌清）。清空发生在
/// `PremeditationPower.AfterCardPlayed` —— **在格挡结算之后**，所以这一击吃得到自己攒的预谋。
/// </summary>
public sealed class Wary : ThiefCard
{
    public override bool GainsBlock => true;

    /// <summary>技能牌里唯一会清空预谋的那张（默认规则是"只有攻击牌清"）。</summary>
    public override bool ClearsPremeditation => true;

    public Wary()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只传基础值：预谋倍率由 PremeditationPower.ModifyBlockMultiplicative 给（卡面才会跟着变）。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    /// <summary>升级：格挡 5 → 7（设计稿的 `5（7）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
