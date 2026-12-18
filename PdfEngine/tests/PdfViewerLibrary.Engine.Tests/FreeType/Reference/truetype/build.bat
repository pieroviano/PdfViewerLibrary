@echo off
rem Builds tt_ref.exe against FreeType 2.4.3 (sfnt + truetype modules only) into a scratch folder outside the repo.
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars64.bat" >nul
set F=C:\CommonLibrary\_PortSources\freetype-2.4.3
set OUT=C:\CommonLibrary\_PortScratch\ft-truetype\build
if not exist %OUT% mkdir %OUT%
pushd %OUT%
cl /nologo /O2 /W0 /DFT2_BUILD_LIBRARY /DWIN32 /I"%~dp0include" /I%F%\include /I%F%\src /Fe:tt_ref.exe "%~dp0tt_ref.c" %F%\src\base\ftbase.c %F%\src\base\ftsystem.c %F%\src\base\ftdebug.c %F%\src\base\ftinit.c %F%\src\truetype\truetype.c %F%\src\sfnt\sfnt.c
popd
