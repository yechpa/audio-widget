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
    say 'Usage: sh deploy.sh [--no-start]' 'Utilisation : sh deploy.sh [--no-start]'
    say '  --no-start  Install or update without starting the widget.' \
        '  --no-start  Installe ou met à jour sans lancer le widget.'
}

start=1
case ${1:-} in
    -h|--help) usage; exit 0 ;;
    --no-start) start=0; shift ;;
esac
if [ "$#" -ne 0 ]; then
    usage >&2
    exit 2
fi

project=$(CDPATH='' cd -P -- "$(dirname -- "$0")" && pwd -P)
sh "$project/install.sh" --check

case ${XDG_DATA_HOME:-} in
    /*) data_home=$XDG_DATA_HOME ;;
    *) data_home=$HOME/.local/share ;;
esac
case ${XDG_CONFIG_HOME:-} in
    /*) config_home=$XDG_CONFIG_HOME ;;
    *) config_home=$HOME/.config ;;
esac
install_dir=$data_home/audio-widget
launcher=$data_home/applications/widget-audio.desktop
autostart=$config_home/autostart/widget-audio.desktop

if [ -d "$install_dir" ]; then
    current_install=$(CDPATH='' cd -P -- "$install_dir" && pwd -P)
    case $project/ in
        "$current_install/"*)
            say 'Run deploy.sh from a separate copy of the project.' \
                'Lancez deploy.sh depuis une autre copie du projet.' >&2
            exit 1
            ;;
    esac
fi

# Keep a relative PYTHON path usable after switching to the installed directory.
python_bin=${PYTHON:-python3}
case $python_bin in
    /*) ;;
    */*) python_bin=$(pwd -P)/$python_bin ;;
    *)
        python_bin=$(command -v "$python_bin")
        case $python_bin in /*) ;; *) python_bin=$(pwd -P)/$python_bin ;; esac
        ;;
esac

widget_pids() {
    # Verify the argument boundaries because pgrep flattens the command line.
    pgrep -u "$(id -u)" -f -- '(^|[[:space:]])-m[[:space:]]+widgetaudio([[:space:]]|$)' |
        while IFS= read -r pid; do
            [ "$pid" != "$$" ] || continue
            if (xargs -0 sh -c '
                previous=
                for argument do
                    [ "$previous" = -m ] && [ "$argument" = widgetaudio ] && exit 0
                    previous=$argument
                done
                exit 1
            ' sh < "/proc/$pid/cmdline") 2>/dev/null; then
                printf '%s\n' "$pid"
            fi
        done
}

stop_widget() {
    pids=$(widget_pids)
    [ -n "$pids" ] || return 0
    for pid in $pids; do kill -TERM "$pid" 2>/dev/null || :; done
    for second in 1 2 3; do
        [ -n "$(widget_pids)" ] || return 0
        sleep 1
    done
    for pid in $(widget_pids); do kill -KILL "$pid" 2>/dev/null || :; done
}

exchange_directories() {
    # Linux renameat2 exchanges two paths in a single operation, even when both
    # contain files. The staged copy lives on the same filesystem.
    "$python_bin" -B -c '
import ctypes
import os
import sys

renameat2 = ctypes.CDLL(None, use_errno=True).renameat2
renameat2.argtypes = (ctypes.c_int, ctypes.c_char_p, ctypes.c_int, ctypes.c_char_p, ctypes.c_uint)
at_fdcwd, rename_exchange = -100, 2
if renameat2(at_fdcwd, os.fsencode(sys.argv[1]), at_fdcwd, os.fsencode(sys.argv[2]), rename_exchange):
    errno = ctypes.get_errno()
    raise OSError(errno, os.strerror(errno))
' "$1" "$2"
}

stop_widget
if [ -n "$pids" ]; then
    say 'Stopped the running widget.' 'Le widget en cours d’exécution a été arrêté.'
fi

mkdir -p -- "$data_home"
temporary=$(mktemp -d "$data_home/.audio-widget.XXXXXXXX")
autostart_temp=
trap 'rm -rf -- "$temporary"; if [ -n "$autostart_temp" ]; then rm -rf -- "$autostart_temp"; fi' 0
trap 'exit 1' HUP INT TERM
staged=$temporary/copy
mkdir -- "$staged"
tar -C "$project" --exclude=__pycache__ -cf "$temporary/copy.tar" \
    widgetaudio install.sh uninstall.sh deploy.sh widget-audio.desktop README.md LISEZMOI.md
tar -C "$staged" -xf "$temporary/copy.tar"

replacing=0
if [ -e "$install_dir" ] || [ -L "$install_dir" ]; then
    if ! exchange_directories "$staged" "$install_dir" 2>/dev/null; then
        say 'Could not replace the installation at %s.' \
            'Impossible de remplacer l’installation dans %s.' "$install_dir" >&2
        exit 1
    fi
    replacing=1
else
    mv -T -- "$staged" "$install_dir"
fi

if ! PYTHON="$python_bin" sh "$install_dir/install.sh"; then
    if [ "$replacing" -eq 1 ]; then
        if ! exchange_directories "$staged" "$install_dir"; then
            trap - 0
            say 'Previous installation saved at %s.' \
                'Installation précédente conservée dans %s.' "$staged" >&2
        fi
    else
        mv -T -- "$install_dir" "$staged"
    fi
    exit 1
fi
say 'Installed the widget at %s' 'Widget installé dans %s' "$install_dir"

if [ -e "$autostart" ] || [ -L "$autostart" ]; then
    autostart_temp=$(mktemp -d "$config_home/autostart/.widget-audio.XXXXXXXX")
    cp -- "$launcher" "$autostart_temp/widget-audio.desktop"
    mv -fT -- "$autostart_temp/widget-audio.desktop" "$autostart"
    say 'Updated the start-at-login shortcut at %s' \
        'Raccourci de démarrage automatique mis à jour dans %s' "$autostart"
fi

if [ "$start" -eq 1 ]; then
    (
        cd -- "$install_dir"
        if command -v setsid >/dev/null 2>&1; then
            exec setsid "$python_bin" -m widgetaudio
        else
            exec nohup "$python_bin" -m widgetaudio
        fi
    ) </dev/null >/dev/null 2>&1 &
    say 'Started the widget in the background.' 'Le widget a été lancé en arrière-plan.'
fi
