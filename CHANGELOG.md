# 更新日志 / Changelog

## v5.7.3（2026-12-20）
【吟游诗人】卡面统一按升调、降调、落幕排列，分别使用橙色、淡蓝色和紫色。共用效果仍合并显示。
【吟游诗人】落幕就绪时，紫色光边沿能量水晶的轮廓向内收拢，贴合时两端闪光。每秒循环一次，收拢用时 0.6 秒。
【学者】乱流每段基础伤害由 8 降至 6，守藏的伤害成长由 4 降至 3，次数成长仍为 1。门道增加虚无，升级移除虚无，费用始终为 1。
【修复】书卷风暴按精确切击的顺序计算伤害，空位惩罚后仍计算力量。修复微型城堡与精进未加成守藏格挡的问题，更新积累经验和全能宝珠的格挡预览。
使用海克斯拓展包的玩家请同时更新至 v0.3.3，联机请保持版本一致。

Bard cards now list Upbeat, Downbeat and Finale in order, with distinct colors. When Finale is ready, a violet outline contracts around the energy crystal over 0.6 seconds and glints at both tips once per second. Turbulence deals 6 damage per hit and gains 3 damage or 1 hit from Hoard. Knack costs 1 and loses Ethereal when upgraded. Tome Storm now applies Strength before flooring damage at zero. Fixed Hoard Block modifiers and previews. Update Hextech Runes to v0.3.3 if installed.

## v5.7.2（2026-12-20）
新增第六、七批卡牌战斗特效，调整血铠和病入膏肓的特效触发时机。修正部分攻击牌的伤害预览及英文标签。
Added two batches of combat effects and corrected effect triggers for Blood Armor and Terminal Illness. Fixed attack damage previews and English labels.

## v5.7.1

### 中文

#### 23 张卡牌新增战斗特效

- 瘟疫医生（6 张）　巫毒傀儡、荒疫冲击、转嫁、最终试剂、手术、群体麻痹。荒疫冲击的毒浪延伸至屏幕外，手术的刀光逐次对应实际命中。
- 吟游诗人（5 张）　狂想曲、鼓点、滑弦、交响曲、安魂曲。交响曲的音符跟随抽到后自动打出的乐曲牌出现。
- 盗贼（5 张）　绞杀、九面骰、豪赌、通缉令、工具乱舞。飞刀将通缉令钉在目标身上，击杀者确认获得赏金时会听到金币声。工具乱舞的冷色刀轮随消耗堆中的工具数量变密，最后汇成一击。
- 圣骑士（3 张）　碎甲连击、飞盾、神圣新星。荣耀为负时，碎甲连击变为红色。神圣新星触发光环时，角色上方会浮现对应的圆形图案。
- 学者（4 张）　书页快刀、书卷风暴、点金术、法力涌动。书页环绕成阵后依次飞出，点金术获得金币时迸出钱币，法力涌动每次命中都会在敌人脚下喷出蓝白光柱。

新增特效适配普通和快速模式。

#### 平衡调整与修复

括号内为升级后的数值。

#### 吟游诗人

- 乐谱（遗物）每打出 7 张乐曲牌，先获得 7 点格挡，再对所有敌人造成 7 点伤害。计数仍跨战斗保留。
- 急板的魂缚锁链由 2（2）层改为 3（2）层。升级后不再减费，始终为 1 费。每张仍使你每回合额外抽 2 张牌，可叠加。
- 高潮由 3 费降至 2 费，升级后仍获得保留。
- 跌宕起伏新增虚无。升级改为移除虚无，费用保持 1 点。
- 强音的伤害由 20（30）调整为 20（25）。
- 调整回声的回手判定，改善测试版中通用回声补丁挂载失败的问题。通过重奏获得回声的其他角色卡牌也使用同一判定。
- 鼓点结算时计入自身打出时的耗能，修复进入结算区后伤害低于预览的问题。具体伤害仅在战斗中另起一行显示。
- 泛音、颤音、快速演奏的旋律追加攻击与基础攻击合并为一次多段攻击，每段均可获得活力加成。完美谢幕、多重演奏在合奏形态下重复触发落幕时，也按一次多段攻击结算。
- 狂想曲的攻击次数规则不变，调整卡面描述，直接显示当前攻击次数。基础攻击 1（2）次，每打出一张狂想曲，本场战斗中你的所有狂想曲仍会多攻击 1 次。
- 律动合并了升调和落幕的描述，两者仍可分别触发。修正变调卡面及能力说明中的标点。

#### 瘟疫医生

- 制造疾病的群体伤害由 6（8）提高至 7（10），每次熟练触发的伤害成长由 3（4）提高至 4（5）。

#### 圣骑士

