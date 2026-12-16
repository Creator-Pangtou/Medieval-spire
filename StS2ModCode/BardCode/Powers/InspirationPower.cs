using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 灵感（Inspiration）：回合开始时，在抽牌堆里添加随机「乐曲」牌 —— **张数 = 层数**。
/// 「升级后产出的牌是升级过的」是**卡牌的升级效果**，由卡牌在施加时写进
/// <see cref="GrantsUpgraded"/>；本 power 只负责按它执行。
///
/// 【可叠加（2026-10-04 改）】此前是 <c>PowerStackType.Single</c>：重复打出灵感时，
/// 引擎虽然会把内部层数加到 2，但层数不可见、实现也只塞固定 1 张 —— 玩家看到的现象是
/// "第二个灵感完全没作用"（有玩家报「只塞一张」）。现改为 <c>Counter</c>：
/// 状态栏显示层数，<c>AfterPlayerTurnStart</c> 按 <c>Amount</c> 塞对应张数
/// （与「合奏形态 / 卡农」同一套叠层范式）。
///
/// 候选池 = **该角色自己的**卡池里、允许战斗内生成、且拥有乐曲的牌。
/// 用角色卡池而不是写死吟游诗人的池子：吟游卡会被别的角色拿到（瘟疫医生那边就有
/// 「色彩哲学家」事件发角色卡池），那种情况下这个 power 由别的角色持有，
/// 池子里自然没有乐曲牌，于是什么也不发生——优雅降级，不会造出莫名其妙的牌。
///
/// ⚠️ 「桥段」不在候选之列：它的乐曲是**升级才获得**的，canonical 关键词里没有乐曲，
/// 所以按"这张牌本身是不是乐曲牌"筛的时候不会被选中。
/// </summary>
public sealed class InspirationPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>叠层：层数 = 回合开始时塞进抽牌堆的乐曲牌张数（Counter → 状态栏显示数字）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>产出的牌是否升级过。由「灵感」按自身升级状态写入。</summary>
    public bool GrantsUpgraded { get; set; }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;
        if (player.Creature.CombatState is not { } combatState) return;

        //候选池 = **吟游的卡池**（不是使用者自己的）：这个 power 也可能落在别的角色身上
        //（多人/转嫁等），拿使用者卡池会静默取到空集（2026-09-27 与「灵感药水」统一口径）。
        List<CardModel> pool = MelodyHelper.BardCardsFor(player, BardKeywords.Melody);

        if (pool.Count == 0) return;

        //张数 = 层数（可叠加；防御性地保底 1）。逐张都走同一条 CombatCardSelection 随机流，
        //循环次数由同步的 Amount 决定 → 多人 lockstep 一致。
        int count = Amount > 0 ? Amount : 1;
        Rng rng = player.RunState.Rng.CombatCardSelection;
        List<CardModel> created = [];
        for (int i = 0; i < count; i++)
        {
            CardModel card = combatState.CreateCard(pool[rng.NextInt(pool.Count)], player);
            if (GrantsUpgraded)
            {
                CardCmd.Upgrade(card, CardPreviewStyle.None);
            }
            created.Add(card);
        }

        //"在抽牌堆中添加"照本体的洗牌惯例用随机位置（Random 走 RunState.Rng.Shuffle，多人同步）。
        //⚠️ 必须走 CardPileFx：只 Add 不预览的话**没有飞牌动画、顶栏抽牌堆数字也不涨**
        //（玩家报过"灵感没有塞牌特效"）。这是每回合开始时触发的，所以把停留与等待都调短些；
        //多张时一次批量入堆 + 一段预览（不要逐张 await，否则 3 层就要等 3.6 秒）。
        await CardPileFx.AddGeneratedWithPreview(created, PileType.Draw, player,
            CardPilePosition.Random, previewTime: 0.6f, wait: 1.2f);
    }
}
