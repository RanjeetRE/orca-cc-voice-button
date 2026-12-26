@echo off
rem For development. The plugin itself runs the same compiler on first start (see worker.mjs).
set F=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319
%F%\csc.exe /nologo /target:winexe /platform:anycpu /optimize+ /win32manifest:"%~dp0app\app.manifest" /out:"%~dp0dev.exe" /lib:%F%\WPF /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Drawing.dll,Accessibility.dll "%~dp0app\*.cs"
