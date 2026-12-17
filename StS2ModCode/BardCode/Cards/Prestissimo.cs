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
/// 急板（Prestissimo）——1 费能力（罕见）。
/// 获得 3（2）层魂缚锁链。每回合开始时额外抽 2 张牌。
/// </summary>
public sealed class Prestissimo : BardCard
{
    /// <summary>与 power 层数同名（层数 = 每回合额外抽几张）。</summary>
    private const string AmountKey = "PrestissimoPower";

    private const string ChainsKey = "BoundStacks";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ChainsKey, 3m),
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
    /// 标题借本体的「魂缚锁链」，说明用我们自己的键（按实际层数说明）。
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
            DynamicVars[ChainsKey].BaseValue, Owner.Creature, this);

        await PowerCmd.Apply<PrestissimoPower>(choiceContext, Owner.Creature,
            DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级仅将魂缚锁链从 3 层减至 2 层。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[ChainsKey].UpgradeValueBy(-1m);
    }
}
