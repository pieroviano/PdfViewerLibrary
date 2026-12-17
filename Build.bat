cd PdfLibNet
call Build.bat
cd ..
IF NOT DEFINED Configuration SET Configuration=Release
MSBuild.exe PdfViewerLibrary.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfViewerLibrary.sln -t:clean
MSBuild.exe PdfViewerLibrary.sln -m /property:Configuration=%Configuration%
git add -A
git commit -a --allow-empty-message -m ''
git push