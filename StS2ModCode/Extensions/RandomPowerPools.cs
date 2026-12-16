using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.StS2ModCode.Extensions;

/// <summary>
/// 随机增益/减益池——按池索引（int）施加对应 power。
///
/// **索引 → power 的映射是行为契约**：调用方（奇异药水 StrangePotion.cs / 混合毒药 MixedVenom.cs
/// 等）**都改走本类**，别在调用方再维护第二份 switch —— 否则同一 RNG 索引会静默落到另一种 power 上，
/// 多人/存档回放行为漂移。
/// （2026-12-02：听诊器遗物删除、剔除重做后不再随机抽池；本类保留给现存调用方。）
///
/// 抽取由调用方完成：runState.Rng.CombatCardSelection.NextInt(池大小)
/// （共享流，保证多人 lockstep 确定性）。
///
/// 14 种减益对玩家与敌人**都**安全——已排除会解引用 Owner.Player 的玩家专属减益
/// （恶咒/缠绕/潮闷/鸣响/混乱/烟雾，见 <see cref="StS2Mod.StS2ModCode.Utils.DebuffReflection"/>）。
/// 2026-10-30 新增：增益池加入盗贼的「技巧」(Finesse)、减益池加入盗贼的「弱点」(Weakpoint)
/// —— 两者都只读 target/Owner 与 props，对任何玩家/敌人施加都安全。
/// </summary>
public static class RandomPowerPools
{
    /// <summary>增益池大小（11 种：力量/敏捷/再生/人工制品/荆棘/韧性/专注/润滑/活力/仪式/技巧）。</summary>
    public const int BuffPoolSize = 11;

    /// <summary>减益池大小（14 种：易伤/虚弱/脆弱/中毒/灾厄/疫病/缠绕/解体/死亡倒计时/神经冲击/玷污/勒杀/湮灭/弱点）。</summary>
    public const int DebuffPoolSize = 14;

    /// <summary>
    /// 按池索引施加增益。index 须 ∈ [0, BuffPoolSize)。
    /// applier 传施加者（自施加即施法者本人）——勿传 null，勒杀/湮灭等会解引用 Applier。
    /// </summary>
    public static async Task ApplyBuff(PlayerChoiceContext choiceContext, Creature target, int index,
        decimal amount, Creature applier, CardModel? cardSource)
    {
        switch (index)
        {
            case 0:
                await PowerCmd.Apply<StrengthPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 1:
                await PowerCmd.Apply<DexterityPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 2:
                await PowerCmd.Apply<RegenPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 3:
                await PowerCmd.Apply<ArtifactPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 4:
                await PowerCmd.Apply<ThornsPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 5:
                await PowerCmd.Apply<PlatingPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 6:
                await PowerCmd.Apply<FocusPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 7:
                await PowerCmd.Apply<LubricatePower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 8:
                await PowerCmd.Apply<VigorPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 9:
                await PowerCmd.Apply<RitualPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 10:
                await PowerCmd.Apply<FinessePower>(choiceContext, target, amount, applier, cardSource);
                break;
            default:
                await PowerCmd.Apply<RitualPower>(choiceContext, target, amount, applier, cardSource);
                break;
        }
    }

    /// <summary>按池索引施加减益。index 须 ∈ [0, DebuffPoolSize)。</summary>
    public static async Task ApplyDebuff(PlayerChoiceContext choiceContext, Creature target, int index,
        decimal amount, Creature applier, CardModel? cardSource)
    {
        switch (index)
        {
            case 0:
                await PowerCmd.Apply<VulnerablePower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 1:
                await PowerCmd.Apply<WeakPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 2:
                await PowerCmd.Apply<FrailPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 3:
                await PowerCmd.Apply<PoisonPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 4:
                await PowerCmd.Apply<DoomPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 5:
                await PowerCmd.Apply<PlaguePower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 6:
                await PowerCmd.Apply<ConstrictPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 7:
                await PowerCmd.Apply<DisintegrationPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 8:
                await PowerCmd.Apply<DemisePower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 9:
                await PowerCmd.Apply<NeurosurgePower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 10:
                await PowerCmd.Apply<TaintedPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 11:
                await PowerCmd.Apply<StranglePower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 12:
                await PowerCmd.Apply<OblivionPower>(choiceContext, target, amount, applier, cardSource);
                break;
            case 13:
                await PowerCmd.Apply<WeakpointPower>(choiceContext, target, amount, applier, cardSource);
                break;
            default:
                await PowerCmd.Apply<OblivionPower>(choiceContext, target, amount, applier, cardSource);
                break;
        }
    }
}
