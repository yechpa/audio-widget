"""Display and placement rules for the audio widget."""

from collections.abc import Callable, Iterable
from dataclasses import dataclass

from .i18n import t


@dataclass(frozen=True)
class Device:
    id: str
    name: str


@dataclass(frozen=True)
class Usage:
    is_input: bool
    app: str | None
    device: Device | None


@dataclass
class Snapshot:
    default_output: Device | None
    default_input: Device | None
    outputs: list[Device]
    inputs: list[Device]
    usages: list[Usage]


@dataclass(frozen=True)
class Row:
    text: str
    warning: bool


@dataclass
class Section:
    title: str
    is_input: bool
    device_name: str
    default_id: str | None
    devices: list[Device]
    apps: list[Row]


def build_view(s: Snapshot, lang: str = "en") -> list[Section]:
    return [
        _build_section(t(lang, "output"), False, s.default_output, s.outputs, s.usages, lang),
        _build_section(t(lang, "input"), True, s.default_input, s.inputs, s.usages, lang),
    ]


def _build_section(
    title: str,
    is_input: bool,
    default: Device | None,
    devices: list[Device],
    usages: list[Usage],
    lang: str,
) -> Section:
    default_id = default.id if default is not None else None
    apps: list[Row] = []
    seen: set[tuple[str | None, str | None]] = set()

    for usage in usages:
        if usage.is_input != is_input:
            continue

        device_id = usage.device.id if usage.device is not None else None
        key = (usage.app, device_id)
        if key in seen:
            continue
        seen.add(key)

        warning = device_id != default_id
        text = f"● {usage.app or t(lang, 'stream')}"
        if warning:
            text += f" → {_device_name(usage.device, lang)}"
        apps.append(Row(text, warning))

    return Section(title, is_input, _device_name(default, lang), default_id, list(devices), apps)


def _device_name(device: Device | None, lang: str) -> str:
    return device.name if device is not None else t(lang, "none")


_APP_ALIASES = {
    "ms-teams": "Teams",
    "teams": "Teams",
    "whatsapp": "WhatsApp",
    "whatsapp web": "WhatsApp",
    "brave-browser": "Brave",
    "brave": "Brave",
    "google-chrome": "Chrome",
    "chrome": "Chrome",
    "firefox": "Firefox",
}


def reported_app_name(props: dict[str, str]) -> str | None:
    name = props.get("application.name") or props.get("application.process.binary")
    return _APP_ALIASES.get(name.casefold(), name) if name else None


def app_name(props: dict[str, str], lang: str = "en") -> str:
    return reported_app_name(props) or t(lang, "stream")


def sound_settings_commands(desktop: str, which: Callable[[str], str | None]) -> list[list[str]]:
    """Return installed sound settings commands in launch order."""
    desktops = {name.strip().casefold() for name in desktop.split(":")}
    gnome = ["gnome-control-center", "sound"]
    kde = ["systemsettings", "kcm_pulseaudio"]
    pavucontrol = ["pavucontrol"]

    if "kde" in desktops:
        commands = (kde, gnome, pavucontrol)
    elif desktops & {"gnome", "ubuntu", "unity", "budgie"}:
        commands = (gnome, kde, pavucontrol)
    else:
        commands = (pavucontrol, gnome, kde)

    return [command for command in commands if which(command[0])]


def parse_opacity(text: str | None) -> int:
    try:
        percent = int(text or "80")
    except ValueError:
        return 80
    return percent if percent in (100, 80, 65, 50) else 80


_Point = tuple[int, int]
_Size = tuple[int, int]
_Rect = tuple[int, int, int, int]  # x, y, width, height
_MARGIN = 12


def choose_position(
    saved: _Point | None, size: _Size, areas: Iterable[_Rect], primary: _Rect
) -> _Point:
    """Restore a fully visible position or use the primary area's top right."""
    width, height = size
    if saved is not None:
        x, y = saved
        for left, top, area_width, area_height in areas:
            right, bottom = left + area_width, top + area_height
            if (
                left <= x < right
                and top <= y < bottom
                and x + width <= right
                and y + height <= bottom
            ):
                return saved

    left, top, area_width, area_height = primary
    rightmost = left + area_width - width
    bottommost = top + area_height - height
    return (
        max(left, rightmost - _MARGIN),
        max(top, min(top + _MARGIN, bottommost)),
    )


def on_screen(saved: _Point | None, size: _Size, areas: Iterable[_Rect]) -> _Point | None:
    """Keep a saved position if the window overlaps any working area."""
    if saved is None:
        return None

    x, y = saved
    width, height = size
    for left, top, area_width, area_height in areas:
        if (
            x < left + area_width
            and x + width > left
            and y < top + area_height
            and y + height > top
        ):
            return saved
    return None


def keep_close_visible(
    pos: _Point, size: _Size, close_rect: _Rect, areas: Iterable[_Rect]
) -> _Point:
    """Keep the close button visible, preferring areas that fit the window."""
    x, y = pos
    width, height = size
    button_x, button_y, button_width, button_height = close_rect
    button_right = button_x + button_width
    button_bottom = button_y + button_height
    nearest = pos
    best_score: tuple[bool, int] | None = None

    for left, top, area_width, area_height in areas:
        right, bottom = left + area_width, top + area_height
        if (
            left <= x + button_x
            and x + button_right <= right
            and top <= y + button_y
            and y + button_bottom <= bottom
        ):
            return pos
        if button_width > area_width or button_height > area_height:
            continue

        fitted_x = _fit_axis(x, left, right, width, button_x, button_right)
        fitted_y = _fit_axis(y, top, bottom, height, button_y, button_bottom)
        window_too_large = width > area_width or height > area_height
        distance_squared = (fitted_x - x) ** 2 + (fitted_y - y) ** 2
        # False sorts before True, so a full fit takes priority over distance.
        score = (window_too_large, distance_squared)
        if best_score is None or score < best_score:
            nearest = (fitted_x, fitted_y)
            best_score = score

    return nearest


def _fit_axis(
    coordinate: int, start: int, end: int, length: int, button_start: int, button_end: int
) -> int:
    last = end - length
    if last < start:
        # If the window is too large on this axis, fit the button alone.
        return max(start - button_start, min(coordinate, end - button_end))
    return max(start, min(coordinate, last))
