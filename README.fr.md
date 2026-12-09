# audio-widget

Petit widget toujours au premier plan qui montre la **sortie** et l'**entrée** audio utilisées par défaut, et quelles applications s'en servent en ce moment. Il permet aussi de changer le périphérique par défaut d'un clic.

Né d'un problème courant : après un appel Teams avec un casque, un appel WhatsApp part sur le mauvais micro, sans qu'on sache lequel.

![Le widget sous Windows : sortie et entrée par défaut, et l'application qui les utilise](docs/images/widget-windows.png)

Quand une application utilise un autre périphérique que le défaut, la ligne porte un avertissement :

```text
┌─────────────────────────────────────────────┐
│ SORTIE  Headphones (Example)  ▾   ⚙   ✕     │
│   ● brave                                   │
├─────────────────────────────────────────────┤
│ MICRO   Microphone (USB PnP Audio Device) ▾ │
│   ● WhatsApp → Microphone (Built-in)   ⚠    │
└─────────────────────────────────────────────┘
```

- `● App` : l'application utilise le périphérique par défaut. `● App → Périphérique ⚠` : elle en utilise un autre.
- `▾` : choisir un périphérique (Windows : tous les rôles, appels compris ; Linux : défaut et flux en cours).
- `⚙` : ouvre les réglages Son du système. `✕` : ferme le widget.
- Semi-transparent (80 % par défaut, opaque au survol), déplaçable, position mémorisée.

L’interface est disponible en français et en anglais. Par défaut, le widget s’affiche en français si le système est en français, et en anglais sinon. Faites un clic droit sur le widget et ouvrez **Langue / Language** pour choisir **English**, **Français** ou **Automatique / Automatic** pour rétablir la sélection automatique.

| Plateforme | Guides de compilation et d’installation | Technique |
|---|---|---|
| Windows 11 | [Français](windows/LISEZMOI.md) · [English](windows/README.md) | C# (.NET Framework 4, compilé avec le `csc.exe` fourni), Core Audio |
| Ubuntu, CachyOS et autres bureaux PipeWire/PulseAudio (GNOME, KDE ; X11 et Wayland via XWayland) | [Français](linux/LISEZMOI.md) · [English](linux/README.md) | Python 3.10+, PySide6, `pactl` |

Les notes de conception et les plans se trouvent dans [`docs/`](docs).

## Limites
- « Utilise » veut dire que l'application a ouvert le périphérique, pas qu'on entend du son.
- Certaines applications (Teams, Zoom) choisissent leur périphérique et peuvent ignorer le défaut.
- Sous Windows, le changement de périphérique passe par une interface non documentée (`IPolicyConfig`) : une mise à jour de Windows pourrait la casser.
- Aucun son n'est enregistré ni écouté, rien n'est envoyé sur le réseau.

## Licence
GPL-3.0, voir [`LICENSE`](LICENSE).
