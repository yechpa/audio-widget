import errno
import json
import subprocess
import unittest
from unittest.mock import patch

from widgetaudio.model import Device, Row, Snapshot, build_view
from widgetaudio.pactl import PactlError, PactlMissing, read_snapshot, set_default, system_runner


SPEAKERS = Device("alsa_output.pci-0000_00_1f.3.analog-stereo", "Built-in Audio Analog Stereo")
HEADSET = Device("alsa_output.usb-Logitech_USB_Headset-00.analog-stereo", "USB Headset Analog Stereo")
BUILT_IN_MIC = Device("alsa_input.pci-0000_00_1f.3.analog-stereo", "Built-in Audio Analog Stereo")
USB_MIC = Device("alsa_input.usb", "USB PnP Sound Device Mono")

GET_DEFAULT_SINK = ("get-default-sink",)
GET_DEFAULT_SOURCE = ("get-default-source",)
LIST_SINKS = ("-f", "json", "list", "sinks")
LIST_SOURCES = ("-f", "json", "list", "sources")
LIST_SINK_INPUTS = ("-f", "json", "list", "sink-inputs")
LIST_SOURCE_OUTPUTS = ("-f", "json", "list", "source-outputs")
PAVUCONTROL = {
    "application.name": "Contrôle du volume PulseAudio",
    "application.id": "org.PulseAudio.pavucontrol",
}

MIC_STREAMS = [
    {
        "index": 71, "source": 37, "client": 64, "corked": False,
        "properties": {"application.process.binary": "ms-teams", "media.name": "RecordStream"},
    },
    {"index": 72, "source": 37, "client": 65, "corked": False},
    {
        "index": 73, "source": 37, "client": 66, "corked": True,
        "properties": {"application.name": "Audacity"},
    },
]

# Representative pactl JSON fields. A stream can omit its properties object.
SAMPLE_RESPONSES = {
    GET_DEFAULT_SINK: HEADSET.id + "\n",
    GET_DEFAULT_SOURCE: USB_MIC.id + "\n",
    LIST_SINKS: json.dumps([
        {"index": 31, "state": "RUNNING", "name": SPEAKERS.id, "description": SPEAKERS.name},
        {"index": 42, "state": "RUNNING", "name": HEADSET.id, "description": HEADSET.name},
    ]),
    LIST_SOURCES: json.dumps([
        {
            "index": 37, "state": "RUNNING", "name": BUILT_IN_MIC.id,
            "description": BUILT_IN_MIC.name, "monitor_of_sink": None,
        },
        {
            "index": 38, "state": "IDLE", "name": SPEAKERS.id + ".monitor",
            "description": "Monitor of " + SPEAKERS.name, "monitor_of_sink": SPEAKERS.id,
        },
        {
            "index": 46, "state": "IDLE", "name": USB_MIC.id,
            "description": USB_MIC.name, "monitor_of_sink": None,
        },
    ]),
    LIST_SINK_INPUTS: json.dumps([
        {
            "index": 51, "sink": 31, "client": 61, "corked": False,
            "properties": {
                "application.name": "BrAvE-BrOwSeR", "application.process.binary": "chrome",
            },
        },
        {"index": 52, "sink": 42, "client": 62, "corked": False},
        {
            "index": 53, "sink": 42, "client": 63, "corked": True,
            "properties": {"application.name": "Firefox"},
        },
        {"index": 54, "sink": 42, "client": 67, "corked": False, "properties": PAVUCONTROL},
        {
            "index": 55, "sink": 999, "client": 68, "corked": False,
            "properties": {"application.name": "VLC media player"},
        },
    ]),
    LIST_SOURCE_OUTPUTS: json.dumps([
        *MIC_STREAMS,
        {"index": 74, "source": 37, "client": 67, "corked": False, "properties": PAVUCONTROL},
        {
            "index": 75, "source": 998, "client": 69, "corked": False,
            "properties": {"application.name": "OBS Studio"},
        },
        {
            "index": 76, "source": 38, "client": 70, "corked": False,
            "properties": {"application.name": "Sound Recorder"},
        },
    ]),
}


