# audio-widget

Petit widget toujours au premier plan qui montre la **sortie** et l'**entrée** audio utilisées par défaut, et quelles applications s'en servent en ce moment. Il permet aussi de changer le périphérique par défaut d'un clic.

Né d'un problème courant : après un appel Teams avec un casque, un appel WhatsApp part sur le mauvais micro, sans qu'on sache lequel.

- `● App` : l'application utilise le périphérique par défaut. `● App → Périphérique ⚠` : elle en utilise un autre.
- `▾` : choisir un périphérique (Windows : tous les rôles, appels compris ; Linux : défaut et flux en cours).
- `⚙` : ouvre les réglages Son du système. `✕` : ferme le widget.
- Semi-transparent (80 % par défaut, opaque au survol), déplaçable, position mémorisée.

| Plateforme | Dossier | Technique |
|---|---|---|
| Windows 11 | [`windows/`](windows) | C# (.NET Framework 4, compilé avec le `csc.exe` fourni), Core Audio |
| Ubuntu, CachyOS et autres bureaux PipeWire/PulseAudio (GNOME, KDE ; X11 et Wayland via XWayland) | [`linux/`](linux) | Python 3.10+, PySide6, `pactl` |

Chaque dossier a son `LISEZMOI.md` avec la compilation ou l'installation. Conceptions et plans : [`docs/`](docs).

## Limites
- « Utilise » veut dire que l'application a ouvert le périphérique, pas qu'on entend du son.
- Certaines applications (Teams, Zoom) choisissent leur périphérique et peuvent ignorer le défaut.
- Sous Windows, le changement de périphérique passe par une interface non documentée (`IPolicyConfig`) : une mise à jour de Windows pourrait la casser.
- Aucun son n'est enregistré ni écouté, rien n'est envoyé sur le réseau.

## Licence
GPL-3.0, voir [`LICENSE`](LICENSE).
