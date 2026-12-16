using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 急板（Prestissimo）——1（0）费能力（罕见）。
/// 获得 2 层**魂缚锁链**。每回合开始时额外抽 2 张牌。
///
/// **代价与收益是成对的**：多抽牌让你更快转起来，但魂缚锁链会把每回合前 2 张抽到的牌
/// 侵蚀成魂缚（那些牌每回合只能打出一张）。抽得越多，被绑住的也越多——
/// 名字取的是比 Presto 更急的速度记号，正对应"更快、但更失控"。
///
/// 施加的是**本体的** <c>ChainsOfBindingPower</c>（魂缚锁链，Debuff），层数 2 = 每回合前 2 张。
/// 它只认"抽到第几张"来计名额，所以我们额外抽的牌同样会被算进名额——
/// 两者接在同一条抽牌链上，天然咬合。
///
/// 描述里写的「魂缚锁链」是那股 power 的本体名（悬停能看到完整说明）。
/// 设计稿那行写的是「获得2层魂缚」——「魂缚」本身是**贴在卡上的**词条、没有层数，
/// 有层数的是魂缚锁链，所以文案按后者写，避免玩家误解。
///
/// 升级只改费用（1 → 0），两个 2 都不变。
/// </summary>
public sealed class Prestissimo : BardCard
{
    /// <summary>与 power 层数同名（层数 = 每回合额外抽几张）。</summary>
    private const string AmountKey = "PrestissimoPower";

    /// <summary>给自己上的魂缚锁链层数（固定 2，不随升级变化）。</summary>
    private const decimal BoundStacks = 2m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PrestissimoPower>(2m)
    ];

    /// <summary>
    /// 魂缚锁链的悬停**手工拼**，不能直接用 <c>HoverTipFactory.FromPower&lt;ChainsOfBindingPower&gt;()</c>：
    /// 本体那句 <c>description</c> 把层数**写死成 3**（女王的默认值），只有 <c>smartDescription</c>
    /// 用 <c>{Amount}</c> 动态显示；而那条动态路径要求 power 实例是 mutable
    /// （见 <c>PowerModel.HoverTips</c> 的 <c>HasSmartDescription &amp;&amp; IsMutable</c>）——
    /// 我们这儿拿的是原型实例，走的是写死那条，于是打出 2 层却显示"前3张"。
    ///
    /// 覆盖本体的本地化键能修，但会连带影响女王的显示与百科条目，所以改用自定义悬停：
    /// 标题借本体的「魂缚锁链」，说明用我们自己的键（写明本牌施加的是 2 层）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("powers", "CHAINS_OF_BINDING_POWER.title"),
            new LocString("powers", "STS2MOD-PRESTISSIMO_POWER.chainsHint").GetFormattedText())
    ];

    public Prestissimo()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //先上代价（魂缚锁链），再上收益（额外抽牌）——顺序不影响结果，但读起来更顺。
        await PowerCmd.Apply<ChainsOfBindingPower>(choiceContext, Owner.Creature,
            BoundStacks, Owner.Creature, this);

        await PowerCmd.Apply<PrestissimoPower>(choiceContext, Owner.Creature,
            DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：费用 1 → 0（两个 2 都不变）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
