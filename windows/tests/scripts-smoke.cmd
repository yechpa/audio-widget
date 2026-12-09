@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "widget_test_action=test"
if /i "%~1"=="/?" set "widget_test_action=help"
if "%widget_test_action%"=="test" if not "%~1"=="" set "widget_test_action=invalid"
if not "%~2"=="" set "widget_test_action=invalid"
set "widget_test_scripts=%~dp0.."

powershell.exe -NoProfile -NonInteractive -Command ^
    "$ErrorActionPreference = 'Stop'; $french = (Get-UICulture).TwoLetterISOLanguageName -eq 'fr';" ^
    "function Say($en, $fr) { if ($french) { $fr } else { $en } };" ^
    "if ($env:widget_test_action -eq 'help') { 'tests\scripts-smoke.cmd'; Say 'Tests deployment and removal with temporary user paths and a disposable Run key.' 'Teste l''installation et la suppression avec des dossiers temporaires et une cle Run de test.'; exit 0 };" ^
    "if ($env:widget_test_action -eq 'invalid') { [Console]::Error.WriteLine((Say 'Unknown arguments. Use /?.' 'Arguments inconnus. Utilisez /?.')); exit 2 };" ^
    "function Check($ok, $en, $fr) { if (-not $ok) { throw (Say $en $fr) } };" ^
    "$deploy = Join-Path $env:widget_test_scripts 'deploy.cmd'; $uninstall = Join-Path $env:widget_test_scripts 'uninstall.cmd';" ^
    "$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()); $id = [Guid]::NewGuid().ToString('N');" ^
    "$root = [IO.Path]::GetFullPath((Join-Path $temp ('Audio Widget smoke ' + $id)));" ^
    "Check ([IO.Path]::GetDirectoryName($root) -eq $temp.TrimEnd('\')) 'Invalid test folder.' 'Dossier de test incorrect.';" ^
    "$env:LOCALAPPDATA = Join-Path $root 'Local'; $env:APPDATA = Join-Path $root 'Roaming';" ^
    "$env:AUDIO_WIDGET_START_MENU = Join-Path $root 'Programs'; $env:AUDIO_WIDGET_EXE = Join-Path $root 'source.exe';" ^
    "$installDir = Join-Path $env:LOCALAPPDATA 'AudioWidget'; $exe = Join-Path $installDir 'WidgetAudio.exe';" ^
    "$settings = Join-Path $env:APPDATA 'WidgetAudio'; $link = Join-Path $env:AUDIO_WIDGET_START_MENU 'Widget audio.lnk';" ^
    "$registry = [Microsoft.Win32.Registry]::CurrentUser; $parent = 'Software\AudioWidgetTest'; $subkey = $parent + '\Run';" ^
    "try {" ^
    "  [void][IO.Directory]::CreateDirectory($root); $rootCreated = $true;" ^
    "  $existingParent = $registry.OpenSubKey($parent);" ^
    "  if ($existingParent) { $existingParent.Dispose(); $subkey += '-' + $id } else { $newParent = $true };" ^
    "  $env:AUDIO_WIDGET_RUN_KEY = 'HKCU\' + $subkey;" ^
    "  try { $testKey = $registry.CreateSubKey($subkey) } catch {" ^
    "    $cause = $_.Exception.GetBaseException();" ^
    "    if ($cause -isnot [UnauthorizedAccessException] -and $cause -isnot [System.Security.SecurityException]) { throw };" ^
    "    Say 'Registry writes are blocked. Skipping registry assertions.' 'Ecriture dans le registre bloquee. Tests du registre ignores.';" ^
    "  };" ^
    "  [IO.File]::WriteAllText($env:AUDIO_WIDGET_EXE, 'version 1');" ^
    "  & $deploy /nostart;" ^
    "  Check ($LASTEXITCODE -eq 0 -and [IO.File]::ReadAllText($exe) -eq 'version 1') 'Install failed.' 'Installation en echec.';" ^
    "  Check ([IO.File]::Exists($link)) 'Shortcut missing.' 'Raccourci absent.';" ^
    "  $shell = New-Object -ComObject WScript.Shell; $shortcut = $shell.CreateShortcut($link);" ^
    "  Check ($shortcut.TargetPath -eq $exe -and $shortcut.IconLocation -like '*\mmsys.cpl,0') 'Incorrect shortcut target or icon.' 'Cible ou icone du raccourci incorrecte.';" ^
    "  if ($testKey) { Check ($null -eq $testKey.GetValue('WidgetAudio')) 'Install unexpectedly enabled startup.' 'L''installation a active le demarrage automatique.' };" ^
    "  [void][IO.Directory]::CreateDirectory($settings); $position = Join-Path $settings 'position.txt'; [IO.File]::WriteAllText($position, '10,20');" ^
    "  $legacy = Join-Path $root 'old location\WidgetAudio.exe';" ^
    "  $shortcut.TargetPath = $legacy; $shortcut.Arguments = '/old'; $shortcut.Save();" ^
    "  if ($testKey) { $testKey.SetValue('WidgetAudio', $legacy); $testKey.SetValue('OtherValue', 'keep') };" ^
    "  [IO.File]::WriteAllText($env:AUDIO_WIDGET_EXE, 'version 2');" ^
    "  & $deploy /nostart;" ^
    "  Check ($LASTEXITCODE -eq 0 -and [IO.File]::ReadAllText($exe) -eq 'version 2') 'Update failed.' 'Mise a jour en echec.';" ^
    "  Check ([IO.File]::Exists($link)) 'Shortcut missing after update.' 'Raccourci absent apres la mise a jour.';" ^
    "  $shortcut = $shell.CreateShortcut($link);" ^
    "  Check ($shortcut.TargetPath -eq $exe -and -not $shortcut.Arguments) 'Update did not refresh the shortcut.' 'Le raccourci n''a pas ete actualise.';" ^
    "  Check ([IO.File]::ReadAllText($position) -eq '10,20') 'Update changed saved settings.' 'La mise a jour a modifie les preferences.';" ^
    "  if ($testKey) {" ^
    "    $expected = [string][char]34 + $exe + [char]34;" ^
    "    Check ($testKey.GetValue('WidgetAudio') -ceq $expected -and $testKey.GetValueKind('WidgetAudio') -eq 'String') 'Startup entry was not rewritten as a quoted path.' 'L''entree de demarrage ne contient pas le chemin entre guillemets.';" ^
    "  };" ^
    "  $broken = Join-Path $root 'failed build'; [void][IO.Directory]::CreateDirectory($broken);" ^
    "  [IO.File]::Copy($deploy, (Join-Path $broken 'deploy.cmd'));" ^
    "  [IO.File]::WriteAllText((Join-Path $broken 'build.cmd'), ('@exit /b 42' + [Environment]::NewLine));" ^
    "  $source = $env:AUDIO_WIDGET_EXE; Remove-Item Env:AUDIO_WIDGET_EXE;" ^
    "  try { & (Join-Path $broken 'deploy.cmd') /nostart } finally { $env:AUDIO_WIDGET_EXE = $source };" ^
    "  Check ($LASTEXITCODE -ne 0 -and [IO.File]::ReadAllText($exe) -eq 'version 2' -and [IO.File]::Exists($link)) 'A failed build changed the installation.' 'Une compilation en echec a modifie l''installation.';" ^
    "  Push-Location -LiteralPath $installDir;" ^
    "  try { & $uninstall /purge } finally { Pop-Location };" ^
    "  Check ($LASTEXITCODE -ne 0 -and [IO.File]::Exists($exe) -and [IO.File]::Exists($position)) 'Uninstall failed to protect the working directory.' 'La desinstallation n''a pas protege le dossier courant.';" ^
    "  $shortcut.TargetPath = $legacy; $shortcut.Save(); if ($testKey) { $testKey.SetValue('WidgetAudio', $legacy) };" ^
    "  & $uninstall;" ^
    "  Check ($LASTEXITCODE -eq 0 -and -not (Test-Path -LiteralPath $installDir) -and -not (Test-Path -LiteralPath $link)) 'Uninstall left installation files or the old shortcut.' 'La desinstallation a laisse des fichiers ou l''ancien raccourci.';" ^
    "  Check ([IO.File]::ReadAllText($position) -eq '10,20') 'Uninstall removed saved settings without /purge.' 'La desinstallation a efface les preferences sans /purge.';" ^
    "  if ($testKey) { Check ($null -eq $testKey.GetValue('WidgetAudio') -and $testKey.GetValue('OtherValue') -eq 'keep') 'Uninstall did not remove just the old startup entry.' 'La desinstallation n''a pas retire uniquement l''ancienne entree de demarrage.' };" ^
    "  & $uninstall /purge;" ^
    "  Check ($LASTEXITCODE -eq 0 -and -not (Test-Path -LiteralPath $settings)) 'Purge left the settings directory.' 'La purge a laisse le dossier des preferences.';" ^
    "  $output = @(& $uninstall /purge);" ^
    "  Check ($LASTEXITCODE -eq 0 -and $output.Count -eq 0) 'A repeated uninstall was not quiet and successful.' 'La desinstallation repetee n''a pas reussi silencieusement.';" ^
    "  Say 'Script smoke tests passed.' 'Tests des scripts reussis.';" ^
    "} catch { [Console]::Error.WriteLine((Say 'Smoke test failed.' 'Echec du test.') + ' ' + $_.Exception.Message); exit 1 }" ^
    "finally {" ^
    "  try {" ^
    "    if ($testKey) { $testKey.Dispose(); $registry.DeleteSubKey($subkey, $false) };" ^
    "    if ($testKey -and $newParent) { $registry.DeleteSubKey($parent, $false) };" ^
    "  } finally { if ($rootCreated) { [IO.Directory]::Delete($root, $true) } }" ^
    "}"
exit /b %errorlevel%
