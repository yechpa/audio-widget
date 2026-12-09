# Audio widget

- Double-click `bin\WidgetAudio.exe` to launch the widget.
- Drag the widget with the mouse to move it. The widget remembers its position.
- Click the device name or the `▾` next to **OUTPUT** or **INPUT** to see the active devices. The default device has a checkmark. Selecting a device, including the one already checked, applies it to the Console, Multimedia and Communications roles.
- Click the gear `⚙` in the upper right to open Windows Sound settings.
- Click the cross `✕` in the upper right to close the widget.
- Right-click the widget to open the menu. You can choose **Quit** or check **Start with Windows**. If you enable this option, keep `WidgetAudio.exe` in the same location.
- In the right-click menu, **Opacity** lets you choose 100%, 80%, 65% or 50%. The widget remembers your choice and displays at 100% opacity when you hover over it or open a menu. The initial opacity is 80%.
- In the **Langue / Language** submenu of the right-click menu, choose **English** or **Français** to force the interface language. The default, **Automatic / Automatique**, uses French when Windows is set to French and English otherwise.

The **calls** line appears with `⚠` only when the communications device differs from the default device. Next to an application, the symbol indicates that the app uses a device other than either of those two.

## Install, update, uninstall

Run these commands from the `windows` folder. They work on Windows 11 without administrator rights.

- Run `deploy.cmd` to build and install the widget in `%LOCALAPPDATA%\AudioWidget` for your account. The script adds **Widget audio** to the Start menu and opens the widget. Use `deploy.cmd /nostart` to leave it closed.
- Run `deploy.cmd` again to update. If you’ve enabled **Start with Windows**, the script updates that entry to point to the installed copy. Use the widget’s right-click menu to change that setting.
- Run `uninstall.cmd` to remove the installed copy, Start menu shortcut and startup entry. Use `uninstall.cmd /purge` to also delete the saved position, opacity and language from `%APPDATA%\WidgetAudio`.

If you launched `bin\WidgetAudio.exe` manually, close it before running `deploy.cmd` so the compiler can replace that file.

Use `deploy.cmd /?` or `uninstall.cmd /?` for help.

Run `tests\scripts-smoke.cmd` to check installation, update, a failed build, startup entry handling, removal, purge and repeated removal. It uses a stub executable, temporary folders and a disposable Run key under `HKCU\Software\AudioWidgetTest`. If registry writes are blocked, it reports that and continues with the file and shortcut checks.

`AUDIO_WIDGET_START_MENU` overrides the user’s Programs folder and `AUDIO_WIDGET_RUN_KEY` overrides `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Set `AUDIO_WIDGET_EXE` to supply an executable to `deploy.cmd` and bypass the build.

## Known limitations

- An application listed in the widget has opened the device, even if you cannot hear any sound.
- Teams and Zoom can choose their own microphone or audio output.
- A web app such as WhatsApp Web appears under the browser’s name. Some applications may appear under a technical name such as WebView2.

To rebuild the widget, run `build.cmd` from the project folder.

## Reopen from the taskbar

Right-click `bin\WidgetAudio.exe`, choose **Show more options**, then **Pin to taskbar**. If you move the widget folder, pin it again.
