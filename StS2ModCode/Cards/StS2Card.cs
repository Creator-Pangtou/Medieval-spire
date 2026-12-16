using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 你的模组的卡牌基类：统一处理卡牌图像路径和角色池归属。
/// [Pool] 标记在此（继承链可被分析器识别），所有卡自动归入瘟疫医生卡池。
/// 新建卡牌时继承这个类（而不是直接继承 CustomCardModel）。
/// </summary>
[Pool(typeof(PlagueDoctorCardPool))]
public abstract class StS2Card(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true) :
    CustomCardModel(cost, type, rarity, target, showInCardLibrary)
{
    /// <summary>
    /// 「任意目标」（BaseLib <c>CustomTargetType.Anyone</c>）卡在目标为空时的兜底。
    ///
    /// 引擎自己的出牌路径只认 `AnyEnemy / AnyAlly` 两种单选目标（<c>NCardPlay.TryPlayCard</c>），
    /// 自定义目标类型会落到"无目标"分支以 <c>target = null</c> 结算；BaseLib 虽然补了一条
    /// `TryPlayCardPatch`（无目标时取消），但**部分输入路径绕过了它**——2026-12-06 安卓玩家的
    /// 实例日志里就有 <c>playing card STS2MOD-VIRULENT (no target)</c>：
    /// 牌正常打出、费用照扣，OnPlay 里"没目标就 return"，玩家看到的就是「猛毒无任何效果」。
    ///
    /// 这里统一兜底为**第一个存活的敌人**（<c>HittableEnemies</c> 顺序各端一致，多人安全），
    /// 并打一条 Warn 留痕；确实没有敌人时返回 null（调用方原本就什么都不做）。
    /// 目标本来就存在时原样返回，行为不变。
    /// </summary>
    protected Creature? ResolveAnyoneTarget(Creature? chosen, string cardName)
    {
        if (chosen != null) return chosen;

        if (Owner?.Creature?.CombatState is not { } combatState) return null;

        Creature? fallback = null;
        foreach (Creature creature in combatState.HittableEnemies)
        {
            if (!creature.IsAlive) continue;
            fallback = creature;
            break;
        }

        if (fallback != null)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] {cardName} 以无目标方式打出（目标丢失），自动选择 {fallback.Name}");
        }

        return fallback;
    }

    // 卡图规格：卡面图与大图均为 25:19 横图（1000x760；500x380 也可，会被缩放）。
    // 注意：游戏实际显示的是 big/ 大图路径（CustomPortraitPath），显示窗口为横构图，
    // 竖图会两侧透明留空——所以大图也必须用横图，不能用 606x852 竖图。
    // 这里路径约定：StS2Mod/images/card_portraits/{卡牌名}.png
    // 文件名取自卡牌的 Id（注册键），会自动转小写。
    public override string CustomPortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();

    public override string PortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override string BetaPortraitPath =>
        $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();
}