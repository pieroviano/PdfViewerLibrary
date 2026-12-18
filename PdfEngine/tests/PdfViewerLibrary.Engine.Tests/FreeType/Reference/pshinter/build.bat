@echo off
rem Builds psh.exe: real FreeType 2.4.3 with only the type1, cff, sfnt, psaux, psnames and pshinter modules.
rem Usage: build.bat <scratch dir>   (default C:\CommonLibrary\_PortScratch\ft-pshinter\build)
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars64.bat" >nul
set F=C:\CommonLibrary\_PortSources\freetype-2.4.3
set D=%~1
if "%D%"=="" set D=C:\CommonLibrary\_PortScratch\ft-pshinter\build
if not exist "%D%\inc\freetype\config" mkdir "%D%\inc\freetype\config"
copy /y "%~dp0ftmodule.h" "%D%\inc\freetype\config\ftmodule.h" >nul
cd /d "%D%"
cl /nologo /O1 /W0 /DFT2_BUILD_LIBRARY /DWIN32 /I"%D%\inc" /I%F%\include /I%F%\src /Fe:psh.exe "%~dp0psh.c" %F%\src\base\ftbase.c %F%\src\base\ftbbox.c %F%\src\base\ftsystem.c %F%\src\base\ftdebug.c %F%\src\base\ftbitmap.c %F%\src\base\ftinit.c %F%\src\base\ftglyph.c %F%\src\base\ftmm.c %F%\src\type1\type1.c %F%\src\cff\cff.c %F%\src\psaux\psaux.c %F%\src\psnames\psnames.c %F%\src\pshinter\pshinter.c %F%\src\sfnt\sfnt.c
