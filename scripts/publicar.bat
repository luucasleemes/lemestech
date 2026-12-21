@echo off
rem Gera o LemesTech pronto para levar a outro PC (nao precisa instalar o .NET la).
rem Saida: LemesTech-dist (ao lado da pasta do repositorio)\LemesTech.exe + LEIA-ME.txt
rem Sempre recompila do zero a partir do codigo atual desta pasta.
cd /d "%~dp0..\src\LemesTech"
echo Fechando o LemesTech se estiver aberto ...
taskkill /f /im LemesTech.exe >nul 2>&1
echo Gerando LemesTech.exe a partir do codigo atual ...
rmdir /s /q obj\Release >nul 2>&1
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o "..\..\..\LemesTech-dist" -nologo -v q
if errorlevel 1 (
    echo.
    echo FALHOU. Veja os erros acima. O .exe antigo NAO foi atualizado.
    pause
    exit /b 1
)
copy /y "..\..\docs\LEIA-ME.txt" "..\..\..\LemesTech-dist\LEIA-ME.txt" >nul
echo.
echo Pronto: %~dp0..\..\LemesTech-dist
for %%F in ("..\..\..\LemesTech-dist\LemesTech.exe") do echo Arquivo gerado em %%~tF (confira se e de agora^)
pause
