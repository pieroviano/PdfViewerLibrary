@echo off
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars64.bat" >nul
set F=C:\CommonLibrary\_PortSources\freetype-2.4.3
cl /nologo /O1 /W0 /DFT2_BUILD_LIBRARY /DWIN32 /I%F%\include /I%F%\src /Fe:ref.exe ref.c %F%\src\base\ftbase.c %F%\src\base\ftbbox.c %F%\src\base\ftsystem.c %F%\src\base\ftdebug.c %F%\src\base\ftbitmap.c
