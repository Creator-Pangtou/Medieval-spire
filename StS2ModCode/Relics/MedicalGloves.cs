using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 医用手套（Medical Gloves）——瘟疫医生的稀有遗物。
/// 每当触发熟练时，获得 3 点格挡。
///
/// "熟练触发"的识别（模组无统一广播点，各熟练卡自行执行效果）：
///  - MasteryHelper.IsMasteryCard(card)：原生熟练卡（CanonicalKeywords 含 Mastery）
///    或被"练习"赋予熟练的卡（PracticeMastery.Practiced 标记）。
///  - 触发次数 = MasteryHelper.GetTicks(Owner.Creature)——有精益求精时按层数加成（1 + 层数），
///    与熟练效果实际执行次数完全一致（一张熟练卡触发两次 → 获得 6 格挡）。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class MedicalGloves : StS2Relic
{
    /// <summary>每次熟练触发获得的格挡量。</summary>
    private const decimal BlockPerMastery = 3m;

    public override RelicRarity Rarity => RelicRarity.Rare;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只处理自己打出的卡。
        if (cardPlay?.Card is not { } card) return;
        if (card.Owner?.Creature != Owner.Creature) return;

        //熟练来源：原生熟练卡，或被"练习"赋予熟练的卡（与内啡肽共用同一判定）。
        if (!MasteryHelper.IsMasteryCard(card)) return;

        //触发次数与熟练效果执行次数一致（精益求精在场时为 2，一次打出获得 6 格挡）。
        int ticks = MasteryHelper.GetTicks(Owner.Creature);

        Flash();
        //Unpowered = 遗物给的格挡：不吃敏捷加成，也不被脆弱削减。
        await CreatureCmd.GainBlock(Owner.Creature, BlockPerMastery * ticks, ValueProp.Unpowered, null);
    }
}
