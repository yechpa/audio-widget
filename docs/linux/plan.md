# Widget audio Linux : plan de développement

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans (code délégué à Codex tâche par tâche, relu avant la suivante). Étapes suivies avec `- [ ]`.

**Goal:** un widget Qt qui montre les périphériques audio par défaut et les applications qui les utilisent, et permet de changer de périphérique, sur Ubuntu et CachyOS.

**Architecture:** `model.py` (règles pures) ← `pactl.py` (lecture/commandes via `pactl`, injectable) ← `ui.py` (Qt, lecture dans un thread). Seuls `model.py` et `pactl.py` sont testés automatiquement.

**Tech Stack:** Python 3.10+, PySide6, `pactl` (PipeWire/PulseAudio), `unittest`.

**Spec:** `widget-audio-linux/conception.md`

## Global Constraints
- Python 3.10 minimum, aucune dépendance hors PySide6 et la bibliothèque standard.
- Tests : `python -I tests/run.py` depuis `widget-audio-linux/` (exécutables sous Windows), sans Qt ni `pactl`.
- Textes en français : `SORTIE`, `MICRO`, `Aucun`, `Lancer à l'ouverture de session`, `Quitter`, `Opacité`, `Ouvrir les réglages Son`.
- Appels `pactl` : délai 2 s, jamais sur le fil de l'interface, jamais `shell=True`.
- Opacité 80 % au départ, 100 % au survol ou menu ouvert ; mise à jour toutes les 1 000 ms.
- Aucun accès réseau, aucun root, aucun changement de réglage sans clic.

## Review Focus
1. Aucun périphérique, ou `pactl` absent : afficher `Aucun` / « pactl introuvable », sans plantage (tâches 1, 2).
2. `pactl` lent, en erreur ou JSON invalide : garder la dernière vue, réessayer (tâche 2).
3. Flux pointant vers un index de périphérique inconnu : ignoré (tâche 2).
4. Position mémorisée hors écran : retour en haut à droite ; croix toujours visible (tâche 1).
5. Double lancement : une seule fenêtre ; XWayland absent : repli natif sans plantage (tâche 3).

## Fichiers (`widget-audio-linux/`)
- `widgetaudio/model.py`, `widgetaudio/pactl.py`, `widgetaudio/ui.py`, `widgetaudio/__main__.py`, `widgetaudio/__init__.py`
- `tests/run.py` (lance `unittest`, ajoute le dossier parent à `sys.path`), `tests/test_model.py`, `tests/test_pactl.py`
- `install.sh`, `widget-audio.desktop`, `LISEZMOI.md`

---

### Task 1: Règles pures (`model.py`)

**Interfaces (Produces):**
```python
@dataclass(frozen=True) class Device: id: str; name: str
@dataclass(frozen=True) class Usage: is_input: bool; app: str; device: Device | None
@dataclass class Snapshot: default_output: Device|None; default_input: Device|None; outputs: list[Device]; inputs: list[Device]; usages: list[Usage]
@dataclass(frozen=True) class Row: text: str; warning: bool
@dataclass class Section: title: str; is_input: bool; device_name: str; default_id: str|None; devices: list[Device]; apps: list[Row]
def build_view(s: Snapshot) -> list[Section]          # [0]=SORTIE, [1]=MICRO
def app_name(props: dict[str, str]) -> str
def parse_opacity(text: str | None) -> int            # 100, 80, 65, 50, sinon 80
def choose_position(saved, size, areas, primary) -> tuple[int,int]
def keep_close_visible(pos, size, close_rect, areas) -> tuple[int,int]
def on_screen(saved, size, areas) -> tuple[int,int] | None
```

- [ ] **Step 1: Tests d'abord** (`tests/test_model.py`), avec d = casque (défaut), r = micro intégré, u = micro USB (défaut) :
  - `build_view` : titres `SORTIE`/`MICRO` ; app sur le défaut → `Row("● Brave", False)` ; app sur un autre périphérique → `Row("● WhatsApp → " + r.name, True)` ; deux usages identiques (même app, même périphérique) → une ligne ; snapshot vide → `device_name == "Aucun"`, `apps == []`.
  - `app_name` : `application.name` prioritaire ; sinon `application.process.binary` ; sinon `"Flux"` ; alias : `ms-teams`, `teams` → `Teams` ; `whatsapp`, `WhatsApp Web` → `WhatsApp` ; `brave-browser`, `brave` → `Brave` ; `google-chrome`, `chrome` → `Chrome` ; `firefox` → `Firefox` ; casse ignorée.
  - `parse_opacity` : `"65"`→65, `"37"`→80, `""`→80, `None`→80, `"abc"`→80.
  - Placement : portage des assertions de `widget-audio/tests/Tests.cs` (`CheckPlacement`, `CheckCloseButtonPlacement`, `OnScreen`), mêmes nombres.
