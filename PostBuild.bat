cd %3
set SolutionDir=%1
set SolutionDir=%SolutionDir:"=%
echo %SolutionDir%
pushd %1
del %2\obj /s /q
pushd Docs\%2
if exist html rd /q /s html
"c:\program files\doxygen\bin\Doxygen.exe" "DoxyFile"
"c:\program files (x86)\HTML Help Workshop\hhc.exe" "html\Index.hhp"
cd html
ren Index.chm %2.chm
popd
popd