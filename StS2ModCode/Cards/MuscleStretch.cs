using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 肌肉拉伸（Muscle Stretch）——1 费技能，罕见卡（2026-12-02 作者新增）。
/// 获得 5（8）点格挡。抽 1 张牌。熟练：这张牌抽牌数 +1（每次熟练触发后本场累计）。
/// 写法照「连续戳击」的成长字段：BaseValue 成长 + AfterDowngraded 恢复基准。
/// </summary>
public sealed class MuscleStretch : StS2Card
{
    private const string _drawKey = "Draw";

    private decimal _extraDrawFromPlays;

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new DynamicVar(_drawKey, 1m)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Mastery];

    public MuscleStretch()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars[_drawKey].IntValue, owner);

        //熟练：每次打出后本牌抽牌数 +1（精益求精则多触发一次，仅本场战斗）。
        for (int i = 0; i < MasteryHelper.GetTicks(owner.Creature); i++)
        {
            DynamicVars[_drawKey].BaseValue += 1m;
            _extraDrawFromPlays += 1m;
        }
    }

    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars[_drawKey].BaseValue -= _extraDrawFromPlays;
        _extraDrawFromPlays = 0m;
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 5→8。
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}
