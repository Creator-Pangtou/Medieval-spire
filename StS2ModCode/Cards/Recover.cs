using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 剔除（Excise）——1 费技能，罕见卡（2026-12-02 作者重做）。
/// **消耗至多 2 张手牌；每消耗 1 张，获得 1 层随机增益（奇异药水池）和 1 层随机减益（混合毒药池）。**
/// **升级后不再降费，而是添加保留。**
/// 前半句由「所有状态牌」改为「至多 2 张手牌」，后半句（每张随机增益/减益）保留（作者口径）。
///
/// 逐张依次结算（消耗该张 → 抽增益 → 抽减益）：CardCmd 文档明确禁止批量消耗，
/// 前一张的钩子必须跑完才能处理下一张。RNG 走 RunState.Rng.CombatCardSelection
/// （与奇异药水/混合毒药同流，多人 lockstep 确定性）。
/// </summary>
public sealed class Recover : StS2Card
{
    /// <summary>每消耗一张牌给予的层数（增益、减益各 1 层）。</summary>
    private const decimal _stacksPerCard = 1m;

    public Recover()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>描述里金标了「消耗」，本牌自身无消耗词条——补悬停说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (owner.Creature.CombatState?.RunState is not { } runState) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //至多 2 张：min=0（可取消/少选），与整理/门道同一 prefs 写法。
        var selection = (await CardSelectCmd.FromHand(
            choiceContext,
            owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 0, 2),
            _ => true,
            this)).ToList();
        if (selection.Count == 0) return;

        Creature self = owner.Creature;

        //逐张结算：消耗该张 → 1 层随机增益 → 1 层随机减益（顺序是 RNG 契约的一部分，勿调换）。
        foreach (CardModel card in selection)
        {
            await CardCmd.Exhaust(choiceContext, card);

            //applier 必须为自身施法者：勒杀/湮灭的钩子会解引用 Applier.Player，传 null 会 NRE。
            int buff = runState.Rng.CombatCardSelection.NextInt(RandomPowerPools.BuffPoolSize);
            await RandomPowerPools.ApplyBuff(choiceContext, self, buff, _stacksPerCard, self, this);

            int debuff = runState.Rng.CombatCardSelection.NextInt(RandomPowerPools.DebuffPoolSize);
            await RandomPowerPools.ApplyDebuff(choiceContext, self, debuff, _stacksPerCard, self, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：添加保留（2026-12-02 作者口径，不再降费）。
        AddKeyword(CardKeyword.Retain);
    }
}
