# Glosario de localización al español (España) — Medieval Spire (glossary.esp.md)

> Fuente: `StS2Mod/localization/eng/`. Los términos oficiales se extrajeron de `localization/esp` del juego base (2026-12-05).
> El chino (`zhs`) solo sirve para desambiguar; la fuente es siempre el inglés.
> Este archivo es para **español de España** (`esp`), no para la variante latinoamericana (`spa`).

## 1. Estilo y formato

- Estilo de las cartas del juego base: segunda persona informal (tú): «Infliges X de daño.», «Obtienes X de [gold]bloqueo[/gold].», «Aplicas X de [gold]vulnerabilidad[/gold].», «Robas X cartas.»
- Una frase por línea; conserva el número y la posición de los `\n` del original.
- Títulos: sintagma nominal, sin punto final.
- Números y porcentajes en mitad de ancho (3, 25 %). El juego oficial usa un espacio fino antes de `%`; aquí se puede usar `%` pegado o ` %`; mantén un solo criterio dentro de la misma frase.
- Signos: punto `.`, coma `,`, punto y coma `;`, paréntesis `( )`, comillas `« »` o `" "`.
- Conserva el `+` de las cartas mejoradas: `Remedy+` → `Remedio+`.
- Nombres propios: Medieval Spire y BaseLib no se traducen.

## 2. Reglas obligatorias (validación mecánica)

- No cambies ninguna clave; solo los valores.
- Conserva los marcadores `{...}` con su nombre y modificador: `{Damage:diff()}`, `{Block:diff()}`, `{Amount}`, `{Energy:energyIcons()}`, `{energyPrefix:energyIcons(1)}`.
- `{IfUpgraded:show:A|B}`: conserva `IfUpgraded:show:` y `|`; traduce A/B. Conserva los `\n` internos.
- `{Cards:plural:card|cards}`: en español se puede mantener el plural traducido, p. ej. `{Cards:plural:carta|cartas}`. Conserva la variable `Cards`.
- `!D!`, `!B!`, `!CD!`, `!CB!`: sin cambios.
- Etiquetas `[gold]...[/gold]`, `[blue]...[/blue]`, `[red]`, `[green]`, `[purple]`, `[img]...[/img]`: mismo número y mismo emparejamiento. No toques las rutas `res://...`.
- Conserva el `#` inicial; no lo añadas si el original no lo tiene.
- `*keyword*` y `$keyword$`: conserva los pares (sintaxis de resaltado SimpleLoc). No añadas ni quites asteriscos.
- No introduzcas `-`, `+`, `*`, `$` ASCII nuevos dentro de valores que empiezan por `#`; usa `＋`, `－`, `＊` o `~`, `·` si hace falta.

## 3. Términos oficiales del juego base

### 3.1 Valores y estados

| English | Español |
|---|---|
| Block | Bloqueo |
| Energy | Energía |
| Damage | daño |
| Gold | oro |
| HP | PV |
| Max HP | PV máx. |
| Strength | Fuerza |
| Dexterity | Destreza |
| Weak | Debilitamiento |
| Vulnerable | Vulnerabilidad |
| Frail | Fragilidad |
| Poison | Veneno |
| Doom | Condena |
| Regen | Regeneración |
| Plating | Revestimiento |
| Artifact | Artefacto |
| Thorns | Espinas |
| Vigor | Vigor |
| Ritual | Ritual |
| Buffer | Búfer |
| Intangible | Intangibilidad |
| Smoggy | Contaminado |
| Shriek | Grito |
| Flutter | Revoloteo |
| Tainted | Corrupción |
| Hardened Shell | Caparazón endurecido |
| Constrict | Constricción |
| Shrink | Encogimiento |
| Disintegration | Desintegración |
| Hard to Kill | Duro de matar |
| Fatal | fatal |
| Stun / Stunned | aturdido |

### 3.2 Palabras clave de cartas

