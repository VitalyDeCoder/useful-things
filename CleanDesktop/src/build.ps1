# Сборка встроенным в Windows компилятором, ничего ставить не нужно
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path (Split-Path $PSScriptRoot) 'CleanDesktop.exe'
$opt = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', "/out:$out", '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')
$icon = Join-Path $PSScriptRoot 'icon.ico'
if (Test-Path $icon) { $opt += "/win32icon:$icon" }
& "$fw\csc.exe" @opt (Join-Path $PSScriptRoot 'CleanDesktop.cs')