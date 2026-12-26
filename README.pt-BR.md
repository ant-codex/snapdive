<p align="center"><img src="docs/logo.svg" width="120" alt="Logo do Snapdive"></p>

# Snapdive

[English](README.md) · **Português**

**Uma alternativa de código aberto ao Skydive da OpenAI, para Windows e em português.** Fale ou digite, e ele mexe no PC por você: abre programas, clica, escreve, toca música, desenha na tela e explica apontando.

**[Baixar para Windows](https://github.com/ant-codex/snapdive/releases/latest)** · [Site](https://snapdive.antcodex.pro/pt-br/) · grátis, código aberto, beta

![O Snapdive desenhando um coração na tela com a setinha do mouse](docs/screen.png)

- **Só uma pílula no topo.** Ela abre já ouvindo. Clique nela para digitar.
- **Desenha como gente.** A setinha do mouse risca cada linha, uma de cada vez, e pinta no fim. Peça uma mudança e ele corrige só aquele desenho.
- **Responde onde você está olhando.** A mensagem aparece perto do assunto, sem tapar o que importa, e some sozinha.
- **Tarefas longas.** Compara páginas, vai anotando e guarda tabelas, textos e imagens em `Documentos\Snapdive`.
- **Acompanha você.** Peça para ele ficar de olho enquanto você usa o PC: ele ensina passo a passo, corrige, ou conta seus agachamentos na câmera.
- **Mexe nos seus arquivos.** Acha, lê, edita, move e organiza sem ficar clicando no Explorador.
- **Você vê tudo acontecer.** A setinha vai até o ícone na barra de tarefas ou no menu Iniciar e clica. Para abrir um site, ela vai ao navegador e escreve o endereço. Nada aparece do nada.
- **Comando curto sai na hora.** "Próxima guia", "vai para a guia do YouTube", "clica em Entrar", "aumenta o volume" e "desce a página" levam uma fração de segundo, sem modelo e sem custo.
- **A resposta aparece enquanto é escrita.** Enquanto o modelo pensa, um arco roxo gira em volta da setinha.
- **Aprende rotinas.** Quando uma tarefa der certo, diga "salva como rotina relatório". Depois, "roda a rotina relatório" repete tudo sem modelo.
- **Legenda ao vivo.** Legenda e traduz o que o PC está tocando ou o que o microfone ouve.
- **Você escolhe o cérebro.** ChatGPT, Claude, Antigravity ou OpenRouter, com a sua conta ou a sua chave.
- **Dez idiomas.** Inglês, português, espanhol, francês, alemão, italiano, russo, japonês, coreano e chinês. Segue o Windows, e dá para trocar no menu.
- **Pede antes do que é sério.** Enviar, comprar, apagar e instalar só com o seu sim.

## Instalar

1. Baixe o `Snapdive.exe` na [versão mais recente](https://github.com/ant-codex/snapdive/releases/latest).
2. Abra. Não precisa instalar nada.
3. Clique no **"…"** da pílula e conecte a sua conta ou chave.

Precisa de Windows 10 ou 11 (64 bits). O programa não tem assinatura digital, então o Windows pode avisar que não o reconhece. Cada versão traz o SHA-256 do arquivo, para você conferir se baixou o mesmo. Se preferir não confiar num arquivo pronto, compile o seu, logo abaixo. Para remover, apague o arquivo. Os ajustes e as chaves ficam em `%USERPROFILE%\.snapdive`.

**Isto é um beta.** Ele foi feito e testado num único PC com Windows 11. Se algo quebrar, [abra um relato](https://github.com/ant-codex/snapdive/issues), sem fotos que mostrem dados pessoais ou chaves.

### Pelo código

Com o [SDK do .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), baixe este repositório, abra o PowerShell na pasta dele e rode:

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
| Claude | O programa oficial [Claude Code](https://code.claude.com/docs/en/overview), com a sua conta | não | O limite do seu plano |
| Antigravity | O programa oficial [Antigravity](https://antigravity.google), do Google, com a sua conta | não | O limite do seu plano |
| Claude API | [Chave da Anthropic](https://platform.claude.com/settings/keys) | não | Créditos da API |
| OpenRouter | [Chave do OpenRouter](https://openrouter.ai/settings/keys) | sim | Créditos do OpenRouter |

A voz usa sempre a chave do OpenRouter, mesmo com outro modelo pensando. Sem ela, é só digitar.

**Contas Claude e Antigravity:** o Snapdive roda o programa oficial que já está no seu PC e nunca vê a sua senha nem o código de acesso. [As regras da Anthropic](https://code.claude.com/docs/en/legal-and-compliance) mandam os desenvolvedores usar chaves da API e não permitem que outros apps passem pedidos pelo plano do usuário, e o Google não confirmou que aceita. Os dois podem limitar a sua conta. Para o Claude, use a chave da API: veja [como ligar](https://snapdive.antcodex.pro/pt-br/skydive-com-claude/).

**Qual é mais rápido:** nas medições de dezembro de 2026, o Haiku na conta do Claude e o GPT-6 Luna no OpenRouter começam a agir em cerca de 1 segundo. O Luna na conta do ChatGPT leva de 1,6 a 2,7 segundos, e o Antigravity, cerca de 3. O [teste de velocidade](https://snapdive.antcodex.pro/pt-br/teste-de-velocidade/) tem o método, quatro modelos comparados e os dados brutos.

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

## Acesso total

De fábrica, o Snapdive tem acesso normal. Em **Mais opções → Acesso** dá para trocar para **Total**: aparece um aviso e depois o Windows pede a sua permissão. Ligado, ele roda como administrador, mexe em arquivos sem perguntar a cada um e pode rodar comandos. Pagar, enviar, instalar, apagar de vez e mexer nas pastas do Windows continuam pedindo o seu sim. O Windows pergunta de novo cada vez que o Snapdive abre, e dá para voltar ao normal quando quiser.

## Comparação com o Skydive da OpenAI

| | Snapdive | Skydive da OpenAI |
|---|---|---|
| Preço | Programa grátis. Você usa o limite do seu plano ou paga pelo uso da API | Vem no ChatGPT Pro e no Business Premium |
| Código | Aberto, MIT | Produto da OpenAI. Não achamos código publicado |
| Sistemas | Windows 10 e 11 | macOS 26 ou mais novo, Windows 10 versão 2004 ou mais novo |
| Modelos | ChatGPT, Claude, Antigravity ou OpenRouter | ChatGPT |
| Voz | Precisa de uma chave do OpenRouter | Já vem pronta |
| Maturidade | Beta novo, testado em um PC | Produto com o suporte da OpenAI |

O Skydive é a melhor escolha no Mac ou para conversar por voz sem configurar nada. A [comparação completa](https://snapdive.antcodex.pro/pt-br/#comparar) traz as fontes, conferidas em 26 de dezembro de 2026.

## Perguntas

**Dá para usar o Skydive com o Claude?** Dentro do Skydive, não: ele funciona com o ChatGPT. No Windows, o Snapdive faz um trabalho parecido com o Claude, por uma chave da API da Anthropic. O Claude Desktop também tem o próprio controle do computador. [Compare os dois e veja como ligar](https://snapdive.antcodex.pro/pt-br/skydive-com-claude/).

**Existe alternativa grátis ao Skydive da OpenAI?** O Snapdive é grátis e de código aberto. O modelo de IA não é: você usa um plano que já tem ou créditos de API. Rotinas salvas e comandos curtos não usam modelo.

**Preciso do ChatGPT Pro?** Não. Dá para usar os modelos do seu plano do ChatGPT, uma chave da API do Claude, o Antigravity ou o OpenRouter.

**Funciona no Mac ou no Linux?** Não, só no Windows 10 e 11 de 64 bits.

## Privacidade e gasto

- Para trabalhar, ele manda a imagem da sua tela para o serviço que você escolheu. Com a voz ligada, o áudio do microfone vai para o OpenRouter. Nada passa por servidor nosso.
- Enquanto acompanha você, ele continua mandando imagens da tela. Com a legenda ouvindo o PC, o som do PC vai para o OpenRouter. Os dois param quando você pede.
- Programas de senha (1Password, Bitwarden, KeePass e outros) são pintados de cinza antes de a imagem sair do seu PC, e ele não consegue clicar nem digitar neles. Vale para os programas, não para extensões do navegador nem páginas de senha.
- Em **Mais opções → Programas** dá para limitar o Snapdive a um programa só. O resto fica cinza e bloqueado.
- Rotinas e anotações ficam no seu PC, cifradas pela sua conta do Windows. Dá para apagar em **Mais opções**.
- As chaves ficam em `%USERPROFILE%\.snapdive`, cifradas pela sua conta do Windows.
- Há limite de gasto por dia e por mês em **Mais opções**. A voz desliga sozinha após 3 minutos sem uso.
- O gasto da Claude API é calculado pela tabela de preços. O do ChatGPT e o das contas de plano não aparecem.

## Limites conhecidos

- Só enxerga e clica no monitor principal.
- Só controla programas abertos como administrador com o acesso total ligado.
- As respostas faladas usam as vozes instaladas no Windows. Sem voz para a sua língua, a resposta fica só na tela.
- A contagem de movimentos funciona melhor com a câmera parada e uma pessoa só na imagem. Sair e voltar no meio da série pode somar uma.
- A rotina segue os botões pelo nome. Se a tela mudou demais, o modelo assume daquele passo em diante.
- A legenda ao vivo precisa da chave do OpenRouter.
- Pode errar. Fique por perto quando o assunto for importante.

## Mexer no código

C# com WPF, sem framework de interface. A única dependência é o WebView2, usado para o áudio. As traduções ficam em [`Idiomas`](Idiomas), um arquivo JSON por língua, com o texto em português como chave.

```powershell
dotnet build -c Release
```

Para gerar o arquivo único de download, na pasta `saida`:

```powershell
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o saida
```

Os testes rodam contra um simulador local dos serviços e não gastam nada. Eles usam o mouse e cobrem a tela por alguns minutos:

```powershell
.\bin\Release\net10.0-windows\Snapdive.exe --autoteste-modelos resultado.txt --grupo linguas
```

Outros grupos: `risco`, `escritos`, `folego`, `acompanha`, `legenda`, `presenca`, `conexoes`, `texto`, `balao`, `abrir`, `avista`, `voz`, `escuta`, `trava`, `gasto`, `arquivos`, `acesso`, `contas`, `rapidos`, `rotinas`, `escondidos`, `contagem`.

## Licença

[MIT](LICENSE). Projeto independente, sem ligação com OpenAI, Anthropic, Google ou OpenRouter.