| English | Español |
|---|---|
| Exhaust | Agotamiento |
| Ethereal | Evanescencia |
| Innate | Innatismo |
| Retain | Retención |
| Sly | Astucia |
| Unplayable | Injugabilidad |
| Eternal | Inmutabilidad |

### 3.3 Tipos y rarezas

| English | Español |
|---|---|
| Attack | Ataque |
| Skill | Habilidad |
| Power | Poder |
| Status | Estado |
| Curse | Maldición |
| Quest | Misión |
| Basic | Básica |
| Common | Común |
| Uncommon | Infrecuente |
| Rare | Rara |
| Ancient | Ancestral |
| Token | Simbólica |
| Event | Evento |

### 3.4 Mazos y acciones

| English | Español |
|---|---|
| Deck | Mazo |
| Hand | Mano |
| Draw Pile | Mazo de robo |
| Discard Pile | Mazo de descarte |
| Exhaust Pile | Pila de agotamiento |
| Draw | Robar |
| Discard | Descartar |
| Exhaust | Agotar |
| Upgrade | Mejorar |
| Transform | Transformar |
| Enchant | Encantar |
| Potion | Poción |
| Relic | Reliquia |
| Combat | Combate |
| Turn | Turno |
| Player | Jugador |
| Enemy | Enemigo |
| Monster | Monstruo |
| Ally | Aliado |
| Character | Personaje |
| Random | Aleatorio |
| Choose / Select | Elegir |
| Play | Jugar |
| Trigger | Activar |
| Cost | Costo |

### 3.5 Frases habituales

| English | Español |
|---|---|
| Deal X damage. | Infliges X de daño. |
| Deal X damage to ALL enemies. | Infliges X de daño a todos los enemigos. |
| Gain X Block. | Obtienes X de [gold]bloqueo[/gold]. |
| Apply X Weak. | Aplicas X de [gold]debilitamiento[/gold]. |
| Gain X Strength. | Obtienes X de [gold]fuerza[/gold]. |
| Lose X HP. | Pierdes X PV. |
| Heal X HP. | Recuperas X PV. |
| Gain X Max HP. | Obtienes X PV máx. |
| Draw X cards. | Robas X cartas. |
| Discard X cards. | Descartas X cartas. |
| Exhaust X cards. | Agotas X cartas. |
| Add X cards to your Hand. | Añades X cartas a tu [gold]mano[/gold]. |
| At the start of your turn. | Al comienzo de tu turno. |
| At the end of your turn. | Al final de tu turno. |
| At the start of combat. | Al comienzo de cada combate. |
| This turn. | Este turno. |
| This combat. | Durante este combate. |
| Whenever you ... | Cada vez que ... |
| After you ... | Después de que ... |
| For each ... | Por cada ... |
| Equal to ... | igual a ... |
| Up to X. | hasta X. |
| Random enemy. | Un enemigo aleatorio. |
| ALL enemies. | Todos los enemigos. |
| ALL players. | Todos los jugadores. |
| Other players. | Otros jugadores. |
| Play it for free. | La juegas sin costo. |
| It costs X less. | Cuesta X menos. |
| Double. | El doble. |
| Instead. | En su lugar. |
| Permanently. | Permanentemente. |

## 4. Términos propios del mod

