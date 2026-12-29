# Recortar Vídeo

Recorte vídeos no Windows direto pelo botão direito do mouse: escolha o trecho, salve e pronto. Tem corte instantâneo sem perda de qualidade, corte exato no quadro e upscale por IA opcional.

![Tela principal com a prévia do vídeo e a linha do tempo](docs/tela-principal.png)

## Recursos

- **Integração com o Explorer**: opção "Recortar" no menu de contexto dos vídeos.
- **Linha do tempo com miniaturas** e alças para marcar o início e o fim.
- **Corte rápido**, sem recodificar, ou **corte preciso**, exato no quadro.
- **Navegação quadro a quadro.**
- **Salvar uma cópia ou sobrescrever** o original.
- **Salvar sem áudio.**
- **Upscale por IA** de 2× ou 4× (opcional).

Formatos no menu de contexto: `.mp4`, `.mkv`, `.mov`, `.avi`, `.webm`, `.wmv`, `.m4v`, `.ts`, `.mts`, `.m2ts`, `.flv`, `.mpg`, `.mpeg` e `.3gp`.

## Instalação

Requisitos: Windows 11, internet e o `winget`, usado para instalar o que faltar (SDK do .NET 10 e FFmpeg).

1. Baixe o projeto em **Code > Download ZIP** e extraia, ou clone:

   ```
   git clone https://github.com/fernandoapolinario/RecortarVideo.git
   ```

2. Dê duplo clique em `instalar.bat`.

O instalador obtém o FFmpeg e o SDK do .NET 10 pelo `winget` se for preciso, compila o programa em `%LOCALAPPDATA%\RecortarVideo` e adiciona a opção ao menu do botão direito.

### Upscale por IA (opcional)

Depois do `instalar.bat`, rode `instalar-upscale.bat`. Ele baixa o Real-ESRGAN do GitHub oficial e confere o arquivo por SHA-256. É necessária uma placa de vídeo com suporte a Vulkan.

### Desinstalação

Rode `desinstalar.bat`. O FFmpeg e o .NET continuam instalados.

## Como usar

1. Clique com o botão direito em um vídeo e escolha **Mostrar mais opções > Recortar** (ou use `Shift` + botão direito para abrir o menu completo).
2. Arraste as alças amarelas para marcar o início e o fim, ou use as teclas `I` e `O`.
3. Se quiser, ligue **Corte preciso**, **Salvar sem áudio** ou um modo de upscale.
4. Clique em **Salvar cópia** ou em **Sobrescrever**.

A cópia fica na mesma pasta do original, com o nome `video (recorte).mp4`. O programa fecha sozinho ao terminar.

> [!WARNING]
> **Sobrescrever** não pede confirmação. O original vai para a Lixeira, mas é apagado de vez se o disco não tiver Lixeira (rede, pendrive) ou se o arquivo for grande demais para ela.

### Corte rápido ou preciso?

| Corte preciso | Velocidade | Qualidade | Ponto de início |
| --- | --- | --- | --- |
| Desligado | Instantâneo | Sem perda | Pode voltar alguns segundos, até o quadro-chave anterior |
| Ligado | Mais lento | Recodifica o vídeo | Exato no quadro |

### Atalhos

| Tecla | Ação |
| --- | --- |
| `Espaço` | Tocar ou pausar |
| `I` / `O` | Marcar início / fim |
| `←` / `→` | Voltar / avançar 1 segundo (com `Shift`, 5 segundos) |
| `,` / `.` ou `Ctrl` + `←` / `→` | Voltar / avançar 1 quadro |
| `M` | Ligar ou desligar o som da prévia (não altera o arquivo salvo) |
| `Ctrl` + `S` | Salvar cópia |
| `Ctrl` + `Shift` + `S` | Sobrescrever |
| `Esc` | Fechar (cancela o que estiver em andamento) |

### Upscale por IA

Ao escolher um modo, o programa mostra a resolução final e quantos quadros serão processados. Só o trecho selecionado passa pela IA.

![Modo 2× rápido selecionado, de 1280×720 para 2560×1440](docs/upscale-opcoes.png)

| Modo | Indicado para |
| --- | --- |
| 2× rápido | Animação, gravação de tela e jogos |
| 4× rápido | Vídeos pequenos, até 720p |
| 2× detalhado | Filmagem real (bem mais lento) |

Durante o processamento aparecem o progresso e o tempo restante:

![Upscale em andamento, com barra de progresso e tempo restante](docs/upscale-progresso.png)

O upscale não funciona com vídeos HDR, e o resultado pode ter no máximo 8192 px no lado maior.

## Tecnologias

- **C# e WPF (.NET 10)**: programa e interface. Compile com `dotnet build` (SDK do .NET 10 ou mais novo).
- **[FFmpeg](https://ffmpeg.org/) e FFprobe**: leitura, corte, codificação, miniaturas e prévia.
- **[Real-ESRGAN](https://github.com/xinntao/Real-ESRGAN) (ncnn/Vulkan)**: upscale por IA na placa de vídeo.
- **PowerShell e Batch**: instalação e desinstalação.
- **API do Windows**: Lixeira, barra de título escura e bloqueio da suspensão durante o upscale.

## Estrutura

| Arquivo | Conteúdo |
| --- | --- |
| `RecortarVideo.csproj` | Projeto .NET 10 |
| `RecortarVideo.cs` | Janela, linha do tempo, prévia e exportação |
| `Upscaler.cs` | Upscale por IA, em blocos de quadros |
| `instalar.*` / `desinstalar.*` | Instalação e remoção |
| `instalar-upscale.*` | Download do Real-ESRGAN |
