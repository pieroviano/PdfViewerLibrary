IF NOT DEFINED Configuration SET Configuration=Release
MSBuild.exe PdfLibNet.x86.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfLibNet.x86.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x86
MSBuild.exe PdfLibNet.x64.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfLibNet.x64.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x64
MSBuild.exe PdfLibNet.x86.NetCore.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfLibNet.x86.NetCore.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x86
MSBuild.exe PdfLibNet.x64.NetCore.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfLibNet.x64.NetCore.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x64
MSBuild.exe PdfLibNetLibrary\PdfLibNetLibrary.csproj -m /property:Configuration=%Configuration%,Pack=true
