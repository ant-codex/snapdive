<p align="center"><img src="docs/logo.svg" width="120" alt="Logo do Snapdive"></p>

# Snapdive

[English](README.md) · **Português**

Fale ou digite, e ele mexe no PC por você: abre programas, clica, escreve, toca música, desenha na tela e explica apontando.

![O Snapdive desenhando um coração na tela com a setinha do mouse](docs/screen.png)

- **Só uma pílula no topo.** Ela abre já ouvindo. Clique nela para digitar.
- **Desenha como gente.** A setinha do mouse risca cada linha, uma de cada vez, e pinta no fim. Peça uma mudança e ele corrige só aquele desenho.
- **Responde onde você está olhando.** A mensagem aparece perto do assunto, sem tapar o que importa, e some sozinha.
- **Tarefas longas.** Compara páginas, vai anotando e guarda tabelas, textos e imagens em `Documentos\Snapdive`.
- **Acompanha você.** Peça para ele ficar de olho enquanto você usa o PC: ele ensina passo a passo e corrige.
- **Legenda ao vivo.** Legenda e traduz o que o PC está tocando ou o que o microfone ouve.
- **Você escolhe o cérebro.** ChatGPT, Claude, OpenRouter ou NVIDIA Nemotron, com a sua conta ou a sua chave.
- **Dez idiomas.** Inglês, português, espanhol, francês, alemão, italiano, russo, japonês, coreano e chinês. Segue o Windows, e dá para trocar no menu.
- **Pede antes do que é sério.** Enviar, comprar, apagar e instalar só com o seu sim.

## Instalar

Precisa de Windows 10 ou 11 (64 bits) e do [SDK do .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). Baixe este repositório, abra o PowerShell na pasta dele e rode:

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
```

Ele compila, instala em `%LOCALAPPDATA%\Programs\Snapdive` e cria o atalho no menu Iniciar. Para remover, rode o mesmo comando com `-Remover`.

## Conectar

Abra o Snapdive e clique no **"…"** da pílula.

<img src="docs/menu-pt.png" width="320" alt="Menu com conexão, modelo, voz, personalidade e idioma">

| Conexão | O que precisa | Voz | Quem paga |
|---|---|---|---|
| ChatGPT | Entrar com a sua conta, no navegador | não | O limite do seu plano |
| Claude | [Chave da Anthropic](https://platform.claude.com/settings/keys) | não | Créditos da API |
| OpenRouter | [Chave do OpenRouter](https://openrouter.ai/settings/keys) | sim | Créditos do OpenRouter |
| NVIDIA Nemotron | [Chave da NVIDIA](https://build.nvidia.com/settings/api-keys) | não | Grátis para testar |

A voz usa sempre a chave do OpenRouter, mesmo com outro modelo pensando. Sem ela, é só digitar.

**Claude:** a Anthropic não permite que outros apps usem o login do plano Pro ou Max, por isso só chave.

**NVIDIA:** o acesso grátis registra o que recebe, e isso inclui a imagem da sua tela. Não use com nada particular.

## Usar

| Para | Faça |
|---|---|
| Abrir ou esconder | `Ctrl+Alt+Enter` (dá para trocar) |
| Digitar | Clique na pílula |
| Parar tudo | `Esc` duas vezes, ou diga "para" |
| Assumir o controle | Mexa no mouse. Ele para na hora |
| Mudar a pílula de lugar | Arraste |
| Fechar | Diga "pode descansar", ou feche na barra de tarefas |

Exemplos: "coloca a música do Homem de Ferro", "abre o bloco de notas e escreve uma lista de compras", "me mostra onde muda o papel de parede", "desenha um coração na tela", "compara o preço com frete nessas lojas e guarda uma tabela", "me ensina a resolver isso e fica de olho", "traduz esse vídeo ao vivo".

## Privacidade e gasto

- Para trabalhar, ele manda a imagem da sua tela para o serviço que você escolheu. Com a voz ligada, o áudio do microfone vai para o OpenRouter. Nada passa por servidor nosso.
- Enquanto acompanha você, ele continua mandando imagens da tela. Com a legenda ouvindo o PC, o som do PC vai para o OpenRouter. Os dois param quando você pede.
- As chaves ficam em `%USERPROFILE%\.snapdive`, cifradas pela sua conta do Windows.
- Há limite de gasto por dia e por mês em **Mais opções**. A voz desliga sozinha após 3 minutos sem uso.
- O gasto do Claude é calculado pela tabela de preços. O do ChatGPT e o da NVIDIA não aparecem.

## Limites conhecidos

- Só enxerga e clica no monitor principal.
- Não controla programas abertos como administrador.
- As respostas faladas usam as vozes instaladas no Windows. Sem voz para a sua língua, a resposta fica só na tela.
- Contar movimentos na câmera (como agachamentos) é experimental: no nosso teste ele contou 3 de 4.
- A legenda ao vivo precisa da chave do OpenRouter.
- Pode errar. Fique por perto quando o assunto for importante.

## Mexer no código

C# com WPF, sem framework de interface. A única dependência é o WebView2, usado para o áudio. As traduções ficam em [`Idiomas`](Idiomas), um arquivo JSON por língua, com o texto em português como chave.

```powershell
dotnet build -c Release
```

Os testes rodam contra um simulador local dos quatro serviços e não gastam nada. Eles usam o mouse e cobrem a tela por alguns minutos:

```powershell
.\bin\Release\net10.0-windows\Snapdive.exe --autoteste-modelos resultado.txt --grupo linguas
```

Outros grupos: `risco`, `escritos`, `folego`, `acompanha`, `legenda`, `presenca`, `conexoes`, `texto`, `balao`, `abrir`, `voz`, `escuta`, `trava`, `gasto`.

## Licença

[MIT](LICENSE). Projeto independente, sem ligação com OpenAI, Anthropic, OpenRouter ou NVIDIA.
