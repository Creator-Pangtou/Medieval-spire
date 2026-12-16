# Medieval Spire 日语本地化术语表（jpn）

> 配套文件：`docs/localization/HANDOFF.md`、`docs/localization/agent_prompt.md`。
> 源语言：`StS2Mod/localization/eng/`。中文 `zhs` 只用于消歧，不作为源文本。
> 官方术语取自游戏本体 `localization/jpn`（2026-12-05 从 `SlayTheSpire2.pck` 提取）。

## 1. 文体与排版

- 文体：常体（だ・である调）。卡牌、能力、遗物、药水说明统一用「〜する。」「〜を得る。」「〜を与える。」
- 一句一行：译文保留源文的 `\n` 数量和位置，不要合并或新增换行。
- 标点：句号「。」、逗号「、」、中黑「・」、括号「（）」、引号「「」」。正文不用 ASCII `,` `.`。
- 数字与百分比：半角（`3`、`25%`）。
- 标题（`.title` / `.shortTitle` 等）：体言止め，不加「。」。标题内可以用汉字、片假名、中黑。
- 不使用「です・ます」；不要用「あなた」指代玩家，优先「自身」「あなた」仅在必须区分第二人称时使用。
- 卡牌描述中「你」通常省略；需要时用「自身」。
- 风味文本（`.flavor`）可以用文学化表达，但保持一句一行。

## 2. 硬性保留（机械校验）

- 键名一个都不能改；只翻译 value。
- 占位符原样保留变量名与语义后缀：
  - `{Damage:diff()}`、`{Block:diff()}`、`{Amount}`、`{Energy:energyIcons()}`、`{energyPrefix:energyIcons(1)}`
  - `{IfUpgraded:show:...|...}` 的 `IfUpgraded:show:` 与 `|` 必须保留，括号内文字翻译。
  - `{Cards:plural:card|cards}`：日语不需要复数，建议写成 `{Cards}枚` 或 `{Cards:diff()}枚`，保留 `Cards` 变量即可。
- `!D!`、`!B!`、`!CD!`、`!CB!` 等原样保留。
- `[gold]`、`[/gold]`、`[blue]`、`[red]`、`[green]`、`[purple]`、`[img]...[/img]`、`[sine]...[/sine]` 等标签成对保留，数量不变。
- 值开头的 `#` 必须保留；源文没有 `#` 的不要加。
- `*关键词*`、`$关键词$` 成对保留（SimpleLoc 高亮语法）；不要新增、删除或落单。
- 特殊字符 `+ - * $` 在 `#` 值里是 SimpleLoc 语法：不要在 `#` 值中引入新的 ASCII `-` / `+` / `*` / `$`；需要时用全角「＋」「－」「＊」「＄」或「〜」「・」。
- 卡牌升级名的 `+` 保留，如 `Composition+` → `作曲+`。
- `\n` 数量不变。
- `res://`、URL、`{...}` 内部的变量名不要翻译。
- 不要写入 BOM；文件用 UTF-8、LF。

## 3. 官方本体术语（StS2 jpn）

### 3.1 数值与状态

| English | 日本語 |
|---|---|
| Block | ブロック |
| Energy | エナジー |
| Damage | ダメージ |
| Gold | ゴールド |
| HP | HP |
| Max HP | 最大HP |
| Strength | 筋力 |
| Dexterity | 敏捷 |
| Weak | 脱力 |
| Vulnerable | 弱体 |
| Frail | 脆弱 |
| Poison | 毒 |
| Doom | 破滅 |
| Regen | 再生 |
| Plating | プレート |
| Artifact | アーティファクト |
| Thorns | トゲ |
| Vigor | 活力 |
| Ritual | 儀式 |
| Buffer | バッファー |
| Intangible | 霊体 |
| Smoggy | スモッグ |
| Shriek | 悲鳴 |
| Flutter | 羽ばたき |
| Tainted | 汚染 |
| Hardened Shell | 硬い殻 |
| Constrict | 締め付け |
| Shrink | 縮小 |
| Disintegration | 崩壊 |
| Lubricate | 潤滑 |
| Hard to Kill | 不死身 |
| Stunned / Stun | スタン |
| Slimed | 粘液 |
| Fatal | リーサル |

