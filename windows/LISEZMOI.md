# Widget audio

- Double-cliquez sur `bin\WidgetAudio.exe` pour lancer le widget.
- Faites glisser le widget à la souris pour le déplacer. Sa position est mémorisée.
- Cliquez sur le nom du périphérique ou sur `▾` à côté de « SORTIE » ou de « MICRO » pour afficher les périphériques actifs. Le périphérique par défaut est coché. Choisir un périphérique, y compris celui déjà coché, l’applique aux rôles Console, Multimédia et Communications.
- Cliquez sur la roue dentée `⚙` en haut à droite pour ouvrir le panneau Son de Windows.
- Cliquez sur la croix `✕` en haut à droite pour le fermer.
- Faites un clic droit sur le widget pour ouvrir le menu. Vous pouvez choisir « Quitter » ou cocher « Lancer au démarrage de Windows ». Si vous cochez cette option, laissez ensuite `WidgetAudio.exe` au même emplacement.
- Dans le menu du clic droit, « Opacité » permet de choisir 100 %, 80 %, 65 % ou 50 %. Le widget mémorise le choix et s’affiche à 100 % au survol ou quand un menu est ouvert. L’opacité initiale est de 80 %.
- Dans le sous-menu « Langue / Language » du clic droit, choisissez « English » ou « Français » pour imposer la langue de l’interface. Par défaut, « Automatique / Automatic » affiche le widget en français si Windows est en français, et en anglais sinon.

La ligne « appels » n’apparaît, avec `⚠`, que si le périphérique de communication diffère du périphérique par défaut. À côté d’une application, il indique qu’elle utilise un autre périphérique que ces deux-là.

## Limites connues

- Une application affichée a ouvert le périphérique, même si aucun son n’est audible.
- Teams et Zoom peuvent choisir leur propre micro ou leur propre sortie audio.
- Une application web comme WhatsApp Web apparaît sous le nom du navigateur. Certaines applications peuvent apparaître sous un nom technique comme WebView2.

Pour recompiler le widget, lancez `build.cmd` depuis le dossier du projet.

## Rouvrir depuis la barre des tâches

Clic droit sur `bin\WidgetAudio.exe`, « Afficher plus d’options », puis « Épingler à la barre des tâches ». Si le dossier du widget est déplacé, il faut l’épingler de nouveau.
