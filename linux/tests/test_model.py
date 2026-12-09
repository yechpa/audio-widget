import unittest

from widgetaudio import model
from widgetaudio.model import (
    Device,
    Row,
    Snapshot,
    Usage,
    app_name,
    build_view,
    choose_position,
    keep_close_visible,
    on_screen,
    parse_opacity,
)


class ViewTests(unittest.TestCase):
    def setUp(self):
        self.headphones = Device("headphones", "Casque")
        self.built_in = Device("built-in-mic", "Micro intégré")
        self.usb = Device("usb-mic", "Micro USB")
        self.snapshot = Snapshot(
            default_output=self.headphones,
            default_input=self.usb,
            outputs=[self.headphones],
            inputs=[self.built_in, self.usb],
            usages=[
                Usage(False, "Brave", self.headphones),
                Usage(True, "WhatsApp", self.built_in),
            ],
        )

    def test_builds_output_and_input_sections(self):
        output, microphone = build_view(self.snapshot, lang="fr")

        self.assertEqual(output.title, "SORTIE")
        self.assertFalse(output.is_input)
        self.assertEqual(output.device_name, self.headphones.name)
        self.assertEqual(output.default_id, self.headphones.id)
        self.assertEqual(output.devices, [self.headphones])
        self.assertEqual(output.apps, [Row("● Brave", False)])

        self.assertEqual(microphone.title, "MICRO")
        self.assertTrue(microphone.is_input)
        self.assertEqual(microphone.device_name, self.usb.name)
        self.assertEqual(microphone.default_id, self.usb.id)
        self.assertEqual(microphone.devices, [self.built_in, self.usb])
        self.assertEqual(microphone.apps, [Row("● WhatsApp → " + self.built_in.name, True)])

    def test_builds_english_sections_with_reported_device_and_app_names(self):
        output, microphone = build_view(self.snapshot, lang="en")

        self.assertEqual((output.title, microphone.title), ("OUTPUT", "INPUT"))
        self.assertEqual(output.device_name, self.headphones.name)
        self.assertEqual(microphone.device_name, self.usb.name)
        self.assertEqual(output.apps, [Row("● Brave", False)])
        self.assertEqual(microphone.apps, [Row("● WhatsApp → " + self.built_in.name, True)])
        self.assertEqual(build_view(self.snapshot), [output, microphone])

    def test_deduplicates_by_application_and_device_id(self):
        same_device = Device(self.headphones.id, "Casque renommé")
        self.snapshot.usages.append(Usage(False, "Brave", same_device))

        output, _ = build_view(self.snapshot)

        self.assertEqual(output.apps, [Row("● Brave", False)])

    def test_keeps_separate_rows_for_the_same_app_on_different_devices(self):
        speakers = Device("speakers", "Enceintes")
        self.snapshot.outputs.append(speakers)
        self.snapshot.usages.append(Usage(False, "Brave", speakers))

        output, _ = build_view(self.snapshot)

        self.assertEqual(output.apps, [Row("● Brave", False), Row("● Brave → Enceintes", True)])

    def test_empty_snapshot(self):
        snapshot = Snapshot(None, None, [], [], [])

        for lang, device_name in (("fr", "Aucun"), ("en", "None")):
            for section in build_view(snapshot, lang=lang):
                with self.subTest(lang=lang, title=section.title):
                    self.assertEqual(section.device_name, device_name)
                    self.assertIsNone(section.default_id)
                    self.assertEqual(section.devices, [])
                    self.assertEqual(section.apps, [])

    def test_localizes_missing_device_in_warning_rows(self):
        self.snapshot.usages.append(Usage(False, "Firefox", None))

        for lang, row in (("fr", "● Firefox → Aucun"), ("en", "● Firefox → None")):
            with self.subTest(lang=lang):
                output, _ = build_view(self.snapshot, lang=lang)
                self.assertEqual(output.apps[-1], Row(row, True))


class AppNameTests(unittest.TestCase):
    def test_application_name_takes_priority(self):
        props = {"application.name": "VLC media player", "application.process.binary": "brave"}
        self.assertEqual(app_name(props), "VLC media player")

    def test_falls_back_to_process_binary(self):
        self.assertEqual(app_name({"application.process.binary": "vlc"}), "vlc")
        self.assertEqual(
            app_name({"application.name": "", "application.process.binary": "vlc"}), "vlc"
        )

    def test_localizes_unnamed_streams(self):
        for lang, label in (("fr", "Flux"), ("en", "Stream")):
            with self.subTest(lang=lang):
                self.assertEqual(app_name({}, lang=lang), label)
        self.assertEqual(app_name({}), "Stream")

    def test_aliases_ignore_case(self):
        cases = (
            ("ms-teams", "Teams"),
            ("teams", "Teams"),
            ("whatsapp", "WhatsApp"),
            ("WhatsApp Web", "WhatsApp"),
            ("brave-browser", "Brave"),
            ("brave", "Brave"),
            ("google-chrome", "Chrome"),
            ("chrome", "Chrome"),
            ("firefox", "Firefox"),
        )
        for prop in ("application.name", "application.process.binary"):
            for alias, expected in cases:
                for value in (alias, alias.swapcase()):
                    with self.subTest(prop=prop, value=value):
                        self.assertEqual(app_name({prop: value}), expected)


