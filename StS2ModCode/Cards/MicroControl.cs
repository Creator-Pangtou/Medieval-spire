using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 微操（Micro Control）——1 费攻击，罕见卡。消耗（2026-12-02 作者：由「技能 + 格挡」改为「攻击」）。
/// 造成 8（11）点伤害；从弃牌堆中选择 3 张牌放入抽牌堆顶部（后半句不变）。
/// 参考储君“宇宙冷漠”（CosmicIndifference）的弃堆选牌→置顶。
/// </summary>
public sealed class MicroControl : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    public MicroControl()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //从弃牌堆精确选 3 张放入抽牌堆顶部（不足 3 张自动全选）。
        //参考原版清淤（Dredge）/宇宙冷漠（CosmicIndifference）：2 参数预设施加确认语义 + 集合一次性移动。
        CardSelectorPrefs prefs = new(SelectionScreenPrompt, 3);
        CardModel[] selection = (await CardSelectCmd.FromCombatPile(choiceContext, PileType.Discard.GetPile(Owner), Owner, prefs)).ToArray();
        if (selection.Length != 0)
        {
            await CardPileCmd.Add(selection, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 8→11。
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
