"""Non-activating Qt widget and its background audio worker."""

import os
import shutil
from collections.abc import Callable
from html import escape
from pathlib import Path

from PySide6.QtCore import QEvent, QIODevice, QObject, QPoint, QProcess, QSaveFile, Qt, QThread, QTimer, Signal, Slot
from PySide6.QtGui import (
    QCloseEvent,
    QContextMenuEvent,
    QEnterEvent,
    QGuiApplication,
    QMouseEvent,
    QResizeEvent,
    QScreen,
)
from PySide6.QtWidgets import (
    QApplication,
    QFrame,
    QHBoxLayout,
    QLabel,
    QPushButton,
    QScrollArea,
    QSizePolicy,
    QVBoxLayout,
    QWidget,
)

from . import pactl
from .i18n import LANGUAGE_SETTINGS, config_home, load_language, resolve_language, save_language, t
from .model import (
    Section,
    Snapshot,
    build_view,
    choose_position,
    keep_close_visible,
    parse_opacity,
    sound_settings_commands,
)


_STYLE = """
QWidget#widgetAudio { background: #1c1f25; }
QLabel, QPushButton { color: #f0f2f6; }
QLabel#heading { color: #b5becb; font-weight: bold; }
QLabel#warning { color: #ffad4a; }
QFrame#rule { background: #3a404b; }
QFrame#menu { background: #272c35; border-radius: 4px; }
QScrollArea { background: transparent; border: 0; }
QPushButton { background: transparent; border: 0; padding: 2px 4px; }
QPushButton#caption { text-align: left; }
QPushButton:hover { background: #373f4b; border-radius: 3px; }
QPushButton:disabled { color: #a4abba; }
"""

_AUDIO_ERRORS = (pactl.PactlError, OSError, ValueError, KeyError, TypeError, AttributeError)


class AudioWorker(QObject):
    snapshot_ready = Signal(object, str)
    change_done = Signal(bool)
    settings_done = Signal(bool)

    @staticmethod
    def _run(args: list[str]) -> str:
        if QThread.currentThread().isInterruptionRequested():
            raise InterruptedError
        return pactl.system_runner(args)

    @Slot()
    def read(self) -> None:
        try:
            snapshot = pactl.read_snapshot(self._run)
        except pactl.PactlMissing:
            self.snapshot_ready.emit(None, "pactl_missing")
        except _AUDIO_ERRORS:
            self.snapshot_ready.emit(None, "audio_unavailable")
        else:
            self.snapshot_ready.emit(snapshot, "")

    @Slot(bool, str)
    def change_device(self, is_input: bool, device_id: str) -> None:
        try:
            success = pactl.set_default(self._run, is_input, device_id)
        except _AUDIO_ERRORS:
            success = False
        self.change_done.emit(success)

    @Slot()
    def open_settings(self) -> None:
        if QThread.currentThread().isInterruptionRequested():
            return
        commands = sound_settings_commands(
            os.environ.get("XDG_CURRENT_DESKTOP", ""), which=shutil.which
        )
        for program, *args in commands:
            started, _ = QProcess.startDetached(program, args)
            if started:
                self.settings_done.emit(True)
                return
        self.settings_done.emit(False)


def _read_setting(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8").strip()
    except (OSError, UnicodeError):
        return ""


def _write_setting(path: Path, text: str) -> bool:
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
    except OSError:
        return False
    data = text.encode("utf-8")
    file = QSaveFile(str(path))
    return file.open(QIODevice.OpenModeFlag.WriteOnly) and file.write(data) == len(data) and file.commit()


class ElidedLabel(QLabel):
    def __init__(self, text: str = "") -> None:
        super().__init__()
        self.setTextFormat(Qt.TextFormat.PlainText)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        self.set_caption(text)

    def set_caption(self, text: str) -> None:
        self._caption = text
        visible = self.fontMetrics().elidedText(text, Qt.TextElideMode.ElideRight, self.width())
        self.setText(visible)
        self.setToolTip(f"<qt>{escape(text)}</qt>" if visible != text else "")

    def resizeEvent(self, event: QResizeEvent) -> None:
        super().resizeEvent(event)
        self.set_caption(self._caption)


class CaptionButton(QPushButton):
    def __init__(self, text: str = "", suffix: str = "") -> None:
        super().__init__()
        self._suffix = suffix
        self.setObjectName("caption")
        self.setFocusPolicy(Qt.FocusPolicy.NoFocus)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Fixed)
        self.set_caption(text)

    def set_caption(self, text: str) -> None:
        self._caption = text
        metrics = self.fontMetrics()
        width = max(0, self.width() - 10 - metrics.horizontalAdvance(self._suffix))
        visible = metrics.elidedText(text, Qt.TextElideMode.ElideRight, width)
        self.setText(visible.replace("&", "&&") + self._suffix)
        self.setAccessibleName(text)
        self.setToolTip(f"<qt>{escape(text)}</qt>" if visible != text else "")

    def resizeEvent(self, event: QResizeEvent) -> None:
        super().resizeEvent(event)
        self.set_caption(self._caption)