### 3.2 卡牌关键词

| English | 日本語 |
|---|---|
| Exhaust | 廃棄 |
| Ethereal | エセリアル |
| Innate | 天賦 |
| Retain | 保留 |
| Unplayable | プレイ不可 |
| Eternal | 永劫 |
| Sly | スライ |
| Bound | 束縛 |

### 3.3 卡牌类型 / 稀有度

| English | 日本語 |
|---|---|
| Attack | アタック |
| Skill | スキル |
| Power | パワー |
| Status | 状態異常 |
| Curse | 呪い |
| Quest | クエスト |
| Basic | ベーシック |
| Common | コモン |
| Uncommon | アンコモン |
| Rare | レア |
| Ancient | エンシェント |
| Event | イベント |
| Token | トークン |

### 3.4 区域 / 牌堆 / 操作

| English | 日本語 |
|---|---|
| Deck | デッキ |
| Hand | 手札 |
| Draw Pile | 山札 |
| Discard Pile | 捨て札 |
| Exhaust Pile | 廃棄札 |
| Draw | ドロー / カードを引く |
| Discard | 捨てる |
| Exhaust | 廃棄 |
| Upgrade | アップグレード |
| Transform | 変化 |
| Enchant | エンチャント |
| Potion | ポーション |
| Relic | レリック |
| Combat | 戦闘 |
| Turn | ターン |
| Player | プレイヤー |
| Enemy | 敵 |
| Monster | モンスター |
| Ally | 味方 |
| Character | キャラクター |
| Random | ランダム |
| Choose / Select | 選択 / 選ぶ |
| Play | プレイする |
| Trigger | 発動する |
| Cost | コスト |

### 3.5 常用句式（照此口径）

| English | 日本語 |
|---|---|
| Deal X damage. | Xダメージを与える。 |
| Deal X damage to ALL enemies. | すべての敵にXダメージを与える。 |
| Deal X damage N times. | XダメージをN回与える。 |
| Gain X Block. | [gold]ブロック[/gold]Xを得る。 |
| Apply X Weak. | [gold]脱力[/gold]Xを付与する。 |
| Gain X Strength. | [gold]筋力[/gold]Xを得る。 |
| Lose X HP. | HPをX失う。 |
| Heal X HP. | HPをX回復する。 |
| Gain X Max HP. | 最大HPをX得る。 |
| Draw X cards. | カードをX枚引く。 |
| Discard X cards. | カードをX枚捨てる。 |
| Exhaust X cards. | カードをX枚[gold]廃棄[/gold]する。 |
| Add X cards to your Hand. | カードをX枚[gold]手札[/gold]に加える。 |
| Put a card on top of your Draw Pile. | カードを1枚[gold]山札[/gold]の一番上に置く。 |
| Shuffle ... into your Draw Pile. | ...を[gold]山札[/gold]に混ぜる。 |
| At the start of your turn. | ターン開始時。 |
| At the end of your turn. | ターン終了時。 |
| At the start of combat. | 戦闘開始時。 |
| This turn. | このターン。 |
| This combat. | この戦闘中。 |
| For each ... | ...ごとに / ...1枚につき |
| Equal to ... | ...に等しい |
| Up to X. | 最大X。 |
| Random enemy. | ランダムな敵。 |
| ALL enemies. | すべての敵。 |
| ALL players. | すべてのプレイヤー。 |
| Other players. | 他のプレイヤー。 |
| Whenever you ... | ...するたび。 |
| After you ... | ...した後。 |
| Instead. | 代わりに。 |
| Permanently. | 永続的に。 |
| Costs 0. | コスト0。 |
| Play it for free. | コストを支払わずにプレイする。 |
| It costs X less. | コストがX減少する。 |
| Increase by X. | X増加する。 |
| Reduce by X. | X減少する。 |
| Double. | 2倍にする。 |
| Half. | 半分にする。 |

