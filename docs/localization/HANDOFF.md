# 日语本地化交接（Japanese Localization Handoff）

> 新对话开头请先读本文件，再读 `docs/localization/glossary.jpn.md`（若尚未创建，先用下面的术语表）。
> 任务：为 Medieval Spire（`StS2Mod-beta` 唯一发布树）新增**日语 `jpn`** 本地化。只做翻译落地，**不做语言校对/审核**。

## 1. 范围

- 源语言：英文 `StS2Mod/localization/eng/`（**不要基于 zhs**）。
- 目标目录：`StS2Mod/localization/jpn/`（15 张表，键集必须与 eng 完全一致）。
- csproj 的 `SyncBetaLocAlias` 会把 `StS2Mod/localization/**/*.json` 自动复制到 `StS2ModBeta/localization/`，无需手改副本。
- 规模（2026-12-05 统计）：

| 表 | 键数 |
|---|---:|
| cards.json | 949 |
| powers.json | 435 |
| relics.json | 141 |
| spices.json | 96 |
| characters.json | 76 |
| card_keywords.json | 43 |
| potions.json | 41 |
| ancients.json | 22 |
| rest_site_ui.json | 16 |
| events.json | 14 |
| settings_ui.json | 9 |
| card_modifiers.json | 7 |
| vow_ui.json | 6 |
| aura_ui.json | 5 |
| main_menu_ui.json | 1 |
| **合计** | **1,860** |

## 2. 硬性规则（机械校验）

- **键名一个都不能改**；只翻译 JSON 的 value。
- 保留并原样复制：
  - `{...}` 占位符（含 `{IfUpgraded:show:...|...}`、`{Cards:plural:card|cards}`、`{Damage:diff()}`、`{energyIcons()}` 等）
  - `!D!`、`!B!`
  - `[gold]`、`[blue]`、`[red]`、`[purple]`、`[green]`、`[img]...[/img]` 等标签
  - `*关键词*` 星号标记
  - 值开头的 `#`（SimpleLoc 前缀）
  - `\n` 换行；卡牌文本按「一句一行」排版
  - 资源路径（`res://...`）与 URL
- 不改 `characters.json` 的 `.pronoun*` 键名；值用日语（下记）。
- 专有名词（Medieval Spire、BaseLib、角色/怪物/遗物原名）按官方日语或术语表处理。

## 3. 日语术语（初版，后续补全到 glossary）

官方 StS2 日语（已从本体 `localization/jpn` 核对）：

- Block ブロック / Energy エナジー / Damage ダメージ / Gold ゴールド / HP HP / Max HP 最大HP
- Strength 筋力 / Dexterity 敏捷 / Weak 脱力 / Vulnerable 弱体 / Frail 脆弱
- Poison 毒 / Doom 破滅 / Regen 再生 / Plating プレート / Artifact アーティファクト
- Thorns トゲ / Vigor 活力 / Ritual 儀式 / Buffer バッファー / Intangible 霊体
- Smoggy スモッグ / Shriek 悲鳴 / Flutter 羽ばたき / Tainted 汚染 / Hardened Shell 硬い殻
- Exhaust 廃棄 / Ethereal エセリアル / Innate 天賦 / Retain 保留（需再核对本体 jpn 关键词）
- Draw ドロー / Hand 手札 / Draw Pile 山札 / Discard Pile 捨て札 / Exhaust Pile 廃棄置き場
- Upgrade アップグレード / Transform 変化 / Enchant エンチャント / Potion ポーション / Relic レリック

自定义机制（暂定）：

- Plague 疫病 / Mastery 熟練 / Cadence リズム / Upbeat アップビート / Downbeat ダウンビート / Finale フィナーレ / Melody メロディ / Echo エコー
- Premeditation 予謀 / Weakpoint 弱点 / Loot 戦利品 / Tool 道具
- Glory 栄光 / Tenacity 靭性 / Aura オーラ / Vow 誓約
- Spell 呪文 / Depletion 枯渇 / Wisdom 知恵 / Hoard 秘蔵 / Overdraft オーバードロー
- Sachet 香袋 / Herb 薬草 / Blend Incense お香を調合 / Free Blend 無料調合
- 角色：Plague Doctor ペスト医師 / Bard 吟遊詩人 / Thief 盗賊 / Paladin 聖騎士 / Scholar 学者
- 代词：he 彼 / him 彼 / his 彼の / his（所有代名詞）彼のもの；she 彼女 / her 彼女 / her 彼女の / hers 彼女のもの

## 4. 推荐执行流程

1. 用 `tools/localization/make_chunks.py`（待创建）把大表按 key 顺序切块：
   - cards 4–5 块（每块约 190–240 键）
   - powers 2–3 块
   - relics + spices 1–2 块
   - 其余小表合并 1–2 块
