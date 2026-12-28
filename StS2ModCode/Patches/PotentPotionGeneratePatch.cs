using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 强效药 × **数值写死在 OnUse 里、DynamicVar 翻倍覆盖不到**的药水。
///
/// 覆盖范围：
///   · 选择生成类：攻击/无色/技能/能力药水（生成 3 张选 1 → 强效药再复制一张同卡）；
///   · 欧洛巴斯之酸：攻/技/能各 1 张 → 各 2 张；
///   · 复制药水：1 层复制 → 2 层；黑暗精华：栏位数个黑暗球 → 2 倍数量；
///   · 固化药水：格挡变为 3 倍 → 6 倍；瓶中精灵：阻止死亡时回复 30% → 60%。
/// 赌徒特酿 / 混沌药水 / 灰水这类"选择任意张 / 填满槽位"的效果翻倍没有意义，不处理。
///
/// 原版流程为"生成 3 张 → 选 1 张 → 加入手牌"，数量均写死（BeforePotionUsed 的
/// 变量翻倍对其无效）。强效药在场时整体替换 OnUse：选 1 张 → 加入手牌 **2 张**（复制一张）。
/// 不走"生成 6 张选 2"——CardSelectCmd.FromChooseACardScreen 仅支持 ≤3 张且只能选 1 张
/// （CardSelectCmd.cs:216-221）。不额外消耗 RNG（生成 3 张照旧），lockstep 安全。
///
/// 实现：**transpiler** 把原版 OnUse 的方法体整体替换为对本类静态 async 方法的调用。
/// 为什么不用 prefix：Harmony 的 prefix/postfix 不允许 async（返回类型必须是 bool/void，
/// 否则 PatchAll 直接抛 HarmonyException 导致模组初始化失败）；而 OnUse 内部要 await
/// 玩家选卡（真实异步），同步 GetResult() 会阻塞主线程卡死。
/// transpiler 替换后原方法照常返回 Task，OnUseWrapper 的 await 时序、lockstep 均不变。
/// 四个药水共享 <see cref="PotentPotionCardGainShared.ChooseAndGain"/> 的选卡加牌逻辑，
/// 各自仅提供卡池来源（角色池按类型过滤 / 无色池）。
///
/// 【2026-10-04 修复：多人投掷给队友时效果落回自己】0.110/0.111 起本体把这 8 瓶药从
/// <c>TargetType.Self</c> 改成了 <c>TargetType.AnyPlayer</c>（多人可投掷给队友），原版 OnUse 也随之改成
/// "谁被投掷就按谁的卡池/牌堆来"（<c>Player player = target.Player;</c>）。而本补丁整体替换方法体时
/// 只认 <c>potion.Owner</c>、把 <c>target</c> 丢了 → 投掷到队友头像上，卡池/选择/收牌
/// 全落回喝药的人，玩家看到的就是"投掷了却只作用于自身"。
/// 现在每个替换实现都先解析"被投掷的玩家"（<c>target?.Player ?? owner</c>，0.107 这几瓶还是 Self、
/// target 恒为 Owner，同一份代码两版通用），卡池/选牌/入手全部跟随它，<c>creator</c> 仍记喝药的人
/// （与 0.111 原版一致：creator 只进战斗记录，牌堆取自 card.Owner）。
/// </summary>

