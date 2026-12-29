# La vraie fenêtre Windows : elle s'ouvre, elle affiche la partie, et la fermer arrête le programme.
$ErrorActionPreference = 'Stop'
$d = Join-Path $env:RUNNER_TEMP 'fenetre'
New-Item -ItemType Directory -Force "$d\st_1" | Out-Null
Copy-Item partie\*.hg "$d\st_1"
$p = Start-Process sortie\StarwrightV2.exe -ArgumentList '--dossier', "$d\st_1", '--copies', "$d\d\copies" -PassThru
for ($i = 0; $i -lt 30 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep 1; $p.Refresh(); if ($p.HasExited) { throw "Le programme s'est arrêté, code $($p.ExitCode)" } }
if ($p.MainWindowHandle -eq 0) { throw "Aucune fenêtre" }
Write-Host "fenêtre : $($p.MainWindowTitle)"
Start-Sleep 12
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$e = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$b = New-Object System.Drawing.Bitmap $e.Width, $e.Height
[System.Drawing.Graphics]::FromImage($b).CopyFromScreen(0, 0, 0, 0, $b.Size)
$b.Save("$pwd\fenetre.png")
$erreur = "$env:LOCALAPPDATA\StarwrightV2\erreur.txt"
if (Test-Path $erreur) { Get-Content $erreur; throw 'La fenêtre a noté une erreur' }
$p.CloseMainWindow() | Out-Null
if (-not $p.WaitForExit(15000)) { $p.Kill(); throw 'La fenêtre fermée, le programme tourne encore' }
Write-Host 'ok fenêtre ouverte puis fermée'
