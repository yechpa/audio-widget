# Audio widget for Linux

The widget shows the default audio output and microphone, along with the applications using them. It runs on Ubuntu and CachyOS with PipeWire (via `pipewire-pulse`) or PulseAudio.

## Installation

From the project folder, run `sh install.sh`. The script checks for Python 3.10 or newer, PySide6 and `pactl`. If any dependencies are missing, it prints the commands for you to run. Once all dependencies are available, it creates the **Widget audio** shortcut as a single file in `~/.local/share/applications` (or `$XDG_DATA_HOME/applications` if that variable is an absolute path).

| Distribution | Commands to run if dependencies are missing |
| --- | --- |
| Ubuntu 26.04 | `sudo apt install python3-pyside6.qtwidgets pulseaudio-utils` ([Ubuntu package](https://packages.ubuntu.com/resolute/python3-pyside6.qtwidgets)) |
| Ubuntu 22.04 or 24.04 | `sudo apt install python3-venv libxcb-cursor0 pulseaudio-utils`, then the commands below |
| CachyOS | `sudo pacman -S pyside6 libpulse` ([PySide6](https://archlinux.org/packages/extra/x86_64/pyside6/), [`pactl` in libpulse](https://archlinux.org/packages/extra/x86_64/libpulse/files/)) |

To install PySide6 in a virtual environment, run these commands from the project folder.

```sh
python3 -m venv .venv
.venv/bin/python -m pip install PySide6
PYTHON=.venv/bin/python sh install.sh
```

Once the dependencies are available, run `sh install.sh` again (or the last command above if you use the virtual environment) to create the **Widget audio** shortcut.

## Update and uninstall

Run the following command from the `linux/` folder of a fresh copy of the project. The copy can be on a network share.

```sh
sh deploy.sh
```

The script checks dependencies, stops the running widget and replaces the local copy at `~/.local/share/audio-widget` (or `$XDG_DATA_HOME/audio-widget` if the variable is an absolute path). It updates the application shortcut and any existing start-at-login shortcut, then starts the widget. Use `sh deploy.sh --no-start` to leave it stopped. If you use a virtual environment, set `PYTHON` to the absolute path of its Python executable in a stable local folder. Use `sh install.sh --check` to check dependencies without writing any files.

Run the following command from outside the installed folder to remove the widget and its saved position, opacity and language.

```sh
sh ~/.local/share/audio-widget/uninstall.sh --purge
```

Omit `--purge` to keep the settings. If you deployed with an absolute `XDG_DATA_HOME`, use it in the path to `uninstall.sh` and keep the same XDG settings you used for deployment.

Use these commands if you installed an older version before the deployment and uninstall scripts existed.

```sh
pkill -f 'm widgetaudio'
rm -f ~/.local/share/applications/widget-audio.desktop ~/.config/autostart/widget-audio.desktop
```

Then delete the old project folder. If you used absolute XDG paths, remove the shortcuts from those locations.

## Launching and using the widget

- Open **Widget audio** from the applications menu, or run `python3 -m widgetaudio` from the project folder. If you use the virtual environment, run `.venv/bin/python -m widgetaudio`.
- To pin the shortcut, find **Widget audio** in the applications menu, right-click it and choose **Add to Favorites** in GNOME or **Pin to Task Manager** in Plasma.
- Drag the widget’s background to move it. The widget remembers its position under X11 and XWayland.
- Click the device name or the `▾` next to **OUTPUT** or **INPUT** to open the list. The default device has a checkmark. Selecting a device, even if it is already checked, sets it as the default and attempts to move the corresponding active streams to it.
- Click `⚙` to open Sound settings. Click `✕` to close the widget.
- Right-click to choose **Quit**, adjust **Opacity** (100%, 80%, 65% or 50%) or check **Start at login**. The initial opacity is 80%. The widget displays at 100% opacity when you hover over it or open a menu.
- In the **Langue / Language** submenu of the right-click menu, choose **English** or **Français** to force the interface language. The default, **Automatic / Automatique**, uses French when the system is set to French and English otherwise.
- Automatic startup is off by default. If you created the shortcut with `install.sh` and move the project or its virtual environment, recreate the shortcut and, if enabled, clear and reselect **Start at login**.

## Known limitations

- `⚠` marks an active stream that uses a device other than the default. A stream can remain active even if you cannot hear any sound. A web app may appear under the browser’s name.
- Teams, Zoom and other applications can enforce their own device selection. Moving a stream may briefly interrupt the sound.
- In a Wayland session, the widget prefers XWayland if available. In native Wayland mode, the compositor manages placement, stacking and focus. Remembering the widget’s position and changing opacity depend on running under X11 or XWayland.
- The widget displays **pactl not found** if the command is missing. If a read fails, it keeps the last view it received and retries automatically.