## 4. 模组自定义机制

| English | 日本語 | 备注 |
|---|---|---|
| Plague | 疫病 | 状态；回合结束受到伤害，死亡时传染 |
| Mastery | 熟練 | 每次打出后强化，仅本场战斗 |
| Cadence | リズム | 吟游诗人核心层数 |
| Upbeat | アップビート | 实际费用高于上一张 |
| Downbeat | ダウンビート | 实际费用低于上一张 |
| Finale | フィナーレ | 实际费用等于当前能量 |
| Melody | メロディ | 抽到时自动打出，不耗能 |
| Echo | エコー | 打出后回到手牌 |
| Premeditation | 予謀 | 盗贼资源；攻击后清空 |
| Weakpoint | 弱点 | 盗贼标记 |
| Loot | 戦利品 | 盗贼资源 |
| Tool | 道具 | 无色衍生牌 |
| Stealth | 隠密 | 免疫攻击伤害、攻击伤害翻倍 |
| Glory | 栄光 | 圣骑士 -3〜3（可扩到 -5〜5 / -10〜3） |
| Tenacity | 靭性 | 少失去等量 HP |
| Aura | オーラ | 光环牌堆 |
| Vow | 誓約 | 不可打出，满足条件后变化 |
| Spell | 呪文 | 学者；可透支能量打出 |
| Depletion | 枯渇 | 不能打呪文，每回合 -1 |
| Wisdom | 知恵 | 强化呪文的蓝色部分 |
| Hoard | 秘蔵 | 被保留时触发额外效果 |
| Overdraft | オーバードロー | 透支 |
| Finesse | 技巧 | 强化非黑牌伤害/格挡 |
| Other Color | 他の色 | 非本职业卡池（不含无色） |
| Non-Black | 非黒 | 非盗贼卡池 |
| Any | 任意 | 敌人、自身、队友 |
| Sachet | 香袋 | 调香容器 |
| Herb | 薬草 | 药材 |
| Blend Incense | お香を調合 | 休息处操作 |
| Free Blend | 無料調合 | 免费调合次数 |
| Blight | 疫病 | 建筑师台词中的“Blight” |
| Enthrall | 魅了 | 诗人 debuff（Taint / Enfeeble） |
| Sforzando | スフォルツァンド | 突强 |
| Lento | レント | 慢板 |
| Prestissimo | プレスティッシモ | 最急板 |
| Aeolian | エオリアン | 天籁 |
| Modulation | 転調 | |
| Undulation | うねり | 跌宕起伏 |
| Lingering Echo | 残響 | 余音绕梁 |
| Rhapsody | 狂詩曲 | |
| Ensemble | アンサンブル | |
| Composition | 作曲 | 卡名 |
| Motif | モチーフ | |
| Canon | カノン | |
| Eighth Note | 八分音符 | |
| Quarter Note | 四分音符 | |

## 5. 角色 / 卡池 / 颜色

| English | 日本語 |
|---|---|
| The Plague Doctor / Plague Doctor | ペスト医師 |
| The Bard / Bard | 吟遊詩人 |
| The Thief / Thief | 盗賊 |
| The Paladin / Paladin | 聖騎士 |
| The Scholar / Scholar | 学者 |
| Cyan | シアン |
| Beige | ベージュ |
| Black | 黒 |
| Gold | 金 |
| Purple | 紫 |
| Red | 赤 |
| Blue | 青 |
| Green | 緑 |

代词键（`.pronounObject` / `.possessiveAdjective` / `.pronounPossessive` / `.pronounSubject`）用日语：
- he → 彼 / him → 彼 / his → 彼の / his（所有代名詞）→ 彼のもの
- she → 彼女 / her → 彼女 / her → 彼女の / hers → 彼女のもの

## 6. 草药（Herb）固定译名

