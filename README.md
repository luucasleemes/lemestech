<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="src/LemesTech/Assets/logo.png">
  <img src="src/LemesTech/Assets/logo-dark.png" alt="LemesTech" width="96">
</picture>

# LemesTech

Otimizador e diagnóstico de PCs para **escritórios, notebooks antigos e computadores fracos**.

[![Baixar LemesTech.exe](https://img.shields.io/badge/BAIXAR-LemesTech.exe-111111?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/luucasleemes/lemestech/releases/latest/download/LemesTech.exe)

[![Versão](https://img.shields.io/github/v/release/luucasleemes/lemestech?label=vers%C3%A3o&color=111111)](https://github.com/luucasleemes/lemestech/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/luucasleemes/lemestech/total?color=111111)](https://github.com/luucasleemes/lemestech/releases)
![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-111111)
![.NET 8](https://img.shields.io/badge/.NET-8-111111)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-111111)](LICENSE)

</div>

## Baixar

1. Clique em **[BAIXAR LemesTech.exe](https://github.com/luucasleemes/lemestech/releases/latest/download/LemesTech.exe)** (sempre a versão mais nova).
2. Abra o arquivo e aceite o pedido de administrador. Não precisa instalar nada: o .NET já vem dentro do .exe.
3. Se o Windows mostrar "O Windows protegeu o computador", clique em **Mais informações › Executar assim mesmo** (o .exe não tem assinatura digital paga).

Depois de aberto, ele se atualiza sozinho. Também há o [LemesTech.zip](https://github.com/luucasleemes/lemestech/releases/latest/download/LemesTech.zip)
(com o [LEIA-ME](docs/LEIA-ME.txt)) e todas as versões em [Releases](https://github.com/luucasleemes/lemestech/releases).
O que mudou em cada versão: [NOVIDADES](docs/NOVIDADES.md).

## Pastas do repositório

```
lemestech/
├── src/LemesTech/        código do app (WPF, .NET 8)
│   ├── Core/             configurações, tema, atualização, relatórios
│   ├── Hardware/         leitura de CPU, GPU, discos, sensores e bateria
│   ├── Otimizacao/       limpeza, ajustes do Windows, inicialização, apps e drivers
│   ├── Testes/           benchmarks, stress test e teste de rede
│   ├── Jogos/            biblioteca de jogos e medição de FPS
│   ├── Assets/ e Fonts/  ícone, logos e fontes
│   └── MainWindow.*      telas (XAML + uma parte do código por tela)
├── docs/                 LEIA-ME, NOVIDADES e como lançar versões
├── scripts/              publicar.bat e lancar-versao.bat
└── .github/workflows/    gera o .exe e publica a Release a cada tag v*
```

> **Base do projeto:** derivado do [RESET EXPLODE](https://github.com/GustavoReset/ResetExplode), de Gustavo (GustavoReset),
> licença [MIT](LICENSE). O aviso de copyright original foi mantido no arquivo `LICENSE`, como a licença exige.

## O que ele faz (foco: deixar o PC rápido)

**Início** (`MainWindow.Home.cs`, `HomeAnalyzer.cs`) — a tela de abertura: nota do PC de 0 a 100, memória, processador, disco e tempo
ligado, **o que está pesando agora** (programas por memória ou processador, com FECHAR), **o que fazer** (recomendações com ação),
ações rápidas (`QuickActions.cs`: limpar memória/disco, atualizar programas pelo winget, limpar DNS, destravar a barra de tarefas,
reparar o Windows com DISM + SFC, ponto de restauração) e limpeza automática da memória acima de 85%.

**Atualização automática** (`Updater.cs`) — lê a Release mais nova do GitHub, confere o SHA-256 e troca o .exe. Veja [docs/ATUALIZACOES.md](docs/ATUALIZACOES.md).

**FERRAMENTAS › Otimização** — a tela principal, com um botão **OTIMIZAR** que, de uma vez:
1. limpa a memória em espera e enxuga a RAM dos programas;
2. fecha os programas marcados (só os seguros vêm marcados: OneDrive, atualizadores, Widgets, Adobe...; Teams e Skype aparecem desmarcados);
3. apaga os arquivos descartáveis marcados na **Limpeza de disco**.

**Limpeza de disco** (`DiskCleaner.cs`) — mostra quanto cada categoria ocupa antes de apagar:
temporários do usuário e do Windows, relatórios de erro, dumps de falha, miniaturas, cache de otimização de entrega, cache de navegadores
(Chrome, Edge, Brave, Firefox: só cache, nunca senhas ou histórico), logs do CBS, downloads do Windows Update, cache de shaders e Lixeira.
Nunca toca em documentos, fotos ou programas; não atravessa atalhos de pasta (junctions); pula arquivos em uso; arquivos recentes (menos de 1 h) em pastas Temp são preservados.

**Ajustes do Windows** (`WindowsTweaks.cs`) — interruptor com estado real, valor original guardado e botão **Restaurar originais**:
- *PC lento e escritório:* plano Alto desempenho, efeitos visuais leves (sem animações), sem transparência, bloquear apps em segundo plano,
  desligar dicas e anúncios do Windows, desligar hibernação (libera GBs de disco), desativar Game DVR.
- *Jogos:* Modo de Jogo, HAGS, otimizações para jogos em janela, aceleração do mouse.
- Nada que reduza a segurança (Defender, VBS, UAC, Windows Update). Há também **Criar ponto de restauração** com um clique.

**Inicialização** — veja, desative ou remova os programas que abrem junto com o Windows, com opção de desfazer. Cada programa tem um interruptor
**MINIMIZADO** (e há o botão **MINIMIZAR TODOS**): ele abre sem subir na tela. Usa o atalho "Executar: Minimizado" do Windows (entradas do registro
viram atalhos na pasta Inicializar, com o valor original guardado) e, nos programas conhecidos (Steam, Discord, Spotify, Telegram), também o
parâmetro do próprio programa. Alguns programas ignoram o pedido do Windows; aí é preciso ligar a opção dentro deles.
**Instalar apps** — instala os essenciais depois de formatar (Chrome, 7-Zip, WinRAR, VLC...) pelo winget.
**Drivers** — inventário de drivers, NVIDIA, Windows Update e backup.

## Outras telas
- **Visão geral:** gráfico de CPU × GPU, componentes, RAM e disco, eventos recentes e "Saúde do PC" (sensores, erros de hardware, espaço em disco, RAM).
- **Sistema, Sensores, Placa de vídeo, Discos (S.M.A.R.T.), Energia/bateria e Rede** (latência, perda e velocidade), com relatório HTML/JSON exportável.
- **Benchmark** de CPU (render 3D), memória e disco, e **Stress test** de CPU/RAM/GPU com limite de temperatura.
- Aviso na tela ao conectar ou remover pendrive, HD externo ou dispositivo USB.

As funções para jogos (biblioteca, FPS estimado, gargalo, overlay, ray tracing), overclock, iluminação RGB e ferramentas Arduino (MAKER)
do projeto original foram removidas desta versão, que é focada em escritório e PCs fracos.

## Requisitos
- Windows 10/11, 64 bits.
- Para compilar: [.NET 8 SDK](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.8`).
- Opcional, só para temperatura/consumo da CPU: driver **PawnIO** (`winget install namazso.PawnIO`).
- O app pede administrador ao abrir (necessário para limpar pastas do sistema e ler sensores).

## Como rodar e gerar o .exe
```
dotnet run --project src/LemesTech     # roda direto do código
scripts\publicar.bat                   # gera ..\LemesTech-dist\LemesTech.exe (arquivo único, comprimido, .NET embutido)
scripts\lancar-versao.bat 1.3.4        # lança uma versão nova para todos os PCs (veja docs/ATUALIZACOES.md)
```
O `.exe` gerado (~70 MB, comprimido) não precisa de .NET instalado no PC do cliente: basta copiar o arquivo. Ele **não é assinado digitalmente**: o Windows (SmartScreen) e alguns antivírus
podem avisar "editor desconhecido". Clique em *Mais informações › Executar assim mesmo*, ou assine o `.exe` com um certificado de código.

## Licenças de terceiros
- Código do RESET EXPLODE (base): MIT, © 2026 Gustavo (GustavoReset). Veja [LICENSE](LICENSE).
- [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor): MPL 2.0 (mantenha o aviso ao distribuir).
- [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (Direct3D 11, usado no stress de GPU): MIT.
- Medição de FPS por ETW (`FrameMonitor.cs`) e leitura das bibliotecas de jogos (`GameLibrary.cs`, `Vdf.cs`): do RESET EXPLODE (MIT).
- [Microsoft.Diagnostics.Tracing.TraceEvent](https://github.com/microsoft/perfview): MIT.
- Fontes [Outfit](https://github.com/Outfitio/Outfit-Fonts) e [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono): SIL OFL 1.1 (licenças em `src/LemesTech/Fonts/`).
- Visual: design system "Painéis" (tema Noturno/Operação) da biblioteca de referências do Lucas.

## Licença
MIT — veja [LICENSE](LICENSE).
