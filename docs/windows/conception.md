# Widget audio : conception

## Pourquoi
Avec le casque et Teams, puis un appel WhatsApp, le micro change ou ne marche plus, sans qu'on voie lequel est utilisé. Le widget doit montrer en permanence quelle application utilise quel micro et quelle sortie.

## Objectifs
- Afficher la sortie et le micro par défaut de Windows.
- Afficher la sortie et le micro de communication seulement s'ils diffèrent du défaut (modifié après essai).
- Afficher, sous chaque rubrique, les applications qui utilisent un périphérique en ce moment, et lequel.
- Signaler par `⚠` une application sur un périphérique différent des deux défauts, et un défaut de communication différent du défaut.
- Se mettre à jour seul, en 2 secondes au plus.

## Hors périmètre (première version)
- Changer de périphérique, couper le micro, régler le volume.
- Historique des changements, notifications.

## À éviter
- Enregistrer ou écouter du son, utiliser le réseau.
- Demander les droits administrateur ou une installation.
- Gêner : voler le focus, prendre trop de place, consommer du processeur de façon visible.

## Contraintes
- Windows 11. Pas de SDK .NET : compilation avec le `csc.exe` du .NET Framework 4 déjà présent (donc C# 5).
- Un seul fichier `.exe`.

## Approches envisagées
1. **Programme C# sur mesure (choisi)** : un `.exe` sans installation ; l'accès à l'audio Windows est plus long à écrire.
2. Script Python : plus rapide à écrire, mais demande des bibliothèques.
3. Outil existant (EarTrumpet, SoundSwitch) : rien à développer, mais pas la vue voulue.

## Fonctionnement
- Petite fenêtre sombre, toujours au premier plan, déplaçable à la souris, position mémorisée.
- Croix `✕` en haut à droite : ferme le widget et arrête le programme (par exemple pendant un film). On le rouvre en relançant le `.exe`.
- Clic droit : « Lancer au démarrage de Windows » (désactivé au départ) et « Quitter ».
- Lecture de l'audio Windows (Core Audio) toutes les secondes : périphériques par défaut et sessions actives de chaque périphérique.

```text
┌──────────────────────────────────────┐
│                                    ✕ │
│ SORTIE  Headphones (Example)         │
│   appels : Headset (Example H-F)  ⚠  │
│   ● Teams                            │
├──────────────────────────────────────┤
│ MICRO   USB PnP Audio Device         │
│   appels : USB PnP Audio Device      │
│   ● WhatsApp → Realtek (intégré)  ⚠  │
└──────────────────────────────────────┘
```

## Limites connues
- « Utilise » signifie que l'application a ouvert le périphérique, pas qu'on entend du son.
- Le nom affiché vient du processus. WhatsApp ou Teams peuvent apparaître sous un composant technique (par exemple WebView2) : il faudra remonter à l'application d'origine, et le vérifier sur un vrai appel.

## Vérification
- Changer le défaut dans les réglages Windows : le widget suit.
- Débrancher le micro USB : le widget suit, sans planter.
- Passer un appel d'essai Teams puis WhatsApp : la bonne application apparaît avec le bon micro.

## Laissé au développeur
Couleurs, tailles, abréviation des noms longs, organisation du code.

## Version 2 (validée) : changer de périphérique, transparence, panneau Son
Remplace « Hors périmètre » pour le changement de périphérique (couper le micro et régler le volume restent hors périmètre).

### Approches
1. **Changement direct dans le widget (choisi)** : interface Windows non documentée `IPolicyConfig`, répandue ; une mise à jour de Windows peut la casser, un EDR peut la signaler.
2. Boutons vers les panneaux Windows seulement : sans risque, mais réglage à la main.
Écarté : outil externe à télécharger.

### Comportement
- `▾` à côté du nom en SORTIE et en MICRO (clic sur le nom ou le `▾`) : liste des périphériques actifs de ce sens, l'actuel coché.
- Choisir un périphérique le règle pour les rôles Console (0), Multimédia (1) et Communications (2). Choisir l'actuel est permis et réaligne les trois.
- Échec du changement : message court, le widget continue.
- `⚙` à gauche de la croix : lance `control.exe "mmsys.cpl,,1"` (chemin complet de System32), avec infobulle « Ouvrir le panneau Son ».
- Opacité 80 % au départ, 100 % au survol ou quand un menu est ouvert. Clic droit > « Opacité » : 100, 80, 65, 50 %, choix mémorisé dans `%APPDATA%\WidgetAudio\`.
- Les menus ne volent toujours pas le focus.

### À éviter
Changer un réglage sans clic de l'utilisateur.
