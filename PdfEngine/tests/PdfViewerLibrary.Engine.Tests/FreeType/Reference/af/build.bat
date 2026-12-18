@echo off
rem Builds FreeType 2.4.3 (as shipped: ftoption.h default) with the harness afref.c in a scratch folder.
rem usage: build.bat <scratch dir>
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars64.bat" >nul
set F=C:\CommonLibrary\_PortSources\freetype-2.4.3
set S=%~1
if "%S%"=="" set S=C:\CommonLibrary\_PortScratch\ft-autofit\build
if not exist "%S%" mkdir "%S%"
cd /d "%S%"
cl /nologo /O1 /W0 /DFT2_BUILD_LIBRARY /DWIN32 /DFT_CONFIG_MODULES_H="<ftmodule.h>" /I"%~dp0." /I%F%\include /I%F%\src /Fe:afref.exe "%~dp0.\afref.c" %F%\src\base\ftbase.c %F%\src\base\ftbbox.c %F%\src\base\ftsystem.c %F%\src\base\ftdebug.c %F%\src\base\ftinit.c %F%\src\base\ftglyph.c %F%\src\base\ftbitmap.c %F%\src\autofit\autofit.c %F%\src\truetype\truetype.c %F%\src\type1\type1.c %F%\src\cff\cff.c %F%\src\cid\type1cid.c %F%\src\psaux\psaux.c %F%\src\psnames\psnames.c %F%\src\pshinter\pshinter.c %F%\src\sfnt\sfnt.c
