# Medieval Spire 한국어 로컬라이제이션 용어집 (glossary.kor.md)

> 원문: `StS2Mod/localization/eng/`. 공식 용어는 게임 본편 `localization/kor`에서 추출(2026-12-05).
> zhs는 의미 확인용으로만 참고하고, 원문은 반드시 eng를 사용한다.

## 1. 문체와 표기

- 문체: 공식 본편과 같은 **합니다체** (예: "피해를 3 줍니다.", "카드를 1장 뽑습니다.").
- 카드/파워/유물/포션 설명은 한 문장 한 줄. 원문의 `\n` 개수와 위치를 그대로 유지.
- 제목(.title/.shortTitle 등)은 명사구로, 마침표 없음.
- 숫자/퍼센트는 반각(3, 25%).
- 문장 부호: 마침표 `.`, 쉼표 `,`, 가운뎃점 `·`, 괄호 `( )`, 따옴표 `" "` 또는 `「 」`.
- 카드 이름의 `+`(업그레이드)는 유지: `Remedy+` → `치료약+`.
- 고유명사: Medieval Spire, BaseLib는 번역하지 않음.

## 2. 필수 보존 규칙

- 키 이름은 절대 변경하지 않는다. value만 번역.
- `{...}` 자리표시자는 변수명과 의미 접미사를 그대로: `{Damage:diff()}`, `{Block:diff()}`, `{Amount}`, `{Energy:energyIcons()}`, `{energyPrefix:energyIcons(1)}`.
- `{IfUpgraded:show:A|B}`는 `IfUpgraded:show:`와 `|`를 유지하고 A/B만 번역. 내부 `\n`도 유지.
- `{Cards:plural:card|cards}` 같은 복수형은 한국어에서 `{Cards}장`처럼 쓴다. `Cards` 변수는 유지.
- `!D!`, `!B!`, `!CD!`, `!CB!`는 그대로.
- `[gold]...[/gold]`, `[blue]...[/blue]`, `[red]`, `[green]`, `[purple]`, `[img]...[/img]` 태그는 짝과 개수를 정확히 유지. `[img]res://...[/img]` 경로는 한 글자도 바꾸지 않는다.
- 값 맨 앞의 `#`은 반드시 유지. 원문에 없으면 추가하지 않는다.
- `*키워드*`, `$키워드$`는 짝을 유지(SimpleLoc 강조 문법). 별표를 새로 넣거나 지우지 않는다.
- `#` 값 안에는 ASCII `-`, `+`, `*`, `$`를 새로 넣지 않는다. 필요하면 전각 `＋`, `－`, `＊` 또는 `~`, `·`를 쓴다.

## 3. 공식 본편 용어

### 3.1 수치/상태

| English | 한국어 |
|---|---|
| Block | 방어도 |
| Energy | 에너지 |
| Damage | 피해 |
| Gold | 골드 |
| HP | 체력 |
| Max HP | 최대 체력 |
| Strength | 힘 |
| Dexterity | 민첩 |
| Weak | 약화 |
| Vulnerable | 취약 |
| Frail | 손상 |
| Poison | 중독 |
| Doom | 종말 |
| Regen | 재생 |
| Plating | 판금 |
| Artifact | 인공물 |
| Thorns | 가시 |
| Vigor | 활력 |
| Ritual | 의식 |
| Buffer | 버퍼 |
| Intangible | 불가침 |
| Smoggy | 연무 |
| Shriek | 괴성 |
| Flutter | 날갯짓 |
| Tainted | 훼손됨 |
| Hardened Shell | 단단한 껍질 |
| Constrict | 조이기 |
| Shrink | 압축 |
| Disintegration | 분해 |
| Hard to Kill | 질긴 생존력 |
| Fatal | 치명타 |
| Stun / Stunned | 기절 |

### 3.2 카드 키워드

| English | 한국어 |
|---|---|
| Exhaust | 소멸 |
| Ethereal | 휘발성 |
| Innate | 선천성 |
| Retain | 보존 |
| Sly | 교활 |
| Unplayable | 사용불가 |
| Eternal | 영구 |

### 3.3 카드 타입/희귀도

| English | 한국어 |
|---|---|
| Attack | 공격 |
| Skill | 스킬 |
| Power | 파워 |
| Status | 상태이상 |
| Curse | 저주 |
| Quest | 퀘스트 |
| Basic | 기본 |
| Common | 일반 |
| Uncommon | 고급 |
| Rare | 희귀 |
| Ancient | 고대의 존재 |
| Token | 토큰 |
| Event | 이벤트 |

