using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 启动解锁：进度（Progress）加载完成后，把本模组所有卡牌（瘟疫医生 / 吟游诗人 / 盗贼 全部卡池）
/// 标记为「已发现」（DiscoveredCards），使百科/图鉴中无需逐张解锁即可点击查看卡牌描述。
/// 挂在 SaveManager.InitProgressData 之后：每次启动/切存档时幂等注入。
/// 注：这里遍历的是本程序集内所有 CardModel 子类型，天然覆盖角色池 token（如伤药）
/// 及未来新增的卡，不依赖具体卡池类型。
/// </summary>
[HarmonyPatch(typeof(SaveManager), nameof(SaveManager.InitProgressData))]
internal static class UnlockModCardsPatch
{
    [HarmonyPostfix]
    private static void MarkAllModCardsAsSeen()
    {
        try
        {
            ProgressState? progress = SaveManager.Instance?.Progress;
            if (progress == null) return;

            int marked = 0;
            foreach (Type type in typeof(MainFile).Assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface) continue;
                if (!typeof(CardModel).IsAssignableFrom(type)) continue;
                //被角色开关过滤掉的卡不在 ModelDb 里；继续查会抛 ModelNotFoundException。
                if (!ModelDb.Contains(type)) continue;
                // Token 稀有度为隐藏衍生牌（伤药等），不进图鉴，跳过解锁。
                // 例外：圣骑士/学者的 Token（初阶/高阶光环的选项载体、动摇的两张、喋血寻仇、
                // 学者的书签等）**要**进图鉴的「衍生牌」栏——两棵树当年都特意删掉了这条闸，
                // 合并时按命名空间放行。
                bool tokenWanted = type.Namespace?.StartsWith("StS2Mod.PaladinCode", StringComparison.Ordinal) == true
                                   || type.Namespace?.StartsWith("StS2Mod.ScholarCode", StringComparison.Ordinal) == true;
                if (ModelDb.GetById<CardModel>(ModelDb.GetId(type)).Rarity == CardRarity.Token && !tokenWanted)
                {
                    continue;
                }

                try
                {
                    if (progress.MarkCardAsSeen(ModelDb.GetId(type)))
                    {
                        marked++;
                    }
                }
                catch (Exception e)
                {
                    MainFile.Logger.Warn($"MarkCardAsSeen failed for {type.Name}: {e.Message}");
                }
            }

            if (marked > 0)
            {
                MainFile.Logger.Info($"已解锁 {marked} 张模组卡牌（百科可直接查看描述）");
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Error($"UnlockModCardsPatch failed: {e}");
        }
    }
}