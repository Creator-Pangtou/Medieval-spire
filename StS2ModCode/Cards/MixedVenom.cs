using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 混合毒药（Mixed Venom）——1 费技能，罕见卡。
/// 给予目标随机 2 种减益 2（3）层。熟练：每次打出后减益种类 +1（本场战斗累计）。
/// 减益池 14 种（定义在 <see cref="RandomPowerPools"/>，与「剔除」共用）：
/// 易伤/虚弱/脆弱/中毒/灾厄/疫病/缠绕(Constrict)/解体(Disintegration)/死亡倒计时(Demise)/
/// 神经冲击(Neurosurge)/玷污(Tainted)/勒杀(Strangle)/湮灭(Oblivion)/弱点(Weakpoint)。
/// 抽取逻辑：**无放回优先不重复**——洗牌池子后依次取；仅当本次种类数超过池子大小
/// （熟练叠满 14 种以上）时，超出部分才允许重复（随机补抽）。
/// 注：曾含失衡(Imbalanced)/迟缓(Slow)/击倒(Knockdown)——用户要求移出；
/// 更早的 12 种池曾含诅咒(Hex)/纠缠(Tangled)——它们是玩家专属减益（内部访问
/// Owner.Player.PlayerCombatState），施加给敌人（Player 为 null）会 NRE 卡死，已移除。
/// </summary>
public sealed class MixedVenom : StS2Card
{
    private const string _amountKey = "Amount";
    private const string _typesKey = "Types";

    private decimal _extraTypesFromPlays;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_amountKey, 2m),
        new DynamicVar(_typesKey, 2m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public MixedVenom()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner.Creature.CombatState?.RunState is not { } runState) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        int types = DynamicVars[_typesKey].IntValue;
        int poolSize = RandomPowerPools.DebuffPoolSize;

        //无放回抽取：洗牌池子索引，依次取；仅当种类数超过池子大小时，超出部分随机补抽（允许重复）。
        int[] order = Enumerable.Range(0, poolSize).ToArray();
        for (int i = poolSize - 1; i > 0; i--)
        {
            int j = runState.Rng.CombatCardSelection.NextInt(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        for (int i = 0; i < types; i++)
        {
            int pick = i < poolSize ? order[i] : runState.Rng.CombatCardSelection.NextInt(poolSize);
            await RandomPowerPools.ApplyDebuff(choiceContext, target, pick,
                DynamicVars[_amountKey].BaseValue, Owner.Creature, this);
        }

        //熟练：每次打出后种类 +1（精益求精则多触发一次），本场战斗累计。
        for (int i = 0; i < MasteryHelper.GetTicks(Owner.Creature); i++)
        {
            DynamicVars[_typesKey].BaseValue += 1m;
            _extraTypesFromPlays += 1m;
        }
    }

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars[_typesKey].BaseValue -= _extraTypesFromPlays;
        _extraTypesFromPlays = 0;
    }

    protected override void OnUpgrade()
    {
        //升级：每种层数 2→3。
        DynamicVars[_amountKey].UpgradeValueBy(1m);
    }
}