- [ ] **Step 2:** `python -I tests/run.py` : échec attendu (module absent).
- [ ] **Step 3:** Implémenter `model.py` ; port de `Placement.cs` pour le placement.
- [ ] **Step 4:** `python -I tests/run.py` : tous passent, code de sortie 0.

### Task 2: Lecture et commandes `pactl` (`pactl.py`)

**Interfaces:** Consumes `model.py`. Produces :
```python
Runner = Callable[[list[str]], str]          # lève PactlError (échec, délai, absent)
class PactlError(Exception)
def system_runner(args: list[str]) -> str    # subprocess, timeout 2 s, sans shell
def read_snapshot(run: Runner) -> Snapshot
def set_default(run: Runner, is_input: bool, device_id: str) -> bool   # set-default + déplace les flux actifs de ce sens
```

- [ ] **Step 1: Tests d'abord** (`tests/test_pactl.py`, faux `Runner` avec JSON `pactl` d'exemple) :
  - `read_snapshot` : défauts lus via `get-default-sink`/`get-default-source` ; sources dont `monitor_of_sink` n'est pas nul exclues ; flux `corked: true` exclus ; flux `application.id == "org.PulseAudio.pavucontrol"` exclus ; flux dont `sink`/`source` est un index inconnu ignoré ; noms via `model.app_name`.
  - `PactlError` d'un appel → `read_snapshot` le laisse remonter ; JSON invalide → `PactlError`.
  - `set_default(is_input=True, "alsa_input.usb")` : appelle `set-default-source`, puis `move-source-output <index> <id>` pour chaque flux non en pause ; rend `False` si `set-default` échoue ; un échec de déplacement n'annule pas le reste mais rend `False`.
- [ ] **Step 2:** lancer les tests : échec. **Step 3:** implémenter (`-f json list sinks|sources|sink-inputs|source-outputs`). **Step 4:** tests verts.

### Task 3: Fenêtre Qt (`ui.py`, `__main__.py`)

**Interfaces:** Consumes `pactl.read_snapshot`, `system_runner`, `set_default`, `model.*`. Produces `python -m widgetaudio` (lance le widget).

- [ ] **Step 1:** `__main__.py` : si `WAYLAND_DISPLAY` est défini et le plugin `xcb` disponible, définir `QT_QPA_PLATFORM=xcb` avant `QApplication` ; instance unique (`QLockFile` dans le dossier d'exécution utilisateur) ; second lancement : se termine.
- [ ] **Step 2:** `ui.py` selon la conception : sans bordure, sombre, toujours au premier plan (`WindowStaysOnTopHint | Tool`, `WA_ShowWithoutActivating`, `WindowDoesNotAcceptFocus`), largeur 340 px logiques, déplaçable, position dans `~/.config/widgetaudio/position`, opacité dans `~/.config/widgetaudio/opacity`, `✕`, `⚙`, `▾`, `⚠` orange, noms longs coupés avec `…` et infobulle, menus clic droit (Opacité, Lancer à l'ouverture de session via `~/.config/autostart/widget-audio.desktop`, Quitter).
- [ ] **Step 3:** lecture dans un thread (`QThread`) toutes les secondes ; une lecture en cours empêche la suivante ; échec → dernière vue conservée, message « pactl introuvable » si `FileNotFoundError` ; repaint seulement si la vue change ; croix toujours visible (`keep_close_visible`).
- [ ] **Step 4:** `⚙` essaie dans l'ordre `gnome-control-center sound`, `systemsettings kcm_pulseaudio`, `pavucontrol` (premier trouvé par `shutil.which`) ; sinon message court.
- [ ] **Step 5 (vérification locale) :** `python -I -m py_compile widgetaudio/ui.py widgetaudio/__main__.py` sans erreur ; `python -I tests/run.py` vert.
- [ ] **Step 6 (sur Ubuntu et CachyOS, par l'utilisateur) :** les vérifications de la conception.

### Task 4: Installation et mode d'emploi

**Files:** `install.sh`, `widget-audio.desktop`, `LISEZMOI.md`
- [ ] **Step 1:** `install.sh` (POSIX sh, sans root) : vérifie Python ≥ 3.10, `pactl`, et l'import de PySide6 ; sinon affiche la commande adaptée (`sudo apt install python3-pyside6.qtwidgets` sur Ubuntu, `sudo pacman -S pyside6` sur CachyOS, ou `python3 -m venv` + `pip install PySide6`) sans l'exécuter ; installe `~/.local/share/applications/widget-audio.desktop` avec le chemin absolu du dossier ; ne modifie rien d'autre.
- [ ] **Step 2:** `LISEZMOI.md` en français : installer, lancer, épingler le raccourci au dock/à la barre, fermer, démarrage automatique, limites connues.
- [ ] **Step 3:** `sh -n install.sh` (si `sh` disponible) sans erreur.
