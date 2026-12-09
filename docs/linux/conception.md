# Widget audio pour Linux : conception

Version Linux du widget Windows (voir `../widget-audio/conception.md`). Cibles : Ubuntu (GNOME) et CachyOS (probablement KDE Plasma), PipeWire, sessions X11 et Wayland.

## Pourquoi
Voir en permanence quelle application utilise quel micro et quelle sortie, et pouvoir changer d'un clic, comme sur Windows.

## Objectifs
- Fenêtre sombre, sans bordure, toujours au premier plan, qui ne prend pas le focus, déplaçable, position mémorisée, croix `✕` qui ferme le programme.
- SORTIE et MICRO : nom du périphérique par défaut, puis les applications qui l'utilisent en ce moment (`● Brave`), avec `● App → Périphérique ⚠` si le flux est sur un autre périphérique que le défaut.
- `▾` / clic sur le nom : liste des périphériques ; en choisir un le met par défaut et déplace les flux actifs de ce sens vers lui (mon choix : « utiliser celui-ci maintenant »).
- `⚙` : ouvre les réglages Son du bureau (essais dans l'ordre : `gnome-control-center sound`, `systemsettings kcm_pulseaudio`, `pavucontrol`).
- Opacité 80 % au départ, 100 % au survol ou menu ouvert ; clic droit > Opacité 100/80/65/50, mémorisée.
- Mise à jour en 2 secondes au plus ; la fenêtre ne se fige jamais (lecture audio hors du fil de l'interface).
- Raccourci `.desktop` (épinglable) ; option « Lancer à l'ouverture de session » (fichier dans `~/.config/autostart`, décochée au départ).

## Hors périmètre
Volume, coupure du micro, historique, notifications. Pas de ligne « appels » (Linux n'a qu'un défaut par sens).

## À éviter
Écouter ou enregistrer du son, utiliser le réseau, demander root, changer un réglage sans clic de l'utilisateur, afficher plusieurs fenêtres (instance unique).

## Approches
1. Python + GTK3 : rien à installer sur Ubuntu, rendu étranger sous KDE.
2. **Python + Qt (PySide6), choisi** : rendu naturel sous KDE, installation de Qt nécessaire sous Ubuntu.
3. Extension GNOME + widget Plasma : deux programmes.

## Décisions
- **Plateforme graphique :** le programme demande XWayland (`QT_QPA_PLATFORM=xcb`) quand il est disponible, sinon le mode natif ; Wayland natif interdit premier plan et position. Mon choix.
- **Audio :** commandes `pactl` (compatibles PipeWire) avec sortie JSON : `-f json list sinks|sources|sink-inputs|source-outputs`, `get-default-sink`, `get-default-source`, `set-default-sink|source`, `move-sink-input`, `move-source-output`. Délai de 2 s par appel. Exclus : sources « monitor », flux en pause (`corked`), flux de mesure de pavucontrol.
- **Nom d'application :** propriétés du flux `application.name`, sinon `application.process.binary`, sinon « Flux N » ; table d'alias (`ms-teams`/`teams` → Teams, `whatsapp` → WhatsApp, `brave-browser`/`brave` → Brave, `google-chrome`/`chrome` → Chrome, `firefox` → Firefox).
- **Code :** `widgetaudio/model.py` (règles, noms, opacité, placement, sans dépendance), `pactl.py` (lecture et commandes), `ui.py` (Qt), `__main__.py`. Tests `unittest` sur ce qui ne dépend ni de Qt ni de `pactl`, exécutables sous Windows ; le reste est vérifié à la main sur Ubuntu et CachyOS.
- **Installation :** `install.sh` (vérifie Python 3.10+ et PySide6 et dit la commande à lancer sinon, installe le raccourci `.desktop`) ; paquets à confirmer sur chaque distribution.

## Limites connues
- Une application qui impose son propre périphérique (Teams, Zoom) peut ne pas suivre le défaut.
- Déplacer un flux en cours peut couper brièvement le son.
- « Utilise » = flux ouvert et non en pause.

## Vérification (à la main, sur les deux machines)
Défauts affichés = `pactl get-default-sink/source` ; lecture d'une vidéo : l'application apparaît en SORTIE ; appel ou enregistrement : en MICRO ; changement de périphérique depuis la liste ; `⚙` ; fermeture et relance par le raccourci ; fenêtre toujours visible en X11 et en Wayland.

## Laissé au développeur
Couleurs, tailles, organisation interne, messages d'erreur.
