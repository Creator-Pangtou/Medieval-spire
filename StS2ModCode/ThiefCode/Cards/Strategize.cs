using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Powers;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 运筹帷幄（Strategize）——罕见能力：**每当预谋值达到上限时，抽 2 张牌**。
///
/// 卡本身只是一层壳（`PowerCmd.Apply` 挂上 <see cref="StrategizePower"/>），
/// 真正的逻辑全在那个 power 里 —— 因为「达到上限」是个**持续监听**的事件，
/// 只有 power 能整场挂着听。详见该 power 的类注释。
///
/// 层数语义：每次打出叠 2 层，而 power 的层数就是**每次触发的抽牌数**
/// （与本体 `ViciousPower` 同款：`CardPileCmd.Draw(choiceContext, base.Amount, ...)`），
/// 所以打出两张就是每次触发抽 4 张。
/// </summary>
public sealed class Strategize : ThiefCard
{
    /// <summary>每次打出叠的层数 = 每次触发的抽牌数。</summary>
    private const decimal DrawPerTrigger = 2m;

    public Strategize()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂，只有 CanonicalVars 里的才会）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrategizePower>(choiceContext, Owner.Creature, DrawPerTrigger, Owner.Creature, this);
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
