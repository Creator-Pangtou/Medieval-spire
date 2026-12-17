using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 乐谱（Sheet Music）——吟游诗人的**稀有**遗物。
/// 每打出 7 张「乐曲」牌，获得 7 点格挡，并对所有敌人造成 7 点伤害。计数**跨战斗保留**。
///
/// 【怎么数】挂在 <c>AfterCardPlayed</c>，按 <see cref="MelodyHelper.HasLocalKeyword"/> 判这张牌是否拥有
/// 「乐曲」。引擎对**自动打出**（乐曲抽到就自动打）与手动打出**一视同仁**地广播这个钩子
/// （已核对引擎源码：<c>OnPlayWrapper</c> 里 <c>Hook.AfterCardPlayed</c> 不带 <c>isAutoPlay</c> 判断），
/// 所以"抽到即自动打出"的乐曲同样计数——这正是乐曲卡组的常态，也符合"打出"的字面意思。
///
/// 【跨战斗保留】计数用 <c>[SavedProperty]</c> 持久化，两个硬约束照「注射器」（Syringe）的踩坑记录：
///  ① 必须是**属性**（引擎只枚举 `GetProperties()`，打在字段上的标记永远不会被保存）；
///  ② 类型必须在白名单里（**int** ✓；decimal ✗ 会在存档时抛 JsonException → 过图永久黑屏）。
/// 属性名带 mod 前缀（<c>StS2Mod_</c>）防多模组串档。
///
/// 【触发】每满 7 扣 7、余数继续累计（<c>while</c> 循环，一次触发多张也能连发）。
/// 伤害口径与「注射器」一致：<c>ValueProp.Unpowered</c> —— **不吃力量**（同疫病结算/荆棘）；
/// 但施加方式改用**集合重载**（两版签名一致，免 #if BETA），见 Trigger 里的说明。
///
/// 【顶栏徽标】显示当前进度（0~6），满 7 触发后归零重计——照 Syringe 的 ShowCounter 写法，
/// 且每次改动都要调 <c>InvokeDisplayAmountChanged()</c>（引擎不会自己发现数值变了）。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class SheetMusic : BardRelic
{
    /// <summary>触发阈值：每打出这么多张乐曲牌触发一次。</summary>
    private const int MelodyPerTrigger = 7;

    /// <summary>每次触发的伤害量。</summary>
    private const decimal DamageAmount = 7m;
    private const decimal BlockAmount = 7m;

    /// <summary>稀有：进战利品池按 17% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>顶栏显示计数徽标（当前进度）。</summary>
    public override bool ShowCounter => true;

    /// <summary>徽标数值 = 当前已累计的乐曲牌张数（0~6）。</summary>
    public override int DisplayAmount => _melodyPlayed;

    /// <summary>当前进度（每满 7 张扣一次、余数继续累计）。</summary>
    private int _melodyPlayed;

    /// <summary>
    /// 跨战斗保留的计数。必须是**属性**、且类型必须在引擎白名单内（int ✓ / decimal ✗）——
    /// 见类注释里的两个硬约束；属性名带 mod 前缀防串档。
    /// </summary>
    [SavedProperty]
    private int StS2Mod_MelodyPlayed
    {
        get => _melodyPlayed;
        set
        {
            AssertMutable();
            _melodyPlayed = value;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只认自己的牌（遗物 Owner 是 Player，卡牌 Owner 也是 Player）。
        if (cardPlay.Card.Owner != Owner) return;

        //只认「乐曲」牌（本地来源口径，含升级后才获得的那种）。
        if (!MelodyHelper.HasLocalKeyword(cardPlay.Card, BardKeywords.Melody)) return;

        //理论上打牌只在战斗里，但照 Syringe 的防呆先判一次战斗状态。
        if (Owner.Creature?.CombatState is not { } combat) return;

        //触发过程可能撞上"最后一个敌人被打死 → 过图结算"这类零容错区：
        //异常一律吞掉并记日志，绝不能让它把过图流程炸掉（同 Syringe / SachetRelic 的兜底范式）。
        try
        {
            await Trigger(combat);
        }
        catch (System.Exception e)
        {
            Godot.GD.PushError($"[StS2Mod] 乐谱触发异常（已吞掉，避免影响过图/结算）: {e}");
        }
    }

    private async Task Trigger(ICombatState combat)
    {
        _melodyPlayed++;

        while (_melodyPlayed >= MelodyPerTrigger)
        {
            _melodyPlayed -= MelodyPerTrigger;
            Flash();

            // 先结算遗物格挡，避免群伤击杀最后一名敌人后战斗已结束。
            await CreatureCmd.GainBlock(Owner.Creature, BlockAmount, ValueProp.Unpowered, null);

            //⚠️ 这里用**集合重载**（5 参：targets, amount, props, dealer），不是「注射器」那种逐个敌人的调用。
            //原因：0.107 的 (ctx, 单体, 数额, props, 施加者 Creature, null) 在 0.111 里把第 5 参换成了
            //`CardModel?`（施加者挪去 7 参版本）——逐体调用会在 beta 树 CS1503，需要 #if BETA 分叉。
            //而这个集合重载在**两个快照里签名完全一致**（已反编译核对），所以一份代码两树通用。
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(),
                combat.Creatures.Where(c => c.Side == CombatSide.Enemy && c.IsAlive).ToList(),
                DamageAmount, ValueProp.Unpowered, Owner.Creature);
        }

        InvokeDisplayAmountChanged();
    }
}