| key | English | 日本語 |
|---|---|---|
| healing_herb | Healing Herb | 治癒草 |
| ink_mud | Ink Mud | 墨泥 |
| ritual_horn | Ritual Horn | 儀式の角 |
| kin_rot | Rotten Wood | 朽ち木 |
| strangler_skin | Strangler Skin | 絞蛇の皮 |
| flyconid_spore | Fly Spore | フライコニドの胞子 |
| lagavulin_claw | Lagavulin Claw | ラガヴーリンの爪 |
| waterfall_moss | Waterfall Moss | 滝苔 |
| soulfish_innards | Soulfish Innards | ソウルフィッシュの内臓 |
| sewer_pearl | Sewer Pearl | 下水の真珠 |
| gremlin_horn | Gremlin Horn | グレムリンの角 |
| kaiser_rocket | Rocket Claw | ロケットの爪 |
| insatiable_fang | Sandworm Claw | サンドワームの爪 |
| rot_brain | Rotten Brain | 腐った脳 |
| spiny_thorn | Giant Thorn | 巨大なトゲ |
| shrink_shell | Shrink Shell | 縮小の殻 |
| seaweed | Seaweed | 海藻 |
| exoskeleton_plate | Exoskeleton Plate | 外骨格板 |
| myte_mouthpart | Myte Mouthpart | マイトの口器 |
| mecha_core | Mecha Core | メカコア |
| soul_eye | Soul Eye | 魂の眼 |
| ectoplasm | Ectoplasm | エクトプラズム |
| byrdonis_beak | Byrdonis Beak | ビャードニスのくちばし |
| effigy_scythe | Effigy Scythe | 偶像の鎌 |
| phrog_parasite | Phrog Parasite | 寄生キャエル |
| polluted_coral | Polluted Coral | 汚染されたサンゴ |
| garden_fin | Garden Fin | ガーデンフィン |
| terror_eel_eye | Terror Eel Eye | テラーウツボの眼 |
| infected_tetrahedron | Infected Tetrahedron | 感染した四面体 |
| hive | Hive | 蜂の巣 |
| millipede_slime | Millipede Slime | 万足ムカデの粘液 |
| hopper_wing | Hopper Wing | 泥棒バッタの羽 |
| silt_shell | Silt Shell | シルトの殻 |
| slime_goo | Slime Goo | スライムの粘液 |
| mawler_tail | Mawler Tail | モーラーの尾 |
| canned_fog | Canned Fog | 缶詰の霧 |
| flash_fruit | Flash Fruit | 閃光果 |
| flash_fruit_core | Flash Fruit Core | 閃光果の核 |
| golden_barnacle | Golden Barnacle | 黄金のフジツボ |
| herb_codex | Herb Codex | 薬草図鑑 |

## 7. 专有名词

| English | 日本語 |
|---|---|
| The Architect | アーキテクト |
| Orobas | オロバス |
| Neow | ネオー |
| Pael | パエル |
| Spire | スパイア |
| BaseLib | BaseLib（不译） |
| Medieval Spire | Medieval Spire（不译，模组名） |
| Aura Pile | オーラ札 |
| Mysterious Sachet | 神秘の香袋 |
| Strange Sachet | 奇妙な香袋 |
| Herb Collection | 薬草コレクション |
| Herb Codex | 薬草図鑑 |
| Relic Reward | レリック報酬 |
| ? Room | 「？」部屋 |
| Holy Smite | 聖なる一撃 |

## 8. 命名与一致性

