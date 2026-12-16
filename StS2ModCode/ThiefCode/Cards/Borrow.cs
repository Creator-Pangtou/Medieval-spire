using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 借用（Borrow）—— 1（0）费稀有技能，**多人模式专属**。消耗。
/// 从**另一名玩家**的牌组里挑一张牌，复制一份加入你的手牌；再把一张「借用」洗进对方的弃牌堆。
///
/// ## 为什么是"复制"而不是"把他的牌搬过来"
/// 引擎里牌的归属是写死的：`CardPileCmd.Add` 一律按 `card.Owner` 找牌堆
/// （`newPileType.GetPile(card.Owner)`），而 `CardModel.Owner` 只允许"从 null 赋一次"
/// （已归属的牌再赋值会抛 `already has an owner`）。所以"把别人的牌塞进我的手牌"在引擎层面做不到。
/// 本卡取的是 `combatState.CreateCard(选中牌.CanonicalInstance, 我)` —— **归我所有的复制**，
/// 对方牌组一张不少（2026-10-14 作者拍板：从本局牌组取材、只做复制）。
/// **"复制"要连实例状态一起搬**（作者 2026-10-14 追问附魔后补上）：升级、**附魔**（层数在附魔实例上）、
/// **折磨** 三样都不在卡原型里，得单独搬过去（见 <see cref="OnPlay"/> ②）。
///
/// ## 取牌界面
/// 走 `CardSelectCmd.FromSimpleGrid`（本体「悖论」遗物同款），列表 = 对方**本局牌组**
/// （`PileType.Deck.GetPile(ally).Cards`，战斗中一样拿得到）。第三个参数 player 是
/// **发起选择的人**（= 我，**不是**牌主本人），多人下这一步由引擎的
/// `PlayerChoiceSynchronizer` 按**列表下标**同步（两端列表顺序一致 ⇒ 确定性）；
/// 界面文案走 `SelectionScreenPrompt` 那条键（引擎读的是 **potions 表**里的
/// `<卡 id>.selectionScreenPrompt`）。
/// ⚠️ **别改回 `FromCombatPile`** —— 它只收战斗牌堆（手牌/抽牌堆/弃牌堆/消耗堆），
/// 传 `PileType.Deck` 会抛 `Cannot perform on a non combat pile`（2026-10-14 踩过）。
///
/// ## 回赠
/// 洗进对方**弃牌堆**的那张就是本卡自己（`ModelDb.Card&lt;Borrow&gt;()` 造的实例，`Owner = 对方`），
/// 位置 `CardPilePosition.Random`（"洗入"）。**升级版给升级版**（作者拍板；同「调制」的
/// `{IfUpgraded:show:伤药+|伤药}` 约定）—— 我打的是借用+，他收到的也是借用+。
/// 他拿到后可以照打（目标只能选**别人**：`TargetType.AnyAlly` 的定义就是 "any player excluding itself"），
/// 于是形成一来一回的互换 —— 这不是漏洞，是这张牌的玩法。
///
/// ## 多人专属
/// 单人跑团的卡池/奖励/商店里不会出现它（引擎按 `RunState.CardMultiplayerConstraint`
/// 在 `CardPoolModel.GetUnlockedCards` 里剔除）。场上没有第二名存活玩家时这张牌**不可打**
/// （引擎给 `UnplayableReason.NoLivingAllies`）。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/borrow.png` + `big/borrow.png`。
/// </summary>
public sealed class Borrow : ThiefCard
{
    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    /// <summary>
    /// 消耗（2026-10-14 作者追加；设计稿同步改成了"……洗入该玩家的弃牌堆。消耗。"）。
    /// ⚠️ 回收的**不是**回赠给对方那张 —— 那张是新造的实例、带不带消耗都进他的弃牌堆；
    /// 这里消耗的是**我打出的这一张**（升级只降费、不下消耗，见 <see cref="OnUpgrade"/>）。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Borrow()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target || target.Player is not { } ally) return;
        if (Owner.Creature.CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //① 从对方的**本局牌组**里挑一张（**挑的人是我**；SelectionScreenPrompt 给界面标题）。
        //   ⚠️ 必须走 FromSimpleGrid，**不能**用 FromCombatPile：后者只收**战斗牌堆**（手牌/抽牌堆/
        //   弃牌堆/消耗堆），传 `PileType.Deck` 会当场抛 `InvalidOperationException:
        //   Cannot perform on a non combat pile` → 整个出牌动作失败（卡面停在屏幕中央、
        //   什么都没发生；2026-10-14 线上玩家实测）。
        //   本体把"从牌组里选"分成两套：`FromDeckGeneric(player=牌主)` 是**牌主本人**选
        //   （那是升级/移除/转化那类界面），而本卡要的是**施法者选**——所以把牌组列表摊平后
        //   走通用的 `FromSimpleGrid`（本体「悖论」遗物同款）。多人下它按**列表下标**同步，
        //   两端列表顺序一致 ⇒ 天然确定性。
        CardModel? chosen = (await CardSelectCmd.FromSimpleGrid(
            choiceContext, PileType.Deck.GetPile(ally).Cards.ToList(), Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1))).FirstOrDefault();

