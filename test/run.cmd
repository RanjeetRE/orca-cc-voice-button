@echo off
rem Three checks that show nothing on screen: the typing rules, finding the place of the mic, and keeping no memory.
setlocal
if "%~1"=="" call "%~f0" TypingTest PlaceTest MemoryTest 
if "%~1"=="" exit /b
set F=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319
set R=PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,UIAutomationClient.dll,UIAutomationTypes.dll,UIAutomationProvider.dll,System.Xaml.dll,Accessibility.dll
for %%T in (%*) do (
  %F%\csc.exe /nologo /target:exe /platform:anycpu /win32manifest:"%~dp0..\app\app.manifest" /out:"%~dp0%%T.exe" /lib:%F%\WPF /r:%R% "%~dp0..\app\Native.cs" "%~dp0..\app\Eye.cs" "%~dp0..\app\Screen.cs" "%~dp0%%T.cs" && "%~dp0%%T.exe"
  del "%~dp0%%T.exe" 2>nul
)
