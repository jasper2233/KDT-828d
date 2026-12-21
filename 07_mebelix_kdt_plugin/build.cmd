@echo off
rem MebeliX qo'shimcha — KDT plagini va yuklovchisi. KDT 32-bit (.NET 4.7.2) — x86 bilan yig'iladi. C# 5 (csc 4.x).
rem Natija: bin\MebeliX\ papkasi. Stanokda u KDT papkasidagi plugin\MebeliX\ ga qo'yiladi (0_MebelixBoot.dll esa plugin\ ga).
rem KDT fayllari o'zgartirilmaydi: kdt_ref\PanelSaw.Base.dll faqat kompilyatsiya uchun havola.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist bin\vaqt mkdir bin\vaqt
if not exist bin\MebeliX mkdir bin\MebeliX

rem 1. Plagin (oddiy havola bilan)
"%CSC%" /nologo /target:library /platform:x86 /out:bin\vaqt\Mebelix.KdtQoshimcha.dll ^
 /reference:kdt_ref\PanelSaw.Base.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll ^
 /reference:System.Management.dll /reference:System.Web.Extensions.dll /reference:System.Core.dll /reference:System.dll ^
 src\*.cs
if errorlevel 1 (echo PLAGIN YIG'ISHDA XATO & exit /b 1)

rem 2. O'ZIMIZNING DLL dagi PanelSaw.Base havolasi Culture=uz qilinadi (diskdagi KDT nusxasi probing'da topilmaydi,
rem    yuklovchining AssemblyResolve i KDT xotirasidagi nusxani beradi)
asbob\HavolaQayta.exe bin\vaqt\Mebelix.KdtQoshimcha.dll bin\MebeliX\Mebelix.KdtQoshimcha.dll uz
if errorlevel 1 (echo HAVOLA QAYTA YOZILMADI & exit /b 1)

rem 3. Yuklovchi (PanelSaw.Base ga havola QILMAYDI)
"%CSC%" /nologo /target:library /platform:x86 /out:bin\MebeliX\Mebelix.Yuklovchi.dll ^
 /reference:System.Windows.Forms.dll /reference:System.Core.dll /reference:System.dll ^
 yuklovchi\*.cs
if errorlevel 1 (echo YUKLOVCHI YIG'ISHDA XATO & exit /b 1)

echo YIG'ISH OK: bin\MebeliX\
