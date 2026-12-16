using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 茁壮成长（Thriving Growth）——1 费能力，罕见卡（2026-12-02 作者新增）。
/// **你每回合第一次给予自身减益时，获得 1 层再生。**
/// **升级后额外增加一句「获得 1 层再生」**——即升级版打出时再额外获得 1 层再生
/// （2026-12-02 作者澄清：不是把被动触发数值改成 2）。
/// </summary>
public sealed class ThrivingGrowth : StS2Card
{
    private const string _regenKey = "Regen";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_regenKey, 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public ThrivingGrowth()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "PowerUp", owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<ThrivingGrowthPower>(
            choiceContext, owner.Creature, DynamicVars[_regenKey].BaseValue, owner.Creature, this);

        //升级追加：打出时额外获得 1 层再生（对应卡面多出的那句「获得1层再生。」）。
        if (IsUpgraded)
        {
            await PowerCmd.Apply<RegenPower>(choiceContext, owner.Creature, 1m, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级内容 = 打出时额外获得 1 层再生（在 OnPlay 里按 IsUpgraded 处理），
        //被动触发数值保持 1 层不变。
    }
}