### 3.4 더미/조작

| English | 한국어 |
|---|---|
| Deck | 덱 |
| Hand | 손 |
| Draw Pile | 뽑을 카드 더미 |
| Discard Pile | 버린 카드 더미 |
| Exhaust Pile | 소멸된 카드 더미 |
| Draw | 뽑다 |
| Discard | 버리다 |
| Exhaust | 소멸시키다 |
| Upgrade | 업그레이드 |
| Transform | 변화 |
| Enchant | 마법 부여 |
| Potion | 포션 |
| Relic | 유물 |
| Combat | 전투 |
| Turn | 턴 |
| Player | 플레이어 |
| Enemy | 적 |
| Monster | 몬스터 |
| Ally | 아군 |
| Character | 캐릭터 |
| Random | 무작위 |
| Choose / Select | 선택 |
| Play | 사용 |
| Trigger | 발동 |
| Cost | 비용 |

### 3.5 상용 문형

| English | 한국어 |
|---|---|
| Deal X damage. | 피해를 X 줍니다. |
| Deal X damage to ALL enemies. | 모든 적에게 피해를 X 줍니다. |
| Deal X damage N times. | 피해를 X씩 N회 줍니다. |
| Gain X Block. | [gold]방어도[/gold]를 X 얻습니다. |
| Apply X Weak. | [gold]약화[/gold]를 X 부여합니다. |
| Gain X Strength. | [gold]힘[/gold]을 X 얻습니다. |
| Lose X HP. | 체력을 X 잃습니다. |
| Heal X HP. | 체력을 X 회복합니다. |
| Gain X Max HP. | 최대 체력을 X 얻습니다. |
| Draw X cards. | 카드를 X장 뽑습니다. |
| Discard X cards. | 카드를 X장 버립니다. |
| Exhaust X cards. | 카드를 X장 [gold]소멸[/gold]시킵니다. |
| Add X cards to your Hand. | 카드를 X장 [gold]손[/gold]에 추가합니다. |
| At the start of your turn. | 턴 시작 시. |
| At the end of your turn. | 턴 종료 시. |
| At the start of combat. | 전투 시작 시. |
| This turn. | 이번 턴. |
| This combat. | 이번 전투 동안. |
| Whenever you ... | ~할 때마다. |
| After you ... | ~한 후. |
| For each ... | ~마다 / ~당. |
| Equal to ... | ~에 해당하는 / ~만큼. |
| Up to X. | 최대 X. |
| Random enemy. | 무작위 적. |
| ALL enemies. | 모든 적. |
| ALL players. | 모든 플레이어. |
| Other players. | 다른 플레이어. |
| Play it for free. | 비용 없이 사용합니다. |
| It costs X less. | 비용이 X 감소합니다. |
| Double. | 2배. |
| Instead. | 대신. |
| Permanently. | 영구적으로. |

## 4. 모드 고유 용어

| English | 한국어 | 비고 |
|---|---|---|
| Plague | 역병 | 상태 |
| Mastery | 숙련 | 사용할 때마다 강화 |
| Cadence | 리듬 | 음유시인 핵심 |
| Upbeat | 업비트 | 직전 카드보다 비용 높음 |
| Downbeat | 다운비트 | 직전 카드보다 비용 낮음 |
| Finale | 피날레 | 비용이 현재 에너지와 같음 |
| Melody | 멜로디 | 뽑으면 자동 사용 |
| Echo | 에코 | 사용 후 손으로 돌아옴 |
| Premeditation | 예모 | 도적 자원 |
| Weakpoint | 약점 | 도적 표식 |
| Loot | 전리품 | 도적 자원 |
| Tool | 도구 | 무색 토큰 |
| Stealth | 은신 | 공격 피해 면역, 공격 피해 2배 |
| Glory | 영광 | 성기사 -3~3 |
| Tenacity | 강인함 | 잃는 체력 감소 |
| Aura | 오라 | 오라 더미 |
| Vow | 서약 | 사용 불가, 조건 달성 시 변화 |
| Spell | 주문 | 마나 초과 사용 |
| Depletion | 고갈 | 주문 사용 불가 |
| Wisdom | 지혜 | 주문 강화 |
| Hoard | 비장 | 보존 시 추가 효과 |
| Overdraft | 오버드로우 | 초과 사용 |
| Finesse | 기교 | 비흑색 카드 강화 |
| Other Color | 다른 색 | 다른 직업 카드 |
| Non-Black | 비흑색 | 도적 카드풀 제외 |
| Any | 임의 | 적/자신/아군 |
| Sachet | 향주머니 | 향 조합 용기 |
| Herb | 약초 | |
| Blend Incense | 향 조합 | 휴식 장소 |
| Free Blend | 무료 조합 | |
| Faith | 신앙 | |
| Self-Transcendence | 자기 초월 | |
| Holy Light | 성광 | |
| Enthrall | 매혹 | |
| Sforzando | 스포르찬도 | |
| Lento | 렌토 | |
| Prestissimo | 프레스티시모 | |
| Aeolian | 에올리안 | |
| Modulation | 전조 | |
| Undulation | 기복 | |
| Lingering Echo | 여운 | |
| Rhapsody | 광시곡 | |
| Ensemble | 앙상블 | |
| Composition | 작곡 | |
| Motif | 모티프 | |
| Canon | 카논 | |