class FakeRunner:
    def __init__(self, responses: dict[tuple[str, ...], str | PactlError]):
        self.responses = dict(responses)
        self.calls: list[tuple[str, ...]] = []

    def __call__(self, args: list[str]) -> str:
        command = tuple(args)
        self.calls.append(command)
        if command not in self.responses:
            raise AssertionError(f"Unexpected pactl command: {args!r}")
        response = self.responses[command]
        if isinstance(response, PactlError):
            raise response
        return response


class ReadSnapshotTests(unittest.TestCase):
    def test_reads_defaults_and_filters_devices_and_streams(self):
        run = FakeRunner(SAMPLE_RESPONSES)

        snapshot = read_snapshot(run)

        self.assertCountEqual(run.calls, SAMPLE_RESPONSES.keys())
        self.assertEqual(snapshot.default_output, HEADSET)
        self.assertEqual(snapshot.default_input, USB_MIC)
        self.assertCountEqual(snapshot.outputs, [SPEAKERS, HEADSET])
        self.assertCountEqual(snapshot.inputs, [BUILT_IN_MIC, USB_MIC])
        self.assertEqual(len(snapshot.usages), 4)
        for lang, fallback in (("fr", "Flux"), ("en", "Stream")):
            with self.subTest(lang=lang):
                output, microphone = build_view(snapshot, lang=lang)
                self.assertCountEqual(output.apps, [
                    Row(f"● Brave → {SPEAKERS.name}", True),
                    Row(f"● {fallback}", False),
                ])
                self.assertCountEqual(microphone.apps, [
                    Row(f"● Teams → {BUILT_IN_MIC.name}", True),
                    Row(f"● {fallback} → {BUILT_IN_MIC.name}", True),
                ])

    def test_excludes_monitor_names_with_null_or_missing_monitor_of_sink(self):
        sources = json.loads(SAMPLE_RESPONSES[LIST_SOURCES])
        sources.extend([
            {"index": 47, "name": HEADSET.id + ".monitor", "monitor_of_sink": None},
            {"index": 48, "name": "alsa_output.usb.virtual.monitor"},
        ])
        run = FakeRunner({**SAMPLE_RESPONSES, LIST_SOURCES: json.dumps(sources)})

        snapshot = read_snapshot(run)

        self.assertCountEqual(snapshot.inputs, [BUILT_IN_MIC, USB_MIC])

    def test_empty_device_lists_show_localized_fallback_for_both_directions(self):
        run = FakeRunner({
            GET_DEFAULT_SINK: "\n",
            GET_DEFAULT_SOURCE: "\n",
            LIST_SINKS: "[]",
            LIST_SOURCES: "[]",
            LIST_SINK_INPUTS: "[]",
            LIST_SOURCE_OUTPUTS: "[]",
        })

        snapshot = read_snapshot(run)

        self.assertEqual(snapshot, Snapshot(None, None, [], [], []))
        for lang, fallback in (("fr", "Aucun"), ("en", "None")):
            with self.subTest(lang=lang):
                view = build_view(snapshot, lang=lang)
                self.assertEqual([section.device_name for section in view], [fallback, fallback])

    def test_failed_read_leaves_previous_view_usable_and_next_read_recovers(self):
        cases = (
            ("timeout", PactlError("pactl timed out")),
            ("command failure", PactlError("Connection failure: Connection refused")),
            ("invalid JSON", "["),
        )
        for failure, response in cases:
            with self.subTest(failure=failure):
                run = FakeRunner(SAMPLE_RESPONSES)
                previous = read_snapshot(run)
                previous_view = build_view(previous)
                run.responses[GET_DEFAULT_SINK] = SPEAKERS.id + "\n"
                run.responses[LIST_SOURCE_OUTPUTS] = response

                with self.assertRaises(PactlError) as raised:
                    read_snapshot(run)

                if isinstance(response, PactlError):
                    self.assertIs(raised.exception, response)
                self.assertEqual(build_view(previous), previous_view)

                run.responses[LIST_SOURCE_OUTPUTS] = SAMPLE_RESPONSES[LIST_SOURCE_OUTPUTS]
                recovered = read_snapshot(run)
                self.assertEqual(recovered.default_output, SPEAKERS)
                self.assertEqual(recovered.default_input, USB_MIC)
                self.assertCountEqual(recovered.usages, previous.usages)


