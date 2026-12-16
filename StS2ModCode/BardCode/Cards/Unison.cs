using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 同频（Unison）——1 费技能（普通）。
/// 获得 8（11）点格挡。**力量和活力也会作用于这张牌**。
///
/// 它是「共振」的镜像：共振是张**攻击**牌，把本加格挡的敏捷、与增加成的韵律挪到了伤害上；
/// 同频是张**防御**牌，反过来把本加伤害的力量、与增加成的活力挪到了格挡上。
/// 两张牌各自"抢"了对方那边的两个数值来源，打法却是同一套：数值够高时一张牌顶两张。
///
/// 与共振的另一处一致：**打出后会消耗掉活力**。注意这张牌不吃 VigorPower 自己的
/// 「下一次攻击消耗」流程（那条挂在攻击结算上，技能牌碰不到），所以像共振处理韵律那样
/// 手动读层数、结算完再移除整个活力。
///
/// 也正因为是**手写移除**，「不绝」（<see cref="UnceasingPower"/>）那道拦在
/// <c>VigorPower.AfterAttack</c> 上的 Harmony 前缀管不到这里——得自己查一次
/// （<see cref="UnceasingPower.ProtectsConsumption"/>）。
///
/// ⚠️ 卡面描述里**不写"会消耗活力"**——作者明确要求（共振的描述也一并去掉了那半句）。
///
/// 格挡的加成走 <c>ModifyBlockAdditive</c> 而不是在 OnPlay 里手动加：卡面数字显示的就是
/// 这条链算出来的（预览时 <c>cardPlay == null</c> 但 <c>cardSource</c> 是这张牌），
/// 手算只有实际值对、牌面永远显示基础值。
///
/// 另外这张牌 GainsBlock 为 true，所以**韵律**照常按本体机制作用于它
/// （那是"下一张能获得格挡的牌"的通用规则，不属于上面那两条挪用）。
/// </summary>
public sealed class Unison : BardCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<VigorPower>()
    ];

    public Unison()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    /// <summary>
    /// 「力量和活力也会作用于这张牌」的落点——把两者的层数当作**格挡的加法加成**返回。
    ///
    /// 只认 <c>cardSource == this</c>，不会影响同一结算里别的来源产生的格挡
    /// （附魔、遗物、韵律……那些各有各的钩子）。
    /// </summary>
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != this) return 0m;
        if (Owner is not { } owner) return 0m;
        if (target != owner.Creature) return 0m;

        int strength = owner.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
        int vigor = owner.Creature.GetPower<VigorPower>()?.Amount ?? 0;

        return strength + vigor;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只传基础值——力量与活力的加成由上面的 ModifyBlockAdditive 统一给出。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        //消耗活力。必须在格挡结算**之后**移除——上面的钩子要在结算期间读到层数。
        //
        //⚠️「不绝」在场时**不消耗**（加成照给、整叠活力留在身上），与共振和两条引擎侧路径一致。
        //这里是最容易漏的一处：不走 VigorPower.AfterAttack、也不走 CadencePower，是**手写移除**，
        //所以那道 Harmony 拦截根本管不到——玩家报过"打出不绝后同频仍然消耗活力"。
        if (UnceasingPower.ProtectsConsumption(Owner.Creature)) return;

        if (Owner.Creature.GetPower<VigorPower>() is { Amount: > 0 } vigorPower)
        {
            await PowerCmd.Remove(vigorPower);
        }
    }

    /// <summary>升级：格挡 8 → 11（力量与活力按自己的层数算，会跟着一起涨）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}
