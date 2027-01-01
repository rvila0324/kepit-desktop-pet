@echo off
rem Builds Kepit.exe with the C# compiler that ships with Windows. Quit Kepit first.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /out:Kepit.exe /lib:"%FW%\WPF" ^
 /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:"%FW%\System.Xaml.dll" ^
 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll ^
 App.cs Crab.cs Fun.cs Monitor.cs Tally.cs
