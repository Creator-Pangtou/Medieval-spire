using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 手法（Technique）——普通技能：获得 5（7）点格挡。将**一张手牌**变化为随机**其他颜色的罕见牌**。
///
/// ## "变哪张"照本体「坚毅」（TrueGrit）的两分支
///  · **未升级**：从手牌里**随机**挑一张（`TakeRandom`，走 `Rng.CombatCardSelection`）；
///  · **升级**：弹选牌界面让**玩家自己挑**（`CardSelectCmd.FromHand` +
///    `CardSelectorPrefs.TransformSelectionPrompt`）。
/// 卡面文案用坚毅那种写法：`{IfUpgraded:show:|随机}` —— 空 A 分支、"随机"放在**未升级**侧。
///
/// ## ⚠️ 带「重放」时**每一遍都会重新挑**，不需要自己排除上一张（2026-10-12 作者明确）
/// 引擎的"重放"= **同一个出牌流程里把 `OnPlay` 跑 N 遍**（`CardModel.OnPlayWrapper` 里的
/// `for (i = 0; i &lt; PlayCount; i++)`，每轮现场 `new CardPlay { PlayIndex = i }`）。
/// 所以：未升级的每一遍各自 `TakeRandom`（拿到的是**新的一张** —— 上一遍变过的那张已经从手牌里
/// 换成了替换牌）；升级的每一遍**各弹一次窗**，由玩家各挑一张。
/// **不要**再自己记"上一轮变过哪张"去排除 —— 作者看过实现后说"不一定要排除"，那层簿记已删。
///
/// ## 两个必须的过滤
///  · 候选手牌先过 `IsTransformable`（永恒牌之类硬塞给 `CardTransformation` 会抛异常）；
///  · 替换牌从**其他颜色**池里取 `CardRarity.Uncommon` + `CanBeGeneratedInCombat`，
///    并排掉与原牌同 Id 的（引擎自己的过滤也是这么做的）。池子为空时打日志当白板。
///
/// ## ⚠️ 带「重放」时：每一遍都重新挑（**不需要**排除上一张）
/// 引擎的"重放"= 同一个出牌流程里把 `OnPlay` 跑 N 遍（见上一节），所以每一遍都会
/// 重新随机抽 / 重新弹窗，天然拿到新的一张。作者 2026-10-12 明确"不一定要排除之前被变的那一张"，
/// 所以这里**不做**任何"记住上一轮变了谁"的簿记。
///
/// 变形改的是**战斗克隆**，战斗结束自动还原，不碰存档牌组。
/// </summary>
public sealed class Technique : ThiefCard
{
    public override bool GainsBlock => true;

    public Technique()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.CombatState is not { } combatState) return;

        Rng rng = Owner.RunState.Rng.CombatCardSelection;

        //没升级：随机挑；升级：玩家自己挑（照本体坚毅）。
        //重放时本方法会被逐遍调用，于是未升级的每遍各抽一次、升级的每遍各弹一次窗
        //——**不需要**自己排除"上一遍变过的那张"（见类注释）。
        CardModel? chosen;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1);
            chosen = (await CardSelectCmd.FromHand(
                choiceContext, Owner, prefs, card => card.IsTransformable, this)).FirstOrDefault();
        }
        else
        {
            //⚠️ 候选 = **当前手牌里的每一张**（`IsTransformable` 对手牌恒为真，见类注释），
            //   每一次调用（含重放的每一遍）都**重新洗牌重抽**：`TakeRandom` 内部是
            //   `ToList().UnstableShuffle(rng).Take(1)`，而引擎在重放里就是再调一遍 `OnPlay`，RNG 继续往前推。
            List<CardModel> pickable =
                [.. PileType.Hand.GetPile(Owner).Cards.Where(card => card.IsTransformable)];

            chosen = pickable.TakeRandom(1, rng).FirstOrDefault();

            //诊断（玩家 2026-10-12 反馈"重放那次还是变同一张"）：这一行能直接看出
            //每一遍是不是各自重新抽的、当时手牌有几张候选。
            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 手法：第 {cardPlay.PlayIndex + 1}/{cardPlay.PlayCount} 遍，" +
                $"候选 {pickable.Count} 张，抽中 {chosen?.Id.Entry ?? "(空)"}");
        }

        if (chosen is null) return;

        //兜底：候选一律来自手牌，万一拿到一张已经不在手牌里的，硬塞给 Transform 会因为"没有牌堆"直接抛。
        if (chosen.Pile?.Type != PileType.Hand) return;

        List<CardModel> options = Owner.UnlockState.CharacterCardPools
            .Where(pool => pool != Owner.Character.CardPool)
            .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
            .Where(card => card.Rarity == CardRarity.Uncommon
                           && card.CanBeGeneratedInCombat
                           && card.Id != chosen.Id)
            .WhereUsable(Owner).Distinct()
            .ToList();

        if (options.Count == 0)
        {
            //只解锁了盗贼一个角色时会出现。格挡照给，变形这一段当白板。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 手法找不到候选卡（其他颜色的罕见牌池为空？），只结算格挡。");
            return;
        }

        CardModel replacement = combatState.CreateCard(options.TakeRandom(1, rng).First(), Owner);
        await CardCmd.Transform(chosen, replacement);
    }

    /// <summary>升级：格挡 5 → 7（设计稿的 `5（7）`），并解锁"自己挑一张手牌"。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
