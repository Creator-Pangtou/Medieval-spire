# Glossário de localização (português do Brasil) — Medieval Spire (glossary.ptb.md)

> Fonte: `StS2Mod/localization/eng/`. Termos oficiais extraídos de `localization/ptb` do jogo base (2026-12-05).
> O chinês (`zhs`) serve apenas para desambiguar; a fonte é sempre o inglês.
> Este arquivo é para **português do Brasil** (`ptb`).

## 1. Estilo e formatação

- Estilo das cartas do jogo base: imperativo com você implícito: «Cause X de dano.», «Receba X de [gold]Proteção[/gold].», «Aplique X de [gold]Vulnerável[/gold].», «Compre X cartas.»
- Uma frase por linha; preserve a quantidade e a posição dos `\n` do original.
- Títulos: sintagma nominal, sem ponto final.
- Números e porcentagens em meia-largura (3, 25%).
- Pontuação: ponto `.`, vírgula `,`, ponto e vírgula `;`, parênteses `( )`, aspas `“ ”`.
- Preserve o `+` das cartas melhoradas: `Remedy+` → `Remédio+`.
- Nomes próprios: Medieval Spire e BaseLib não são traduzidos.

## 2. Regras obrigatórias (validação mecânica)

- Não altere nenhuma chave; traduza apenas os valores.
- Preserve os marcadores `{...}` com nome e modificador: `{Damage:diff()}`, `{Block:diff()}`, `{Amount}`, `{Energy:energyIcons()}`, `{energyPrefix:energyIcons(1)}`.
- `{IfUpgraded:show:A|B}`: preserve `IfUpgraded:show:` e `|`; traduza A/B. Preserve `\n` internos.
- `{Cards:plural:card|cards}`: em português, mantenha o plural traduzido, p. ex. `{Cards:plural:carta|cartas}`. Preserve a variável `Cards`.
- `!D!`, `!B!`, `!CD!`, `!CB!`: sem alterações.
- Tags `[gold]...[/gold]`, `[blue]...[/blue]`, `[red]`, `[green]`, `[purple]`, `[img]...[/img]`: mesma quantidade e mesmo emparelhamento. Não toque nos caminhos `res://...`.
- Preserve o `#` inicial; não o adicione se o original não tiver.
- `*keyword*` e `$keyword$`: preserve os pares (sintaxe de destaque SimpleLoc). Não adicione nem remova asteriscos.
- Não introduza `-`, `+`, `*`, `$` ASCII novos em valores que começam com `#`; use `＋`, `－`, `＊` ou `~`, `·` se necessário.

## 3. Termos oficiais do jogo base

### 3.1 Valores e estados

| English | Português |
|---|---|
| Block | Proteção |
| Energy | Energia |
| Damage | dano |
| Gold | Ouro |
| HP | PV |
| Max HP | PV Máximos |
| Strength | Força |
| Dexterity | Destreza |
| Weak | Fraqueza |
| Vulnerable | Vulnerável |
| Frail | Frágil |
| Poison | Veneno |
| Doom | Ruína |
| Regen | Regeneração |
| Plating | Blindagem |
| Artifact | Artefato |
| Thorns | Espinhos |
| Vigor | Vigor |
| Ritual | Ritual |
| Buffer | Amortecedor |
| Intangible | Intangível |
| Smoggy | Poluição |
| Shriek | Grunhido |
| Flutter | Bater Asas |
| Tainted | Contaminação |
| Hardened Shell | Carapaça Endurecida |
| Constrict | Apertar |
| Shrink | Encolhimento |
| Disintegration | Desintegração |
| Hard to Kill | Duro de Matar |
| Fatal | Letal |
| Stun / Stunned | atordoado |

### 3.2 Palavras-chave de cartas

| English | Português |
|---|---|
| Exhaust | Exaurir |
| Ethereal | Etérea |
| Innate | Inata |
| Retain | Manter |
| Sly | Sagaz |
| Unplayable | Injogável |
| Eternal | Perpétua |

### 3.3 Tipos e raridades

| English | Português |
|---|---|
| Attack | Ataque |
| Skill | Técnica |
| Power | Poder |
| Status | Condição |
| Curse | Maldição |
| Quest | Missão |
| Basic | Básica |
| Common | Comum |
| Uncommon | Incomum |
| Rare | Rara |
| Ancient | Ancestral |
| Token | Ficha |
| Event | Evento |

### 3.4 Pilhas e ações

| English | Português |
|---|---|
| Deck | Baralho |
| Hand | Mão |
| Draw Pile | Pilha de Compra |
| Discard Pile | Pilha de Descarte |
| Exhaust Pile | Pilha de Exaustão |
| Draw | Comprar |
| Discard | Descartar |
| Exhaust | Exaurir |
| Upgrade | Melhorar |
| Transform | Transformar |
| Enchant | Encantar |
| Potion | Poção |
| Relic | Relíquia |
| Combat | Combate |
| Turn | Turno |
| Player | Jogador |
| Enemy | Inimigo |
| Monster | Monstro |
| Ally | Aliado |
| Character | Personagem |
| Random | Aleatório |
| Choose / Select | Escolher |
| Play | Jogar |
| Trigger | Ativar |
| Cost | Custo |

### 3.5 Frases habituais

