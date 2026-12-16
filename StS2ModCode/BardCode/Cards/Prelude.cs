using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 前奏（Prelude）——0 费技能（普通）。固有。消耗。
/// **落幕：获得 4（5）点格挡 2 次。**
///
/// ⚠️ 这张牌的效果**整段挂在落幕里**——落幕不成立时它什么都不做，只是把自己消耗掉。
/// （对比新章：那张的基础效果是"抽1张牌"，落幕只是额外加一段。）
///
/// 两个由此而来的要点：
///  1. 必须声明 <see cref="GainsBlock"/>，否则韵律不会武装它、卡面也不会显示韵律加成；
///  2. CadencePower 那边已改成"**只有真的加成过才消耗韵律**"，
///     否则一张没触发落幕的前奏会平白吃掉玩家一整叠韵律。
/// </summary>
public sealed class Prelude : BardCard
{
    /// <summary>格挡段数（固定 2 段，不随升级变化）。</summary>
    private const int BlockTimes = 2;

    public override bool GainsBlock => true;

    /// <summary>固有 + 落幕 + 消耗。固有/消耗由游戏自动追加说明，描述里不手写。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Innate, BardKeywords.Finale, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

    public Prelude()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            //两段分开结算（"获得格挡2次"）——韵律对每段分别加成，与和弦一致。
            //整段会随 MelodyTicks 重复（合奏形态下 2 次触发 = 4 段格挡）。
            for (int i = 0; i < BlockTimes; i++)
            {
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
            }
        });
    }

    /// <summary>滑弦强制触发：落幕 = 两段格挡。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;
        if (play is not { } cardPlay) return;

        for (int i = 0; i < BlockTimes; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