/// <summary>选卡并加入手牌：无强效药加 1 张，有强效药加 2 张（复制）。</summary>
internal static class PotentPotionCardGainShared
{
    /// <summary>
    /// 选卡并加入手牌：无强效药加 1 张，有强效药加 2 张（复制）。
    /// <paramref name="chooser"/> = 出卡池、弹选择界面、最终收牌的人 —— 0.111 起这几瓶药可投掷给队友，
    /// 原版语义就是"全都归被投掷者"（<c>Player player = target.Player;</c>）；0.107 是 Self，target 恒为 Owner。
    /// <paramref name="creator"/> 只进战斗记录（原版同样把喝药的人记成 creator）——牌堆取自 card.Owner，
    /// 而牌是用 <c>GetDistinctForCombat(chooser, …)</c> 生成的，所以自然进 chooser 的手牌。
    /// </summary>
    public static async Task ChooseAndGain(Player chooser, Player? creator, PlayerChoiceContext choiceContext, List<CardModel> cards, bool doubled)
    {
        CardModel? selected = await CardSelectCmd.FromChooseACardScreen(choiceContext, cards, chooser, canSkip: true);
        if (selected == null) return;

        selected.SetToFreeThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(selected, PileType.Hand, creator);

        //翻倍：复制一张同样加入他的手牌（复制件也归 chooser）。
        //⚠️ 不能用 combatState.CreateCard(selected, chooser)：那个入口是「从 canonical 造新卡」，
        //   selected 是 GetDistinctForCombat 造出来的**可变**战斗实例，ToMutable() 会抛
        //   MutableModelException（2026-11-12 修：此前所有"生成类药水"的翻倍都在这里炸掉，
        //   表现就是强效药对攻击/技能/能力/无色/欧洛巴斯之酸不生效）。
        //   复制可变战斗牌要用 CreateClone()（本体「愤怒」同款；Owner 保持 selected 的 chooser）。
        if (doubled)
        {
            CardModel copy = selected.CreateClone();
            copy.SetToFreeThisTurn();
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, creator);
        }
    }

    /// <summary>从角色卡池生成 3 张指定类型的候选卡（消耗 CombatCardGeneration 流，与药水原版一致）。</summary>
    public static List<CardModel> BuildCharacterPool(Player player, CardType type)
    {
        return CardFactory.GetDistinctForCombat(player,
            from c in MedievalCardPool.InStableOrder(player.Character.CardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint))
            where c.Type == type
            select c, 3, player.RunState.Rng.CombatCardGeneration).ToList();
    }

    /// <summary>从无色卡池生成 3 张候选卡。</summary>
    public static List<CardModel> BuildColorlessPool(Player player)
    {
        return CardFactory.GetDistinctForCombat(player,
            MedievalCardPool.InStableOrder(ModelDb.CardPool<ColorlessCardPool>().GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)),
            3, player.RunState.Rng.CombatCardGeneration).ToList();
    }
}

