import os
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

from widgetaudio.i18n import CATALOGS, resolve_language, t


class ResolveLanguageTests(unittest.TestCase):
    def test_explicit_setting_overrides_locale(self):
        cases = (
            ("en", {"LC_ALL": "fr_FR.UTF-8"}),
            ("fr", {"LC_ALL": "en_US.UTF-8"}),
        )
        for setting, env in cases:
            with self.subTest(setting=setting):
                self.assertEqual(resolve_language(setting, env), setting)

    def test_auto_follows_gettext_precedence(self):
        # Like gettext: LANGUAGE (first supported entry) overrides the locale, unless the locale is C/POSIX.
        cases = (
            ({"LC_ALL": "fr_FR.UTF-8", "LC_MESSAGES": "en_US", "LANG": "en", "LANGUAGE": "en"}, "en"),
            ({"LC_ALL": "", "LC_MESSAGES": "fr_CA", "LANG": "en", "LANGUAGE": ""}, "fr"),
            ({"LC_MESSAGES": "en_US", "LANG": "fr", "LANGUAGE": "fr"}, "fr"),
            ({"LC_ALL": "", "LC_MESSAGES": "", "LANG": "fr", "LANGUAGE": "en"}, "en"),
            ({"LANG": "en_US", "LANGUAGE": "fr"}, "fr"),
            ({"LANG": "", "LANGUAGE": "fr:en"}, "fr"),
            ({"LANG": "en_US.UTF-8", "LANGUAGE": "de:fr"}, "fr"),
            ({"LANG": "fr_FR.UTF-8", "LANGUAGE": "de:es"}, "fr"),
            ({"LANG": "en_US.UTF-8", "LANGUAGE": "en_US:fr"}, "en"),
        )
        for env, expected in cases:
            with self.subTest(env=env):
                self.assertEqual(resolve_language("auto", env), expected)

    def test_auto_defaults_to_english_for_empty_and_non_french_locales(self):
        cases = (
            {},
            {"LC_ALL": "", "LC_MESSAGES": "", "LANG": "", "LANGUAGE": ""},
            {"LC_ALL": "C", "LANG": "fr"},
            {"LC_ALL": "POSIX", "LANG": "fr"},
            {"LANG": "de_DE.UTF-8"},
        )
        for env in cases:
            with self.subTest(env=env):
                self.assertEqual(resolve_language("auto", env), "en")

    def test_missing_empty_and_unknown_settings_behave_as_auto(self):
        for setting in (None, "", "es", "fr_FR.UTF-8"):
            for locale, expected in (("fr", "fr"), ("en_US.UTF-8", "en")):
                with self.subTest(setting=setting, locale=locale):
                    self.assertEqual(resolve_language(setting, {"LANG": locale}), expected)


class CatalogTests(unittest.TestCase):
    def test_catalogs_have_identical_keys_and_nonempty_values(self):
        self.assertEqual(set(CATALOGS), {"fr", "en"})
        self.assertTrue(CATALOGS["fr"])
        self.assertEqual(CATALOGS["fr"].keys(), CATALOGS["en"].keys())
        for lang, catalog in CATALOGS.items():
            for key, value in catalog.items():
                with self.subTest(lang=lang, key=key):
                    self.assertIsInstance(value, str)
                    self.assertTrue(value.strip())
                    self.assertEqual(t(lang, key), value)

    def test_catalogs_contain_the_linux_widget_labels(self):
        translations = {(t("fr", key), t("en", key)) for key in CATALOGS["fr"]}
        expected = (
            ("SORTIE", "OUTPUT"),
            ("MICRO", "INPUT"),
            ("Aucun", "None"),
            ("Flux", "Stream"),
            ("Quitter", "Quit"),
            ("Opacité", "Opacity"),
            ("Lancer à l'ouverture de session", "Start at login"),
            ("Ouvrir les réglages Son", "Open Sound settings"),
            ("Langue", "Language"),
            ("Automatique", "Automatic"),
            ("English", "English"),
            ("Français", "Français"),
        )
        for pair in expected:
            with self.subTest(translation=pair):
                self.assertIn(pair, translations)

    def test_missing_pactl_status_has_a_translation(self):
        keys = [key for key in CATALOGS["fr"] if t("fr", key).casefold() == "pactl introuvable"]
        self.assertTrue(keys)
        for key in keys:
            with self.subTest(key=key):
                self.assertIn("pactl", t("en", key).casefold())
                self.assertNotEqual(t("en", key), t("fr", key))


class WidgetLanguageTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        try:
            from PySide6.QtWidgets import QApplication
        except ModuleNotFoundError as exc:
            if exc.name != "PySide6":
                raise
            raise unittest.SkipTest("PySide6 is required for widget interaction tests") from exc

        with patch.dict(os.environ, {"QT_QPA_PLATFORM": "offscreen"}):
            cls.app = QApplication.instance() or QApplication([])

    def test_saved_language_and_menu_choices_update_the_same_widget(self):
        from PySide6.QtWidgets import QLabel

        from widgetaudio.ui import AudioWidget

        home = TemporaryDirectory()
        self.addCleanup(home.cleanup)
        env = {
            "HOME": home.name,
            "USERPROFILE": home.name,
            "LC_ALL": "en_US.UTF-8",
            "XDG_CONFIG_HOME": "",
        }
        with patch.dict(os.environ, env), patch.object(AudioWidget, "_read", lambda self: None):
            language_file = Path(home.name) / ".config" / "widgetaudio" / "language"
            language_file.parent.mkdir(parents=True)
            language_file.write_text("fr\n", encoding="utf-8")
            widget = AudioWidget(self.app, "widget-audio.desktop", lambda: "")
            try:
                widget.show()
                cases = (
                    ("Langue", "Automatique", "Automatique", "auto", ["OUTPUT", "INPUT"]),
                    ("Language", "Automatic", "Français", "fr", ["SORTIE", "MICRO"]),
                    ("Langue", "Automatique", "English", "en", ["OUTPUT", "INPUT"]),
                )
                self.assertCountEqual(
                    [title.text() for title in widget.findChildren(QLabel, "heading")],
                    ["SORTIE", "MICRO"],
                )
                for submenu, automatic, choice, saved, titles in cases:
                    with self.subTest(choice=choice):
                        self.open_context_menu(widget)
                        self.menu_button(widget, submenu).click()
                        for caption in (automatic, "English", "Français"):
                            self.menu_button(widget, caption)
                        self.menu_button(widget, choice).click()

                        self.assertEqual(language_file.read_text(encoding="utf-8").strip(), saved)
                        self.assertCountEqual(
                            [title.text() for title in widget.findChildren(QLabel, "heading")],
                            titles,
                        )
            finally:
                widget.close()
                widget.finish_audio()

    def open_context_menu(self, widget):
        from PySide6.QtCore import QPoint
        from PySide6.QtGui import QContextMenuEvent

        point = QPoint(8, 8)
        event = QContextMenuEvent(QContextMenuEvent.Reason.Mouse, point, widget.mapToGlobal(point))
        self.app.sendEvent(widget, event)

    def menu_button(self, widget, caption):
        from PySide6.QtWidgets import QFrame, QPushButton

        buttons = [
            button
            for menu in widget.findChildren(QFrame, "menu")
            if menu.isVisibleTo(widget)
            for button in menu.findChildren(QPushButton)
            if button.accessibleName().strip(" ✓▸") == caption
        ]
        self.assertEqual(len(buttons), 1, caption)
        return buttons[0]
