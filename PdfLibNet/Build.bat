IF NOT DEFINED Configuration SET Configuration=Release
MSBuild.exe PdfLibNet.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfLibNet.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x86
MSBuild.exe PdfLibNet.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x64
MSBuild.exe PdfLibNet.NetCore.sln -t:restore -p:RestorePackagesConfig=true
MSBuild.exe PdfLibNet.NetCore.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x86
MSBuild.exe PdfLibNet.NetCore.sln /t:Build -m /property:Configuration=%Configuration%,Platform=x64
MSBuild.exe PdfLibNetLibrary\PdfLibNetLibrary.csproj -m /property:Configuration=%Configuration%,Pack=true
