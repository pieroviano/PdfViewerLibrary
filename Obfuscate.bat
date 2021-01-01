set Obfuscar=%~1
set TargetDir=%~2
set TargetFileName=%~3
set ProjectDir=%~4
set Configuration=%~5

if "%Configuration%" neq "Release" goto End

cd "%TargetDir%"
"%Obfuscar%" "%ProjectDir%obfuscar.xml"
copy /y "%TargetDir%Obfuscator_Output\%TargetFileName%" "%TargetDir%%TargetFileName%"
rmdir /s /q "%TargetDir%Obfuscator_Output"
:End