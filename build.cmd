@echo off
setlocal
set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
pushd "%~dp0"
"%fx%\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:drop.ico /out:QRDrop.exe /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\WindowsBase.dll" /r:System.Xaml.dll /resource:phone.html,mobile /resource:ui.xaml,ui App.cs Share.cs Qr.cs Video.cs Controls.cs
set "res=%errorlevel%"
popd
exit /b %res%
