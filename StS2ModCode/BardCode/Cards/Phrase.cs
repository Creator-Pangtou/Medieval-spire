using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 乐句（Phrase）——1 费技能（罕见）。
/// **回声** + **虚无**。获得 1 点敏捷。（升级后加上**乐曲**。）
///
/// 一张反复回手的敏捷来源：回声让它打完回手、可以反复打（费用保底 ≥1 由基类统一处理），
/// 但**虚无**意味着回合结束时若还捏在手里就会被消耗——所以要么打掉、要么丢掉，
/// 留不到下一回合。音乐里的"乐句"本来就是一个个唱出来、不囤积的，
/// 这里把那条规则做进了机制里。
///
/// 升级给的是**乐曲**（设计稿里的 `（乐曲）`）：抽到时自动打出，
/// 于是它不再需要在手里"被记得"，整副牌转一圈就自己响一次。
///
/// 敏捷固定 1 点，不随升级变化。
/// </summary>
public sealed class Phrase : BardCard
{
    /// <summary>给的敏捷（固定 1，不随升级变化）。</summary>
    private const decimal DexterityGain = 1m;

    /// <summary>回声 + 虚无。乐曲是升级才给的（见 OnUpgrade）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Echo, CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DexterityPower>(DexterityGain)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public Phrase()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature,
            DynamicVars["DexterityPower"].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：获得**乐曲**（设计稿里的 `（乐曲）`）。敏捷不变。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(BardKeywords.Melody);
    }
}