- 卡名、能力名、遗物名、药水名、草药名：**同一个英文名必须用同一个日文名**。同名卡与能力（如 `Plague Form` 与 `Plague Form` 能力）必须完全一致。
- 能力名通常就是卡名；不要另造译名。
- 卡名中的 `+`（升级版）保留，如 `Remedy+` → `治療薬+`。
- 卡名引用：描述里提到的卡名必须与 `build/loc-jpn/names.jpn.json` 中该英文名的译名完全一致。
- 卡名长度尽量控制在 12 个全角字符以内；过长的用短名（如 `Self-Transcendence` → 自己超越）。
- 音乐术语用标准日语音乐用语（见第 4 节）；不要逐字直译。
- 药剂/医学词用常见日语医学词（例：`Vaccine` ワクチン、`Endorphins` エンドルフィン、`Painkiller` 鎮痛剤）。
- 盗贼的 `Tool` 是关键词，译「道具」；具体工具卡名可自由发挥（如 `Lockpick` ピッキング、`Skeleton Key` マスターキー）。
- 学者的 `Spell` 是关键词，译「呪文」；`Mana` 译「マナ」。
- 圣骑士的 `Glory` 是关键词，译「栄光」；`Holy Light` 译「聖光」。
- 诗人的 `Melody` 是关键词，译「メロディ」；`Echo` 译「エコー」。
- 瘟疫医生的 `Plague` 是关键词，译「疫病」；`Remedy` 译「治療薬」。

## 9. 易错点

- 官方 `Exhaust Pile` 是「廃棄札」，不是「廃棄置き場」。
- 官方 `Discard Pile` 是「捨て札」，`Draw Pile` 是「山札」。
- 官方 `Block` 在句子里是「[gold]ブロック[/gold]」；不要只写「ブロック」而丢掉 gold 标签（如果源文有标签）。
- `creature` 在多人语境指玩家+怪物时用「キャラクター」；单体敌人用「敵」或「モンスター」。
- `non-minion enemy` → 「ミニオン以外の敵」。
- `boss` → 「ボス」；`elite` → 「エリート」。
- `Act` → 「層」（第1層）。
- `Rest Site` → 「焚き火」？官方 StS2 jpn 用「休憩所」还是「焚き火」？见下：本模组统一用「休憩所」。
- `Treasure room` → 「宝物部屋」。
- `Shop` → 「ショップ」。
- `Event` → 「イベント」。
- `Potion slot` → 「ポーションスロット」。
- `Relic reward` → 「レリック報酬」。
- `Card reward` → 「カード報酬」。
- `Upgrade preview` / `Upgraded` → 「アップグレード版」。
- `Turn N` → 「Nターン目」。

## 10. 译文示例（卡牌正文）

| English | 日本語 |
|---|---|
| `#Deal !D! damage.` | `!D!ダメージを与える。` |
| `#Gain !B! [gold]Block[/gold].` | `!B![gold]ブロック[/gold]を得る。` |
| `#Apply {PoisonPower:diff()} [gold]Poison[/gold], [gold]Doom[/gold] and [gold]Plague[/gold] to *any* target.` | `*任意の*対象に[gold]毒[/gold]{PoisonPower:diff()}、[gold]破滅[/gold]、[gold]疫病[/gold]を付与する。` |
| `#ALL enemies lose {StrengthLoss:diff()} [gold]Strength[/gold] this turn.` | `このターン、すべての敵は[gold]筋力[/gold]{StrengthLoss:diff()}を失う。` |
| `#Draw {Cards:diff()} cards.` | `カードを{Cards:diff()}枚引く。` |
| `#Gain {IfUpgraded:show:[EEE]|[EE]}.` | `{IfUpgraded:show:[EEE]|[EE]}を得る。` |
| `#Add [blue]{Cards}[/blue] [gold]{Cards:plural:Remedy|Remedies}[/gold] into your [gold]Hand[/gold].` | `[gold]手札[/gold]に[blue]{Cards}[/blue]枚の[gold]治療薬[/gold]を加える。` |
| `At the start of your next turn, gain 1 [gold]Vulnerable[/gold].` | `次のターン開始時、自身に[gold]弱体[/gold]1を付与する。` |
| `Whenever you play a [gold]non-black[/gold] card, gain {Amount} [gold]Finesse[/gold].` | `[gold]非黒[/gold]のカードをプレイするたび、[gold]技巧[/gold]{Amount}を得る。` |
