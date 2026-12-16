using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 初阶光环（内部类名/entry/卡图仍为 Retribution/RETRIBUTION/retribution.png）——
/// 圣骑士的初始光环：1 费攻击，光环。
///
/// 回合开始触发时弹出二选一界面：
///   · 对随机敌人造成 5（6）点伤害；
///   · 获得 4（5）点格挡。
/// 升级各 +1（作者 2026-11-07 指定，覆盖设计稿的 +2）。
///
/// 选中的效果按光环规则实时结算：伤害走 <see cref="PaladinAuraCard.DealAuraDamage"/>
/// （吃力量/易伤/威严/虚弱；打出那一次吃活力/附魔/荆棘反伤，光环触发屏蔽荆棘），
/// 格挡走 <see cref="PaladinAuraCard.GainAuraBlock"/>
/// （吃敏捷/荣耀，但不按出牌记账）。
///
/// 两个选项用 Token 卡（<see cref="NoviceAuraAttack"/> / <see cref="NoviceAuraGuard"/>）
/// 只作为 <c>CardSelectCmd.FromChooseACardScreen</c> 的展示载体，不会真的被打出。
///
/// 先古遗物「古老牙齿」（ArchaicTooth）的起始卡超越：实现
/// <see cref="ITranscendenceCard"/>，由 BaseLib 自动接入映射表，
/// 把这件初始卡变成 <see cref="AdvancedAura"/>（高阶光环）。
/// </summary>
public sealed class Retribution : PaladinAuraCard, ITranscendenceCard
{
    /// <summary>古老牙齿的超越目标（canonical；升级/附魔由遗物那侧继承）。</summary>
    public CardModel GetTranscendenceTransformedCard() => ModelDb.Card<AdvancedAura>();

    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new BlockVar(4m, ValueProp.Move)
    ];

    public Retribution()
        // 效果本来就是"随机敌人"，所以不选目标（回合开始触发也是随机）。
        : base(1, CardType.Attack, CardRarity.Basic, TargetType.RandomEnemy)
    {
    }

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        if (CombatState is not { } combatState) return;

        // 选项卡的数值按「此刻实际会打出多少」显示：先跑一遍与卡面预览相同的全局钩子
        // （力量 / 荣耀 / 附魔等），再把算出的实时值写给副本——否则只显示基础值
        // （2026-11-12 作者要求初阶光环的 token 实时计算）。
        DynamicVars.Damage.UpdateCardPreview(this, CardPreviewMode.Normal, null, runGlobalHooks: true);
        DynamicVars.Block.UpdateCardPreview(this, CardPreviewMode.Normal, null, runGlobalHooks: true);

        CardModel attackOption = combatState.CreateCard<NoviceAuraAttack>(Owner);
        attackOption.DynamicVars.Damage.BaseValue = DynamicVars.Damage.PreviewValue;

        CardModel guardOption = combatState.CreateCard<NoviceAuraGuard>(Owner);
        guardOption.DynamicVars.Block.BaseValue = DynamicVars.Block.PreviewValue;

        List<CardModel> options = [attackOption, guardOption];
        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(
            choiceContext, options, Owner);
        if (chosen is null) return;

        if (chosen is NoviceAuraAttack)
        {
            IReadOnlyList<Creature> enemies = HittableEnemies;
            if (enemies.Count == 0) return;

            Creature? target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
            if (target == null) return;

            await DealAuraDamage(choiceContext, [target], DynamicVars.Damage.BaseValue);
        }
        else if (chosen is NoviceAuraGuard)
        {
            await GainAuraBlock(DynamicVars.Block.BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
