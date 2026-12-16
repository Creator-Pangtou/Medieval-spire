using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 高阶光环（Advanced Aura）——初阶光环的**古老牙齿（ArchaicTooth）超越版**：
/// 1 费攻击，光环，<see cref="CardRarity.Ancient"/>（不进奖励桶）。
///
/// 回合开始触发时弹出二选一界面：
///   · 对所有敌人造成 8（10）点伤害，并在本回合获得 2（3）点力量；
///   · 获得 6（8）点格挡，并在**1 回合内**获得 2（3）点韧性
///     （撑过敌方回合，下回合开始时扣回）。
///
/// 伤害走 <see cref="PaladinAuraCard.DealAuraDamage"/>（吃力量/易伤/威严/虚弱；
/// 打出那一次吃活力/附魔/荆棘反伤，光环触发屏蔽荆棘），
/// 格挡走 <see cref="PaladinAuraCard.GainAuraBlock"/>；临时力量/韧性分别走
/// <see cref="AdvancedAuraStrengthPower"/>（本体 TemporaryStrengthPower 形制）与
/// <see cref="AdvancedAuraTenacityPower"/>（复用坚定打击的借条形制）。
///
/// 两个选项仍用 Token 卡作 <c>CardSelectCmd.FromChooseACardScreen</c> 的展示载体。
/// 超越时升级/附魔由古老牙齿那侧继承，所以这里只在本体上实现 OnUpgrade。
/// </summary>
public sealed class AdvancedAura : PaladinAuraCard
{
    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    /// <summary>描述里提到力量/韧性 → 手动挂 hover（它们不是这张牌的关键词）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("Strength", 2m),
        new DynamicVar("Tenacity", 2m)
    ];

    public AdvancedAura()
        : base(1, CardType.Attack, CardRarity.Ancient, TargetType.RandomEnemy)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        if (CombatState is not { } combatState) return;

        // 伤害/格挡按「此刻实际会打出多少」实时算（力量 / 荣耀 / 附魔等全局钩子）；
        // 力量/韧性是施加层数，直接抄基础值（2026-11-12 作者要求高阶光环同口径）。
        DynamicVars.Damage.UpdateCardPreview(this, CardPreviewMode.Normal, null, runGlobalHooks: true);
        DynamicVars.Block.UpdateCardPreview(this, CardPreviewMode.Normal, null, runGlobalHooks: true);

        CardModel attackOption = combatState.CreateCard<AdvancedAuraAttack>(Owner);
        attackOption.DynamicVars.Damage.BaseValue = DynamicVars.Damage.PreviewValue;
        attackOption.DynamicVars["Strength"].BaseValue = DynamicVars["Strength"].BaseValue;

        CardModel guardOption = combatState.CreateCard<AdvancedAuraGuard>(Owner);
        guardOption.DynamicVars.Block.BaseValue = DynamicVars.Block.PreviewValue;
        guardOption.DynamicVars["Tenacity"].BaseValue = DynamicVars["Tenacity"].BaseValue;

        List<CardModel> options = [attackOption, guardOption];
        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(
            choiceContext, options, Owner);
        if (chosen is null) return;

        if (chosen is AdvancedAuraAttack)
        {
            IReadOnlyList<Creature> enemies = HittableEnemies;
            if (enemies.Count > 0)
            {
                await DealAuraDamage(choiceContext, enemies, DynamicVars.Damage.BaseValue);
            }

            await PowerCmd.Apply<AdvancedAuraStrengthPower>(
                choiceContext, Owner.Creature, DynamicVars["Strength"].BaseValue, Owner.Creature, this);
        }
        else if (chosen is AdvancedAuraGuard)
        {
            await GainAuraBlock(DynamicVars.Block.BaseValue);
            await PowerCmd.Apply<AdvancedAuraTenacityPower>(
                choiceContext, Owner.Creature, DynamicVars["Tenacity"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["Strength"].UpgradeValueBy(1m);
        DynamicVars["Tenacity"].UpgradeValueBy(1m);
    }
}