2. 每个块交给一个**独立子代理/新对话**翻译；子代理只读源块、写目标块，不碰其他文件。提示词模板见 `docs/localization/agent_prompt.md`（待创建）。
3. 合并：`tools/localization/merge_chunks.py`（待创建）按 eng 键顺序合并成 `StS2Mod/localization/jpn/<table>.json`。
4. 校验：`tools/localization/validate_loc.py --lang jpn`（待创建）：
   - JSON 合法、UTF-8
   - 键集与 eng 完全一致、无空值
   - 每个值的占位符/标签/`!D!`/`!B!`/`#`/`*` 多重集合与 eng 一致
   - 输出问题清单（不做语言审校）
5. 构建到临时目录，不覆盖装机/发布：
   `dotnet build StS2Mod.csproj -c Debug -p:ModsPath=E:/tmp/loc-jpn-check/`
   用 Godot `ProjectSettings.load_resource_pack` 检查 `res://StS2Mod/localization/jpn/*.json` 全部能加载，且 `StS2ModBeta/localization/jpn/*.json` 已由 csproj 同步存在。
6. **不要部署、不要发工坊、不要改版本/workshop.json/tags**，除非用户明确说「部署」「发布」。

## 5. 工作流文件

已创建：

- `docs/localization/README.md`：通用流程（任意语言）
- `docs/localization/glossary.jpn.md`：完整术语表（含本体 jpn 对照）
- `docs/localization/agent_prompt.md`：子代理提示词模板
- `tools/localization/make_chunks.py`：按唯一英文字符串切块（标题/正文分开）
- `tools/localization/merge_chunks.py`：合并、代词与同名键覆盖、同步 `names.jpn.json`
- `tools/localization/validate_loc.py`：键集/占位符/标签/星号/换行/SimpleLoc 校验
- `tools/localization/check_chunk.py`：单块自检
- `tools/localization/check_names.py`：专有名词引用一致性（advisory）
- `tools/localization/build_names.py`：仅从标题块生成名称表
- `tools/localization/normalize_terms.py`：术语归一（非黒/リーサル等）
- `tools/localization/check_loc_pck.gd`：构建后 pck 加载检查

## 6. 当前状态（2026-12-05）

- **日语已落地**：`StS2Mod/localization/jpn/` 15 张表、1,861 键（第 1 节表格逐项相加为 1,861，原「合计 1,860」为笔误）；构建时 `SyncBetaLocAlias` 已同步到 `StS2ModBeta/localization/jpn/`。
- 机械校验：`validate_loc.py --lang jpn` → 15 表全部 0 problem；键集/键序与 eng 完全一致；UTF-8 / LF / 无 BOM。
- 专有名词引用：`check_names.py` 仅 7 条误报（`{Aura}` 变量、动词 fill/defend、Plague Doctor 内的 Plague），无实际不一致。
- 临时目录构建检查通过：`E:/tmp/loc-jpn-check/StS2Mod/StS2Mod.pck` 内 `res://StS2Mod/localization/jpn/*` 与 `res://StS2ModBeta/localization/jpn/*` 15 表全部加载成功，抽样值正确。
- `export_presets.cfg` 的 `exclude_filter` 已加 `build/*`，避免把切块/译文中间文件打进 pck。
- 已确认游戏本体支持 `jpn`，BaseLib 的加载路径为 `res://{manifest.id}/localization/{language}/`。
- 本体 `SlayTheSpire2.pck` 的 `localization/jpn` 可用 Godot headless + `ProjectSettings.load_resource_pack` 读取，用来核对官方术语。
- **未部署、未发布**；当前发布版本仍为 v5.2.1。

### 6.1 追加语种（2026-12-05）

- `zht`：由 `zhs` 经 OpenCC `s2twp` 转换 + 官方 zh-TW 术语修正（`tools/localization/make_zht.py`、`patch_zht.py`）。
- `kor`、`esp`、`ptb`、`fra`：以 `eng` 为源，共享切块 `build/loc-i18n/chunks`，术语表 `glossary.kor.md` / `glossary.esp.md` / `glossary.ptb.md` / `glossary.fra.md`；**已全部完成**。
- 各语言均按当前 eng 键集对齐（2026-12-08：15 表 1,880 键），`validate_loc.py --lang <lang>` 0 problem；`check_names.py` 仅剩变量名/动词等误报；UTF-8、LF、无 BOM。
- 构建到 `E:/tmp/loc-jpn-check/StS2Mod/StS2Mod.pck` 后，`check_loc_pck.gd` 对 5 语 × 2 个资源根 × 15 表共 150 项全部加载成功；抽样值正确。
- 多语言合并：`python tools/localization/merge_chunks.py --lang <kor|esp|ptb>`；名称表 `build_names.py --lang <lang>`。
- 各语言 `StS2Mod/localization/<lang>/` 已由 csproj `SyncBetaLocAlias` 同步到 `StS2ModBeta/localization/<lang>/`。

## 7. 给新对话的开场白

> 继续 Medieval Spire 的日语本地化。先读 `StS2Mod-beta/docs/localization/HANDOFF.md`，按里面的范围、术语和流程执行；只翻译落地，不做语言审校，不要部署/发布。上下文不够就按文件/键分块开子代理。
