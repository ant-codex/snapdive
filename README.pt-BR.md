<p align="center"><img src="docs/logo.svg" width="120" alt="Logo do Snapdive"></p>

# Snapdive

[English](README.md) · **Português**

Fale ou digite, e ele mexe no PC por você: abre programas, clica, escreve, toca música, desenha na tela e explica apontando.

![O Snapdive desenhando um coração na tela com um lápis](docs/screen.png)

- **Só uma pílula no topo.** Ela abre já ouvindo. Clique nela para digitar.
- **Desenha como gente.** Um lápis percorre cada linha, uma de cada vez, e pinta no fim.
- **Responde onde você está olhando.** A mensagem aparece perto do assunto, sem tapar o que importa, e some sozinha.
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

Exemplos: "coloca a música do Homem de Ferro", "abre o bloco de notas e escreve uma lista de compras", "me mostra onde muda o papel de parede", "desenha um coração na tela".

## Privacidade e gasto

- Para trabalhar, ele manda a imagem da sua tela para o serviço que você escolheu. Com a voz ligada, o áudio do microfone vai para o OpenRouter. Nada passa por servidor nosso.
- As chaves ficam em `%USERPROFILE%\.snapdive`, cifradas pela sua conta do Windows.
- Há limite de gasto por dia e por mês em **Mais opções**. A voz desliga sozinha após 3 minutos sem uso.
- O gasto do Claude é calculado pela tabela de preços. O do ChatGPT e o da NVIDIA não aparecem.

## Limites conhecidos

- Só enxerga e clica no monitor principal.
- Não controla programas abertos como administrador.
- As respostas faladas usam as vozes instaladas no Windows. Sem voz para a sua língua, a resposta fica só na tela.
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

Outros grupos: `lapis`, `conexoes`, `texto`, `balao`, `abrir`, `voz`, `escuta`, `trava`, `gasto`.

## Licença

[MIT](LICENSE). Projeto independente, sem ligação com OpenAI, Anthropic, OpenRouter ou NVIDIA.
