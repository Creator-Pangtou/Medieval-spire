using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 制造疾病（Craft Illness）——1 费攻击卡，瘟疫医生普通卡。
/// **对所有敌人造成 6（8）点伤害。熟练：这张牌伤害 +3（4）。**
/// （2026-12-02 作者改版：由单体 8/熟练+4 改为群攻 6(8)/熟练+3(4)。）
/// 机制复刻原版 Rampage：全局“打出次数加成”字段在战斗中持久，本卡每场战斗重新创建。
/// </summary>
public sealed class CraftIllness : StS2Card
{
    private const string _increaseKey = "Increase";

    private decimal _extraDamageFromPlays;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar(_increaseKey, 3m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    /// <summary>打出次数累计的额外伤害，升/降级时用于恢复基准值。</summary>
    private decimal ExtraDamageFromPlays
    {
        get => _extraDamageFromPlays;
        set
        {
            AssertMutable();
            _extraDamageFromPlays = value;
        }
    }

    public CraftIllness()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //本次打出后提升：伤害基准 +熟练值（精益求精则多触发一次），并累计到字段（仅影响本场战斗）。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            DynamicVars.Damage.BaseValue += DynamicVars[_increaseKey].BaseValue;
            ExtraDamageFromPlays += DynamicVars[_increaseKey].BaseValue;
        }
    }

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Damage.BaseValue += ExtraDamageFromPlays;
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 6→8；熟练提升 3→4（2026-12-02 作者口径）。
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars[_increaseKey].UpgradeValueBy(1m);
    }

}