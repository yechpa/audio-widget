# audio-widget

A small always-on-top widget that shows which audio **output** and **input** your system uses by default, and which applications are using them right now. It can also switch the default device with one click.

Born from a common problem: after a Teams call on a headset, a WhatsApp call ends up on the wrong microphone, and nothing tells you which one.

![The widget on Windows, showing the default output and input and the application using them](docs/images/widget-windows.png)

When an application uses a device other than the default, the row gets a warning:

```text
┌─────────────────────────────────────────────┐
│ OUTPUT  Headphones (Example)  ▾   ⚙   ✕     │
│   ● brave                                   │
├─────────────────────────────────────────────┤
│ INPUT   Microphone (USB PnP Audio Device) ▾ │
│   ● WhatsApp → Microphone (Built-in)   ⚠    │
└─────────────────────────────────────────────┘
```

- `● App` : the application uses the default device. `● App → Device ⚠` : it uses another one.
- `▾` : pick a device (Windows: all roles incl. communications; Linux: default + running streams).
- `⚙` : open the system sound settings. `✕` : close.
- Semi-transparent (80 % by default, opaque on hover), draggable, remembers its position.

The interface is available in English and French. By default, the widget uses French on French-language systems and English on all others. Right-click the widget and open **Langue / Language** to choose **English**, **Français**, or **Automatic / Automatique** for automatic selection.

| Platform | Build and installation guides | Stack |
|---|---|---|
| Windows 11 | [English](windows/README.md) · [Français](windows/LISEZMOI.md) | C# (.NET Framework 4, built with the bundled `csc.exe`), Core Audio |
| Ubuntu, CachyOS and other PipeWire/PulseAudio desktops (GNOME, KDE; X11 and Wayland through XWayland) | [English](linux/README.md) · [Français](linux/LISEZMOI.md) | Python 3.10+, PySide6, `pactl` |

Design notes and plans are in [`docs/`](docs).

## Limits
- "Uses" means the application opened the device, not that sound is audible.
- Some apps (Teams, Zoom) choose their own device and may ignore the default.
- Windows uses an undocumented interface (`IPolicyConfig`) to switch devices; a Windows update could break it.
- No audio is recorded or listened to, nothing is sent over the network.

## License
GPL-3.0. See [`LICENSE`](LICENSE).
