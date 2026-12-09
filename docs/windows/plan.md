# Widget audio : plan de développement

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans (le code peut être délégué à Codex tâche par tâche, avec relecture avant de passer à la suivante). Étapes suivies avec les cases `- [ ]`.

**Goal:** un `WidgetAudio.exe` qui montre en permanence les périphériques audio par défaut et les applications qui les utilisent.

**Architecture:** logique pure (règles et textes) séparée de la lecture Core Audio (COM) et de la fenêtre WinForms. La fenêtre lit un `Snapshot` chaque seconde et affiche le résultat de `ViewBuilder.Build`.

**Tech Stack:** C# 5, .NET Framework 4, WinForms, Core Audio en interop COM.

**Spec:** `widget-audio/conception.md`

## Global Constraints
- Compilation avec `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` : pas de syntaxe C# 6+ (`$""`, `?.`, `nameof`, `=>` sur les membres).
- Un seul `.exe`, aucune dépendance, aucun droit administrateur, aucun réseau, aucun accès au contenu audio.
- Scripts en `.cmd` (les `.ps1` sont bloqués sur ce PC).
- Textes de l'interface en français : `SORTIE`, `MICRO`, `appels :`, `Aucun`, `Lancer au démarrage de Windows`, `Quitter`.
- Mise à jour toutes les 1 000 ms.
- Pas de dépôt git : pas d'étape de commit.

## Review Focus
1. Aucun micro ou aucune sortie : afficher `Aucun`, sans plantage (tâche 1).
2. Périphérique débranché pendant une lecture : il est ignoré, le widget continue (tâches 2 et 4).
3. Position mémorisée hors écran (second écran retiré) : retour en haut à droite (tâche 3).
4. Processus terminé ou composant WebView2 : un nom lisible, jamais d'erreur (tâche 1).
5. Double lancement : une seule fenêtre (tâche 3).

## Fichiers
- `widget-audio/src/Model.cs` : types, règles `⚠`, noms d'applications.
- `widget-audio/src/CoreAudio.cs` : interop COM, lecture du `Snapshot`.
- `widget-audio/src/Widget.cs` : fenêtre, croix, menu, position, démarrage.
- `widget-audio/tests/Tests.cs` : tests en console, sans bibliothèque.
- `widget-audio/test.cmd`, `widget-audio/build.cmd` : sortie dans `widget-audio/bin/`.

---

### Task 1: Règles et textes

**Files:** Create `src/Model.cs`, `tests/Tests.cs`, `test.cmd`

**Interfaces (Produces):**
```csharp
class Device   { string Id; string Name; }
class Usage    { bool IsInput; int ProcessId; string AppName; Device Device; }
class Snapshot { Device DefaultOutput, CommOutput, DefaultInput, CommInput; List<Usage> Usages; }
class Row      { string Text; bool Warning; }
class Section  { string Title; string DeviceName; Row Comm; List<Row> Apps; }
class ProcInfo { string Name; int ParentId; }
static class ViewBuilder { static List<Section> Build(Snapshot s); } // [0]=SORTIE, [1]=MICRO
static class AppNames    { static string Resolve(int pid, Func<int, ProcInfo> lookup); }
```

- [ ] **Step 1: Écrire les tests** (`Check.Equal(expected, actual)` maison, code de sortie 1 au premier échec)

```csharp
// d = casque, h = casque Hands-Free, u = micro USB, r = micro intégré
// Snapshot: DefaultOutput=d, CommOutput=h, DefaultInput=u, CommInput=u
var v = ViewBuilder.Build(s);
Check.Equal("SORTIE", v[0].Title);
Check.Equal("appels : " + h.Name, v[0].Comm.Text);  Check.Equal(true,  v[0].Comm.Warning);
Check.Equal(false, v[1].Comm.Warning);
// Teams sur d (sortie)
Check.Equal("● Teams", v[0].Apps[0].Text);          Check.Equal(false, v[0].Apps[0].Warning);
// WhatsApp sur r (entrée)
Check.Equal("● WhatsApp → " + r.Name, v[1].Apps[0].Text); Check.Equal(true, v[1].Apps[0].Warning);
// application sur h (défaut de communication) : flèche, sans alerte
Check.Equal("● Teams → " + h.Name, row.Text);       Check.Equal(false, row.Warning);
// deux sessions même application + même périphérique : une seule ligne
Check.Equal(1, v[0].Apps.Count);
// Snapshot vide (tous les Device à null, aucune Usage)
Check.Equal("Aucun", empty[1].DeviceName);
Check.Equal("appels : Aucun", empty[1].Comm.Text);  Check.Equal(false, empty[1].Comm.Warning);
// noms
Check.Equal("Teams",    AppNames.Resolve(1, Fake("ms-teams")));
Check.Equal("WhatsApp", AppNames.Resolve(1, Fake("WhatsApp.Root")));
Check.Equal("WhatsApp", AppNames.Resolve(3, Chain("msedgewebview2", "msedgewebview2", "WhatsApp.Root")));
Check.Equal("Processus 42", AppNames.Resolve(42, pid => null));
Check.Equal("WebView2", AppNames.Resolve(5, SelfParent("msedgewebview2"))); // boucle de parents
Check.Equal("vlc", AppNames.Resolve(1, Fake("vlc")));
```

- [ ] **Step 2:** `.\test.cmd` : échec attendu à la compilation (types absents).
- [ ] **Step 3:** Implémenter `Model.cs`. Noms : `ms-teams`/`Teams` → `Teams`, `WhatsApp`/`WhatsApp.Root` → `WhatsApp`, `chrome` → `Chrome`, `msedge` → `Edge`, sinon le nom du processus. Pour `msedgewebview2`, remonter les parents (10 niveaux au plus). Comparaisons de périphériques par `Id`.
- [ ] **Step 4:** `.\test.cmd` : tous les tests passent, code de sortie 0.

