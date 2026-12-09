# Widget audio pour Linux

Le widget affiche la sortie et le micro par défaut ainsi que les applications qui les utilisent. Il fonctionne sous Ubuntu et CachyOS avec PipeWire (via `pipewire-pulse`) ou PulseAudio.

## Installation

Depuis le dossier du projet, lancez `sh install.sh`. Le script vérifie Python 3.10 ou plus récent, PySide6 et `pactl`. S’il manque quelque chose, il affiche les commandes à exécuter, sans rien installer lui-même. Sinon, il crée le raccourci **Widget audio** (un seul fichier, dans `~/.local/share/applications`, ou `$XDG_DATA_HOME/applications` si cette variable est un chemin absolu).

| Distribution | Commandes à exécuter si les dépendances manquent |
| --- | --- |
| Ubuntu 26.04 | `sudo apt install python3-pyside6.qtwidgets pulseaudio-utils` ([paquet Ubuntu](https://packages.ubuntu.com/resolute/python3-pyside6.qtwidgets)) |
| Ubuntu 22.04 ou 24.04 | `sudo apt install python3-venv libxcb-cursor0 pulseaudio-utils`, puis les commandes ci-dessous |
| CachyOS | `sudo pacman -S pyside6 libpulse` ([PySide6](https://archlinux.org/packages/extra/x86_64/pyside6/), [`pactl` dans libpulse](https://archlinux.org/packages/extra/x86_64/libpulse/files/)) |

Pour installer PySide6 dans un environnement virtuel, exécutez ces commandes depuis le dossier du projet.

```sh
python3 -m venv .venv
.venv/bin/python -m pip install PySide6
PYTHON=.venv/bin/python sh install.sh
```

Une fois les dépendances disponibles, relancez `sh install.sh` (ou la dernière commande ci-dessus avec l’environnement virtuel) pour créer le raccourci **Widget audio**.

## Lancement et utilisation

- Ouvrez **Widget audio** depuis le menu des applications, ou lancez `python3 -m widgetaudio` depuis le dossier du projet. Si vous utilisez l’environnement virtuel, lancez `.venv/bin/python -m widgetaudio`.
- Pour épingler le raccourci, cherchez **Widget audio** dans le menu des applications, faites un clic droit et choisissez **Ajouter aux favoris** dans GNOME ou **Épingler au gestionnaire de tâches** dans Plasma.
- Faites glisser le fond du widget pour le déplacer. La position est mémorisée sous X11 et XWayland.
- Cliquez sur le nom ou sur `▾` à côté de **SORTIE** ou de **MICRO** pour ouvrir la liste. Le périphérique par défaut est coché. Choisir un périphérique, même déjà coché, le définit comme périphérique par défaut et tente d’y déplacer les flux actifs correspondants.
- Cliquez sur `⚙` pour ouvrir les réglages Son. Cliquez sur `✕` pour fermer le widget.
- Faites un clic droit pour choisir **Quitter**, régler l’**Opacité** (100, 80, 65 ou 50 %) ou cocher **Lancer à l'ouverture de session**. L’opacité initiale est de 80 %. Le widget passe à 100 % au survol et lorsqu’un menu est ouvert.
- Dans le sous-menu **Langue / Language** du clic droit, choisissez **English** ou **Français** pour imposer la langue de l’interface. Par défaut, **Automatique / Automatic** affiche le widget en français si le système est en français, et en anglais sinon.
- Le démarrage automatique est désactivé au départ. Si vous déplacez le projet ou son environnement virtuel, recréez le raccourci et décochez puis recochez la case de démarrage automatique si elle était activée.

## Limites connues

- `⚠` signale un flux actif qui utilise un autre périphérique que celui par défaut. Un flux peut rester actif sans qu’aucun son ne soit audible. Une application web peut apparaître sous le nom du navigateur.
- Teams, Zoom et d’autres applications peuvent imposer leur propre périphérique. Le déplacement d’un flux peut couper brièvement le son.
- Dans une session Wayland, le widget préfère XWayland s’il est disponible. En mode Wayland natif, le compositeur gère le placement, le premier plan et le focus. La position mémorisée et l’opacité dépendent du mode X11/XWayland.
- Le widget affiche « pactl introuvable » si la commande est absente. En cas d’erreur de lecture, il conserve la dernière vue reçue et réessaie automatiquement.
