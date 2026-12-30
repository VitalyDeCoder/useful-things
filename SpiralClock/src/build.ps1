# Сборка встроенным в Windows компилятором, ничего ставить не нужно
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path (Split-Path $PSScriptRoot) 'SpiralClock.exe'
$icon = Join-Path $PSScriptRoot 'icon.ico'
$opt = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', "/out:$out", "/lib:$fw\WPF",
    '/r:PresentationCore.dll', '/r:PresentationFramework.dll', '/r:WindowsBase.dll', "/r:$fw\System.Xaml.dll")
if (Test-Path $icon) { $opt += "/win32icon:$icon" }
& "$fw\csc.exe" @opt "$PSScriptRoot\Core.cs" "$PSScriptRoot\Themes.cs" "$PSScriptRoot\App.cs"
