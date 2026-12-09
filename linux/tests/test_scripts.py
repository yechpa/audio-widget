import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SH = shutil.which("sh")
PROJECT = Path(__file__).resolve().parents[1]


@unittest.skipUnless(SH, "sh is not available")
class ScriptTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="widget scripts ")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.home = self.root / "home"
        self.home.mkdir()
        self.bin = self.root / "bin"
        self.bin.mkdir()
        self.shell_root = self.shell_path(self.root)
        self.env = os.environ.copy()
        for key in ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "PYTHON", "LC_ALL", "LC_MESSAGES", "LANG", "LANGUAGE"):
            self.env.pop(key, None)
        self.env.update(
            HOME=self.shell_root + "/home",
            PATH=str(self.bin) + os.pathsep + self.env.get("PATH", ""),
            TEST_ROOT=self.shell_root,
            TEST_PYTHON=self.shell_path(sys.executable),
        )
        self.data = self.home / ".local" / "share"
        self.config = self.home / ".config"
        self.stub("python3", """
case $3 in
    *sys.version_info*|*PySide6*) [ "${FAIL_CHECK:-0}" = 0 ] ;;
    *desktop_entry*) printf '[Desktop Entry]\nPath=%s\n' "$4" ;;
    *renameat2*) exec "$TEST_PYTHON" "$@" ;;
    *) exit 2 ;;
esac
""")
        self.stub("pactl", "exit 0\n")
        self.stub("apt-get", "exit 2\n")
        self.stub("pgrep", 'touch "$TEST_ROOT/pgrep-called"\nexit 1\n')
        self.stub("setsid", 'touch "$TEST_ROOT/setsid-called"\n')
        self.stub("update-desktop-database", 'printf "%s\n" "$1" > "$TEST_ROOT/database-dir"\nexit 1\n')

    def shell_path(self, path):
        if os.name != "nt":
            return str(path)
        result = subprocess.run(
            [SH, "-c", 'cygpath -u "$1"', "sh", str(path)], check=True,
            capture_output=True, text=True,
        )
        return result.stdout.rstrip("\n")

    def stub(self, name, content):
        path = self.bin / name
        path.write_bytes(("#!/bin/sh\n" + content).encode())
        path.chmod(0o755)

    @property
    def installed(self):
        return self.data / "audio-widget"

    @property
    def launcher(self):
        return self.data / "applications" / "widget-audio.desktop"

    @property
    def autostart(self):
        return self.config / "autostart" / "widget-audio.desktop"

    @property
    def settings(self):
        return self.config / "widgetaudio"

    def write(self, path, content="old"):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")

    def run_script(self, name, *args, cwd=PROJECT, script=None):
        return subprocess.run(
            [SH, script or "./" + name, *args], cwd=cwd, env=self.env,
            capture_output=True, encoding="utf-8", timeout=15,
        )

    def assert_success(self, result):
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def seed_installation(self):
        self.write(self.launcher)
        self.write(self.autostart)
        self.write(self.settings / "opacity", "65")
        self.write(self.installed / "stale")

    def test_uninstall_preserves_settings_and_is_idempotent(self):
        self.env.update(XDG_DATA_HOME="relative-data", XDG_CONFIG_HOME="relative-config")
        self.seed_installation()

        self.assert_success(self.run_script("uninstall.sh"))
        for path in (self.launcher, self.autostart, self.installed):
            self.assertFalse(path.exists(), path)
        self.assertEqual((self.settings / "opacity").read_text(), "65")
        self.assertEqual(
            (self.root / "database-dir").read_text().strip(),
            self.shell_root + "/home/.local/share/applications",
        )
        second = self.run_script("uninstall.sh")
        self.assert_success(second)
        self.assertEqual(second.stdout + second.stderr, "")

    def test_uninstall_purges_settings_with_absolute_xdg_paths(self):
        self.data = self.home / "my data"
        self.config = self.home / "my config"
        self.env.update(
            XDG_DATA_HOME=self.shell_root + "/home/my data",
            XDG_CONFIG_HOME=self.shell_root + "/home/my config",
        )
        self.seed_installation()
        shutil.copyfile(PROJECT / "uninstall.sh", self.installed / "uninstall.sh")
        self.assert_success(self.run_script(
            "uninstall.sh", "--purge", cwd=self.home,
            script=self.shell_root + "/home/my data/audio-widget/uninstall.sh",
        ))
        for path in (self.launcher, self.autostart, self.installed, self.settings):
            self.assertFalse(path.exists(), path)

    def test_uninstall_keeps_the_current_directory(self):
        self.seed_installation()
        subdir = self.installed / "nested"
        subdir.mkdir()
        self.assert_success(self.run_script(
            "uninstall.sh", cwd=subdir, script=self.shell_path(PROJECT / "uninstall.sh"),
        ))
        self.assertTrue(subdir.is_dir())
        self.assertFalse(self.launcher.exists())
        self.assertFalse(self.autostart.exists())

    def test_install_check_writes_nothing(self):
        self.assert_success(self.run_script("install.sh", "--check"))
        self.assertEqual(list(self.home.iterdir()), [])

    def test_deploy_aborts_before_changes_if_check_fails(self):
        self.seed_installation()

        def snapshot():
            return {
                path.relative_to(self.home): path.read_bytes() if path.is_file() else None
                for path in self.home.rglob("*")
            }

        before = snapshot()
        self.env["FAIL_CHECK"] = "1"
        result = self.run_script("deploy.sh")
        self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
        self.assertIn("Python 3.10 or later", result.stderr)
        self.assertIn("sudo apt install python3", result.stdout)
        self.assertEqual(snapshot(), before)
        self.assertFalse((self.root / "pgrep-called").exists())
        self.assertFalse((self.root / "setsid-called").exists())

    def test_deploy_installs_and_rewrites_existing_autostart(self):
        self.data = self.home / "my data"
        self.config = self.home / "my config"
        self.env.update(
            XDG_DATA_HOME=self.shell_root + "/home/my data",
            XDG_CONFIG_HOME=self.shell_root + "/home/my config",
        )
        self.write(self.autostart)
        source = self.root / "project copy"
        shutil.copytree(PROJECT, source)
        self.write(source / "widgetaudio" / "__pycache__" / "ignored.pyc")

        self.assert_success(self.run_script("deploy.sh", "--no-start", cwd=source))
        self.assertEqual(
            {path.name for path in self.installed.iterdir()},
            {"widgetaudio", "install.sh", "uninstall.sh", "deploy.sh",
             "widget-audio.desktop", "README.md", "LISEZMOI.md"},
        )
        self.assertFalse((self.installed / "widgetaudio" / "__pycache__").exists())
        content = self.launcher.read_text()
        self.assertIn("Path=" + self.shell_root + "/home/my data/audio-widget\n", content)
        self.assertEqual(self.autostart.read_text(), content)
        self.assertFalse((self.root / "setsid-called").exists())

        result = self.run_script("deploy.sh", "--no-start", cwd=self.installed)
        self.assertNotEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("separate copy", result.stderr)
        self.assertEqual(self.launcher.read_text(), content)
        self.assertEqual(self.autostart.read_text(), content)

    @unittest.skipUnless(sys.platform == "linux", "atomic replacement uses Linux renameat2")
    def test_deploy_replaces_old_copy_without_stale_files(self):
        self.seed_installation()
        self.assert_success(self.run_script("deploy.sh", "--no-start"))
        self.assertFalse((self.installed / "stale").exists())
        self.assertTrue((self.installed / "widgetaudio" / "__main__.py").is_file())
        self.assertEqual(self.launcher.read_bytes(), self.autostart.read_bytes())
        self.assertEqual(list(self.data.glob(".audio-widget.*")), [])

    def test_help_is_localized(self):
        for script in ("install.sh", "deploy.sh", "uninstall.sh"):
            for variable in ("LC_ALL", "LC_MESSAGES", "LANG", "LANGUAGE"):
                with self.subTest(script=script, variable=variable):
                    self.env[variable] = "fr_FR"
                    result = self.run_script(script, "--help")
                    self.assert_success(result)
                    self.assertIn(f"Utilisation : sh {script}", result.stdout)
                    del self.env[variable]
            result = self.run_script(script, "-h")
            self.assert_success(result)
            self.assertIn(f"Usage: sh {script}", result.stdout)
