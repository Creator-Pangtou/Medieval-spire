# 繁體中文（台灣）本地化術語表 — Medieval Spire (glossary.zht.md)

> 來源：以既有 `zhs` 為底本，用 OpenCC `s2twp` 轉換，再依遊戲本體 `localization/zht` 的官方用語修正。
> 英文 `eng` 仍是最終結構基準；`zht` 的鍵集、鍵序、佔位符與標籤必須與 `eng` 完全一致。
> 本表記錄的是「從 zhs 到 zht」需要特別注意的用語差異。

## 1. 檔案與流程

- 來源表：`StS2Mod/localization/zhs/`
- 產出：`StS2Mod/localization/zht/`
- 指令：
  ```bash
  python tools/localization/make_zht.py
  python tools/localization/patch_zht.py
  python tools/localization/validate_loc.py --lang zht
  ```

## 2. 官方 zh-TW 用語（與 zhs 不同者）

| English | zhs（簡中） | zht（繁中官方） |
|---|---|---|
| Doom | 灾厄 | 惡兆 |
| Plating | 覆甲 | 鍍甲 |
| Tainted | 污染 | 污穢 |
| Smoggy | 烟雾弥漫 | 煙霧瀰漫 |
| Hardened Shell | 硬化外壳 | 硬殼 |
| Constrict | 紧缠 | 緊勒 |
| Intangible | 无实体 | 無形 |
| Disintegration | 瓦解 | 崩解 |
| Shriek | 尖叫 | 尖嘯 |
| Finesse | 技巧 | 妙計 |
| Artifact | 人工制品 | 人工製品 |
| Thorns | 荆棘 | 荊棘 |
| Exhaust | 消耗 | 消耗 |
| Ethereal | 虚无 | 虛無 |
| Innate | 固有 | 固有 |
| Retain | 保留 | 保留 |
| Unplayable | 无法打出 | 無法打出 |
| Eternal | 永恒 | 永恆 |
| Sly | 奇巧 | 奇巧 |
| Block | 格挡 | 格擋 |
| Draw Pile | 抽牌堆 | 抽牌堆 |
| Discard Pile | 弃牌堆 | 棄牌堆 |
| Deck | 牌组 | 牌組 |
| Hand | 手牌 | 手牌 |

其餘狀態沿用官方：力量、敏捷、虛弱、易傷、脆弱、中毒、再生、活力、儀式、緩衝、荊棘、縮小、崩解、難以殺死（Hard to Kill → 難以殺死）。

## 3. 自訂機制

| English | zht |
|---|---|
| Plague | 疫病 |
| Mastery | 熟練 |
| Cadence | 韻律 |
| Upbeat | 升調 |
| Downbeat | 降調 |
| Finale | 落幕 |
| Melody | 樂曲 |
| Echo | 回聲 |
| Premeditation | 預謀 |
| Weakpoint | 弱點 |
| Loot | 贓物 |
| Tool | 工具 |
| Stealth | 隱匿 |
| Glory | 榮耀 |
| Tenacity | 韌性 |
| Aura | 光環 |
| Vow | 誓言 |
| Spell | 法術 |
| Depletion | 枯竭 |
| Wisdom | 智慧 |
| Hoard | 守藏 |
| Overdraft | 透支 |
| Finesse | 妙計 |
| Other Color | 其他顏色 |
| Non-Black | 非黑色 |
| Any | 任意 |
| Sachet | 香囊 |
| Herb | 藥材 |
| Blend Incense | 調香 |
| Free Blend | 免費調香 |
| Faith | 信仰 |
| Self-Transcendence | 自我超越 |
| Holy Light | 聖光 |

## 4. 角色

| English | zht |
|---|---|
| The Plague Doctor / Plague Doctor | 瘟疫醫生 |
| The Bard / Bard | 吟遊詩人 |
| The Thief / Thief | 盜賊 |
| The Paladin / Paladin | 聖騎士 |
| The Scholar / Scholar | 學者 |

代詞：he 他 / him 他 / his 他的 / his（所有代名詞）他的；she 她 / her 她 / her 她的 / hers 她的。

## 5. 硬性規則

與 `HANDOFF.md` 相同：不改鍵名；保留 `{...}`、`!D!`、`!B!`、`[gold]` 等標籤、`#`、`*...*`、`\n` 數量與 `[img]res://...[/img]` 路徑。`zht` 由程式轉換，一般不會改動 ASCII，但仍需用 `validate_loc.py --lang zht` 確認 0 problem。

## 6. 注意

- `zht` 的 `characters.json` 已把 `__Melody Cards` 統一為「樂曲卡牌」，與 `Melody` 關鍵字「樂曲」一致。
- `zht` 不使用簡體字；OpenCC `s2twp` 的異體字（群/羣、秘/祕、才/纔等）以台灣習慣為準，不再改動。
