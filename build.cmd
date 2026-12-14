@echo off
rem Compile Nuance.exe avec le compilateur C# de .NET Framework 4.8 (fourni avec Windows). Aucun outil a installer.
rem Les scripts de scripts\ sont mis DANS l'exe : Nuance les reecrit dans bin\ au demarrage.
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%F%\csc.exe" -nologo -target:winexe -optimize+ -out:Nuance.exe -win32icon:nuance.ico -resource:nuance.xaml,nuance.xaml -resource:nuance.ico,nuance.ico -resource:scripts\adaptatif.ps1,script.adaptatif.ps1 -resource:scripts\lancer-autre.ps1,script.lancer-autre.ps1 -resource:scripts\installer.ps1,script.installer.ps1 -resource:scripts\echange.ps1,script.echange.ps1 -r:"%F%\WPF\PresentationFramework.dll" -r:"%F%\WPF\PresentationCore.dll" -r:"%F%\WPF\WindowsBase.dll" -r:"%F%\System.Xaml.dll" -r:"%F%\System.Web.Extensions.dll" -r:"%F%\System.Windows.Forms.dll" -r:"%F%\Microsoft.CSharp.dll" -r:"%F%\System.Core.dll" -r:"%F%\System.IO.Compression.dll" -r:"%F%\System.IO.Compression.FileSystem.dll" Nuance.cs
