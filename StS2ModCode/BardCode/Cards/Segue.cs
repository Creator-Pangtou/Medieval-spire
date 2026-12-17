using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;
using MegaCrit.Sts2.Core.HoverTips;

using MedievalSpire.CardEffects;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 联动（Segue）——2 费技能（稀有）。升级后去掉消耗。
/// 抽取抽牌堆中所有**乐曲**牌。消耗。
///
/// 「抽取」= 真的走抽牌流程，所以抽出来的乐曲牌会**当场自动打出**——
/// 这正是本牌的效果所在。规则以"是否从抽牌堆**抽**出来"为准：
/// 抽出来会触发乐曲，置入手牌则不会。（同样的道理也适用于「谱写乐章」的"抽取"。）
///
/// ⚠️ **本牌自己没有「乐曲」关键词**（2026-09-24 去掉）：留着它就会形成"抽乐曲的牌自己也是乐曲"
/// 的套娃——任何"塞/抽随机乐曲牌"的效果（灵感、加花、谱写乐章……）都能把交响曲本身塞给你，
/// 再靠它把整叠乐曲又抽一遍。去掉之后它只是一个"乐曲放大器"，不再是乐曲。
///
/// 实现走 <see cref="CardDrawHelper.DrawSpecific"/>，那里解释了
/// 为什么必须用真正的 Draw、以及为什么一张一挪而不是全挪到顶再 Draw(N)。
/// </summary>
public sealed class Segue : BardCard
{
    /// <summary>只有消耗——乐曲已去掉（见类注释），升级后连消耗也去掉。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Exhaust];

    /// <summary>描述里提到的关键词的 hover 说明（2026-09-25 全面审查补齐）。
    /// 描述里提到「乐曲」，但本牌**自己不拥有**该词条（2026-09-24 去掉的，见类注释：
    /// 留着会形成「抽乐曲的牌自己也是乐曲」的套娃），所以引擎不会自动补这条 hover。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    public Segue()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardPile drawPile = PileType.Draw.GetPile(Owner);

        //先快照——抽出来的牌会当场自动打出、离开抽牌堆，边遍历边改集合会出问题。
        List<CardModel> melodies =
        [
            .. drawPile.Cards.Where(card => MelodyHelper.HasLocalKeyword(card, BardKeywords.Melody))
        ];

        if (melodies.Count == 0) return;

        CombatFlourish.WatchScore(melodies, true);
        try { await CardDrawHelper.DrawSpecific(choiceContext, Owner, melodies); }
        finally { CombatFlourish.WatchScore(melodies, false); }
    }

    /// <summary>升级：去掉消耗（设计稿里的 `（升级后去掉消耗词条）`）。</summary>
    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