class SystemRunnerTests(unittest.TestCase):
    def test_missing_pactl_raises_specific_error(self):
        missing = FileNotFoundError(errno.ENOENT, "No such file or directory", "pactl")
        with patch("subprocess.run", side_effect=missing):
            with self.assertRaises(PactlMissing):
                read_snapshot(system_runner)

    def test_timeout_becomes_pactl_error_and_command_runs_without_shell(self):
        command = ["pactl", "-f", "json", "list", "sinks"]
        timeout = subprocess.TimeoutExpired(command, 2)
        with patch("subprocess.run", side_effect=timeout) as process:
            with self.assertRaises(PactlError):
                system_runner(command[1:])

        process.assert_called_once()
        args, kwargs = process.call_args
        self.assertEqual(list(args[0] if args else kwargs["args"]), command)
        self.assertEqual(kwargs.get("timeout"), 2)
        self.assertFalse(kwargs.get("shell", False))

    def test_unsuccessful_command_becomes_pactl_error(self):
        def run_unsuccessfully(args, **options):
            result = subprocess.CompletedProcess(
                args, 1, stdout="", stderr="Connection failure: Connection refused\n"
            )
            if options.get("check"):
                result.check_returncode()
            return result

        with patch("subprocess.run", side_effect=run_unsuccessfully):
            with self.assertRaises(PactlError):
                system_runner(["get-default-sink"])


class SetDefaultTests(unittest.TestCase):
    def setUp(self):
        self.set_source = ("set-default-source", USB_MIC.id)
        self.moves = [
            ("move-source-output", "71", USB_MIC.id),
            ("move-source-output", "72", USB_MIC.id),
        ]
        self.runner = FakeRunner({
            **SAMPLE_RESPONSES,
            GET_DEFAULT_SOURCE: BUILT_IN_MIC.id + "\n",
            LIST_SOURCE_OUTPUTS: json.dumps(MIC_STREAMS),
            self.set_source: "",
            **dict.fromkeys(self.moves, ""),
        })

    def assert_source_change_attempted(self):
        changes = [
            call for call in self.runner.calls if call[0].startswith(("set-default-", "move-"))
        ]
        self.assertEqual(changes[:1], [self.set_source])
        self.assertCountEqual(changes[1:], self.moves)

    def test_sets_default_source_then_moves_each_uncorked_source_output(self):
        result = set_default(self.runner, is_input=True, device_id="alsa_input.usb")

        self.assertIs(result, True)
        self.assert_source_change_attempted()

    def test_moves_microphone_streams_but_skips_monitor_and_pavucontrol_streams(self):
        self.runner.responses.update({
            LIST_SOURCE_OUTPUTS: json.dumps([
                *MIC_STREAMS,
                {"index": 74, "source": 37, "corked": False, "properties": PAVUCONTROL},
                {
                    "index": 76, "source": 38, "corked": False,
                    "properties": {"application.name": "OBS Studio"},
                },
            ]),
            ("move-source-output", "74", USB_MIC.id): "",
            ("move-source-output", "76", USB_MIC.id): "",
        })

        result = set_default(self.runner, is_input=True, device_id=USB_MIC.id)

        self.assertIs(result, True)
        self.assert_source_change_attempted()

    def test_setting_default_failure_returns_false_without_moving_streams(self):
        self.runner.responses[self.set_source] = PactlError("Failure: No such entity")

        result = set_default(self.runner, is_input=True, device_id="alsa_input.usb")

        self.assertIs(result, False)
        self.assertIn(self.set_source, self.runner.calls)
        self.assertFalse(any(call[0].startswith("move-") for call in self.runner.calls))

    def test_move_failure_returns_false_and_still_attempts_other_moves(self):
        for failed_move in self.moves:
            with self.subTest(failed_move=failed_move):
                self.runner.calls.clear()
                self.runner.responses[failed_move] = PactlError("Failure: No such entity")

                result = set_default(self.runner, is_input=True, device_id="alsa_input.usb")

                self.assertIs(result, False)
                self.assert_source_change_attempted()
                self.runner.responses[failed_move] = ""
