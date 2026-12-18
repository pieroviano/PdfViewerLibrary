@echo off
rem Builds ref.exe (real FreeType 2.4.3 smooth + raster1 renderers) into the scratch directory %1 and runs it on %1\cases.bin.
rem 1. dotnet test with FT_RASTER_REF_DIR=%1 writes %1\cases.bin; 2. this script; 3. dotnet test again compares the full bitmaps.
set OUT=%1
if "%OUT%"=="" set OUT=C:\CommonLibrary\_PortScratch\ft-raster\run
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars64.bat" >nul
set F=C:\CommonLibrary\_PortSources\freetype-2.4.3
cl /nologo /O1 /W0 /DFT2_BUILD_LIBRARY /DWIN32 /I%F%\include /I%F%\src /Fo%OUT%\ /Fe:%OUT%\ref.exe ref.c %F%\src\base\ftbase.c %F%\src\base\ftbbox.c %F%\src\base\ftsystem.c %F%\src\base\ftdebug.c %F%\src\base\ftbitmap.c %F%\src\smooth\smooth.c %F%\src\raster\raster.c
%OUT%\ref.exe %OUT%