class AudioWidget(QWidget):
    read_requested = Signal()
    change_requested = Signal(bool, str)
    settings_requested = Signal()

    def __init__(
        self,
        app: QApplication,
        desktop_file: str,
        desktop_entry: Callable[[], str],
        *,
        language_setting: str | None = None,
    ) -> None:
        flags = Qt.WindowType
        super().__init__(
            None, flags.Tool | flags.FramelessWindowHint | flags.WindowStaysOnTopHint | flags.WindowDoesNotAcceptFocus
        )
        self.setAttribute(Qt.WidgetAttribute.WA_ShowWithoutActivating)
        self.setAttribute(Qt.WidgetAttribute.WA_AlwaysShowToolTips)
        self.setFocusPolicy(Qt.FocusPolicy.NoFocus)
        self.setObjectName("widgetAudio")
        self.setStyleSheet(_STYLE)
        self.setFixedWidth(340)

        self._language_setting = load_language() if language_setting is None else language_setting
        self._lang = resolve_language(self._language_setting, os.environ)
        config = config_home()
        self._config = config / "widgetaudio"
        self._autostart = config / "autostart" / desktop_file
        self._desktop_entry = desktop_entry
        self._opacity = parse_opacity(_read_setting(self._config / "opacity"))
        self._native_wayland = app.platformName().startswith("wayland")
        self._hovered = False
        self._drag_offset: QPoint | None = None
        self._menu: QFrame | None = None
        self._menu_name = ""
        self._read_error = ""
        self._action_status = ""
        self._status_text = ""
        self._reading = self._changing = self._closing = False
        self._view: list[Section] = []
        self._snapshot = Snapshot(None, None, [], [], [])

        outer = QVBoxLayout(self)
        outer.setContentsMargins(10, 8, 10, 8)
        outer.setSpacing(4)
        self._close = self._icon_button("✕", self.close)
        self._gear = self._icon_button("⚙", self._open_settings)
        self._headings = [QLabel(), QLabel()]
        self._device_buttons = [CaptionButton(suffix="  ▾"), CaptionButton(suffix="  ▾")]
        output_header = self._header(0)
        output_header.addWidget(self._gear)
        output_header.addWidget(self._close)
        outer.addLayout(output_header)

        self._scroll = QScrollArea()
        self._scroll.setFocusPolicy(Qt.FocusPolicy.NoFocus)
        self._scroll.setFrameShape(QFrame.Shape.NoFrame)
        self._scroll.setWidgetResizable(True)
        self._scroll.setFixedHeight(0)
        self._scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        self._scroll.verticalScrollBar().setFocusPolicy(Qt.FocusPolicy.NoFocus)
        self._scroll.viewport().setAutoFillBackground(False)
        outer.addWidget(self._scroll)
        contents = QWidget()
        self._body = QVBoxLayout(contents)
        self._body.setContentsMargins(0, 0, 0, 0)
        self._body.setSpacing(4)
        self._menu_slots = [QVBoxLayout(), QVBoxLayout()]
        self._app_rows = [QVBoxLayout(), QVBoxLayout()]
        self._body.addLayout(self._menu_slots[0])
        self._body.addLayout(self._app_rows[0])
        line = QFrame()
        line.setObjectName("rule")
        line.setFixedHeight(1)
        self._body.addWidget(line)
        self._body.addLayout(self._header(1))
        self._body.addLayout(self._menu_slots[1])
        self._body.addLayout(self._app_rows[1])
        self._scroll.setWidget(contents)
        contents.setAutoFillBackground(False)

        self._status = ElidedLabel()
        self._status.setObjectName("warning")
        self._status.hide()
        outer.addWidget(self._status)
        self._status_timer = QTimer(self)
        self._status_timer.setSingleShot(True)
        self._status_timer.timeout.connect(self._clear_status)

        self._update_language_labels()
        self._apply_view()
        self._update_opacity()
        if not self._native_wayland:
            try:
                x, y = _read_setting(self._config / "position").split(",")
                saved = (int(x), int(y))
            except ValueError:
                saved = None
            screens = app.screens()
            primary = app.primaryScreen()
            if primary is not None:
                size = self.width(), self.height()
                areas = [self._area(screen) for screen in screens]
                self.move(*choose_position(saved, size, areas, self._area(primary)))
        for screen in app.screens():
            screen.availableGeometryChanged.connect(self._reflow)
        app.screenAdded.connect(self._screen_added)
        app.screenRemoved.connect(self._reflow)

        self._thread = QThread(self)
        self._worker = AudioWorker()
        self._worker.moveToThread(self._thread)
        self._thread.finished.connect(self._worker.deleteLater)
        queued = Qt.ConnectionType.QueuedConnection
        self.read_requested.connect(self._worker.read, queued)
        self.change_requested.connect(self._worker.change_device, queued)
        self.settings_requested.connect(self._worker.open_settings, queued)
        self._worker.snapshot_ready.connect(self._receive_snapshot, queued)
        self._worker.change_done.connect(self._device_changed, queued)
        self._worker.settings_done.connect(self._settings_opened, queued)
        self._thread.finished.connect(app.quit, queued)
        self._poll = QTimer(self)
        self._poll.timeout.connect(self._read)
        self._thread.start()
        self._poll.start(1000)
        self._read()

    @staticmethod
    def _icon_button(symbol: str, action: Callable[[], object]) -> QPushButton:
        button = QPushButton(symbol)
        button.setFixedSize(26, 24)
        button.setFocusPolicy(Qt.FocusPolicy.NoFocus)
        button.clicked.connect(action)
        return button

    def _update_language_labels(self) -> None:
        title = t(self._lang, "title")
        self.setWindowTitle(title)
        QGuiApplication.setApplicationDisplayName(title)
        for button, key in ((self._close, "quit"), (self._gear, "sound_settings")):
            caption = t(self._lang, key)
            button.setAccessibleName(caption)
            button.setToolTip(caption)

    def _header(self, index: int) -> QHBoxLayout:
        header = QHBoxLayout()
        header.setSpacing(4)
        title = self._headings[index]
        title.setObjectName("heading")
        header.addWidget(title)
        button = self._device_buttons[index]
        button.setMinimumHeight(24)
        button.clicked.connect(lambda checked=False: self._show_devices(index))
        header.addWidget(button, 1)
        return header

    @Slot()
    def _read(self) -> None:
        if not (self._closing or self._reading or self._changing):
            self._reading = True
            self.read_requested.emit()

    @Slot(object, str)
    def _receive_snapshot(self, snapshot: Snapshot | None, error: str) -> None:
        self._reading = False
        if self._closing:
            return
        if snapshot is not None:
            self._snapshot = snapshot
            self._apply_view()
        self._read_error = error
        self._update_status()

    def _apply_view(self) -> None:
        # Keep the menu and its surroundings stable until the user dismisses it.
        if self._menu is not None:
            return
        view = build_view(self._snapshot, lang=self._lang)
        if self._view == view:
            return
        for index, section in enumerate(view):
            previous = self._view[index] if self._view else None
            if previous is None or previous.title != section.title:
                self._headings[index].setText(section.title)
            if previous is None or previous.device_name != section.device_name:
                self._device_buttons[index].set_caption(section.device_name)
            if previous is not None and previous.apps == section.apps:
                continue
            rows = self._app_rows[index]
            rows.setContentsMargins(12, 0, 0, 0)
            rows.setSpacing(2)
            while rows.count():
                widget = rows.takeAt(0).widget()
                widget.hide()
                widget.deleteLater()
            for row in section.apps:
                widget = QWidget()
                layout = QHBoxLayout(widget)
                layout.setContentsMargins(0, 0, 0, 0)
                layout.addWidget(ElidedLabel(row.text), 1)
                if row.warning:
                    warning = QLabel("⚠︎")
                    warning.setObjectName("warning")
                    layout.addWidget(warning)
                rows.addWidget(widget)
        heading_width = max(heading.fontMetrics().horizontalAdvance(heading.text()) for heading in self._headings)
        for heading in self._headings:
            heading.setFixedWidth(max(56, heading_width))
        self._view = view
        self._reflow()

    def _show_devices(self, index: int) -> None:
        name = f"device-{index}"
        if self._menu_name == name:
            self._dismiss_menu()
            return
        self._dismiss_menu()
        section = self._view[index]
        choices = [
            (
                ("✓ " if device.id == section.default_id else "    ") + device.name,
                lambda device_id=device.id: self._select_device(section.is_input, device_id),
            )
            for device in section.devices
        ]
        self._show_menu(name, index, choices or [(t(self._lang, "no_devices"), None)])

    def _select_device(self, is_input: bool, device_id: str) -> None:
        self._dismiss_menu()
        self._changing = True
        for button in self._device_buttons:
            button.setEnabled(False)
        self.change_requested.emit(is_input, device_id)

    @Slot(bool)
    def _device_changed(self, success: bool) -> None:
        if self._closing:
            return
        self._changing = False
        for button in self._device_buttons:
            button.setEnabled(True)
        if success:
            self._clear_status()
        else:
            self._show_status("device_change_failed")
        self._read()

    def _show_menu(self, name: str, index: int, choices: list[tuple[str, Callable[[], object] | None]]) -> None:
        # A child panel avoids QMenu's top-level popup and keyboard grab.
        self._menu_name = name
        self._menu = QFrame()
        self._menu.setObjectName("menu")
        layout = QVBoxLayout(self._menu)
        layout.setContentsMargins(4, 4, 4, 4)
        layout.setSpacing(0)
        for text, action in choices:
            button = CaptionButton(text)
            button.setMinimumHeight(23)
            if action is None:
                button.setEnabled(False)
            else:
                button.clicked.connect(lambda checked=False, run=action: run())
            layout.addWidget(button)
        self._menu_slots[index].addWidget(self._menu)
        self._menu.show()
        self._reflow()
        self._scroll.ensureWidgetVisible(layout.itemAt(0).widget(), 0, 4)
        self._update_opacity()

    def _dismiss_menu(self) -> None:
        if self._menu is None:
            return
        self._menu.hide()
        self._menu.deleteLater()
        self._menu = None
        self._menu_name = ""
        self._apply_view()
        self._reflow()
        self._update_opacity()

    def contextMenuEvent(self, event: QContextMenuEvent) -> None:
        was_open = self._menu_name == "context"
        self._dismiss_menu()
        if not was_open:
            checked = "✓ " if self._autostart.is_file() else "    "
            self._show_menu("context", 0, [
                (checked + t(self._lang, "autostart"), self._toggle_autostart),
                (t(self._lang, "opacity") + "  ▸", self._show_opacity_menu),
                (t(self._lang, "language") + "  ▸", self._show_language_menu),
                (t(self._lang, "quit"), self.close),
            ])
        event.accept()

    def _show_language_menu(self) -> None:
        self._dismiss_menu()
        choices = []
        for setting in LANGUAGE_SETTINGS:
            checked = "✓ " if setting == self._language_setting else "    "
            caption = checked + t(self._lang, f"language_{setting}")
            choices.append((caption, lambda value=setting: self._set_language(value)))
        self._show_menu("language", 0, choices)

    def _set_language(self, setting: str) -> None:
        self._dismiss_menu()
        self._language_setting = setting
        self._lang = resolve_language(setting, os.environ)
        self._update_language_labels()
        self._apply_view()
        if save_language(setting):
            self._update_status()
        else:
            self._show_status("language_save_failed")

    def _show_opacity_menu(self) -> None:
        self._dismiss_menu()
        format_percent = t(self._lang, "opacity_percent")
        self._show_menu("opacity", 0, [
            (("✓ " if percent == self._opacity else "    ") + format_percent.format(percent=percent),
             lambda value=percent: self._set_opacity(value))
            for percent in (100, 80, 65, 50)
        ])

    def _set_opacity(self, percent: int) -> None:
        self._opacity = percent
        self._dismiss_menu()
        if not _write_setting(self._config / "opacity", f"{percent}\n"):
            self._show_status("opacity_save_failed")

    def _toggle_autostart(self) -> None:
        self._dismiss_menu()
        try:
            if self._autostart.is_file():
                self._autostart.unlink(missing_ok=True)
            elif not _write_setting(self._autostart, self._desktop_entry()):
                raise OSError
        except (OSError, ValueError, KeyError):
            self._show_status("autostart_change_failed")

    @Slot()
    def _open_settings(self) -> None:
        self._dismiss_menu()
        self.settings_requested.emit()

    @Slot(bool)
    def _settings_opened(self, success: bool) -> None:
        if not self._closing and not success:
            self._show_status("sound_settings_unavailable")

    def _show_status(self, key: str) -> None:
        self._action_status = key
        self._status_timer.start(3500)
        self._update_status()

    @Slot()
    def _clear_status(self) -> None:
        self._status_timer.stop()
        self._action_status = ""
        self._update_status()

    def _update_status(self) -> None:
        key = self._read_error
        if key != "pactl_missing" and self._action_status:
            key = self._action_status
        text = t(self._lang, key) if key else ""
        if text != self._status_text:
            self._status_text = text
            self._status.set_caption(text)
            self._status.setVisible(bool(text))
            self._reflow()

    def _update_opacity(self) -> None:
        self.setWindowOpacity(1.0 if self._hovered or self._menu is not None else self._opacity / 100)

    def enterEvent(self, event: QEnterEvent) -> None:
        self._hovered = True
        self._update_opacity()
        super().enterEvent(event)

    def leaveEvent(self, event: QEvent) -> None:
        self._hovered = False
        self._update_opacity()
        super().leaveEvent(event)

    @staticmethod
    def _area(screen: QScreen) -> tuple[int, int, int, int]:
        rect = screen.availableGeometry()
        return rect.x(), rect.y(), rect.width(), rect.height()

    def _screen_added(self, screen: QScreen) -> None:
        screen.availableGeometryChanged.connect(self._reflow)
        self._reflow()

    @Slot()
    def _reflow(self) -> None:
        screen = self.screen()
        available = screen.availableGeometry().height() if screen is not None else 600
        layout = self.layout()
        chrome_height = layout.sizeHint().height() - self._scroll.minimumHeight()
        self._scroll.setFixedHeight(min(self._body.sizeHint().height(), max(0, available - chrome_height)))
        self.setFixedHeight(layout.sizeHint().height())
        layout.activate()
        if not self._native_wayland:
            self._move_safely(self.pos())
            if self._menu is not None:
                self._fit_menu_on_screen()

    def _fit_menu_on_screen(self) -> None:
        close_center = self._close.mapToGlobal(self._close.rect().center())
        screen = QGuiApplication.screenAt(close_center)
        if screen is None:
            return
        x, y, width, height = self._area(screen)
        new_x, new_y = self.x(), self.y()
        if self.width() <= width:
            new_x = max(x, min(new_x, x + width - self.width()))
        if self.height() <= height:
            new_y = max(y, min(new_y, y + height - self.height()))
        self.move(new_x, new_y)

    def _move_safely(self, pos: QPoint) -> None:
        button = self._close
        corner = button.mapTo(self, QPoint())
        areas = [self._area(screen) for screen in QGuiApplication.screens()]
        size = self.width(), self.height()
        close_rect = corner.x(), corner.y(), button.width(), button.height()
        self.move(*keep_close_visible((pos.x(), pos.y()), size, close_rect, areas))

    def mousePressEvent(self, event: QMouseEvent) -> None:
        if event.button() != Qt.MouseButton.LeftButton:
            super().mousePressEvent(event)
            return
        self._dismiss_menu()
        if self._native_wayland:
            self.windowHandle().startSystemMove()
        else:
            self._drag_offset = event.globalPosition().toPoint() - self.pos()
        event.accept()

    def mouseMoveEvent(self, event: QMouseEvent) -> None:
        if self._drag_offset is not None:
            self._move_safely(event.globalPosition().toPoint() - self._drag_offset)
            event.accept()
        else:
            super().mouseMoveEvent(event)

    def mouseReleaseEvent(self, event: QMouseEvent) -> None:
        if event.button() == Qt.MouseButton.LeftButton and self._drag_offset is not None:
            self._move_safely(event.globalPosition().toPoint() - self._drag_offset)
            self._drag_offset = None
            self._save_position()
            event.accept()
        else:
            super().mouseReleaseEvent(event)

    def _save_position(self) -> None:
        if not self._native_wayland:
            _write_setting(self._config / "position", f"{self.x()},{self.y()}\n")

    def _stop_audio(self) -> None:
        if not self._closing:
            self._closing = True
            self._poll.stop()
            self._status_timer.stop()
            self._thread.requestInterruption()
            self._thread.quit()

    def closeEvent(self, event: QCloseEvent) -> None:
        self._save_position()
        self._stop_audio()
        super().closeEvent(event)

    def finish_audio(self) -> None:
        # Called after QApplication.exec() returns, with no UI loop to block.
        self._stop_audio()
        self._thread.wait()
