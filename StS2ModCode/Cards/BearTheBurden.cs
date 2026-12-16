using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 承担（Bear the Burden）—— 1（0）费罕见技能，**多人模式专属**。消耗。
/// 将**另一名玩家**身上的所有减益效果转移至自身；获得 1 层[缓冲]。
///
/// ## 就是「转嫁」的反向版本
/// 转嫁（<see cref="ShiftBlame"/>）= 把**自己的**减益甩给敌人；本卡 = 把**队友的**减益接过来。
/// 两者共用 <see cref="DebuffTransfer.TransferAllAsync"/> —— 包括那份"不可转嫁"名单
/// （玩家专属机制 / 层数不是状态语义的机制型减益），一份实现两处用。
///
/// ⓘ 接过来的减益是**克隆**（沿用原施加者），临时型减益会一并搬走并在那时照常返还
///   —— 所以"帮队友扛一回合的临时减力"是本卡的正当玩法，不是 bug。
///
/// ⓘ 缓冲（<see cref="BufferPower"/>）是本体状态：**阻挡接下来 N 次生命值损伤**
///   （本体「缓冲」卡同款）。接完一身减益再挂 1 层，是这张牌的保命底。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/bear_the_burden.png` + `big/`。
/// </summary>
public sealed class BearTheBurden : StS2Card
{
    private const string _bufferKey = "BufferPower";

    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BufferPower>(1m)
    ];

    /// <summary>描述里提到「缓冲」→ 挂 power hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BufferPower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public BearTheBurden()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (target.Player is null) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //① 把队友身上所有可转嫁减益接到自己身上（名单与细节见 DebuffTransfer）。
        await DebuffTransfer.TransferAllAsync(choiceContext, from: target, to: Owner.Creature, this);

        //② 接完再挂一层缓冲（顺序有讲究：缓冲是"挡接下来的伤害"，先接减益后挂才合理）。
        await PowerCmd.Apply<BufferPower>(choiceContext, Owner.Creature,
            DynamicVars[_bufferKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1 → 0（缓冲固定 1 层，设计稿的括号只加在费用上）。
        EnergyCost.UpgradeBy(-1);
    }
}
