"""Launch one audio widget in the current user's desktop session."""

import os
import sys
from pathlib import Path
from string import Template

from .i18n import load_language, resolve_language, t


DESKTOP_FILE = "widget-audio.desktop"


def _desktop_string(value: str) -> str:
    return (
        value.replace("\\", "\\\\")
        .replace("\n", r"\n")
        .replace("\r", r"\r")
        .replace("\t", r"\t")
        .replace(" ", r"\s")
    )


def desktop_entry() -> str:
    project = Path(__file__).resolve().parent.parent
    # Exec uses both command-line quoting and desktop-entry string escaping.
    executable = sys.executable.replace("%", "%%")
    quoted = "".join("\\" + char if char in '\\"`$' else char for char in executable)
    template = Template((project / DESKTOP_FILE).read_text(encoding="utf-8"))
    return template.substitute(
        python=_desktop_string(f'"{quoted}"'), project=_desktop_string(str(project))
    )


def main() -> int:
    if os.environ.get("WAYLAND_DISPLAY") and not os.environ.get("QT_QPA_PLATFORM"):
        os.environ["QT_QPA_PLATFORM"] = "xcb;wayland" if os.environ.get("DISPLAY") else "wayland"

    from PySide6.QtCore import QLockFile, QStandardPaths
    from PySide6.QtWidgets import QApplication

    from .ui import AudioWidget

    language_setting = load_language()
    lang = resolve_language(language_setting, os.environ)
    runtime = QStandardPaths.writableLocation(QStandardPaths.StandardLocation.RuntimeLocation)
    if not runtime:
        print(t(lang, "runtime_missing"), file=sys.stderr)
        return 1
    lock = QLockFile(str(Path(runtime) / "widgetaudio.lock"))
    lock.setStaleLockTime(0)
    if not lock.tryLock(0):
        if lock.error() == QLockFile.LockError.LockFailedError:
            return 0
        print(t(lang, "lock_failed"), file=sys.stderr)
        return 1

    try:
        app = QApplication(sys.argv)
        app.setApplicationName(t(lang, "title"))
        app.setDesktopFileName(Path(DESKTOP_FILE).stem)
        app.setQuitOnLastWindowClosed(False)
        widget = AudioWidget(app, DESKTOP_FILE, desktop_entry, language_setting=language_setting)
        try:
            widget.show()
            return app.exec()
        finally:
            widget.finish_audio()
    finally:
        lock.unlock()


if __name__ == "__main__":
    sys.exit(main())
