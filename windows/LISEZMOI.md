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

## Installer, mettre à jour et désinstaller

Lancez ces commandes depuis le dossier `windows`. Elles fonctionnent sous Windows 11 sans droits d’administration.

- Lancez `deploy.cmd` pour compiler et installer le widget dans `%LOCALAPPDATA%\AudioWidget` pour votre compte. Le script ajoute **Widget audio** au menu Démarrer et ouvre le widget. Utilisez `deploy.cmd /nostart` pour le laisser fermé.
- Relancez `deploy.cmd` pour mettre le widget à jour. Si vous avez activé « Lancer au démarrage de Windows », le script fait pointer cette entrée vers la copie installée. Pour modifier ce réglage, faites un clic droit sur le widget.
- Lancez `uninstall.cmd` pour supprimer la copie installée, le raccourci du menu Démarrer et l’entrée de démarrage. Utilisez `uninstall.cmd /purge` pour effacer aussi la position, l’opacité et la langue enregistrées dans `%APPDATA%\WidgetAudio`.

Si vous avez lancé `bin\WidgetAudio.exe` manuellement, fermez-le avant d’exécuter `deploy.cmd` pour que le compilateur puisse remplacer ce fichier.

Utilisez `deploy.cmd /?` ou `uninstall.cmd /?` pour afficher l’aide.

Lancez `tests\scripts-smoke.cmd` pour vérifier l’installation, la mise à jour, l’échec d’une compilation, la gestion de l’entrée de démarrage, la désinstallation, la purge et la répétition de la désinstallation. Le test utilise un exécutable factice, des dossiers temporaires et une clé Run temporaire sous `HKCU\Software\AudioWidgetTest`. Si l’écriture dans le registre est bloquée, le test le signale et poursuit les vérifications sur les fichiers et le raccourci.

`AUDIO_WIDGET_START_MENU` permet de choisir un autre dossier de programmes et `AUDIO_WIDGET_RUN_KEY` une autre clé que `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Définissez `AUDIO_WIDGET_EXE` pour fournir un exécutable à `deploy.cmd` et passer l’étape de compilation.

## Limites connues

- Une application affichée a ouvert le périphérique, même si aucun son n’est audible.
- Teams et Zoom peuvent choisir leur propre micro ou leur propre sortie audio.
- Une application web comme WhatsApp Web apparaît sous le nom du navigateur. Certaines applications peuvent apparaître sous un nom technique comme WebView2.

Pour recompiler le widget, lancez `build.cmd` depuis le dossier du projet.

## Rouvrir depuis la barre des tâches

Clic droit sur `bin\WidgetAudio.exe`, « Afficher plus d’options », puis « Épingler à la barre des tâches ». Si le dossier du widget est déplacé, il faut l’épingler de nouveau.
