using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 慢板（Lento）——1（0）费能力（罕见）。
/// 每回合打出的**前一张攻击牌**造成双倍伤害；代价是**每回合少抽 1 张牌**。
///
/// 典型的"以手牌换质量"：过牌变慢，但那一下特别重。
/// 层数同时抬高两边——前 2 张翻倍、少抽 2 张（设计稿明确写着这条）。
/// 名字取的是"慢"这个速度记号，与代价正好对上。
///
/// 两个效果各挂一个 power：<see cref="LentoPower"/>（少抽牌）+
/// <see cref="SforzandoPower"/>（前 N 张攻击牌翻倍）。层数同步。
/// 升级只改费用（1 → 0）。
///
/// 时机（这一点被玩家报过）：**打出当回合就生效** —— 突强是打出时挂上的，
/// 而"每回合前 N 张"是现算的（数本回合已打出的攻击牌条数），
/// 所以只要这回合还没打过攻击牌，紧接着的那张立刻翻倍（本体致死性同口径）。
/// 反过来，少抽牌要等下个回合（当回合的抽牌早已完成）。
/// </summary>
public sealed class Lento : BardCard
{
    public Lento()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<LentoPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        //伤害那一半由突强承载（见 LentoPower / SforzandoPower 的注释）：
        //打出时就挂上，"每回合前 N 张攻击牌翻倍"现算，所以**当回合立刻生效**。
        await PowerCmd.Apply<SforzandoPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：费用 1 → 0（翻倍张数与少抽张数都不变，都由层数决定）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
