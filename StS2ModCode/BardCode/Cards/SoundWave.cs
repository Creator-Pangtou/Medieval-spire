using MedievalSpire.CardEffects;
using Fx = MedievalSpire.CardEffects.BardCoda.Entry;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 音波（Sound Wave）——1 费攻击（普通）。
/// 获得 2（3）点格挡 2 次。造成 2（3）点伤害 2 次。
///
/// 韵律**会**给它加成——韵律按 CardModel.GainsBlock 判定（不是按卡牌类型），
/// 而这张牌声明了 GainsBlock，所以两段格挡各自都会额外加上韵律层数。
/// （这就是当初把韵律从"下一张技能牌"改成"下一张可以获得格挡的牌"的原因。）
/// 两段格挡是两次独立的获取，因此若将来有"每次获得格挡"的联动会各触发一次。
/// </summary>
public sealed class SoundWave : BardCard
{
    /// <summary>格挡与伤害各自的段数（固定 2 段，不随升级变化）。</summary>
    private const int Times = 2;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new BlockVar(2m, ValueProp.Move)
    ];

    public SoundWave()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //格挡在前、伤害在后，与设计稿的行文顺序一致。
        for (int i = 0; i < Times; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }

        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).WithHitCount(Times).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .WithCastEffect(Fx.Play, Fx.Hit, target)
            .Execute(choiceContext);
    }

    /// <summary>升级：格挡与伤害各 2 → 3，每段各增加 1 点。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
