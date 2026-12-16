using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 羽毛笔（Quill）——吟游诗人的**第一件非 Starter 遗物**（罕见）。
/// 战斗开始时，将 2 张随机「乐曲」牌洗入抽牌堆。
///
/// 与鲁特琴/古琴（回合开始给手牌）不同，它给的是**抽牌堆里的乐曲**：
/// 乐曲抽到就自动打出，所以这两张会在之后的抽牌里自己响起来，等于每场战斗白送两段连奏。
/// （口径与「灵感」「加花」一致：随机乐曲牌 = 该角色卡池里带「乐曲」且允许战斗内生成的牌。）
///
/// 【为什么走 BeforeCombatStart 而不是回合开始】
/// 引擎的战斗建立顺序（CombatManager，已反编译核实）：<c>PopulateCombatState</c>（把牌库铺成抽牌堆并洗牌）
/// 先跑完，之后才 <c>await Hook.BeforeCombatStart</c> —— 所以这个钩子里抽牌堆**已经存在且已洗过**，
/// 可以直接往里加牌，且这 2 张能出现在**开局手牌**里（它们参与了第一轮抽牌）。
///
/// 【洗进去的位置】用 <c>CardPilePosition.Random</c>（走 <c>RunState.Rng.Shuffle</c>，多人同步），
/// 不固定塞顶/塞底——本体的洗牌惯例如此，也免得"每场战斗开局必抽到同一张"的观感。
///
/// 【不发飞牌动画】这里**刻意不配** <c>PreviewCardPileAdd</c>（与「加花」「重复曲」不同）：
/// 那个调用会把飞牌动画的时长（1.5s）await 完，而本钩子跑在战斗开场流程里，
/// 会把遭遇开场整整拖慢 3 秒；何况此刻牌堆计数器还没画出来，动画也无处可看。
/// 牌堆计数由战斗 UI 初始化时按牌堆内容读取，不受影响。
///
/// 两张牌**各自独立抽取**（可能重复），与「灵感」「加花」同口径。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class Quill : BardRelic
{
    /// <summary>战斗开始时塞进抽牌堆的乐曲牌张数。</summary>
    private const int CardsAtCombatStart = 2;

    /// <summary>描述里提到「乐曲」，挂关键词说明（遗物不"拥有"关键词，引擎不会自动补）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    /// <summary>罕见：进战利品池按 33% 掷骰（不进 Starter 那套显式挂载）。</summary>
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override async Task BeforeCombatStart()
    {
        Flash();

        Player owner = Owner;
        if (owner.Creature?.CombatState is not { } combatState) return;

        //随机乐曲牌池 = **吟游诗人的乐曲卡池** + 允许战斗内生成 + 拥有「乐曲」。
        //口径（2026-09-27 作者定）：**凡"生成乐曲牌"的效果一律取吟游的卡池**，不看使用者是谁。
        //（所以别的角色拿到这件遗物时照常塞牌，而不是遗物白板。）
        List<CardModel> pool = MelodyHelper.BardCardsFor(owner, BardKeywords.Melody);

        if (pool.Count == 0) return;

        Rng rng = owner.RunState.Rng.CombatCardSelection;

        for (int i = 0; i < CardsAtCombatStart; i++)
        {
            CardModel created = combatState.CreateCard(pool[rng.NextInt(pool.Count)], owner);
            //走 CardPileFx：Add + 飞牌预览 + 等动画落地（只 Add 会"凭空出现"、抽牌堆数字也不涨）。
            await CardPileFx.AddGeneratedWithPreview(created, PileType.Draw, owner, CardPilePosition.Random);
        }
    }
}
