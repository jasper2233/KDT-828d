@echo off
rem MebeliX Boot — AppDomainManager. x86, .NET 4.7.2.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:library /platform:x86 /out:MebelixBoot.dll MebelixBoot.cs
if errorlevel 1 (echo XATO & exit /b 1)
echo OK — MebelixBoot.dll tayyor
