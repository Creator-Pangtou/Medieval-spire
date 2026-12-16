using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.PaladinRadiance.Entry;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 巨锤（Great Hammer）——罕见攻击：3 费，消耗。
/// 造成 15（20）点伤害；如果当前的回合数不小于 3，击晕敌人。
///
/// 卡面「击晕」在满足条件时金色高亮：<see cref="AddExtraArgsToDescription"/> 注入
/// bool 变量 <c>StunReady</c>，描述里用本体 ChooseFormatter 的
/// <c>{StunReady:[gold]击晕[/gold]|击晕}</c> 分支（与本体 TinkerTime 的写法一致）。
/// 典范模型（图鉴等）没有 Owner/战斗回合，一律显示普通色。
/// </summary>
public sealed class GreatHammer : PaladinCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Stun)
    ];

    /// <summary>
    /// 第3回合起手牌金色高亮（本体 ShouldGlowGold 机制）。
    /// 条件满足时卡框发光，和描述里高亮的「击晕」一起提示这张牌现在会附带击晕。
    /// 典范模型（图鉴/奖励）没有 Owner/战斗回合，保持不高亮。
    /// </summary>
    protected override bool ShouldGlowGoldInternal
        => !IsCanonical && Owner?.PlayerCombatState is { TurnNumber: >= 3 };

    /// <summary>
    /// 回合开始时强制刷一次手牌视觉：卡面描述（含 StunReady 的金色「击晕」）是在
    /// <c>NCard.UpdateVisuals</c> 时现算的，若这张牌跨回合留在手里而引擎没触发刷新，
    /// 第 3 回合起就不会变色。这里在**拥有者**的回合开始补一次，保证高亮跟回合数同步。
    /// 牌不在桌面（抽牌堆/弃牌堆）时 <see cref="NCard.FindOnTable"/> 返回 null，直接跳过。
    /// </summary>
    public override Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        if (player == Owner)
        {
            NCard.FindOnTable(this)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        }

        return Task.CompletedTask;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move)
    ];

    public GreatHammer()
        : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    /// <summary>回合数 ≥ 3 时把 StunReady 置 true，卡面那两个字变金色。</summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        bool stunReady = !IsCanonical && Owner?.PlayerCombatState is { TurnNumber: >= 3 };
        description.Add("StunReady", stunReady);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .WithCastEffect(Fx.GreatHammer, Fx.Hit, target)
            .Execute(choiceContext);

        // 回合数从 1 起算：第 3 回合开始才附带击晕；目标已被打死就不晕。
        if (target.IsAlive && Owner.PlayerCombatState is { TurnNumber: >= 3 })
        {
            await CreatureCmd.Stun(target);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(5m);
}