- 以眼还眼的伤害由 11（14）提高至 11（15）。
- 血盾失去的生命值由 1 点增加至 2 点。
- 虚弱光环新增消耗，升级后仍保留消耗。
- 轻甲的抽牌数由 2（3）提高至 3（4）。现在获得 2 层残影，接下来两个回合开始时格挡不会消失。

#### 学者

- 博览群书每回合首次触发所需的手牌数由 8 张提高至 10 张。
- 进步每次升级卡牌获得的格挡由 4（5）降低至 3（4），打出时不再随机升级一张手牌。
- 终焉新增黑洞斩杀特效。普通版吸入单个目标，升级版在敌群上方展开黑洞。修复百科中王室认证未显示固有和保留的问题。
- 真知灼见的中文描述改为“在本场战斗中每当一张牌被保留，这张牌就额外造成2点伤害。”伤害计算不变。
- 法力涌动在正文直接显示总攻击次数，移除重复的战斗内括号提示。基础 2 次，本场战斗每获得一次枯竭再增加 1 次。

### English

#### New combat effects for 23 cards

- Plague Doctor (6) — Voodoo Doll, Blight Impact, Shift Blame, Final Reagent, Surgery, and Mass Paralysis. Blight Impact sweeps past the edge of the screen. Each hit of Surgery has its own slash.
- Bard (5) — Rhapsody, Beat, Slide, Symphony, and Elegy. Symphony's notes follow Melody cards as they are drawn and played automatically.
- Thief (5) — Garrote, Nine-Sided Die, All In, Wanted Poster, and Tool Flurry. A dagger pins the poster to the target. The player who earns the bounty hears a coin chime. More Tools in the Exhaust Pile add blades to Tool Flurry's spinning wheel before it strikes once.
- Paladin (3) — Shatter Combo, Shield Toss, and Holy Nova. Shatter Combo turns red when Glory is negative. Holy Nova displays the triggered Aura's artwork in a circle above the Paladin.
- Scholar (4) — Page Blade, Tome Storm, Midas Touch, and Mana Surge. Pages spin into formation and fly out in sequence. Midas Touch scatters coins when it awards Gold. Mana Surge sends up a blue-white pillar beneath each enemy on every hit.

The new effects support both normal and fast play.

#### Balance changes and fixes

Values in parentheses are for upgraded cards.

#### Bard

- Sheet Music (relic) now grants 7 Block before dealing 7 damage to all enemies every 7 Melody cards played. The counter still carries over between combats.
- Prestissimo now applies 3 (2) stacks of Chains of Binding, up from 2 (2). Both versions cost 1 Energy. Each copy still draws 2 additional cards per turn, and the effect stacks.
- Climax now costs 2 Energy, down from 3. Upgrading still grants Retain.
- Undulation now has Ethereal. Upgrading removes Ethereal and keeps the cost at 1 Energy.
- Forte damage changed from 20 (30) to 20 (25).
- Updated Echo's return-to-hand logic to address a patch compatibility issue on the beta branch. Cards from other characters that gain Echo now use the same check.
- Beat now counts its own Energy cost at the time of play, fixing a mismatch between its damage preview and the actual hit. The damage preview appears on a separate line only in combat.
- Overtone, Trill and Presto now resolve their base hit and bonus hits as one multi-hit attack, so Vigor applies to each hit. Curtain Call and Ostinato also group repeated Finale hits from Ensemble Form into one attack.
- Rhapsody’s description now shows the current hit count. The effect is unchanged. It starts at one hit (two when upgraded). Each play still adds one hit to all your Rhapsodies for the rest of combat.
- Groove lists Upbeat and Finale together. They still trigger independently. Corrected punctuation in the Chinese card and power descriptions for Modulation.

#### Plague Doctor

- Craft Illness damage to all enemies increased from 6 (8) to 7 (10). Each Mastery trigger now adds 4 (5) damage, up from 3 (4).

#### Paladin

- Eye for an Eye damage increased from 11 (14) to 11 (15).
- Blood Shield now costs 2 HP instead of 1 HP.
- Weakening Aura now Exhausts, even when upgraded.
- Light Armor now draws 3 (4) cards, up from 2 (3), and grants 2 stacks of Blur. Block persists at the start of your next two turns.

#### Scholar

- Well-Versed now triggers the first time your hand reaches 10 cards each turn, up from 8.
- Progress now grants 3 (4) Block per card upgraded in combat, down from 4 (5). It no longer upgrades a random card in your hand when played.
- Finality now pulls its target into a black hole. The upgraded version draws in all eligible enemies. The Card Library now shows Innate and Retain from Royally Approved.
- Clarified the Chinese wording of True Insight. It still deals 2 extra damage for each time a card is retained this combat.
- Mana Surge now shows its total hit count directly in the description without a separate combat tooltip. It starts at 2 hits and gains 1 hit each time you gain Depletion this combat.