| English | Español |
|---|---|
| Plague | Peste |
| Mastery | Maestría |
| Cadence | Cadencia |
| Upbeat | Tiempo fuerte |
| Downbeat | Tiempo débil |
| Finale | Final |
| Melody | Melodía |
| Echo | Eco |
| Premeditation | Premeditación |
| Weakpoint | Punto débil |
| Loot | Botín |
| Tool | Herramienta |
| Stealth | Sigilo |
| Glory | Gloria |
| Tenacity | Tenacidad |
| Aura | Aura |
| Vow | Voto |
| Spell | Hechizo |
| Depletion | Depleción |
| Wisdom | Sabiduría |
| Hoard | Acopio |
| Overdraft | Sobregiro |
| Finesse | Sutileza |
| Other Color | Otro color |
| Non-Black | No negro |
| Any | Cualquiera |
| Sachet | Saquito |
| Herb | Hierba |
| Blend Incense | Mezclar incienso |
| Free Blend | Mezcla gratis |
| Faith | Fe |
| Self-Transcendence | Autotrascendencia |
| Holy Light | Luz sagrada |
| Enthrall | Fascinación |
| Sforzando | Sforzando |
| Lento | Lento |
| Prestissimo | Prestissimo |
| Aeolian | Eólico |
| Modulation | Modulación |
| Undulation | Ondulación |
| Lingering Echo | Eco persistente |
| Rhapsody | Rapsodia |
| Ensemble | Conjunto |
| Composition | Composición |
| Motif | Motivo |
| Canon | Canon |

## 5. Personajes y colores

| English | Español |
|---|---|
| The Plague Doctor / Plague Doctor | El Médico de la Peste / Médico de la Peste |
| The Bard / Bard | El Bardo / Bardo |
| The Thief / Thief | El Ladrón / Ladrón |
| The Paladin / Paladin | El Paladín / Paladín |
| The Scholar / Scholar | La Erudita / Erudita |
| Cyan | Cian |
| Beige | Beis |
| Black | Negro |
| Gold | Dorado |
| Purple | Púrpura |

Pronombres (.pronounObject/.possessiveAdjective/.pronounPossessive/.pronounSubject):
- he → él / him → él / his → su / his (posesivo) → su
- she → ella / her → ella / her → su / hers → su

## 6. Música y erudición

- Composición, Rapsodia, Conjunto, Canon, Motivo, Eco, Modulación, Ondulación, Eco persistente, Director, Canto de sirena, Solo, Incesante, Oleada, Corchea (Eighth Note), Negra (Quarter Note).
- Maná, Erudición, Maña, Scriptorium, Polimorfia, Transcribir, Invisibilidad, Lluvia de estrellas, Concentración, Panacea, Códice antiguo, Libro prohibido.

## 7. Nombres y coherencia

- El mismo nombre inglés debe tener siempre el mismo nombre español. Cartas y poderes con el mismo nombre, idénticos.
- Los nombres citados dentro de descripciones deben coincidir exactamente con `build/loc-esp/names.esp.json`.
- Títulos de cartas: sintagmas nominales breves (≤ 3 palabras si es posible).
- Conserva `+` en las versiones mejoradas.
- Paleta por personaje: Médico de la Peste = Peste/Veneno; Bardo = Cadencia/Melodía; Ladrón = Premeditación/Botín; Paladín = Gloria/Voto; Erudita = Hechizo/Sabiduría.

## 8. Ejemplos

| English | Español |
|---|---|
| `#Deal !D! damage.` | `Infliges !D! de daño.` |
| `#Gain !B! [gold]Block[/gold].` | `Obtienes !B! de [gold]bloqueo[/gold].` |
| `#Apply {PoisonPower:diff()} [gold]Poison[/gold] to *any* target.` | `Aplicas {PoisonPower:diff()} de [gold]veneno[/gold] a *cualquier* objetivo.` |
| `#Draw {Cards:diff()} cards.` | `Robas {Cards:diff()} cartas.` |
| `#Gain {IfUpgraded:show:[EEE]|[EE]}.` | `Obtienes {IfUpgraded:show:[EEE]|[EE]}.` |
| `#Add [blue]{Cards}[/blue] [gold]{Cards:plural:Remedy|Remedies}[/gold] into your [gold]Hand[/gold].` | `Añades [blue]{Cards}[/blue] [gold]{Cards:plural:Remedio|Remedios}[/gold] a tu [gold]mano[/gold].` |
| `At the start of your next turn, gain 1 [gold]Vulnerable[/gold].` | `Al comienzo de tu siguiente turno, obtienes 1 de [gold]vulnerabilidad[/gold].` |
