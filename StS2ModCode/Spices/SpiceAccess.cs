using MegaCrit.Sts2.Core.Entities.Players;
using StS2Mod.StS2ModCode.Character;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香料系统（掉香 / 休息处调香 / 顶栏"香料收藏"入口）的准入门：只服务瘟疫医生本人。
/// 第一道闸门是遗物本身——神秘/奇异香囊是 Starter 稀有度且只挂 PlagueDoctorRelicPool，
/// 别的角色既不会在奖励桶里拿到、也不会被发给；这里是第二道显式判定，覆盖异常路径
/// （控制台给遗物、别的模组塞遗物、旧存档把遗物迁到了别的角色头上）。
/// MP：判定只读 Owner.Character（各端 run state 一致、无本地状态），不影响确定性；
/// 只有顶栏那处用 LocalContext.GetMe（纯本地 UI，各人按自己的角色显示）。
/// </summary>
public static class SpiceAccess
{
    /// <summary>本玩家是不是香料系统的服务对象（瘟疫医生）。</summary>
    public static bool IsPlagueDoctor(Player? player) => player?.Character is PlagueDoctor;
}
