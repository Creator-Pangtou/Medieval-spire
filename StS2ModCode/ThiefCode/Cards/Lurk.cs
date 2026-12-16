using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Utils;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 藏匿（Lurk）——普通技能：获得 10（12）点格挡，并获得 **2 点预谋**。
///
/// 盗贼的"防守起手"：一边挡一边攒预谋，为下一发攻击蓄力。
/// 格挡的 2 不随升级变化（设计稿的 `预谋2` 没有括号），升级只抬格挡 10 → 12
/// （2026-10-12 作者把格挡从 `6（8）` 改成 `10（12）`）。
///
/// 加预谋走 <see cref="Premeditation.GainAsync"/> —— 钳上限、挂"已揭示"标记都在它里面，
/// 卡自己不要直接 `PowerCmd.Apply`。
/// </summary>
public sealed class Lurk : ThiefCard
{
    /// <summary>获得的预谋值（固定 2，不随升级变化）。</summary>
    private const int PremeditationGain = 2;

    /// <summary>能被"格挡加成"类效果识别（与 DefendThief 同款标记）。</summary>
    public override bool GainsBlock => true;

    public Lurk()
        : base(2, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂，只有 CanonicalVars 里的才会）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await Premeditation.GainAsync(choiceContext, Owner, PremeditationGain);
    }

    /// <summary>升级：格挡 10 → 12（设计稿的 `10（12）`，2026-10-12 作者从 `6（8）` 改过来）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
