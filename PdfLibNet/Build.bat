nuget.exe restore PdfLibNet.sln
MSBuild.exe PdfLibNet.sln /t:Clean,Build /property:Configuration=Release,Platform=x86
MSBuild.exe PdfLibNet.sln /t:Clean,Build /property:Configuration=Release,Platform=x64
cd NuSpecs
nuget pack -OutputDirectory ..\..\Packages PdfLibNet.PieroViano.nuspec
git add -A
git commit -a --allow-empty-message -m ''
git push
cd ..