class SoundSettingsCommandsTests(unittest.TestCase):
    def test_prefers_desktop_settings_and_includes_each_fallback_once(self):
        kde = ["systemsettings", "kcm_pulseaudio"]
        gnome = ["gnome-control-center", "sound"]
        pavucontrol = ["pavucontrol"]
        all_commands = [kde, gnome, pavucontrol]
        installed = {command[0]: f"/usr/bin/{command[0]}" for command in all_commands}
        cases = (
            ("KDE", kde),
            ("kDe", kde),
            ("GNOME", gnome),
            ("ubuntu:GNOME", gnome),
            ("Ubuntu", gnome),
            ("Unity", gnome),
            ("Budgie", gnome),
            ("X-Cinnamon", pavucontrol),
            ("", pavucontrol),
        )
        for desktop, preferred in cases:
            with self.subTest(desktop=desktop):
                commands = model.sound_settings_commands(desktop, installed.get)

                self.assertEqual(commands[:1], [preferred])
                self.assertCountEqual(commands, all_commands)

    def test_uses_installed_fallback_when_preferred_settings_are_missing(self):
        installed = {"pavucontrol": "/usr/bin/pavucontrol"}

        self.assertEqual(model.sound_settings_commands("KDE", installed.get), [["pavucontrol"]])

    def test_returns_empty_list_when_no_settings_program_is_installed(self):
        self.assertEqual(model.sound_settings_commands("GNOME", lambda _: None), [])


class OpacityTests(unittest.TestCase):
    def test_parse_opacity(self):
        cases = (
            ("100", 100),
            ("80", 80),
            ("65", 65),
            ("50", 50),
            ("37", 80),
            ("", 80),
            (None, 80),
            ("abc", 80),
        )
        for text, expected in cases:
            with self.subTest(text=text):
                self.assertEqual(parse_opacity(text), expected)


class PlacementTests(unittest.TestCase):
    def test_choose_position(self):
        size = (340, 200)
        primary = (0, 0, 1920, 1040)
        secondary = (-1280, 0, 1280, 1000)
        fallback = (1568, 12)
        cases = (
            (None, [primary], fallback),
            ((100, 100), [primary], (100, 100)),
            ((3000, 100), [primary], fallback),
            ((-1200, 100), [primary, secondary], (-1200, 100)),
            ((1800, 100), [primary], fallback),
            ((2_147_483_647, 100), [primary], fallback),
        )
        for saved, areas, expected in cases:
            with self.subTest(saved=saved):
                self.assertEqual(choose_position(saved, size, areas, primary), expected)

        small_screen = (-300, 20, 300, 150)
        self.assertEqual(
            choose_position(None, size, [small_screen], small_screen), (-300, 20)
        )

    def test_on_screen(self):
        size = (340, 200)
        areas = [(0, 0, 1920, 1040)]

        self.assertIsNone(on_screen((3000, 100), size, areas))
        self.assertEqual(on_screen((1800, 100), size, areas), (1800, 100))

    def test_keep_close_visible(self):
        areas = [(-1920, 911, 1920, 1040), (0, 0, 1920, 1040), (1920, 0, 1920, 1040)]
        size = (340, 200)
        close_rect = (309, 8, 25, 22)
        cases = (
            ((-70, 1136), (-340, 1136)),
            ((1700, 100), (1700, 100)),
            ((1595, 100), (1580, 100)),
            ((3506, 1010), (3506, 1010)),
            ((3507, 100), (3500, 100)),
            ((-2200, 1000), (-2200, 1000)),
            ((4000, -30), (3500, 0)),
            ((2_147_483_647, 100), (3500, 100)),
        )
        for pos, expected in cases:
            with self.subTest(pos=pos):
                self.assertEqual(keep_close_visible(pos, size, close_rect, areas), expected)

        self.assertEqual(
            keep_close_visible((-1000, 1940), (340, 1200), close_rect, areas), (-1000, 1921)
        )
