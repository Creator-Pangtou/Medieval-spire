using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 巫毒傀儡（Voodoo Doll）——2 费技能（消耗），稀有卡。
/// 制造一个 150 生命值的傀儡（原版 BigDummy 假人模型），
/// 对傀儡造成的伤害会同等作用于所有敌人。傀儡不会攻击，死亡即消失。
/// **升级改为添加保留**（2026-12-02 作者：不再增加生命值）。
/// </summary>
public sealed class VoodooDoll : StS2Card
{
    private const string _dollHpKey = "DollHp";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_dollHpKey, 150m)
    ];

    public VoodooDoll()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        if (CombatState is not { } combatState) return;

        decimal hp = DynamicVars[_dollHpKey].BaseValue;

        //场上已有巫毒傀儡时：不添加新假人（防止两个假人互相反射伤害无限传递），
        //改为提升旧傀儡的最大生命（并等量回复当前生命）。
        Creature? existing = combatState.Creatures.FirstOrDefault(c =>
            c.Side == CombatSide.Enemy && c.IsAlive && c.Monster is BattleFriendV1);
        if (existing != null)
        {
            //GainMaxHp 提升最大生命并等量回复当前生命（原版 API）。
            await CreatureCmd.GainMaxHp(existing, hp);
            MedievalSpire.CardEffects.CombatFlourish.Bind(existing, true);
            return;
        }

        //用原版久战假人事件的假人模型（BattleFriendV1，v1 皮肤）在敌方侧召唤。
        //必须走 CreatureCmd.Add 完整召唤流程：SetUpForCombat（招式状态机，否则敌人回合
        //UNSET_MOVE 崩溃卡死）+ NCombatRoom 视觉节点 + PrepareForNextTurn。
        //直接 combatState.CreateCreature/AddCreature 会跳过这些步骤。
        Creature doll = await CreatureCmd.Add(ModelDb.Monster<BattleFriendV1>().ToMutable(), combatState, CombatSide.Enemy, null);

        //BattleFriendV1 的 AfterAddedToRoom 自带事件专用的 3 回合逃跑时限 power，
        //巫毒傀儡需要常驻假人——立即移除该时限。
        if (doll.GetPower<BattlewornDummyTimeLimitPower>() is { } timeLimit)
        {
            await PowerCmd.Remove(timeLimit);
        }

        //强制傀儡生命为卡面数值（75/100），覆盖 CreateCreature 对敌方生物做的随机/多人缩放 HP。
        await CreatureCmd.SetMaxAndCurrentHp(doll, hp);

        //爪牙标记：傀儡是 secondary enemy —— 不阻挡战斗结束（IsEnding 只看存活 primary），
        //且最后一个 primary 敌人死亡时原版会连带击杀所有存活 secondary（CreatureCmd.cs:537）。
        //注：击杀傀儡不再算"处决"（Fatal 失效，设计接受）。
        if (!doll.HasPower<MinionPower>())
        {
            await PowerCmd.Apply<MinionPower>(choiceContext, doll, 1m, null, null);
        }

        //挂上反射标记：傀儡受伤/被施加减益 → 所有其他敌人同伤/同减益。
        await PowerCmd.Apply<VoodooDollPower>(choiceContext, doll, 1m, Owner.Creature, this);
        MedievalSpire.CardEffects.CombatFlourish.Bind(doll, false);
    }

    protected override void OnUpgrade()
    {
        //升级：添加保留（2026-12-02 作者：不再增加生命值）。
        AddKeyword(CardKeyword.Retain);
    }
}
