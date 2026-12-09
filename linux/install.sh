#!/bin/sh
# Vérifie les dépendances et installe le raccourci du widget.
set -eu

python_bin=${PYTHON:-python3}
missing=0

if ! "$python_bin" -B -c 'import sys; sys.exit(sys.version_info < (3, 10))' 2>/dev/null; then
    printf '%s\n' 'Python 3.10 ou plus récent est requis.' >&2
    if command -v apt-get >/dev/null 2>&1; then
        printf '%s\n' 'sudo apt install python3'
    elif command -v pacman >/dev/null 2>&1; then
        printf '%s\n' 'sudo pacman -S python'
    fi
    missing=1
elif ! "$python_bin" -B -c 'from PySide6.QtWidgets import QApplication' 2>/dev/null; then
    printf '%s\n' 'PySide6 avec Qt Widgets est requis pour ce Python.' >&2
    if command -v pacman >/dev/null 2>&1; then
        printf '%s\n' 'sudo pacman -S pyside6'
    else
        if command -v apt-get >/dev/null 2>&1; then
            printf '%s\n' 'Si le paquet PySide6 est disponible sur votre version d’Ubuntu :' >&2
            printf '%s\n' 'sudo apt install python3-pyside6.qtwidgets'
            printf '%s\n' 'Pour utiliser un environnement virtuel sur Ubuntu :' >&2
            printf '%s\n' 'sudo apt install python3-venv libxcb-cursor0'
        fi
        printf '%s\n' 'python3 -m venv .venv' '.venv/bin/python -m pip install PySide6' \
            'PYTHON=.venv/bin/python sh install.sh'
    fi
    missing=1
fi

if ! command -v pactl >/dev/null 2>&1; then
    printf '%s\n' 'pactl est requis.' >&2
    if command -v apt-get >/dev/null 2>&1; then
        printf '%s\n' 'sudo apt install pulseaudio-utils'
    elif command -v pacman >/dev/null 2>&1; then
        printf '%s\n' 'sudo pacman -S libpulse'
    fi
    missing=1
fi

[ "$missing" -eq 0 ] || exit 1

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
set -C
rm -f "$desktop_file"
printf '%s\n' "$entry" > "$desktop_file"
printf 'Raccourci installé dans %s\n' "$desktop_file"