/// <summary>攻击药水：角色卡池攻击卡。</summary>
[HarmonyPatch(typeof(AttackPotion), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionAttackPotionPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        // 方法体整体替换为: return DoubledOnUseAsync((AttackPotion)this, choiceContext, target);
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionAttackPotionPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(AttackPotion potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：被投掷者出池/选牌/收牌；0.107 是 Self（target = 自己）→ 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        List<CardModel> cards = PotentPotionCardGainShared.BuildCharacterPool(chooser, CardType.Attack);
        await PotentPotionCardGainShared.ChooseAndGain(chooser, owner, choiceContext, cards, doubled);
    }
}

/// <summary>技能药水：角色卡池技能卡。</summary>
[HarmonyPatch(typeof(SkillPotion), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionSkillPotionPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionSkillPotionPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(SkillPotion potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：被投掷者出池/选牌/收牌；0.107 是 Self（target = 自己）→ 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        List<CardModel> cards = PotentPotionCardGainShared.BuildCharacterPool(chooser, CardType.Skill);
        await PotentPotionCardGainShared.ChooseAndGain(chooser, owner, choiceContext, cards, doubled);
    }
}

/// <summary>能力药水：角色卡池能力卡。</summary>
[HarmonyPatch(typeof(PowerPotion), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionPowerPotionPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionPowerPotionPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(PowerPotion potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：被投掷者出池/选牌/收牌；0.107 是 Self（target = 自己）→ 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        List<CardModel> cards = PotentPotionCardGainShared.BuildCharacterPool(chooser, CardType.Power);
        await PotentPotionCardGainShared.ChooseAndGain(chooser, owner, choiceContext, cards, doubled);
    }
}

/// <summary>无色药水：无色卡池。</summary>
[HarmonyPatch(typeof(ColorlessPotion), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionColorlessPotionPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionColorlessPotionPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(ColorlessPotion potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：被投掷者出池/选牌/收牌；0.107 是 Self（target = 自己）→ 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        List<CardModel> cards = PotentPotionCardGainShared.BuildColorlessPool(chooser);
        await PotentPotionCardGainShared.ChooseAndGain(chooser, owner, choiceContext, cards, doubled);
    }
}

/// <summary>神谕酸：攻/技/能池各生成 1（强效药 2 张相同）并全部加入手牌。</summary>
[HarmonyPatch(typeof(OrobicAcid), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionOrobicAcidPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionOrobicAcidPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(OrobicAcid potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        if (owner.Creature?.CombatState is null) return;
        //0.111 起可投掷给队友：池子/收牌都归被投掷者；0.107 是 Self（target = 自己）→ 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;

        //攻/技/能池各生成 1 张（取自 chooser 的卡池）；强效药下每张再复制 1 张（同卡两张）。
        List<CardModel> gained = new();
        foreach (CardType type in new[] { CardType.Attack, CardType.Skill, CardType.Power })
        {
            CardModel? baseCard = PotentPotionCardGainShared.BuildCharacterPool(chooser, type).FirstOrDefault();
            if (baseCard == null) continue;
            gained.Add(baseCard);
            if (doubled)
            {
                //⚠️ 同 ChooseAndGain：baseCard 是可变战斗实例，CreateCard 会抛
                //   MutableModelException；复制走 CreateClone()。
                gained.Add(baseCard.CreateClone());
            }
        }

        foreach (CardModel card in gained)
        {
            card.SetToFreeThisTurn();
        }
        if (gained.Count > 0)
        {
            await CardPileCmd.AddGeneratedCardsToCombat(gained, PileType.Hand, owner);
        }
    }
}

/// <summary>液态记忆：弃牌堆选 1（强效药选 2）免费加入手牌。</summary>
[HarmonyPatch(typeof(LiquidMemories), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionLiquidMemoriesPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionLiquidMemoriesPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(LiquidMemories potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：翻**被投掷者**的弃牌堆、由他选（原版同此）；0.107 是 Self → 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        int count = doubled ? 2 : 1;

        var selected = await CardSelectCmd.FromCombatPile(choiceContext, PileType.Discard.GetPile(chooser), chooser,
            new CardSelectorPrefs(potion.SelectionScreenPrompt, count));
        foreach (CardModel card in selected)
        {
            card.SetToFreeThisTurn();
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }
}

/// <summary>预知水滴：抽牌堆选 1（强效药选 2）加入手牌。</summary>
[HarmonyPatch(typeof(DropletOfPrecognition), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionDropletPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionDropletPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(DropletOfPrecognition potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：翻**被投掷者**的抽牌堆、由他选（原版同此）；0.107 是 Self → 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        int count = doubled ? 2 : 1;

        var selected = await CardSelectCmd.FromCombatPile(choiceContext, PileType.Draw.GetPile(chooser), chooser,
            new CardSelectorPrefs(potion.SelectionScreenPrompt, count));
        foreach (CardModel card in selected)
        {
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }
}

/// <summary>疯癫之触：手牌选 1（强效药选 2）张耗能卡免费本场。</summary>
[HarmonyPatch(typeof(TouchOfInsanity), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionTouchOfInsanityPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionTouchOfInsanityPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(TouchOfInsanity potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友：选**被投掷者**的手牌（原版同此）；0.107 是 Self → 行为不变。
        Player chooser = target?.Player ?? owner;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        int count = doubled ? 2 : 1;

        var selected = await CardSelectCmd.FromHand(
            prefs: new CardSelectorPrefs(potion.SelectionScreenPrompt, count),
            context: choiceContext,
            player: chooser,
            filter: c => c.CostsEnergyOrStars(includeGlobalModifiers: false) || c.CostsEnergyOrStars(includeGlobalModifiers: true),
            source: potion);
        foreach (CardModel card in selected)
        {
            card.SetToFreeThisCombat();
        }
    }
}

// ───────────────────────── 数值写死在 OnUse 里的药水（2026-11-12）─────────────────────────
//
// 这几瓶没有 DynamicVar 可翻，同样用「整体替换 OnUse」的 transpiler 处理。
// 判定统一为「喝药的人身上有没有强效药」，被投掷给队友时也按喝药的人算（与原版口径一致）。

/// <summary>复制药水：获得 1 层复制（强效药 2 层）。</summary>
[HarmonyPatch(typeof(Duplicator), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionDuplicatorPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionDuplicatorPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(Duplicator potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友（target）；0.107 是 Self（原版固定 Owner.Creature）→ 同一份代码两版通用。
        Creature recipient = target ?? owner.Creature;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        await PowerCmd.Apply<DuplicationPower>(choiceContext, recipient, doubled ? 2m : 1m, recipient, null);
    }
}

/// <summary>黑暗精华：生成「充能球栏位数」个黑暗球（强效药 2 倍数量）。</summary>
[HarmonyPatch(typeof(EssenceOfDarkness), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionEssenceOfDarknessPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionEssenceOfDarknessPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(EssenceOfDarkness potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友（按被投掷者）；0.107 是 Self → 行为不变。
        Player chooser = target?.Player ?? owner;
        if (chooser.PlayerCombatState is not { } chooserCombat) return;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;

        int count = chooserCombat.OrbQueue.Capacity * (doubled ? 2 : 1);
        for (int i = 0; i < count; i++)
        {
            await OrbCmd.Channel<DarkOrb>(choiceContext, chooser);
        }
    }
}

/// <summary>固化药水：把当前格挡变为 3 倍（强效药 6 倍）。</summary>
[HarmonyPatch(typeof(Fortifier), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionFortifierPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionFortifierPatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(Fortifier potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        //0.111 起可投掷给队友（target）；0.107 是 Self → 行为不变。
        Creature recipient = target ?? owner.Creature;
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;

        //原版：再获得「当前格挡 ×2」→ 总格挡变为 3 倍。翻倍 → 再获得 ×5 → 总格挡 6 倍。
        decimal multiplier = doubled ? 5m : 2m;
        await CreatureCmd.GainBlock(recipient, recipient.Block * multiplier, ValueProp.Unpowered, null);
    }
}

/// <summary>瓶中精灵：阻止死亡时回复 30% 最大生命（强效药 60%）。</summary>
[HarmonyPatch(typeof(FairyInABottle), "OnUse", new[] { typeof(PlayerChoiceContext), typeof(Creature) })]
internal static class PotentPotionFairyInABottlePatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> ReplaceOnUse(IEnumerable<CodeInstruction> instructions)
    {
        return
        [
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PotentPotionFairyInABottlePatch), nameof(DoubledOnUseAsync))),
            new CodeInstruction(OpCodes.Ret),
        ];
    }

    private static async Task DoubledOnUseAsync(FairyInABottle potion, PlayerChoiceContext choiceContext, Creature? target)
    {
        if (potion.Owner is not { } owner) return;
        Creature recipient = target ?? owner.Creature;

        // ⚠️ 此时强效药**还在身上**：本体 KillWithoutCheckingWinCondition 只在「真正死亡」分支
        // 才 RemoveAllPowersAfterDeath；被阻止死亡走 else 分支，AfterPreventingDeath → OnUseWrapper
        // 发生在任何 power 清理之前（2026-11-12 核对）。所以这里能正常读到层数。
        bool doubled = owner.Creature?.GetPower<PotentPotionPower>() != null;
        decimal ratio = doubled ? 0.6m : 0.3m;
        await CreatureCmd.Heal(recipient, Math.Max((decimal)recipient.MaxHp * ratio, 1m));
    }
}

// ───────────────────────── 药水 tooltip 的数值也翻倍显示（2026-11-12）─────────────────────────

/// <summary>
/// 强效药在场时，药水 tooltip 里显示翻倍后的数值（火焰药水 20 → 40、药水形状的石头 15 → 30）。
///
/// 本体 <c>PotionModel.DynamicDescription</c> 是药水 tooltip 的统一出口（`HoverTip` 也用它），
/// 它把 `DynamicVars` 原样塞进 LocString。这里在 postfix 里用「克隆 + BaseValue×2」按同名覆盖，
/// 只在渲染这一瞬间替换显示值，**不改物品实例上的真值**——真值仍由
/// `PotentPotionPower.BeforePotionUsed/AfterPotionUsed` 在喝下的那一刻翻倍并还原。
///
/// ⚠️ `DynamicVar.Clone()` 内部会 `ResetToBase()`（把 PreviewValue 设回**翻倍前**的 BaseValue），
/// 所以翻倍后必须再 `ResetToBase()` 一次，否则 `:diff()`/`ToHighlightedString` 之类读 PreviewValue
/// 的写法会显示旧值。
/// </summary>
[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.DynamicDescription), MethodType.Getter)]
internal static class PotentPotionDescriptionPatch
{
    [HarmonyPostfix]
    private static void Postfix(PotionModel __instance, LocString __result)
    {
        try
        {
            if (__instance.IsCanonical) return;
            if (__instance.Owner is not { } owner) return;
            if (owner.Creature?.GetPower<PotentPotionPower>() == null) return;

            foreach (DynamicVar dynVar in __instance.DynamicVars.Values)
            {
                // 甲虫汁的 DamageDecrease 只是卡面数字：真正的减伤是 ShrinkPower 内部常量 30m，
                // 强效药只翻 {Repeat}（持续回合）。不加这个例外，tooltip 会谎报成 60%。
                if (__instance is BeetleJuice && dynVar.Name == "DamageDecrease") continue;

                DynamicVar doubled = dynVar.Clone();
                doubled.BaseValue *= 2m;
                doubled.ResetToBase();
                __result.AddObj(dynVar.Name, doubled);
            }
        }
        catch (Exception e)
        {
            // UI 路径：任何异常都不能把 tooltip 打断（同卡面描述补丁纪律）。
            Godot.GD.PushError($"[StS2Mod] PotentPotion tooltip doubling failed: {e.Message}");
        }
    }
}
