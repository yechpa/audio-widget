#!/bin/sh
set -eu

french=0
for locale in "${LC_ALL:-}" "${LC_MESSAGES:-}" "${LANG:-}" "${LANGUAGE:-}"; do
    case $locale in fr*) french=1; break ;; esac
done

say() {
    if [ "$french" -eq 1 ]; then
        format=$2
    else
        format=$1
    fi
    shift 2
    printf "$format\n" "$@"
}

usage() {
    say 'Usage: sh install.sh [--check]' 'Utilisation : sh install.sh [--check]'
    say '  --check  Check dependencies without writing any files.' \
        '  --check  Vérifie les dépendances sans écrire de fichiers.'
}

check_only=0
case ${1:-} in
    -h|--help) usage; exit 0 ;;
    --check) check_only=1; shift ;;
esac
if [ "$#" -ne 0 ]; then
    usage >&2
    exit 2
fi

python_bin=${PYTHON:-python3}
missing=0

if ! "$python_bin" -B -c 'import sys; sys.exit(sys.version_info < (3, 10))' 2>/dev/null; then
    say 'Python 3.10 or later is required.' 'Python 3.10 ou plus récent est requis.' >&2
    if command -v apt-get >/dev/null 2>&1; then
        printf '%s\n' 'sudo apt install python3'
    elif command -v pacman >/dev/null 2>&1; then
        printf '%s\n' 'sudo pacman -S python'
    fi
    missing=1
elif ! "$python_bin" -B -c 'from PySide6.QtWidgets import QApplication' 2>/dev/null; then
    say 'PySide6 with Qt Widgets is required for this Python.' \
        'PySide6 avec Qt Widgets est requis pour ce Python.' >&2
    if command -v pacman >/dev/null 2>&1; then
        printf '%s\n' 'sudo pacman -S pyside6'
    else
        if command -v apt-get >/dev/null 2>&1; then
            say 'If PySide6 is packaged for your Ubuntu version:' \
                'Si le paquet PySide6 est disponible sur votre version d’Ubuntu :' >&2
            printf '%s\n' 'sudo apt install python3-pyside6.qtwidgets'
            say 'To use a virtual environment on Ubuntu:' \
                'Pour utiliser un environnement virtuel sur Ubuntu :' >&2
            printf '%s\n' 'sudo apt install python3-venv libxcb-cursor0'
        fi
        printf '%s\n' 'python3 -m venv .venv' '.venv/bin/python -m pip install PySide6' \
            'PYTHON=.venv/bin/python sh install.sh'
    fi
    missing=1
fi

if ! command -v pactl >/dev/null 2>&1; then
    say 'pactl is required.' 'pactl est requis.' >&2
    if command -v apt-get >/dev/null 2>&1; then
        printf '%s\n' 'sudo apt install pulseaudio-utils'
    elif command -v pacman >/dev/null 2>&1; then
        printf '%s\n' 'sudo pacman -S libpulse'
    fi
    missing=1
fi

[ "$missing" -eq 0 ] || exit 1
[ "$check_only" -eq 0 ] || exit 0

project=$(CDPATH='' cd -P "$(dirname "$0")" && pwd)
entry=$("$python_bin" -B -c '
import sys
sys.path.insert(0, sys.argv[1])
from widgetaudio.__main__ import desktop_entry
print(desktop_entry(), end="")
' "$project")

case ${XDG_DATA_HOME:-} in
    /*) applications_dir=$XDG_DATA_HOME/applications ;;
    *) applications_dir=$HOME/.local/share/applications ;;
esac
desktop_file=$applications_dir/widget-audio.desktop
mkdir -p "$applications_dir"
temporary=$(mktemp -d "$applications_dir/.widget-audio.XXXXXXXX")
trap 'rm -rf -- "$temporary"' 0
trap 'exit 1' HUP INT TERM
printf '%s\n' "$entry" > "$temporary/widget-audio.desktop"
mv -fT -- "$temporary/widget-audio.desktop" "$desktop_file"
say 'Shortcut installed at %s' 'Raccourci installé dans %s' "$desktop_file"
