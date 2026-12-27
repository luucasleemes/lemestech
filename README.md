<div align="center">

<img src="docs/img/banner.svg" alt="LemesTech: seu PC mais leve, sem complicação" width="100%">

<br>

[![Baixar LemesTech.exe](https://img.shields.io/badge/BAIXAR-LemesTech.exe-D0F466?style=for-the-badge&logo=windows&logoColor=181A1C&labelColor=181A1C)](https://github.com/luucasleemes/lemestech/releases/latest/download/LemesTech.exe)

[![Versão](https://img.shields.io/github/v/release/luucasleemes/lemestech?label=vers%C3%A3o&color=181A1C)](https://github.com/luucasleemes/lemestech/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/luucasleemes/lemestech/total?color=181A1C)](https://github.com/luucasleemes/lemestech/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/luucasleemes/lemestech/publicar.yml?label=build&color=181A1C)](https://github.com/luucasleemes/lemestech/actions/workflows/publicar.yml)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-181A1C)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-181A1C)](LICENSE)

**Otimizador e diagnóstico de PCs Windows.** Limpa, organiza e acompanha o computador para ele não ficar lento,
com tudo explicado em português e tudo podendo ser desfeito.

[Baixar](#baixar) · [O que ele faz](#o-que-ele-faz) · [Segurança](#seguro-por-padrão) · [Perguntas frequentes](#perguntas-frequentes) · [Novidades](docs/NOVIDADES.md)

</div>

---

## Baixar

1. Baixe o **[LemesTech.exe](https://github.com/luucasleemes/lemestech/releases/latest/download/LemesTech.exe)**. O link sempre aponta para a versão mais nova.
2. Abra o arquivo e aceite o pedido de administrador. **Não precisa instalar nada**: o .NET já vem dentro do `.exe`.
3. Pronto. A partir daí ele **se atualiza sozinho**.

> Também há o [LemesTech.zip](https://github.com/luucasleemes/lemestech/releases/latest/download/LemesTech.zip) (com o [LEIA-ME](docs/LEIA-ME.txt))
> e o histórico completo em [Releases](https://github.com/luucasleemes/lemestech/releases). Cada download tem um `.sha256` para conferir o arquivo.

## O que ele faz

<table>
<tr>
<td width="50%" valign="top">

### Início: a nota do seu PC
Uma nota de 0 a 100, memória, processador, disco e tempo ligado. Mostra **o que está pesando agora** (com botão FECHAR)
e **o que fazer** para melhorar, com a ação a um clique.

</td>
<td width="50%" valign="top">

### OTIMIZAR em um clique
Limpa a memória RAM, fecha o que roda à toa (OneDrive, atualizadores, Widgets…) e apaga arquivos descartáveis.
Antes de fazer, mostra a lista exata do que vai acontecer.

</td>
</tr>
<tr>
<td valign="top">

### Limpeza de disco
Temporários, caches de navegador (nunca senhas ou histórico), Windows Update, relatórios de erro, shaders e Lixeira,
com o tamanho de cada categoria antes de apagar.

</td>
<td valign="top">

### Inicialização
Desative, remova ou faça abrir **minimizado** qualquer programa que liga com o Windows. Encontra programas
instalados que estão fora da lista (Steam, Medal, Discord…) e coloca com um clique.

</td>
</tr>
<tr>
<td valign="top">

### Jogos e FPS
Mede FPS, 1% low, frametime e temperaturas enquanto você joga, grava cada sessão com gráfico e lê a biblioteca
Steam, Epic, GOG e Ubisoft. O **Modo Jogo** libera o PC antes da partida.

</td>
<td valign="top">

### Ajustes do Windows
Plano de energia, efeitos visuais, apps em segundo plano, dicas e anúncios, hibernação, Game DVR, HAGS e mais.
Cada ajuste mostra o estado real e guarda o valor original.

</td>
</tr>
<tr>
<td valign="top">

### Diagnóstico completo
Sistema, sensores, placa de vídeo, discos (S.M.A.R.T.), bateria e rede, com **relatório HTML/JSON** para exportar.
Avisa ao conectar ou remover pendrive e HD externo.

</td>
<td valign="top">

### Testes e manutenção
Benchmark de CPU, memória e disco, stress test com corte por temperatura, drivers (NVIDIA, AMD e Windows Update),
reparo do Windows (DISM + SFC) e instalação dos apps essenciais pelo winget.

</td>
</tr>
</table>

## Seguro por padrão

- **Nada de mágica escondida.** Toda ação que apaga, fecha ou muda algo pede confirmação e mostra a lista do que será feito.
- **Tudo pode ser desfeito.** Os ajustes do Windows guardam o valor original (**Restaurar originais**), programas removidos da inicialização
  podem voltar (**Restaurar removidos**) e há **Criar ponto de restauração** com um clique.
- **Não mexe no que é seu.** Documentos, fotos, programas, senhas e histórico do navegador nunca são tocados. Arquivos em uso são pulados.
- **Não reduz a segurança.** Defender, UAC, VBS e Windows Update ficam como estão.
- **Atualização conferida.** O app só troca o `.exe` se o download bater com o SHA-256 publicado na Release.

## Perguntas frequentes

<details>
<summary><b>O Windows disse "O Windows protegeu o computador". É vírus?</b></summary>

Não. O aviso aparece porque o `.exe` não tem uma assinatura digital paga. Clique em **Mais informações › Executar assim mesmo**.
O código é aberto e cada `.exe` é gerado pelo GitHub Actions a partir deste repositório; você pode conferir o SHA-256 de cada versão em Releases.
</details>

<details>
<summary><b>Por que ele pede administrador?</b></summary>

Para limpar pastas do sistema, ler sensores de temperatura, medir FPS (ETW) e aplicar ajustes do Windows.
</details>

<details>
<summary><b>A temperatura da CPU não aparece.</b></summary>

Instale o driver PawnIO uma vez (`winget install namazso.PawnIO`) e abra o LemesTech de novo. O botão de aviso na tela já oferece isso.
</details>

<details>
<summary><b>Como ele se atualiza?</b></summary>

Ao abrir e a cada 6 horas, ele consulta a Release mais nova deste repositório. Aberto pelo Windows, instala sozinho em silêncio;
aberto por você, mostra o aviso para atualizar. Detalhes em [docs/ATUALIZACOES.md](docs/ATUALIZACOES.md).
</details>

<details>
<summary><b>Encontrei um problema ou tenho uma ideia.</b></summary>

Abra uma [issue](https://github.com/luucasleemes/lemestech/issues/new/choose). Para problemas, o relatório exportado na tela Sistema ajuda muito.
</details>

## Para desenvolvedores

**Requisitos:** Windows 10/11 64 bits e [.NET 8 SDK](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.8`).

```bat
dotnet run --project src/LemesTech      :: roda direto do código
scripts\publicar.bat                    :: gera o .exe único (comprimido, .NET embutido) em ..\LemesTech-dist
scripts\lancar-versao.bat 1.4.2         :: lança uma versão: tag v1.4.2 -> GitHub Actions -> Release -> todos os PCs
```

Todo push em um branch que não seja o `main` gera um `.exe` de teste (Actions › Teste › Artifacts), sem criar Release.

<details>
<summary><b>Estrutura do repositório</b></summary>

```
lemestech/
├── src/LemesTech/        app WPF (.NET 8)
│   ├── Core/             configurações, tema, atualização, relatórios
│   ├── Hardware/         CPU, GPU, discos, sensores e bateria
│   ├── Otimizacao/       limpeza, ajustes do Windows, inicialização, apps e drivers
│   ├── Jogos/            biblioteca de jogos e medição de FPS (ETW)
│   ├── Testes/           benchmarks, stress test e teste de rede
│   ├── Assets/ e Fonts/  ícone, logos e fontes
│   └── MainWindow.*      telas (XAML + uma parte do código por tela)
├── docs/                 LEIA-ME, NOVIDADES e como funcionam as atualizações
├── scripts/              publicar.bat e lancar-versao.bat
└── .github/              workflows (Release e build de teste) e modelos de issue
```
</details>

## Créditos e licenças

O LemesTech é derivado do [RESET EXPLODE](https://github.com/GustavoReset/ResetExplode), de Gustavo (GustavoReset), sob licença MIT.
O aviso de copyright original está mantido em [LICENSE](LICENSE).

| Componente | Uso | Licença |
|---|---|---|
| [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | sensores | MPL 2.0 |
| [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) | Direct3D 11 no stress de GPU | MIT |
| [Microsoft.Diagnostics.Tracing.TraceEvent](https://github.com/microsoft/perfview) | medição de FPS | MIT |
| [Inter](https://github.com/rsms/inter) e [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono) | fontes | SIL OFL 1.1 |

Distribuído sob a licença **MIT**. Veja [LICENSE](LICENSE).
