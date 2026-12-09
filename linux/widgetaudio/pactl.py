"""Read and change PulseAudio or PipeWire audio state through pactl."""

import json
import subprocess
from collections.abc import Callable

from .model import Device, Snapshot, Usage, reported_app_name


Runner = Callable[[list[str]], str]


class PactlError(Exception):
    """A pactl command failed or returned invalid data."""


class PactlMissing(PactlError):
    """The pactl executable could not be found."""


def system_runner(args: list[str]) -> str:
    try:
        result = subprocess.run(
            ["pactl", *args],
            capture_output=True,
            shell=False,
            timeout=2,
            text=True,
            encoding="utf-8",
        )
    except FileNotFoundError as exc:
        raise PactlMissing("pactl introuvable") from exc
    except subprocess.TimeoutExpired as exc:
        raise PactlError("pactl : délai de 2 s dépassé") from exc

    if result.returncode != 0:
        message = result.stderr.strip()
        raise PactlError(message or f"pactl : code de sortie {result.returncode}")
    return result.stdout


def read_snapshot(run: Runner) -> Snapshot:
    default_sink = run(["get-default-sink"]).strip()
    default_source = run(["get-default-source"]).strip()
    sinks = _devices_by_index(run, "sinks")
    sources = _devices_by_index(run, "sources")
    outputs = list(sinks.values())
    inputs = list(sources.values())
    usages = _read_usages(run, False, sinks) + _read_usages(run, True, sources)
    return Snapshot(
        default_output=next((device for device in outputs if device.id == default_sink), None),
        default_input=next((device for device in inputs if device.id == default_source), None),
        outputs=outputs,
        inputs=inputs,
        usages=usages,
    )


def set_default(run: Runner, is_input: bool, device_id: str) -> bool:
    device_type = "source" if is_input else "sink"
    stream_type = "source-output" if is_input else "sink-input"
    monitor_sources = set()
    try:
        run([f"set-default-{device_type}", device_id])
        streams = _active_streams(run, f"{stream_type}s")
        if is_input and streams:
            monitor_sources = {
                source["index"] for source in _list_entries(run, "sources")
                if _is_monitor_source(source)
            }
    except PactlError:
        return False

    success = True
    for stream in streams:
        if is_input and stream.get("source") in monitor_sources:
            continue
        try:
            run([f"move-{stream_type}", str(stream["index"]), device_id])
        except PactlError:
            success = False
    return success


def _list_entries(run: Runner, kind: str) -> list[dict]:
    response = run(["-f", "json", "list", kind])
    try:
        entries = json.loads(response)
    except json.JSONDecodeError as exc:
        raise PactlError(f"pactl list {kind} : JSON invalide") from exc
    if not isinstance(entries, list) or any(not isinstance(entry, dict) for entry in entries):
        raise PactlError(f"pactl list {kind} : liste d'objets JSON attendue")
    return entries


def _is_monitor_source(source: dict) -> bool:
    return source.get("monitor_of_sink") is not None or source["name"].endswith(".monitor")


def _devices_by_index(run: Runner, kind: str) -> dict[int, Device]:
    return {
        entry["index"]: Device(entry["name"], entry.get("description") or entry["name"])
        for entry in _list_entries(run, kind)
        if kind != "sources" or not _is_monitor_source(entry)
    }


def _active_streams(run: Runner, kind: str) -> list[dict]:
    return [
        stream for stream in _list_entries(run, kind)
        if not stream.get("corked")
        and (stream.get("properties") or {}).get("application.id") != "org.PulseAudio.pavucontrol"
    ]


def _read_usages(run: Runner, is_input: bool, devices: dict[int, Device]) -> list[Usage]:
    device_field = "source" if is_input else "sink"
    kind = "source-outputs" if is_input else "sink-inputs"
    usages: list[Usage] = []
    for stream in _active_streams(run, kind):
        device = devices.get(stream.get(device_field))
        if device is not None:
            usages.append(Usage(is_input, reported_app_name(stream.get("properties") or {}), device))
    return usages
