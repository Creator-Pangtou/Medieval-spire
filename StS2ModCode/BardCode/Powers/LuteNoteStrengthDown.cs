using BaseLib;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 琴音+ 的「所有敌人**在本回合**失去 1 点力量」：临时减益，回合结束自动恢复。
///
/// 与 <see cref="LullabyStrengthDown"/>（摇篮曲的降调）是**完全同款**的实现——
/// 本体尖啸（<c>PiercingWail</c>）那套 <see cref="TemporaryStrengthPower"/>：
/// 内部施加负力量、回合末恢复、IgnoreNextInstance（负面力量被复制时防重放）、
/// <c>IsPositive=false</c> 的 debuff 语义。
///
/// ⚠️ 施加时传的是**正数**层数，由本类按 <c>IsPositive=false</c> 扣成负力量（本体同款）。
///
/// 展示层同样不覆写 Title/Description（Title 取自 <see cref="OriginModel"/> = 「琴音」），
/// 只覆写图标路径。
/// </summary>
public class LuteNoteStrengthDown : TemporaryStrengthPower, ICustomModel, ICustomPower
{
    public override AbstractModel OriginModel => ModelDb.Card<LuteNote>();

    /// <summary>负力量（debuff），回合结束恢复。</summary>
    protected override bool IsPositive => false;

    public string? CustomPackedIconPath =>
        "res://StS2Mod/images/powers/lute_note_strength_down.png";

    public string? CustomBigIconPath =>
        "res://StS2Mod/images/powers/big/lute_note_strength_down.png";

    public string? CustomBigBetaIconPath => null;
}
