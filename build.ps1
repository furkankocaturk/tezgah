$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$refs = @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll') | ForEach-Object { '/r:' + (Join-Path $wpf $_) }
$refs += '/r:System.Xaml.dll','/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll'
& (Join-Path $framework 'csc.exe') /nologo /codepage:65001 /target:winexe "/out:$PSScriptRoot\ProjeRampasi.exe" "/resource:$PSScriptRoot\Main.xaml,Main.xaml" "/resource:$PSScriptRoot\Tezgah.ico,Tezgah.ico" "/win32icon:$PSScriptRoot\Tezgah.ico" $refs "$PSScriptRoot\*.cs"
if ($LASTEXITCODE -ne 0) { throw 'Windows derlemesi başarısız.' }
