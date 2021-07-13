cd PdfLibNet
call Build.bat
cd ..
nuget.exe restore PdfViewerLibrary.sln
MSBuild.exe PdfViewerLibrary.sln /property:Configuration=Release
cd NuSpecs
nuget pack -OutputDirectory ..\Packages PdfViewerLibrary.PieroViano.nuspec
git add -A
git commit -a --allow-empty-message -m ''
git push
cd ..