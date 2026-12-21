# Atualização automática do LemesTech

## Como funciona

1. O código fica num repositório **público** do GitHub: `luucasleemes/lemestech`
   (o nome está em `src/LemesTech/Core/Updater.cs`, constantes `Owner` e `Repo`).
2. Quando você cria uma tag de versão (`v1.3.0`), o GitHub Actions (`.github/workflows/publicar.yml`) compila o
   `LemesTech.exe` e publica uma **Release** com 3 arquivos: `LemesTech.exe`, `LemesTech.exe.sha256` e `LemesTech.zip`.
3. Cada LemesTech instalado consulta `https://api.github.com/repos/luucasleemes/lemestech/releases/latest`
   ao abrir e a cada 6 horas. Se a tag for maior que a versão dele:
   - aberto pelo Windows no logon → baixa, confere o SHA-256, troca o .exe e reabre minimizado, sem perguntar;
   - aberto por você → mostra o aviso **ATUALIZAR AGORA** na tela Início.
4. A troca: o .exe atual vira `.old` (o Windows deixa renomear um .exe em uso), o novo entra no lugar e abre. O `.old`
   é apagado na abertura seguinte. Se o download não conferir, nada é trocado.

> Por que público? A API de Releases só responde sem senha para repositório público. Se quiser o código privado,
> crie dois repositórios: um privado com o código e um público só com as Releases (aí mude `Repo` no `Updater.cs`
> e o workflow para publicar no repositório público com um token).

## Configurar uma vez (no PC servLemes)

Abra o **PowerShell** e rode, um bloco por vez:

```powershell
# 1. Entrar no GitHub (abre o navegador para autorizar)
gh auth login --hostname github.com --git-protocol https --web

# 2. Transformar a pasta do código em repositório e enviar
cd D:\ResetExplode-main\ResetExplode-main
git init -b main
git add -A
git commit -m "LemesTech v1.2.0"
gh repo create luucasleemes/lemestech --public --source . --push

# 3. Publicar a primeira versão (o GitHub gera o .exe em uns 5 minutos)
git tag v1.2.0
git push origin v1.2.0
gh run watch
```

Confira em `https://github.com/luucasleemes/lemestech/releases`: deve aparecer **LemesTech v1.2.0** com os 3 arquivos.

## Lançar uma versão nova (sempre)

1. Mude o código e teste (`dotnet run --project src/LemesTech` ou `scripts\publicar.bat`).
2. Escreva o que mudou no topo do `docs/NOVIDADES.md` (vira o texto da Release e do aviso no app).
3. Na raiz do repositório, rode:

```bat
scripts\lancar-versao.bat 1.3.0
```

Pronto: os PCs se atualizam ao ligar ou em até 6 horas. A versão precisa ser sempre maior que a anterior.

## Prompt pronto para mandar a IA fazer tudo

Copie e cole numa sessão do Claude Code aberta em `D:\ResetExplode-main\ResetExplode-main`:

```text
Configure a atualização automática do LemesTech seguindo o ATUALIZACOES.md desta pasta:
1. Confira se o gh está logado (gh auth status). Se não estiver, pare e me peça para rodar
   "gh auth login --hostname github.com --git-protocol https --web".
2. Confira que o .gitignore exclui bin/, obj/ e *.exe e que não há senha ou token no código.
3. git init -b main, commit de tudo, e crie o repositório PÚBLICO luucasleemes/lemestech com
   "gh repo create luucasleemes/lemestech --public --source . --push". Se o nome já existir, me pergunte.
4. Leia a <Version> do src/LemesTech/LemesTech.csproj, crie a tag v<versão> e envie (git push origin v<versão>).
5. Acompanhe com "gh run watch" até terminar. Se falhar, leia o log (gh run view --log-failed), corrija e repita.
6. Confirme que a Release tem LemesTech.exe, LemesTech.exe.sha256 e LemesTech.zip e que
   https://api.github.com/repos/luucasleemes/lemestech/releases/latest responde com a tag certa.
7. Teste a atualização: baixe o .exe da Release para uma pasta temporária, depois lance uma versão
   de teste (versão +0.0.1, com uma linha no docs/NOVIDADES.md) usando scripts\lancar-versao.bat e confirme que
   o .exe antigo detecta a nova (tela Início > PROCURAR ATUALIZAÇÃO).
8. Atualize a nota projetos/lemestech.md no meu cérebro com o que foi feito.
```
