# Glossaire de localisation française — Medieval Spire (glossary.fra.md)

> Source : `StS2Mod/localization/eng/`. Termes officiels extraits de `localization/fra` du jeu de base (2026-12-08).
> Le chinois (`zhs`) ne sert qu'à désambiguïser ; la source reste l'anglais.

## 1. Style et mise en forme

- Style des cartes du jeu officiel : vouvoiement + impératif : « Infligez X dégâts. », « Gagnez X d'[gold]Armure[/gold]. », « Appliquez [gold]Vulnérable[/gold] (X). », « Piochez X cartes. »
- Une phrase par ligne ; conservez le nombre et la position des `\n` de l'original.
- Titres : groupe nominal, sans point final.
- Chiffres et pourcentages en demi-chasse (3, 25%).
- Ponctuation : point `.`, virgule `,`, point-virgule `;`, parenthèses `( )`, guillemets `« »`.
- Conservez le `+` des cartes améliorées : `Remedy+` → `Remède+`.
- Noms propres : Medieval Spire et BaseLib ne sont pas traduits.

## 2. Règles obligatoires (validation mécanique)

- Ne changez aucune clé ; traduisez uniquement les valeurs.
- Conservez les jetons `{...}` avec le nom et le modificateur : `{Damage:diff()}`, `{Block:diff()}`, `{Amount}`, `{Energy:energyIcons()}`, `{energyPrefix:energyIcons(1)}`.
- `{IfUpgraded:show:A|B}` : gardez `IfUpgraded:show:` et `|` ; traduisez A/B. Gardez les `\n` internes.
- `{Cards:plural:card|cards}` : en français, gardez le pluriel traduit, p. ex. `{Cards:plural:carte|cartes}`. Gardez la variable `Cards`.
- `!D!`, `!B!`, `!CD!`, `!CB!` : inchangés.
- Balises `[gold]...[/gold]`, `[blue]...[/blue]`, `[red]`, `[green]`, `[purple]`, `[img]...[/img]` : même nombre et même appariement. Ne touchez pas aux chemins `res://...`.
- Gardez le `#` initial ; ne l'ajoutez pas si l'original n'en a pas.
- `*mot-clé*` / `$mot-clé$` : gardez les paires (syntaxe de surlignage SimpleLoc). N'ajoutez ni ne retirez d'astérisques.
- N'introduisez pas de `-`, `+`, `*`, `$` ASCII nouveaux dans les valeurs commençant par `#` ; utilisez `＋`, `－`, `＊`, `~`, `·` si nécessaire.
- `{InCombat:...|}` : compteur en combat ; gardez l'enveloppe, le `|` et les `\n` internes ; traduisez seulement le texte lisible et gardez les `{Calculated...:diff()}` imbriqués.

## 3. Termes officiels du jeu de base

### 3.1 Valeurs et états

| English | Français |
|---|---|
| Block | Armure |
| Energy | Énergie |
| Damage | Dégâts |
| Gold | Pièces d'or / or |
| HP | PV |
| Max HP | PV Max |
| Strength | Force |
| Dexterity | Dextérité |
| Weak | Affaibli |
| Vulnerable | Vulnérable |
| Frail | Fragilisé |
| Poison | Poison |
| Doom | Fatalité |
| Regen | Régénération |
| Plating | Blindage |
| Artifact | Artéfact |
| Thorns | Épines |
| Vigor | Vigueur |
| Ritual | Rituel |
| Buffer | Tampon |
| Intangible | Intangible |
| Smoggy | Enfumé |
| Shriek | Hurlement |
| Flutter | Battement d'ailes |
| Tainted | Souillure |
| Hardened Shell | Carapace endurcie |
| Constrict | Étreinte |
| Shrink | Rétrécissement |
| Disintegration | Désintégration |
| Hard to Kill | Dur à cuire |
| Fatal | Coup de grâce |
| Stun / Stunned | Étourdi |

### 3.2 Mots-clés de cartes

