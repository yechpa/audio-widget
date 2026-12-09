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
    say 'Usage: sh uninstall.sh [--purge]' 'Utilisation : sh uninstall.sh [--purge]'
    say '  --purge  Also remove the widget settings.' \
        '  --purge  Supprime aussi les réglages du widget.'
}

purge=0
case ${1:-} in
    -h|--help) usage; exit 0 ;;
    --purge) purge=1; shift ;;
esac
if [ "$#" -ne 0 ]; then
    usage >&2
    exit 2
fi

case ${XDG_DATA_HOME:-} in
    /*) data_home=$XDG_DATA_HOME ;;
    *) data_home=$HOME/.local/share ;;
esac
case ${XDG_CONFIG_HOME:-} in
    /*) config_home=$XDG_CONFIG_HOME ;;
    *) config_home=$HOME/.config ;;
esac
applications_dir=$data_home/applications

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

remove_tree() {
    [ -e "$1" ] || [ -L "$1" ] || return 0
    if [ -d "$1" ] && [ ! -L "$1" ]; then
        directory=$(CDPATH='' cd -P -- "$1" && pwd -P)
        case $working_dir/ in
            "$directory/"*)
                say 'Kept %s because it contains the current directory.' \
                    'Dossier %s conservé car il contient le dossier courant.' "$1"
                return 0
                ;;
        esac
    fi
    rm -rf -- "$1"
    say 'Removed %s' 'Suppression de %s' "$1"
}

working_dir=$(pwd -P)
stop_widget
for shortcut in "$applications_dir/widget-audio.desktop" "$config_home/autostart/widget-audio.desktop"; do
    if [ -e "$shortcut" ] || [ -L "$shortcut" ]; then
        rm -f -- "$shortcut"
        say 'Removed %s' 'Suppression de %s' "$shortcut"
    fi
done
remove_tree "$data_home/audio-widget"
if [ "$purge" -eq 1 ]; then
    remove_tree "$config_home/widgetaudio"
fi

if [ -d "$applications_dir" ] && command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$applications_dir" >/dev/null 2>&1 || :
fi
