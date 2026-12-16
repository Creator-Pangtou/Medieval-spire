using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 变调（Modulation）——0 费能力（罕见）。升级后获得固有。
/// 每层随机减费一张，所有层数共用一次加费选牌。
/// </summary>
public sealed class Modulation : BardCard
{
    /// <summary>
    /// 只为描述服务：卡面里的 `{Energy:energyIcons()}` 需要有一个名为 Energy 的
    /// **EnergyVar** 才能渲染出能量图标（照原版「女妖之嚎」的写法；
    /// EnergyIconsFormatter 明确要求变量是 EnergyVar 类型，普通 DynamicVar 不行）。
    /// 这张牌本身不给能量，这个变量只是渲染用的常量 1。
    /// </summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    public Modulation()
        : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<ModulationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：获得固有（设计稿里的 `（固有）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
