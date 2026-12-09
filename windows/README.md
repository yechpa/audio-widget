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

## Known limitations

- An application listed in the widget has opened the device, even if you cannot hear any sound.
- Teams and Zoom can choose their own microphone or audio output.
- A web app such as WhatsApp Web appears under the browser’s name. Some applications may appear under a technical name such as WebView2.

To rebuild the widget, run `build.cmd` from the project folder.

## Reopen from the taskbar

Right-click `bin\WidgetAudio.exe`, choose **Show more options**, then **Pin to taskbar**. If you move the widget folder, pin it again.
