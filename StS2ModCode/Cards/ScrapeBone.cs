using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 刮骨疗毒（Scrape Bone）——1（0）费技能，稀有卡。升级后费用 -1。
/// 消耗任意张手牌；下个回合开始时，将等量随机牌加入手牌（恒为普通牌）。
/// 参考原版铁甲战士的「添柴」（Stoke）——区别：数量自选、下回合才给、且只给普通牌。
/// </summary>
public sealed class ScrapeBone : StS2Card
{
    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public ScrapeBone()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //选择任意张手牌（0..全部）消耗。
        //⚠️ 提示语必须用**本卡自己的** <see cref="CardModel.SelectionScreenPrompt"/>（cards 表里
        //STS2MOD-SCRAPE_BONE.selectionScreenPrompt），不能借通用的 CardSelectorPrefs.ExhaustSelectionPrompt：
        //那条通用文案带 {Amount:plural:…} 模板，而 CardSelectorPrefs 会把 maxCount（这里的 999999999）
        //塞进 {Amount} → 界面显示"消耗 999999999 张牌"（玩家报过"消耗9999999张牌"）。
        //本体的同类卡（灰烬水 Ashwater / 卫兵 Guards）也是这么做的：自定义文案里一个占位符都不写。
        List<CardModel> selected = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 0, 999999999),
            null,
            this)).ToList();

        //逐张消耗：CardCmd 文档明确禁止批量（前一张的钩子必须跑完才处理下一张）。
        foreach (CardModel card in selected)
        {
            await CardCmd.Exhaust(choiceContext, card);
        }

        //下个回合补等量随机牌（层数可叠加：同回合多次打出会累加）。
        if (selected.Count > 0)
        {
            await PowerCmd.Apply<RelapsePower>(choiceContext, Owner.Creature, selected.Count, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0。
        EnergyCost.UpgradeBy(-1);
    }
}
