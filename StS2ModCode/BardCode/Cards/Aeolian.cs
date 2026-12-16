using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 天籁（Aeolian）——1 费能力（罕见）。
/// 每当你打出一张**乐曲**牌，对随机敌人造成 4（6）点伤害。
///
/// 乐曲牌（抽到就自动打出）会顺带甩出一发伤害，所以牌堆转得越快越响。
/// 名字取的是风鸣琴（Aeolian harp）——风一吹就自己出声，正对应"乐曲自动奏响时附带伤害"。
///
/// 伤害**不吃力量等加成**（设计稿明确要求），走的是 <c>ValueProp.Unpowered</c>，
/// 详见 <see cref="AeolianPower"/>。升级加的是伤害（4 → 6，+2），所以数值存
/// <c>PowerVar&lt;AeolianPower&gt;</c>——能力牌的效果强度要跟着卡片升级走，
/// 就靠"打出时按 DynamicVar 施加"这一手。
/// </summary>
public sealed class Aeolian : BardCard
{
    /// <summary>与 power 同名（DynamicVars 的键 = 状态类名）。</summary>
    private const string AmountKey = "AeolianPower";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<AeolianPower>(4m)
    ];

    /// <summary>描述里提到的关键词的 hover 说明（2026-09-25 全面审查补齐）。
    /// 描述里提到「乐曲」，但本牌**自己不拥有**该词条（只监听它：别人打出乐曲牌时触发），
    /// 所以引擎不会自动补这条 hover。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    public Aeolian()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<AeolianPower>(choiceContext, Owner.Creature,
            DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：每张乐曲牌的伤害 4 → 6（+2）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[AmountKey].UpgradeValueBy(2m);
    }
}
