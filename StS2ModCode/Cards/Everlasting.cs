using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 长此以往（Everlasting）——1 费攻击，稀有卡（2026-12-02 作者：由 2 费下调）。
/// 造成 6 点伤害（2026-12-02 由 12 下调）。熟练：每次打出后，本牌造成的伤害永久 +1（2）。
///
/// 机制复刻原版 GeneticAlgorithm：伤害基准直接写入 DynamicVars.Damage.BaseValue，
/// 随卡牌序列化跨战斗保留；字段仅作 CanonicalVars 重建时的基准（6 + 累计加成）。
/// </summary>
public sealed class Everlasting : StS2Card
{
    private const string _increaseKey = "Increase";

    /// <summary>伤害基准（未累计加成时的数值）。只写这一处，避免改数值时漏掉某个入口。</summary>
    private const int BaseDamage = 6;

    private int _currentDamage;
    private int _increasedDamage;

    /// <summary>当前伤害基准（12 + 累计加成）。写入时同步 DynamicVars 以持久化。</summary>
    /// 属性名即存档键（SavedProperties.FromInternal 取 item.Name）→ 加 mod 前缀防多 mod 串档。
    [SavedProperty]
    private int StS2Mod_CurrentDamage
    {
        get => _currentDamage;
        set
        {
            AssertMutable();
            _currentDamage = value;
            DynamicVars.Damage.BaseValue = value;
        }
    }

    /// <summary>打出累计的永久伤害加成。</summary>
    /// 属性名即存档键（SavedProperties.FromInternal 取 item.Name）→ 加 mod 前缀防多 mod 串档。
    [SavedProperty]
    private int StS2Mod_IncreasedDamage
    {
        get => _increasedDamage;
        set
        {
            AssertMutable();
            _increasedDamage = value;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(StS2Mod_CurrentDamage, ValueProp.Move),
        new DynamicVar(_increaseKey, 1m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public Everlasting()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
        _currentDamage = BaseDamage;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //熟练：每次打出后永久 +1（2）伤害（精益求精则多触发一次）。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            int extra = DynamicVars[_increaseKey].IntValue;
            BuffFromPlay(extra);
            //跨战斗持久化：同步写回牌组版本（run 级模型，随存档序列化）。
            //战斗中卡牌是牌组模型的 clone，只改战斗实例不影响牌组 → 下场战斗重新 clone 时加成丢失。
            (DeckVersion as Everlasting)?.BuffFromPlay(extra);
        }
    }

    private void BuffFromPlay(int extraDamage)
    {
        StS2Mod_IncreasedDamage += extraDamage;
        UpdateDamage();
    }

    private void UpdateDamage() => StS2Mod_CurrentDamage = BaseDamage + StS2Mod_IncreasedDamage;

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        UpdateDamage();
    }

    protected override void OnUpgrade()
    {
        //升级：熟练提升 1→2 点。
        DynamicVars[_increaseKey].UpgradeValueBy(1m);
    }
}
