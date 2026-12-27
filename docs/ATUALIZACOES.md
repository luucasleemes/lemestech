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

## Lançar uma versão nova (sempre)

1. Mude o código e teste (`dotnet run --project src/LemesTech` ou `scripts\publicar.bat`).
2. Escreva o que mudou no topo do `docs/NOVIDADES.md`, numa seção `## LemesTech X.Y.Z`. Só essa seção vira o texto da Release.
3. Na raiz do repositório, rode:

```bat
scripts\lancar-versao.bat 1.3.0
```

Pronto: os PCs se atualizam ao ligar ou em até 6 horas. A versão precisa ser sempre maior que a anterior.

## Testar antes de lançar

Todo push em um branch que não seja o `main` roda o workflow **Teste** (`.github/workflows/teste.yml`), que gera o
`LemesTech.exe` e deixa em *Actions › Teste › Artifacts* por 14 dias. Ele não cria Release, então nenhum PC recebe essa versão.