        //② 复制一份归我（对方牌组不动）。"复制"= 连挂在**实例**上的状态一起搬：
        //   **附魔**（层数在附魔实例上，不在卡原型上）、**升级**、**折磨**（铁环那类"敌人给这张牌打的标记"）。
        //   ⚠️ `CreateCard` 是从卡**原型**造的新卡，这三样默认一个都没有 —— 必须自己搬。
        if (chosen is not null)
        {
            CardModel copy = combatState.CreateCard(chosen.CanonicalInstance, Owner);

            //附魔：先附魔后升级（两条都发生在进牌堆之前 —— `Enchant` 内部会 `FinalizeUpgradeInternal`，
            //   `CardCmd.Upgrade` 的注释也写明"进牌堆前才是安全的"）。
            //   附魔原型用 `CanonicalInstance.ToMutable()`（照本体「锋锐」那张卡的写法）；
            //   全量核过：没有任何一条附魔的 `CanEnchant` 看升级状态，所以先后顺序不影响判定。
            //   搬不过去只记一笔、绝不连累这张牌的其他部分（尤其别连累下面那半张回赠）。
            try
            {
                if (chosen.Enchantment is { } enchantment)
                {
                    EnchantmentModel toApply = enchantment.CanonicalInstance.ToMutable();
                    if (toApply.CanEnchant(copy))
                    {
                        CardCmd.Enchant(toApply, copy, enchantment.Amount);
                    }
                    else
                    {
                        MainFile.Logger.Warn($"[{MainFile.ModId}] 借用的复制品无法施加附魔 {enchantment.Id.Entry}（已跳过）。");
                    }
                }
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 借用的复制品施加附魔出错（已跳过）: {e.Message}");
            }

            if (chosen.IsUpgraded) CardCmd.Upgrade(copy, CardPreviewStyle.None);

            //折磨：搬运失败会返回 null（`CardCmd.Afflict` 自己就不抛），那就记一笔。
            if (chosen.Affliction is { } affliction
                && await CardCmd.Afflict(affliction.CanonicalInstance.ToMutable(), copy, affliction.Amount) is null)
            {
                MainFile.Logger.Warn($"[{MainFile.ModId}] 借用的复制品无法施加折磨 {affliction.Id.Entry}（已跳过）。");
            }

            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }

        //③ 回赠一张「借用」进对方弃牌堆（随机位置 = 洗入）。我打的是升级版就给他升级版。
        //   ⚠️ 这张牌的 Owner 是**对方**（所以 `AddGeneratedCardToCombat` 会把它放进**他的**弃牌堆
        //   —— 那个 API 一律用 `newPileType.GetPile(card.Owner)`）；creator 仍传我，历史记录里算我生成的。
        CardModel gift = combatState.CreateCard(ModelDb.Card<Borrow>(), ally);
        if (IsUpgraded) CardCmd.Upgrade(gift, CardPreviewStyle.None);
        await CardPileCmd.AddGeneratedCardToCombat(gift, PileType.Discard, Owner, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0（回赠给对方的版本也跟着变，见 OnPlay ③）。
        EnergyCost.UpgradeBy(-1);
    }
}
