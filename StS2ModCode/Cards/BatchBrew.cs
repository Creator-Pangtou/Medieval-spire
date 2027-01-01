using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 批量制药（Batch Brew）——X 费技能，稀有卡。
/// 获得 X 瓶**普通**药水；升级后不再限制品质（任意稀有度都可能）。消耗。
/// X = 实际消耗的能量数（含 Chemical X 类修正）；瓶数只由 X 决定，升级只放宽药水稀有度。
/// </summary>
public sealed class BatchBrew : StS2Card
{
    public override bool CanBeGeneratedInCombat => false;

    /// <summary>升级标记（0/1，1 = 不限品质）。用 DynamicVar 而不是 IsUpgraded——模组卡该属性会被误判为已升级。</summary>
    private const string _rarityUpKey = "RarityUp";

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_rarityUpKey, 0m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public BatchBrew()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        if (Owner.Creature.CombatState?.RunState is not { } runState) return;

        int count = ResolveEnergyXValue();
        bool anyRarity = DynamicVars[_rarityUpKey].BaseValue >= 1m;

        //候选池 = 角色药水池 + 共享池（见 PotionHelper.GetCombatPotionOptions）。
        //未升级：只出普通药水；升级后：不限品质（普通/罕见/稀有都可能）。
        //逐瓶抽走（池里移除）→ 同一张牌不会开出重复药水，池空则提前收尾。
        var options = PotionHelper.GetCombatPotionOptions(Owner);
        if (!anyRarity) options = options.Where(p => p.Rarity == PotionRarity.Common);
        var pool = options.ToList();

        for (int i = 0; i < count; i++)
        {
            //药水随机走 CombatPotionGeneration —— 与原版药水生成（Alchemize/EntropicBrew/PotionReward）同一条流，
            //不与"从牌堆选牌"的 CombatCardSelection 共用计数器（多人下别的路径漂移会连带我们产出不同）。
            if (!await PotionHelper.GivePotionFromPool(Owner, pool, runState.Rng.CombatPotionGeneration)) break;
        }
    }

    protected override void OnUpgrade()
    {
        //升级：去掉普通限制（任意品质都可能；瓶数由 X 决定，不随升级变化）。
        DynamicVars[_rarityUpKey].UpgradeValueBy(1m);
    }
}