| English | Português |
|---|---|
| Deal X damage. | Cause X de dano. |
| Deal X damage to ALL enemies. | Cause X de dano a todos os inimigos. |
| Gain X Block. | Receba X de [gold]Proteção[/gold]. |
| Apply X Weak. | Aplique X de [gold]Fraqueza[/gold]. |
| Gain X Strength. | Receba X de [gold]Força[/gold]. |
| Lose X HP. | Perca X PV. |
| Heal X HP. | Recupere X PV. |
| Gain X Max HP. | Receba X PV Máximos. |
| Draw X cards. | Compre X cartas. |
| Discard X cards. | Descarte X cartas. |
| Exhaust X cards. | Exaura X cartas. |
| Add X cards to your Hand. | Adicione X cartas à sua [gold]Mão[/gold]. |
| At the start of your turn. | No início do seu turno. |
| At the end of your turn. | No final do seu turno. |
| At the start of combat. | No início de cada combate. |
| This turn. | Neste turno. |
| This combat. | Durante este combate. |
| Whenever you ... | Sempre que você ... |
| After you ... | Depois que você ... |
| For each ... | Para cada ... |
| Equal to ... | igual a ... |
| Up to X. | até X. |
| Random enemy. | Um inimigo aleatório. |
| ALL enemies. | Todos os inimigos. |
| ALL players. | Todos os jogadores. |
| Other players. | Outros jogadores. |
| Play it for free. | Jogue sem custo. |
| It costs X less. | Custa X menos. |
| Double. | O dobro. |
| Instead. | Em vez disso. |
| Permanently. | Permanentemente. |

## 4. Termos próprios do mod

| English | Português |
|---|---|
| Plague | Praga |
| Mastery | Maestria |
| Cadence | Cadência |
| Upbeat | Tempo Forte |
| Downbeat | Tempo Fraco |
| Finale | Final |
| Melody | Melodia |
| Echo | Eco |
| Premeditation | Premeditação |
| Weakpoint | Ponto Fraco |
| Loot | Espólio |
| Tool | Ferramenta |
| Stealth | Furtividade |
| Glory | Glória |
| Tenacity | Tenacidade |
| Aura | Aura |
| Vow | Voto |
| Spell | Feitiço |
| Depletion | Depleção |
| Wisdom | Sabedoria |
| Hoard | Acúmulo |
| Overdraft | Sobressaque |
| Finesse | Sutileza |
| Other Color | Outra Cor |
| Non-Black | Não Negro |
| Any | Qualquer |
| Sachet | Sachê |
| Herb | Erva |
| Blend Incense | Misturar Incenso |
| Free Blend | Mistura Grátis |
| Faith | Fé |
| Self-Transcendence | Autotranscendência |
| Holy Light | Luz Sagrada |
| Enthrall | Fascínio |
| Sforzando | Sforzando |
| Lento | Lento |
| Prestissimo | Prestíssimo |
| Aeolian | Eólio |
| Modulation | Modulação |
| Undulation | Ondulação |
| Lingering Echo | Eco Persistente |
| Rhapsody | Rapsódia |
| Ensemble | Conjunto |
| Composition | Composição |
| Motif | Motivo |
| Canon | Cânone |

## 5. Personagens e cores

| English | Português |
|---|---|
| The Plague Doctor / Plague Doctor | O Médico da Peste / Médico da Peste |
| The Bard / Bard | O Bardo / Bardo |
| The Thief / Thief | O Ladrão / Ladrão |
| The Paladin / Paladin | O Paladino / Paladino |
| The Scholar / Scholar | A Erudita / Erudita |
| Cyan | Ciano |
| Beige | Bege |
| Black | Preto |
| Gold | Dourado |
| Purple | Roxo |

Pronomes (.pronounObject/.possessiveAdjective/.pronounPossessive/.pronounSubject):
- he → ele / him → ele / his → dele / his (possessivo) → seu
- she → ela / her → ela / her → dela / hers → sua

## 6. Música e erudição

- Composição, Rapsódia, Conjunto, Cânone, Motivo, Eco, Modulação, Ondulação, Eco Persistente, Maestro, Canto da Sereia, Solo, Incessante, Surto, Colcheia (Eighth Note), Semínima (Quarter Note).
- Mana, Erudição, Manha, Scriptorium, Polimorfia, Transcrever, Invisibilidade, Chuva de Estrelas, Concentração, Panaceia, Códice Antigo, Livro Proibido.

## 7. Nomes e coerência

- O mesmo nome inglês deve receber sempre o mesmo nome em português. Cartas e poderes de mesmo nome devem ser idênticos.
- Nomes citados nas descrições devem coincidir exatamente com `build/loc-ptb/names.ptb.json`.
- Títulos de cartas: sintagmas nominais curtos.
- Preserve `+` nas versões melhoradas.
- Paleta por personagem: Médico da Peste = Praga/Veneno; Bardo = Cadência/Melodia; Ladrão = Premeditação/Espólio; Paladino = Glória/Voto; Erudita = Feitiço/Sabedoria.

## 8. Exemplos

| English | Português |
|---|---|
| `#Deal !D! damage.` | `Cause !D! de dano.` |
| `#Gain !B! [gold]Block[/gold].` | `Receba !B! de [gold]Proteção[/gold].` |
| `#Apply {PoisonPower:diff()} [gold]Poison[/gold] to *any* target.` | `Aplique {PoisonPower:diff()} de [gold]Veneno[/gold] a *qualquer* alvo.` |
| `#Draw {Cards:diff()} cards.` | `Compre {Cards:diff()} cartas.` |
| `#Gain {IfUpgraded:show:[EEE]|[EE]}.` | `Receba {IfUpgraded:show:[EEE]|[EE]}.` |
| `#Add [blue]{Cards}[/blue] [gold]{Cards:plural:Remedy|Remedies}[/gold] into your [gold]Hand[/gold].` | `Adicione [blue]{Cards}[/blue] [gold]{Cards:plural:Remédio|Remédios}[/gold] à sua [gold]Mão[/gold].` |
| `At the start of your next turn, gain 1 [gold]Vulnerable[/gold].` | `No início do seu próximo turno, receba 1 de [gold]Vulnerável[/gold].` |