### Task 2: Lecture de l'audio Windows

**Files:** Create `src/CoreAudio.cs` ; Modify `tests/Tests.cs`, `test.cmd`

**Interfaces:** Consumes les types de la tâche 1. Produces `static class AudioReader { static Snapshot Read(); }`

- [ ] **Step 1:** Ajouter le mode `.\test.cmd probe` qui imprime les quatre défauts et chaque `Usage` (application, sens, périphérique).
- [ ] **Step 2:** Implémenter `Read()` : `IMMDeviceEnumerator` ; défauts avec les rôles `eConsole` (0) et `eCommunications` (2) ; périphériques `DEVICE_STATE_ACTIVE` ; sessions `IAudioSessionControl2` à l'état actif (1), sans les sons système ni le PID 0 ; nom convivial `{a45c254e-df1c-4efd-8020-67d146a850e0},14` ; parents des processus via `CreateToolhelp32Snapshot`. Un `try/catch` par périphérique et par session ; libérer chaque objet COM.
- [ ] **Step 3:** `.\test.cmd probe` avec le micro USB branché : les noms correspondent aux réglages Son de Windows.
- [ ] **Step 4:** Même commande pendant un enregistrement dans « Enregistreur vocal » : l'application apparaît sur le bon micro.

### Task 3: Fenêtre

**Files:** Create `src/Widget.cs`, `build.cmd` ; Modify `tests/Tests.cs`

**Interfaces:** Consumes `AudioReader.Read()`, `ViewBuilder.Build`. Produces `static class Placement { static Point Choose(Point? saved, Size window, Rectangle[] workingAreas, Rectangle primary); }`

- [ ] **Step 1:** Tests de `Placement` (fenêtre 340×200, écran 1920×1040, marge 12) : `null` → (1568, 12) ; (100,100) → (100,100) ; (3000,100) → (1568, 12). Lancer : échec.
- [ ] **Step 2:** Implémenter `Placement`, relancer : succès.
- [ ] **Step 3:** Fenêtre sombre sans bordure, 340 px de large, hauteur selon le contenu, `TopMost`, ne prend pas le focus (`WS_EX_NOACTIVATE`), absente de la barre des tâches, déplaçable à la souris. Croix `✕` en haut à droite : quitte. `⚠` en orange. Noms trop longs coupés avec `…`, nom complet en infobulle.
- [ ] **Step 4:** Menu clic droit : `Lancer au démarrage de Windows` (coche ; valeur `WidgetAudio` sous `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` ; décoché au départ) et `Quitter`. Position dans `%APPDATA%\WidgetAudio\position.txt`. Mutex `WidgetAudio` : un second lancement se termine aussitôt.
- [ ] **Step 5:** `.\build.cmd` (`/target:winexe`) produit `bin\WidgetAudio.exe`. Lancer deux fois : une seule fenêtre. La croix arrête le processus. La position revient après relance.

### Task 4: Essais réels

**Files:** Create `widget-audio/LISEZMOI.md` ; Modify `src/Model.cs` si un nom d'application est mauvais

- [ ] **Step 1:** Changer le défaut dans Windows, puis débrancher et rebrancher le micro USB : le widget suit en 2 secondes au plus, sans planter.
- [ ] **Step 2 (avec l'utilisateur):** appel d'essai Teams puis WhatsApp : bonne application, bon micro. Pour tout nom technique, ajouter un test dans `Tests.cs`, puis la correspondance.
- [ ] **Step 3:** Après 10 minutes, processeur proche de 0 % et mémoire stable dans le Gestionnaire des tâches.
- [ ] **Step 4:** `LISEZMOI.md` : lancer, fermer, démarrage automatique, sens de `⚠`, limites connues.

---

## Version 2

### Task 5: Liste et changement de périphérique
**Files:** `src/Model.cs`, `src/CoreAudio.cs`, `src/PolicyConfig.cs` (nouveau), `tests/Tests.cs`
**Interfaces:** `Snapshot.Outputs`, `Snapshot.Inputs` (`List<Device>`, actifs, triés par nom) ; `Section.IsInput`, `Section.Devices`, `Section.DefaultId` ; `static bool DeviceSwitcher.SetDefault(string deviceId, Func<string,int,int> setRole)` appelle les rôles 0,1,2 et rend `false` si un HRESULT est négatif ou si une exception survient ; `static bool PolicyConfig.SetDefault(string deviceId)`.
- [ ] Tests d'abord : les trois rôles appelés dans l'ordre ; HRESULT négatif -> false ; exception -> false ; id vide -> false sans appel ; `Build` remplit `Devices` et `DefaultId`.
- [ ] `test.cmd realign` : réécrit chaque rôle (0,1,2) avec son périphérique ACTUEL (aucun changement de réglage) et imprime le résultat.

### Task 6: Interface
**Files:** `src/Widget.cs`, `tests/Tests.cs`, `LISEZMOI.md`
**Interfaces:** `static int Opacity.Parse(string text)` : 100, 80, 65 ou 50, sinon 80.
- [ ] Tests de `Opacity.Parse` d'abord (`"65"`->65, `"37"`->80, `""`->80, `null`->80).
- [ ] `▾`, menus, `⚙`, opacité selon la section « Version 2 » de la conception. La liste ouverte garde les périphériques affichés à l'ouverture.