| English | Français |
|---|---|
| Exhaust | Épuisement |
| Ethereal | Éthéré |
| Innate | Inné |
| Retain | Retenue |
| Sly | Ruse |
| Unplayable | Injouable |
| Eternal | Éternel |

### 3.3 Types et raretés

| English | Français |
|---|---|
| Attack | Attaque |
| Skill | Compétence |
| Power | Pouvoir |
| Status | Statut |
| Curse | Malédiction |
| Quest | Quête |
| Basic | Basique |
| Common | Commun |
| Uncommon | Inhabituel |
| Rare | Rare |
| Ancient | Ancien |
| Token | Généré |
| Event | Événement |

### 3.4 Pioches et actions

| English | Français |
|---|---|
| Deck | Deck |
| Hand | Main |
| Draw Pile | Pioche |
| Discard Pile | Défausse |
| Exhaust Pile | Pile d'épuisement |
| Draw | Piocher |
| Discard | Défausser |
| Exhaust | Épuiser |
| Upgrade | Améliorer |
| Transform | Transformer |
| Enchant | Enchanter |
| Potion | Potion |
| Relic | Relique |
| Combat | Combat |
| Turn | Tour |
| Player | Joueur |
| Enemy | Ennemi |
| Monster | Monstre |
| Ally | Allié |
| Character | Personnage |
| Random | Aléatoire |
| Choose / Select | Choisir |
| Play | Jouer |
| Trigger | Déclencher |
| Cost | Coût |

### 3.5 Formules courantes

| English | Français |
|---|---|
| Deal X damage. | Infligez X dégâts. |
| Deal X damage to ALL enemies. | Infligez X dégâts à tous les ennemis. |
| Gain X Block. | Gagnez X d'[gold]Armure[/gold]. |
| Apply X Weak. | Appliquez [gold]Affaibli[/gold] (X). |
| Gain X Strength. | Gagnez X de [gold]Force[/gold]. |
| Lose X HP. | Perdez X PV. |
| Heal X HP. | Rendez X PV. |
| Gain X Max HP. | Gagnez X PV Max. |
| Draw X cards. | Piochez X cartes. |
| Discard X cards. | Défaussez X cartes. |
| Exhaust X cards. | Épuisez X cartes. |
| Add X cards to your Hand. | Ajoutez X cartes à votre [gold]Main[/gold]. |
| At the start of your turn. | Au début de votre tour. |
| At the end of your turn. | À la fin de votre tour. |
| At the start of combat. | Au début de chaque combat. |
| This turn. | Ce tour-ci. |
| This combat. | Pendant ce combat. |
| Whenever you ... | Chaque fois que vous ... |
| After you ... | Après avoir ... |
| For each ... | Pour chaque ... |
| Equal to ... | égal à ... |
| Up to X. | jusqu'à X. |
| Random enemy. | Un ennemi aléatoire. |
| ALL enemies. | Tous les ennemis. |
| ALL players. | Tous les joueurs. |
| Other players. | Les autres joueurs. |
| Play it for free. | Jouez-la sans coût. |
| It costs X less. | Son coût est réduit de X. |
| Double. | Doublez. |
| Instead. | À la place. |
| Permanently. | Définitivement. |

## 4. Termes propres au mod

