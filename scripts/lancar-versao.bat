@echo off
rem Lança uma versão nova do LemesTech para todos os PCs (atualização automática).
rem Uso:  scripts\lancar-versao.bat 1.3.0
rem Faz: atualiza a <Version> do LemesTech.csproj, commit, cria a tag v1.3.0 e envia ao GitHub.
rem O GitHub Actions gera o .exe e publica a Release; os PCs se atualizam sozinhos em até 6 horas (ou ao ligar).
setlocal
cd /d "%~dp0.."
if "%~1"=="" (
    echo Uso: scripts\lancar-versao.bat 1.3.0
    exit /b 1
)
set VER=%~1
powershell -NoProfile -Command "$p='src\LemesTech\LemesTech.csproj'; $x=[IO.File]::ReadAllText((Resolve-Path $p), [Text.Encoding]::UTF8); $x=$x -replace '<Version>[^<]+</Version>','<Version>%VER%</Version>'; [IO.File]::WriteAllText((Resolve-Path $p), $x)"
git add -A
git commit -m "LemesTech v%VER%"
git tag v%VER%
git push origin HEAD
git push origin v%VER%
if errorlevel 1 (
    echo FALHOU ao enviar. Confira "gh auth status" e "git remote -v".
    exit /b 1
)
echo.
echo Pronto. Acompanhe a publicacao em: https://github.com/luucasleemes/lemestech/actions
