using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Potions;

/// <summary>
/// 灵感药水（Inspiration Potion）——吟游诗人的**罕见**药水。
/// 在抽牌堆中加入 2 张**升级过的**随机「乐曲」牌，然后抽 2 张牌。
///
/// 【两半各照谁写】
///  · 加牌 = 「灵感」power（<see cref="Powers.InspirationPower"/>）的写法逐字照搬：
///    角色卡池 → <c>FilterForCombat</c> → 拥有「乐曲」→ <c>CreateCard</c> → <c>CardCmd.Upgrade</c>
///    → <c>AddGeneratedCardToCombat(..., PileType.Draw, ..., CardPilePosition.Random)</c>。
///    位置用随机（走 <c>RunState.Rng.Shuffle</c>，多人同步）——那是"加进抽牌堆"的既有口径。
///  · 抽牌 = 「重复曲」的 <c>CardPileCmd.Draw(choiceContext, 张数, owner)</c>。
///
/// 顺序按卡面写的来：**先加牌、再抽牌**。加进去的位置是随机的，所以这 2 张抽到的 2 张
/// 不保证就是刚塞进去的那两张（若想改成"必定抽到"，把位置换成 <c>CardPilePosition.Top</c> 即可）。
///
/// 【特效】加牌走 <c>Add</c> + <c>PreviewCardPileAdd</c> 成对写（照「加花」）——
/// 飞牌动画与牌堆计数刷新都在后者里，缺了它牌会"凭空出现"、顶栏抽牌堆计数也不涨。
///
/// 目标为自身（<c>TargetType.Self</c>，无目标选择，因此不调 <c>AssertValidForTargetedPotion</c>）。
/// 图标约定：<c>images/potions/inspiration_potion.png</c>（256×256），缺图时回退原版占位图。
/// </summary>
[Pool(typeof(BardPotionPool))]
public sealed class InspirationPotion : CustomPotionModel
{
    /// <summary>加入抽牌堆的乐曲牌张数。</summary>
    private const int MelodyCardCount = 2;

    /// <summary>抽牌张数。</summary>
    private const decimal DrawCount = 2m;

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>自己喝自己受益，没有目标选择。</summary>
    public override TargetType TargetType => TargetType.Self;

    /// <summary>图标：把图放到 images/potions/inspiration_potion.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "inspiration_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "inspiration_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>描述里的两个数字：{Cards} = 加的乐曲牌数；{DrawCount} = 抽牌数（自定义名，同木马的 {HpLoss}）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(MelodyCardCount),
        new DynamicVar("DrawCount", DrawCount)
    ];

    /// <summary>
    /// 描述里提到「乐曲」，挂关键词说明（药水不"拥有"关键词，引擎不会自动补）。
    /// 注意药水这边是 <c>public override</c>。
    /// </summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        Player owner = Owner;
        if (owner.Creature?.CombatState is not { } combatState) return;

        //候选池 = **吟游诗人的乐曲卡池** + 允许战斗内生成 + 拥有「乐曲」。
        //口径（2026-09-27 作者定）：**凡"生成乐曲牌"的效果一律取吟游的卡池**，不看使用者是谁。
        //于是别的角色（例：故障机器人）喝下它也能正常塞牌——药水池是"角色池 + 共享池"的并集，
        //任何角色都可能捡到它，白板就太糟了。
        List<CardModel> pool = MelodyHelper.BardCardsFor(owner, BardKeywords.Melody);

        if (pool.Count > 0)
        {
            Rng rng = owner.RunState.Rng.CombatCardSelection;
            List<CardModel> generated = [];

            // 读 DynamicVars 而不是常量：强效药（PotentPotionPower）翻倍的就是这些变量，
            // 直接写常量会让翻倍静默失效、tooltip 还会显示翻倍后的假数字。
            for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
            {
                CardModel created = combatState.CreateCard(pool[rng.NextInt(pool.Count)], owner);
                CardCmd.Upgrade(created, CardPreviewStyle.None);   //本药水给的是**升级过的**乐曲牌
                generated.Add(created);
            }

            //塞牌走 CardPileFx：Add + 飞牌预览 + **等动画落地**三件事一次做全。
            //（本药水后面紧接着要抽牌，不等落地的话还没飞完的预览会被顶掉——这正是玩家报的
            // "没动画 + 抽牌堆数字不涨"；理由与坑详见 CardPileFx 的注释。）
            await CardPileFx.AddGeneratedWithPreview(generated, PileType.Draw, owner,
                CardPilePosition.Random, previewTime: 1f, wait: 2f);
        }

        //再抽牌（顺序与卡面一致；抽牌走 owner，与本模组「重复曲」同款）。
        await CardPileCmd.Draw(choiceContext, DynamicVars["DrawCount"].BaseValue, owner);
    }
}
