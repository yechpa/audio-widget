"""Translations, locale resolution, and the saved language preference."""

import os
import re
from collections.abc import Mapping
from pathlib import Path
from tempfile import TemporaryDirectory


CATALOGS = {
    "en": {
        "title": "Audio Widget",
        "output": "OUTPUT",
        "input": "INPUT",
        "none": "None",
        "stream": "Stream",
        "no_devices": "No audio devices",
        "quit": "Quit",
        "opacity": "Opacity",
        "opacity_percent": "{percent}%",
        "autostart": "Start at login",
        "sound_settings": "Open Sound settings",
        "language": "Language",
        "language_auto": "Automatic",
        "language_en": "English",
        "language_fr": "Français",
        "pactl_missing": "pactl not found",
        "audio_unavailable": "Audio unavailable",
        "device_change_failed": "Could not change the audio device.",
        "opacity_save_failed": "Could not save the opacity.",
        "autostart_change_failed": "Could not change the start-at-login setting.",
        "sound_settings_unavailable": "Sound settings unavailable.",
        "language_save_failed": "Could not save the language setting.",
        "runtime_missing": "Runtime directory not found.",
        "lock_failed": "Could not lock the audio widget.",
    },
    "fr": {
        "title": "Widget audio",
        "output": "SORTIE",
        "input": "MICRO",
        "none": "Aucun",
        "stream": "Flux",
        "no_devices": "Aucun périphérique",
        "quit": "Quitter",
        "opacity": "Opacité",
        "opacity_percent": "{percent} %",
        "autostart": "Lancer à l'ouverture de session",
        "sound_settings": "Ouvrir les réglages Son",
        "language": "Langue",
        "language_auto": "Automatique",
        "language_en": "English",
        "language_fr": "Français",
        "pactl_missing": "pactl introuvable",
        "audio_unavailable": "Audio indisponible",
        "device_change_failed": "Impossible de changer le périphérique audio.",
        "opacity_save_failed": "Impossible de mémoriser l’opacité.",
        "autostart_change_failed": "Impossible de modifier le démarrage automatique.",
        "sound_settings_unavailable": "Réglages Son indisponibles.",
        "language_save_failed": "Impossible de mémoriser la langue.",
        "runtime_missing": "Dossier d’exécution introuvable.",
        "lock_failed": "Impossible de verrouiller le widget audio.",
    },
}

LANGUAGE_SETTINGS = ("auto", "en", "fr")


def resolve_language(setting: str | None, env: Mapping[str, str]) -> str:
    if setting is not None and setting in CATALOGS:
        return setting

    # gettext precedence: the locale decides if it is C/POSIX; otherwise the first
    # supported entry of LANGUAGE wins; otherwise the locale itself.
    locale_language = None
    for variable in ("LC_ALL", "LC_MESSAGES", "LANG"):
        locale = env.get(variable, "").strip()
        if locale:
            if locale in ("C", "POSIX"):
                return "en"
            locale_language = re.split(r"[-_.@:]", locale, maxsplit=1)[0].casefold()
            break

    for entry in env.get("LANGUAGE", "").split(":"):
        language = re.split(r"[-_.@]", entry.strip(), maxsplit=1)[0].casefold()
        if language in ("fr", "en"):
            return language

    return "fr" if locale_language == "fr" else "en"


def t(lang: str, key: str) -> str:
    return CATALOGS.get(lang, CATALOGS["en"])[key]


def config_home() -> Path:
    path = Path(os.environ.get("XDG_CONFIG_HOME", ""))
    return path if path.is_absolute() else Path.home() / ".config"


def load_language() -> str:
    path = config_home() / "widgetaudio" / "language"
    try:
        setting = path.read_text(encoding="utf-8").strip()
    except (OSError, UnicodeError):
        return "auto"
    return setting if setting in LANGUAGE_SETTINGS else "auto"


def save_language(setting: str) -> bool:
    if setting not in LANGUAGE_SETTINGS:
        return False

    path = config_home() / "widgetaudio" / "language"
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
        with TemporaryDirectory(dir=path.parent) as directory:
            temporary = Path(directory) / path.name
            temporary.write_text(f"{setting}\n", encoding="utf-8")
            temporary.replace(path)
    except OSError:
        return False
    return True
