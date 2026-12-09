@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "widget_action=uninstall"
if /i "%~1"=="/?" set "widget_action=help"
if /i "%~1"=="/purge" set "widget_action=purge"
if "%widget_action%"=="uninstall" if not "%~1"=="" set "widget_action=invalid"
if not "%~2"=="" set "widget_action=invalid"
set "widget_script_dir=%~dp0"

powershell.exe -NoProfile -NonInteractive -Command ^
    "$ErrorActionPreference = 'Stop'; $french = (Get-UICulture).TwoLetterISOLanguageName -eq 'fr';" ^
    "function Say($en, $fr) { if ($french) { $fr } else { $en } };" ^
    "switch ($env:widget_action) {" ^
    "  'invalid' { [Console]::Error.WriteLine((Say 'Unknown arguments. Use uninstall.cmd /?.' 'Arguments inconnus. Utilisez uninstall.cmd /?.')); exit 2 }" ^
    "  'help' { 'uninstall.cmd [/purge]'; Say 'Removes the widget for the current user. /purge also removes saved settings.' 'Desinstalle le widget pour cet utilisateur. /purge efface aussi ses preferences.'; exit 0 }" ^
    "};" ^
    "function RequestStop($processId) {" ^
    "  $ErrorActionPreference = 'SilentlyContinue';" ^
    "  & taskkill.exe /IM WidgetAudio.exe /FI ('PID eq ' + $processId) *> $null;" ^
    "  return ($LASTEXITCODE -eq 0);" ^
    "};" ^
    "function ResolveRemovalLocation($location) {" ^
    "  $full = [IO.Path]::GetFullPath($location);" ^
    "  for ($depth = 0; $depth -lt 32; $depth++) {" ^
    "    if ($full.Length -gt [IO.Path]::GetPathRoot($full).Length) { $full = $full.TrimEnd('\') };" ^
    "    $ancestor = $full;" ^
    "    while ($ancestor) {" ^
    "      $item = Get-Item -LiteralPath $ancestor -Force -ErrorAction SilentlyContinue;" ^
    "      if ($item.LinkType -in @('Junction', 'SymbolicLink')) {" ^
    "        $target = [string](@($item.Target)[0]);" ^
    "        if (-not $target) { break };" ^
    "        if (-not [IO.Path]::IsPathRooted($target)) { $target = Join-Path ([IO.Path]::GetDirectoryName($ancestor)) $target };" ^
    "        $tail = $full.Substring($ancestor.Length).TrimStart('\');" ^
    "        $full = [IO.Path]::GetFullPath($(if ($tail) { Join-Path $target $tail } else { $target }));" ^
    "        break;" ^
    "      };" ^
    "      $ancestor = [IO.Path]::GetDirectoryName($ancestor);" ^
    "    };" ^
    "    if (-not $ancestor) { return $full };" ^
    "  };" ^
    "  throw ((Say 'Could not resolve folder.' 'Impossible de resoudre le dossier.') + ' ' + $location);" ^
    "};" ^
    "function CheckRemovalPath($path) {" ^
    "  $prefix = $path.TrimEnd('\') + '\'; $resolvedPrefix = (ResolveRemovalLocation $path).TrimEnd('\') + '\';" ^
    "  foreach ($folder in @($env:widget_script_dir, (Get-Location).ProviderPath)) {" ^
    "    $folderPrefix = [IO.Path]::GetFullPath($folder).TrimEnd('\') + '\';" ^
    "    $resolvedFolderPrefix = (ResolveRemovalLocation $folder).TrimEnd('\') + '\';" ^
    "    if ($folderPrefix.StartsWith($prefix, 'OrdinalIgnoreCase') -or $resolvedFolderPrefix.StartsWith($resolvedPrefix, 'OrdinalIgnoreCase')) {" ^
    "      throw ((Say 'Refusing to remove a folder containing the script or the current directory.' 'Suppression refusee : ce dossier contient le script ou le dossier courant.') + ' ' + $path);" ^
    "    }" ^
    "  }" ^
    "};" ^
    "try {" ^
    "  if (-not $env:LOCALAPPDATA) { throw (Say 'LOCALAPPDATA is missing.' 'La variable LOCALAPPDATA est absente.') };" ^
    "  $installDir = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'AudioWidget')); CheckRemovalPath $installDir;" ^
    "  $exe = Join-Path $installDir 'WidgetAudio.exe';" ^
    "  if ($env:widget_action -eq 'purge') {" ^
    "    if (-not $env:APPDATA) { throw (Say 'APPDATA is missing.' 'La variable APPDATA est absente.') };" ^
    "    $settingsDir = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'WidgetAudio')); CheckRemovalPath $settingsDir;" ^
    "  };" ^
    "  $programs = $env:AUDIO_WIDGET_START_MENU; if (-not $programs) { $programs = [Environment]::GetFolderPath('Programs') };" ^
    "  $shortcutPath = Join-Path ([IO.Path]::GetFullPath($programs)) 'Widget audio.lnk';" ^
    "  $defaultRunPath = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Run';" ^
    "  $runPath = $env:AUDIO_WIDGET_RUN_KEY; if (-not $runPath) { $runPath = $defaultRunPath };" ^
    "  if ($runPath -notlike 'HKCU\?*') { throw (Say 'The Run key must be under HKCU.' 'La cle Run doit se trouver sous HKCU.') };" ^
    "  $session = [Diagnostics.Process]::GetCurrentProcess().SessionId;" ^
    "  foreach ($process in (Get-Process -Name WidgetAudio -ErrorAction SilentlyContinue)) {" ^
    "    if ($process.SessionId -ne $session -or ($runPath -ne $defaultRunPath -and $process.Path -ne $exe)) { continue };" ^
    "    if ($process.HasExited) { continue };" ^
    "    if (-not (RequestStop $process.Id) -and -not $process.HasExited) { [void]$process.CloseMainWindow() };" ^
    "    if (-not $process.WaitForExit(1200)) {" ^
    "      try { $process.Kill() } catch { if (-not $process.HasExited) { throw } };" ^
    "      if (-not $process.WaitForExit(2000)) { throw (Say 'Could not stop the widget.' 'Impossible de fermer le widget.') }" ^
    "    };" ^
    "    Say 'Stopped the widget.' 'Widget ferme.';" ^
    "  };" ^
    "  if (Test-Path -LiteralPath $shortcutPath -PathType Leaf) {" ^
    "    Remove-Item -LiteralPath $shortcutPath -Force; Say 'Removed the Start menu shortcut.' 'Raccourci du menu Demarrer supprime.';" ^
    "  };" ^
    "  if (Test-Path -LiteralPath $installDir -PathType Container) {" ^
    "    [IO.Directory]::Delete($installDir, $true); (Say 'Removed' 'Dossier supprime') + ' ' + $installDir;" ^
    "  };" ^
    "  if ($settingsDir -and (Test-Path -LiteralPath $settingsDir -PathType Container)) {" ^
    "    [IO.Directory]::Delete($settingsDir, $true); (Say 'Removed saved settings from' 'Preferences supprimees de') + ' ' + $settingsDir;" ^
    "  };" ^
    "  $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($runPath.Substring(5));" ^
    "  if ($key) {" ^
    "    try { $hasStartup = $key.GetValueNames() -contains 'WidgetAudio' } finally { $key.Dispose() };" ^
    "    if ($hasStartup) {" ^
    "      $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($runPath.Substring(5), $true);" ^
    "      if ($key) {" ^
    "        try { $key.DeleteValue('WidgetAudio', $false) } finally { $key.Dispose() };" ^
    "        Say 'Removed the startup entry.' 'Entree de demarrage supprimee.';" ^
    "      }" ^
    "    }" ^
    "  };" ^
    "} catch { [Console]::Error.WriteLine((Say 'Uninstall failed.' 'Echec de la desinstallation.') + ' ' + $_.Exception.Message); exit 1 }"
exit /b %errorlevel%
