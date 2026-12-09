@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "widget_action=deploy"
if not "%~2"=="" set "widget_action=invalid"
if "%widget_action%"=="invalid" goto run
if /i "%~1"=="/?" set "widget_action=help"
if /i "%~1"=="/nostart" set "widget_action=nostart"
if "%widget_action%"=="deploy" if not "%~1"=="" set "widget_action=invalid"
if "%widget_action%"=="invalid" goto run
if "%widget_action%"=="help" goto run

if defined AUDIO_WIDGET_EXE goto run
call "%~dp0build.cmd"
if errorlevel 1 set "widget_action=build_failed"
set "AUDIO_WIDGET_EXE=%~dp0bin\WidgetAudio.exe"

:run
powershell.exe -NoProfile -NonInteractive -Command ^
    "$ErrorActionPreference = 'Stop'; $french = (Get-UICulture).TwoLetterISOLanguageName -eq 'fr';" ^
    "function Say($en, $fr) { if ($french) { $fr } else { $en } };" ^
    "switch ($env:widget_action) {" ^
    "  'invalid' { [Console]::Error.WriteLine((Say 'Unknown arguments. Use deploy.cmd /?.' 'Arguments inconnus. Utilisez deploy.cmd /?.')); exit 2 }" ^
    "  'help' { 'deploy.cmd [/nostart]'; Say 'Builds, installs or updates the widget for the current user. /nostart skips launching it.' 'Compile, installe ou met a jour le widget pour cet utilisateur. /nostart laisse le widget ferme.'; exit 0 }" ^
    "  'build_failed' { [Console]::Error.WriteLine((Say 'Build failed. Deployment cancelled.' 'Echec de la compilation. Installation annulee.')); exit 1 }" ^
    "};" ^
    "function RequestStop($processId) {" ^
    "  $ErrorActionPreference = 'SilentlyContinue';" ^
    "  & taskkill.exe /IM WidgetAudio.exe /FI ('PID eq ' + $processId) *> $null;" ^
    "  return ($LASTEXITCODE -eq 0);" ^
    "};" ^
    "try {" ^
    "  $source = [IO.Path]::GetFullPath($env:AUDIO_WIDGET_EXE);" ^
    "  if (-not [IO.File]::Exists($source)) { throw ((Say 'Executable not found.' 'Executable introuvable.') + ' ' + $source) };" ^
    "  if (-not $env:LOCALAPPDATA) { throw (Say 'LOCALAPPDATA is missing.' 'La variable LOCALAPPDATA est absente.') };" ^
    "  $installDir = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'AudioWidget'));" ^
    "  $exe = Join-Path $installDir 'WidgetAudio.exe';" ^
    "  $programs = $env:AUDIO_WIDGET_START_MENU; if (-not $programs) { $programs = [Environment]::GetFolderPath('Programs') };" ^
    "  $programs = [IO.Path]::GetFullPath($programs); $shortcutPath = Join-Path $programs 'Widget audio.lnk';" ^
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
    "  [void][IO.Directory]::CreateDirectory($installDir);" ^
    "  $pending = Join-Path $installDir ([IO.Path]::GetRandomFileName());" ^
    "  try {" ^
    "    [IO.File]::Copy($source, $pending);" ^
    "    [IO.File]::SetAttributes($pending, 'Normal');" ^
    "    if ([IO.File]::Exists($exe)) { [IO.File]::Replace($pending, $exe, [System.Management.Automation.Language.NullString]::Value) } else { [IO.File]::Move($pending, $exe) };" ^
    "  } finally { [IO.File]::Delete($pending) };" ^
    "  (Say 'Installed' 'Executable installe dans') + ' ' + $exe;" ^
    "  [void][IO.Directory]::CreateDirectory($programs);" ^
    "  $shell = New-Object -ComObject WScript.Shell; $shortcut = $shell.CreateShortcut($shortcutPath);" ^
    "  $shortcut.TargetPath = $exe; $shortcut.Arguments = ''; $shortcut.WorkingDirectory = $installDir;" ^
    "  $shortcut.IconLocation = (Join-Path ([Environment]::SystemDirectory) 'mmsys.cpl') + ',0'; $shortcut.Save();" ^
    "  (Say 'Updated Start menu shortcut' 'Raccourci du menu Demarrer actualise') + ' ' + $shortcutPath;" ^
    "  $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($runPath.Substring(5));" ^
    "  if ($key) {" ^
    "    try { $hasStartup = $key.GetValueNames() -contains 'WidgetAudio' } finally { $key.Dispose() };" ^
    "    if ($hasStartup) {" ^
    "      $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($runPath.Substring(5), $true);" ^
    "      if ($key) {" ^
    "        try {" ^
    "          if ($key.GetValueNames() -contains 'WidgetAudio') {" ^
    "            $key.SetValue('WidgetAudio', ([string][char]34 + $exe + [char]34), 'String');" ^
    "            Say 'Updated the existing startup entry.' 'Entree de demarrage existante actualisee.';" ^
    "          }" ^
    "        } finally { $key.Dispose() }" ^
    "      }" ^
    "    }" ^
    "  };" ^
    "  if ($env:widget_action -ne 'nostart') {" ^
    "    Start-Process -FilePath $exe -WorkingDirectory $installDir; Say 'Started the widget.' 'Widget lance.';" ^
    "  };" ^
    "} catch { [Console]::Error.WriteLine((Say 'Deployment failed.' 'Echec de l''installation.') + ' ' + $_.Exception.Message); exit 1 }"
exit /b %errorlevel%