## 5. 캐릭터 / 색

| English | 한국어 |
|---|---|
| The Plague Doctor / Plague Doctor | 페스트 의사 |
| The Bard / Bard | 음유시인 |
| The Thief / Thief | 도적 |
| The Paladin / Paladin | 성기사 |
| The Scholar / Scholar | 학자 |
| Cyan | 시안 |
| Beige | 베이지 |
| Black | 검정 |
| Gold | 금색 |
| Purple | 보라 |

대명사 키(.pronounObject/.possessiveAdjective/.pronounPossessive/.pronounSubject):
- he → 그 / him → 그를 / his → 그의 / his(소유대명사) → 그의 것
- she → 그녀 / her → 그녀를 / her → 그녀의 / hers → 그녀의 것

## 6. 음악/학자 용어

- Composition 작곡, Rhapsody 광시곡, Ensemble 앙상블, Canon 카논, Motif 모티프, Echo 에코, Modulation 전조, Undulation 기복, Lingering Echo 여운, Conductor 지휘자, Siren Song 세이렌의 노래, Solo Act 독주, Unceasing 끊임없음, Surge 격류, Eighth Note 8분음표, Quarter Note 4분음표.
- Mana 마나, Erudition 박학, Knack 요령, Scriptorium 필사실, Polymorph 변이, Transcribe 필사, Invisibility 투명화, Starfall 유성우, Concentration 집중, Panacea 만병통치약, Elder Codex 고대 법전, Forbidden Book 금서.

## 7. 작명과 일관성

- 같은 영어 이름은 반드시 같은 한국어 이름으로. 카드와 파워가 같은 이름이면 동일하게.
- 카드 설명에 등장하는 카드/유물/파워 이름은 `build/loc-kor/names.kor.json`의 번역과 정확히 일치해야 한다.
- 카드 이름은 12자 내외의 간결한 명사구. 너무 길면 줄인다.
- `+`가 붙은 업그레이드 이름은 그대로 유지.
- 직업별 색: 페스트 의사=역병/독, 음유시인=리듬/멜로디, 도적=예모/전리품, 성기사=영광/서약, 학자=주문/지혜.

## 8. 번역 예시

| English | 한국어 |
|---|---|
| `#Deal !D! damage.` | `!D! 피해를 줍니다.` |
| `#Gain !B! [gold]Block[/gold].` | `!B! [gold]방어도[/gold]를 얻습니다.` |
| `#Apply {PoisonPower:diff()} [gold]Poison[/gold] to *any* target.` | `*임의의* 대상에게 [gold]중독[/gold]을 {PoisonPower:diff()} 부여합니다.` |
| `#Draw {Cards:diff()} cards.` | `카드를 {Cards:diff()}장 뽑습니다.` |
| `#Gain {IfUpgraded:show:[EEE]|[EE]}.` | `{IfUpgraded:show:[EEE]|[EE]}을 얻습니다.` |
| `#Add [blue]{Cards}[/blue] [gold]{Cards:plural:Remedy|Remedies}[/gold] into your [gold]Hand[/gold].` | `[gold]손[/gold]에 [blue]{Cards}[/blue]장의 [gold]치료약[/gold]을 추가합니다.` |
| `At the start of your next turn, gain 1 [gold]Vulnerable[/gold].` | `다음 턴 시작 시 자신에게 [gold]취약[/gold]을 1 부여합니다.` |
