## LemesTech 1.2

**Nova tela INÍCIO** (abre nela): nota do PC de 0 a 100, memória, processador, espaço livre e há quanto tempo o PC está ligado,
a lista **O que está pesando agora** (por memória ou processador, com botão FECHAR) e **O que fazer**: recomendações com botão de ação
(limpar memória, limpar disco, reiniciar, revisar inicialização).

**Ações rápidas**: limpar memória, limpar disco, inicialização, atualizar todos os programas (winget), limpar DNS, destravar a barra de
tarefas, reparar o Windows (DISM + SFC) e criar ponto de restauração. Tudo roda escondido, sem janela de console.

**Automático**: limpa a memória sozinho quando passa de 85% (no máximo a cada 10 minutos).

**Atualização automática**: o LemesTech procura versão nova ao abrir e a cada 6 horas. Ao ligar o PC, instala sozinho; com o programa
aberto, mostra um aviso com o botão ATUALIZAR AGORA. O download é conferido (SHA-256) antes de trocar o .exe.

## LemesTech 1.1

**Inicia com o Windows** — ao abrir uma vez, o LemesTech se registra no Agendador de Tarefas (tarefa "LemesTech", no logon, como
administrador, sem pedir confirmação e sem janela de console). No logon ele abre minimizado na barra de tarefas, sem roubar o foco.

**MINIMIZADO de verdade** — durante 3 minutos após o logon ele vigia os programas marcados como MINIMIZADO e minimiza na hora qualquer
janela deles que aparecer, inclusive dos programas que ignoram o pedido do Windows (e de processos filhos, como Discord e Steam).
Se você restaurar a janela de propósito, ele não mexe mais. Registro em `%AppData%\LemesTech\inicializacao.log`.

## LemesTech 1.0

**Foco em escritório e PCs fracos**
- Nova **Limpeza de disco** na tela Otimização: mostra o tamanho de cada categoria (temporários, caches de navegadores, relatórios de erro,
  dumps, miniaturas, logs, Windows Update, shaders, Lixeira) e apaga só o que você marcar. Nunca toca em documentos.
- O botão **OTIMIZAR** agora também libera espaço em disco, além de limpar a RAM e fechar programas.
- Barra de **espaço livre do disco C:** ao lado da RAM.
- Novos ajustes do Windows: efeitos visuais leves, sem transparência, bloquear apps em segundo plano, desligar dicas/anúncios e
  desligar hibernação (libera GBs). Todos reversíveis, com **Restaurar originais**.
- **Criar ponto de restauração** com um clique, antes de mexer em ajustes.
- Mais atualizadores e ajudantes em segundo plano na lista de programas para fechar (Google, Edge, Java, iTunes, Acrobat, Epic).
  Teams e Skype aparecem, mas desmarcados.
- Menu reorganizado: **FERRAMENTAS** (Otimização, Inicialização, Instalar apps, Drivers) agora vem primeiro e já abre aberto.

**Inicialização: iniciar minimizado** — novo interruptor MINIMIZADO em cada programa (e MINIMIZAR TODOS): abre sem subir na tela quando o
Windows liga. Reversível; o valor original do registro é guardado.

**Versão enxuta**: removidas as telas de jogos (biblioteca, FPS estimado, gargalo, overlay), overclock, iluminação RGB e MAKER (Arduino), além dos
benchmarks de GPU e ray tracing. O `.exe` caiu de 197 MB para cerca de 68 MB e o app **abre direto em Otimização**.

**Nova marca**: LemesTech (logo, nome e ícone novos). Baseado no RESET EXPLODE (MIT).