| English | Français |
|---|---|
| Plague | Peste |
| Mastery | Maîtrise |
| Cadence | Cadence |
| Upbeat | Temps fort |
| Downbeat | Temps faible |
| Finale | Final |
| Melody | Mélodie |
| Echo | Écho |
| Premeditation | Préméditation |
| Weakpoint | Point faible |
| Loot | Butin |
| Tool | Outil |
| Stealth | Furtivité |
| Glory | Gloire |
| Tenacity | Ténacité |
| Aura | Aura |
| Vow | Vœu |
| Spell | Sort |
| Depletion | Tarissement |
| Wisdom | Sagesse |
| Hoard | Magot |
| Overdraft | Découvert |
| Finesse | Finesse |
| Other Color | Autre couleur |
| Non-Black | Non-noir |
| Any | Quiconque |
| Sachet | Sachet |
| Herb | Herbe |
| Blend Incense | Mélange d'encens |
| Free Blend | Mélange gratuit |
| Faith | Foi |
| Self-Transcendence | Dépassement de soi |
| Holy Light | Sainte Lumière |
| Enthrall | Fascination |
| Sforzando | Sforzando |
| Lento | Lento |
| Prestissimo | Prestissimo |
| Aeolian | Éolien |
| Modulation | Modulation |
| Undulation | Ondulation |
| Lingering Echo | Écho persistant |
| Rhapsody | Rhapsodie |
| Ensemble | Ensemble |
| Composition | Composition |
| Motif | Motif |
| Canon | Canon |

## 5. Personnages et couleurs

| English | Français |
|---|---|
| The Plague Doctor / Plague Doctor | Le Médecin de la Peste / Médecin de la Peste |
| The Bard / Bard | Le Barde / Barde |
| The Thief / Thief | Le Voleur / Voleur |
| The Paladin / Paladin | Le Paladin / Paladin |
| The Scholar / Scholar | L'Érudite / Érudite |
| Cyan | Cyan |
| Beige | Beige |
| Black | Noir |
| Gold | Or |
| Purple | Violet |

Pronoms (.pronounObject/.possessiveAdjective/.pronounPossessive/.pronounSubject) :
- he → il / him → lui / his → son/sa/ses / his (possessif) → le sien/la sienne/les siens/les siennes
- she → elle / her → elle / her → son/sa/ses / hers → le sien/la sienne/les siens/les siennes

## 6. Musique et érudition

- Composition, Rhapsodie, Ensemble, Canon, Motif, Écho, Modulation, Ondulation, Écho persistant, Chef d'orchestre, Chant de sirène, Solo, Incessant, Déferlante, Croche (Eighth Note), Noire (Quarter Note).
- Mana, Érudition, Astuce, Scriptorium, Polymorphie, Transcrire, Invisibilité, Pluie d'étoiles, Concentration, Panacée, Codex ancien, Livre interdit.

## 7. Noms et cohérence

- Un même nom anglais doit toujours recevoir le même nom français. Les cartes et pouvoirs de même nom doivent être identiques.
- Les noms cités dans les descriptions doivent correspondre exactement à `build/loc-fra/names.fra.json`.
- Titres de cartes : groupes nominaux courts.
- Conservez `+` dans les versions améliorées.
- Palette par personnage : Médecin de la Peste = Peste/Poison ; Barde = Cadence/Mélodie ; Voleur = Préméditation/Butin ; Paladin = Gloire/Vœu ; Érudite = Sort/Sagesse.

## 8. Exemples

| English | Français |
|---|---|
| `#Deal !D! damage.` | `Infligez !D! dégâts.` |
| `#Gain !B! [gold]Block[/gold].` | `Gagnez !B! d'[gold]Armure[/gold].` |
| `#Apply {PoisonPower:diff()} [gold]Poison[/gold] to *any* target.` | `Appliquez [gold]Poison[/gold] ({PoisonPower:diff()}) à *n'importe quelle* cible.` |
| `#Draw {Cards:diff()} cards.` | `Piochez {Cards:diff()} cartes.` |
| `#Gain {IfUpgraded:show:[EEE]|[EE]}.` | `Gagnez {IfUpgraded:show:[EEE]|[EE]}.` |
| `#Add [blue]{Cards}[/blue] [gold]{Cards:plural:Remedy|Remedies}[/gold] into your [gold]Hand[/gold].` | `Ajoutez [blue]{Cards}[/blue] [gold]{Cards:plural:Remède|Remèdes}[/gold] à votre [gold]Main[/gold].` |
| `At the start of your next turn, gain 1 [gold]Vulnerable[/gold].` | `Au début de votre prochain tour, appliquez [gold]Vulnérable[/gold] (1) à vous-même.` |
