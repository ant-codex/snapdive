# Gera as páginas em docs/ (inglês e português) e o mapa de busca. Rodar na pasta do projeto: python Site/gerar.py
import json, os, re
import artigos
HOJE='2026-12-26'; VERSAO='1.4.1'  # trocar a data quando o texto mudar de verdade, e a versão a cada lançamento
B=os.environ.get('SNAPDIVE_SITE','https://snapdive.antcodex.pro/')  # endereço público, com barra no fim
G='https://github.com/ant-codex/snapdive'; D=G+'/releases/latest/download/Snapdive.exe'
H1='https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows'; H2='https://help.openai.com/en/articles/20001753-skydive-holiday-promo'; H3='https://openai.com/index/meet-skydive/'; H4='https://learn.chatgpt.com/codex/features/skydive'
CC='https://code.claude.com/docs/en/overview'; OR='https://openrouter.ai/settings/keys'
def a(u,t): return f'<a href="{u}">{t}</a>'
T={}
T['en']=dict(lang='en',url=B,up='',other=('pt-br/','Português','pt-BR'),
 title='Open-source alternative to OpenAI Skydive for Windows | Snapdive',
 desc='Snapdive is a free, open-source alternative to OpenAI Skydive for Windows. Talk or type and it uses your PC, with your own ChatGPT, Claude, Antigravity or OpenRouter account.',
 h1=('An ','open-source',' alternative to OpenAI Skydive'),
 lead='Talk or type, and Snapdive uses your Windows PC for you. It is free, and it works with the AI account you choose.',
 skip='Skip to content',nav=[('#compare','Compare'),('#start','Start'),('#questions','Questions')],get='Download',
 cta='Download for Windows',code='See the code on GitHub',
 fine='Beta for 64-bit Windows 10 and 11. One 60 MB file, nothing to install. The app is not signed, so Windows may say it does not recognize it. Independent project, not affiliated with OpenAI.',
 shotalt='Snapdive drawing a heart on the screen with the mouse arrow, with a small dark pill at the top',
 what='What it does',whatp=['Snapdive looks at your screen, moves the mouse, types and tells you what it did. You see the arrow go to each icon and click it.',
  ],whatl=['Opens apps and sites, clicks, writes, plays music and works with your files.','Draws and points on the screen while it explains something.','Watches while you use the PC and guides you step by step, when you ask.','Captions and translates what the PC is playing.','Repeats a saved routine without a model, and without cost.','Asks before sending, buying, deleting or installing.'],
 speed='How fast it reacts',speedp='We timed Snapdive in December 2026 on a laptop with an Intel <span style="white-space:nowrap">i5-1135G7</span>, from a typed request to the first click. Voice adds time on top. '+a('ai-computer-control-speed-test/','See the full test and the raw data')+'.',
 speedl=['<b>0.1 to 0.5 s</b> for “click Sign in”, which needs no model.','<b>1.0 to 1.3 s</b> with Claude Haiku on a Claude account.','<b>1.1 to 1.5 s</b> with GPT-6 Luna on OpenRouter.','<b>1.6 to 2.7 s</b> with GPT-6 Luna on a ChatGPT account.','<b>About 3 s</b> with Antigravity.'],
 cmp='Snapdive and Skydive, side by side',cap='Skydive details come from OpenAI’s own pages, checked on December 26, 2026.',
 rows=[('Price','The app is free. You use your plan’s limit or pay for API use.','Included in ChatGPT Pro 100, 200 and 500, and in Business Premium seats. Plus and Business Standard have a trial of one hour a week until January 2, 2027.'),
  ('Code','Open, under the MIT license.','An OpenAI product. We found no published source code.'),
  ('Systems','Windows 10 and 11, 64-bit.','macOS 26 or later, and Windows 10 version 2004 or later.'),
  ('Models','ChatGPT, Claude, Antigravity or OpenRouter.','ChatGPT.'),
  ('Voice','Needs an OpenRouter key. Listening costs about US$ 0.22 an hour, plus the model.','Built in. Listening time counts toward your plan’s usage.'),
  ('Time limit','No limit of ours. Your plan or the spending limit you set decides.','OpenAI estimates 5 hours a week on Pro 100, 10 on Pro 200 and 25 on Pro 500 at default speed.'),
  ('What leaves your PC','Images of your screen go to the service you chose, under its rules. Voice audio goes to OpenRouter.','Live video of your screen and your audio go to OpenAI, which says it does not keep or train on them.'),
  ('Where it is sold','You need an account that works in your country.','Pro access excludes the EEA, the UK and Switzerland.'),
  ('Maturity','A new beta from a small studio, tested on one PC.','A product with OpenAI’s team and support behind it.')],
 when='When Skydive is the better choice',whenp='Pick Skydive if you use a Mac, already pay for ChatGPT Pro, or want a spoken back-and-forth conversation with no setup. Pick Snapdive if you want to read and change the code, choose the model, or control Windows without the Pro plan.',
 start='How to start',startl=[f'Download {a(D,"Snapdive.exe")} and open it.','Click “…” on the pill at the top of the screen.',f'Choose your account. ChatGPT opens a sign-in page. For Claude, choose Claude API and paste an {a(artigos.KEY,"Anthropic key")}. Antigravity uses Google’s program.',f'To talk instead of typing, add an {a(OR,"OpenRouter key")}.','Ask for something, such as “open Notepad and write a shopping list”. Press Esc twice to stop.'],
 q='Questions',faq=[('Can I use Skydive with Claude?','Skydive runs on ChatGPT. Snapdive does a similar job on Windows and works with Claude through an Anthropic API key. It can also run the official Claude Code program with your account, but Anthropic does not allow other apps to route requests through a user’s plan, so use the key. '+a('skydive-with-claude/','See how to set it up')+'.'),
  ('Do I need ChatGPT Pro?','No. Snapdive does not require Pro. It uses the models your ChatGPT plan offers and counts toward that plan’s limit. You can also use OpenRouter and pay only for what you use.'),
  ('Is there a free alternative to Skydive?','Snapdive itself is free and open source. The AI model is not: it uses a plan you have or paid API credits. Saved routines and short commands such as “next tab” use no model.'),
  ('Does it work on Mac or Linux?','No. Snapdive is only for Windows.'),
  ('Which languages does it speak?','English, Portuguese, Spanish, French, German, Italian, Russian, Japanese, Korean and Chinese.'),
  ('Is it safe?','It asks before sending, buying, deleting or installing, and it stops when you move the mouse. Password managers are hidden from the model. It can still make mistakes, so stay close when it matters.'),
  ('Is Snapdive made by OpenAI?','No. It is an independent project by AntCodex. Skydive and ChatGPT are OpenAI products, named here only to compare.')],
 src='Sources',srcs=[(H1,'OpenAI Help Center: using Skydive on Mac and Windows'),(H2,'OpenAI Help Center: Skydive holiday promo'),(H3,'OpenAI: Meet Skydive'),(H4,'ChatGPT documentation: Skydive')],
 foot=f'Snapdive is made by {a("https://github.com/ant-codex","AntCodex")} and released under the {a(G+"/blob/main/LICENSE","MIT license")}. Found a problem? {a(G+"/issues","Tell us on GitHub")}.',upd='Updated on December 26, 2026.')
T['pt']=dict(lang='pt-BR',url=B+'pt-br/',up='../',other=('../','English','en'),
 title='Alternativa ao Skydive em português, grátis e aberta | Snapdive',
 desc='Snapdive é uma alternativa de código aberto ao Skydive da OpenAI para Windows. Fale ou digite, e ele mexe no PC com a sua conta do ChatGPT, Claude, Antigravity ou OpenRouter.',
 h1=('Alternativa de ','código aberto',' ao Skydive da OpenAI'),
 lead='Fale ou digite, e o Snapdive usa o Windows por você. Ele é grátis e funciona com a conta de IA que você escolher.',
 skip='Pular para o conteúdo',nav=[('#comparar','Comparar'),('#comecar','Começar'),('#perguntas','Perguntas')],get='Baixar',
 cta='Baixar para Windows',code='Ver o código no GitHub',
 fine='Beta para Windows 10 e 11 (64 bits). Um arquivo só, de 60 MB, sem instalação. O programa não tem assinatura digital, então o Windows pode avisar que não o reconhece. Projeto independente, sem ligação com a OpenAI.',
 shotalt='O Snapdive desenhando um coração na tela com a setinha do mouse e uma pílula escura no topo',
 what='O que ele faz',whatp=['O Snapdive olha a sua tela, mexe o mouse, digita e conta o que fez. Você vê a setinha ir até cada ícone e clicar.'],
 whatl=['Abre programas e sites, clica, escreve, toca música e mexe nos seus arquivos.','Desenha e aponta na tela enquanto explica.','Fica de olho enquanto você usa o PC e ensina passo a passo, quando você pede.','Legenda e traduz o que o PC está tocando.','Repete uma rotina salva sem usar modelo e sem custo.','Pergunta antes de enviar, comprar, apagar ou instalar.'],
 speed='Quanto ele demora para agir',speedp='Medimos em dezembro de 2026, num notebook com Intel <span style="white-space:nowrap">i5-1135G7</span>, do pedido digitado até o primeiro clique. Por voz, demora um pouco mais. '+a('teste-de-velocidade/','Veja o teste completo e os dados brutos')+'.',
 speedl=['<b>0,1 a 0,5 s</b> em “clica em Entrar”, que não precisa de modelo.','<b>1,0 a 1,3 s</b> com o Claude Haiku na conta do Claude.','<b>1,1 a 1,5 s</b> com o GPT-6 Luna no OpenRouter.','<b>1,6 a 2,7 s</b> com o GPT-6 Luna na conta do ChatGPT.','<b>Cerca de 3 s</b> com o Antigravity.'],
 cmp='Snapdive e Skydive, lado a lado',cap='Os dados do Skydive vêm das páginas da própria OpenAI, conferidas em 26 de dezembro de 2026.',
 rows=[('Preço','O programa é grátis. Você usa o limite do seu plano ou paga pelo uso da API.','Vem no ChatGPT Pro 100, 200 e 500 e no Business Premium. Plus e Business Standard têm um teste de uma hora por semana até 2 de janeiro de 2027.'),
  ('Código','Aberto, com licença MIT.','Produto da OpenAI. Não achamos código publicado.'),
  ('Sistemas','Windows 10 e 11, 64 bits.','macOS 26 ou mais novo, e Windows 10 versão 2004 ou mais novo.'),
  ('Modelos','ChatGPT, Claude, Antigravity ou OpenRouter.','ChatGPT.'),
  ('Voz','Precisa de uma chave do OpenRouter. Ouvir custa cerca de US$ 0,22 por hora, mais o modelo.','Já vem pronta. O tempo ouvindo conta no uso do seu plano.'),
  ('Limite de tempo','Nenhum da nossa parte. Quem limita é o seu plano ou o teto de gasto que você definir.','A OpenAI estima 5 horas por semana no Pro 100, 10 no Pro 200 e 25 no Pro 500, na velocidade padrão.'),
  ('O que sai do PC','Imagens da tela vão para o serviço que você escolheu, com as regras dele. O som da voz vai para o OpenRouter.','Vídeo ao vivo da tela e o seu áudio vão para a OpenAI, que diz não guardar nem treinar com eles.'),
  ('Onde funciona','Onde a conta que você escolher funcionar.','No plano Pro, fica fora do Espaço Econômico Europeu, do Reino Unido e da Suíça.'),
  ('Maturidade','Beta novo, de um estúdio pequeno, testado em um PC.','Produto com a equipe e o suporte da OpenAI.')],
 when='Quando o Skydive é a melhor escolha',whenp='Fique com o Skydive se você usa Mac, já paga o ChatGPT Pro ou quer uma conversa falada de ida e volta sem configurar nada. Fique com o Snapdive se quer ler e mudar o código, escolher o modelo ou controlar o Windows sem o plano Pro.',
 start='Como começar',startl=[f'Baixe o {a(D,"Snapdive.exe")} e abra.','Clique no “…” da pílula, no topo da tela.',f'Escolha a sua conta. O ChatGPT abre uma página de login. Para o Claude, escolha Claude API e cole uma {a(artigos.KEY,"chave da Anthropic")}. O Antigravity usa o programa do Google.',f'Para falar em vez de digitar, coloque uma {a(OR,"chave do OpenRouter")}.','Peça alguma coisa, como “abre o Bloco de Notas e escreve uma lista de compras”. Aperte Esc duas vezes para parar.'],
 q='Perguntas',faq=[('Dá para usar o Skydive com o Claude?','O Skydive funciona com o ChatGPT. O Snapdive faz um trabalho parecido no Windows e funciona com o Claude por uma chave da API da Anthropic. Ele também roda o programa oficial Claude Code com a sua conta, mas a Anthropic não permite que outros apps passem pedidos pelo plano do usuário, então use a chave. '+a('skydive-com-claude/','Veja como ligar')+'.'),
  ('Preciso do ChatGPT Pro?','Não. O Snapdive não exige o Pro. Ele usa os modelos que o seu plano do ChatGPT oferece e conta no limite desse plano. Também dá para usar o OpenRouter e pagar só pelo que usar.'),
  ('Existe alternativa grátis ao Skydive?','O Snapdive é grátis e de código aberto. O modelo de IA não é: ele usa um plano que você já tem ou créditos de API. Rotinas salvas e comandos curtos, como “próxima guia”, não usam modelo.'),
  ('Funciona no Mac ou no Linux?','Não. O Snapdive é só para Windows.'),
  ('Ele entende português?','Sim. O programa foi feito em português e também tem inglês, espanhol, francês, alemão, italiano, russo, japonês, coreano e chinês.'),
  ('É seguro?','Ele pergunta antes de enviar, comprar, apagar ou instalar, e para quando você mexe o mouse. Gerenciadores de senha ficam escondidos do modelo. Mesmo assim ele pode errar, então fique por perto no que for importante.'),
  ('O Snapdive é da OpenAI?','Não. É um projeto independente da AntCodex. Skydive e ChatGPT são produtos da OpenAI, citados aqui só para comparar.')],
 src='Fontes',srcs=[(H1,'Central de ajuda da OpenAI: Skydive no Mac e no Windows (em inglês)'),(H2,'Central de ajuda da OpenAI: teste de fim de ano do Skydive (em inglês)'),(H3,'OpenAI: Meet Skydive (em inglês)'),(H4,'Documentação do ChatGPT: Skydive (em inglês)')],
 foot=f'O Snapdive é feito pela {a("https://github.com/ant-codex","AntCodex")} e distribuído com a {a(G+"/blob/main/LICENSE","licença MIT")}. Achou um problema? {a(G+"/issues","Conte no GitHub")}.',upd='Atualizado em 26 de dezembro de 2026.')

T['en'].update(nav=[('#try','Try it'),('#compare','Compare'),('#start','Start'),('#questions','Questions')],
 try_='Give it a request',tryp='This is a small desktop made for this page. Pick a request and watch the arrow do it, the way Snapdive does on your PC.',
 picks=[('notes','Write a shopping list'),('point','Show me where to turn off the sound'),('ask','Reply to Ana'),('draw','Show me how the Moon goes around us')],
 again='Do it again',tryalt='A small desktop where the arrow carries out the request you pick',
 what='What it does',pause='Pause the videos',play='Play the videos',
 feats=[('draw','It draws while it explains','Ask how something works, or where a button is. The arrow draws the answer on top of your screen, line by line.'),
  ('accounts','You choose the AI','Use a ChatGPT, Claude or Antigravity account, a Claude API key or an OpenRouter key. Switching takes one click.'),
  ('ask','It asks first','Before it sends, buys, deletes or installs, it stops and waits for your yes. Move the mouse and it stops too.'),
  ('captions','It captions what is playing','Captions and translates the sound of the PC, live. This part needs an OpenRouter key.'),
  ('routine','It learns your routines','When a task goes well, save it as a routine. The next time it runs by itself, with no model and no cost.')],
 herovid='Snapdive hears “play something calm”, moves the arrow to the Music icon, opens it, searches and starts a song',
 vids=dict(draw='The arrow draws the Earth, the orbit and the Moon on the screen',accounts='The arrow switches between ChatGPT, Claude, Antigravity and OpenRouter in the menu',ask='Snapdive writes a message to Ana and waits for a yes before sending it',captions='A film in French with live English captions',routine='A saved routine opens mail, calendar and music'),
 axis='seconds until the first click',bars=[('Short commands, no model',.1,.5),('Claude Haiku, Claude account',1.0,1.3),('GPT-6 Luna, OpenRouter',1.1,1.5),('GPT-6 Luna, ChatGPT account',1.6,2.7),('Gemini Hydrogen, Antigravity',3.0,3.0)],to='to',about='about 3 s')
T['pt'].update(nav=[('#testar','Testar'),('#comparar','Comparar'),('#comecar','Começar'),('#perguntas','Perguntas')],
 try_='Faça um pedido',tryp='Este é um computador de mentira, feito para esta página. Escolha um pedido e veja a setinha fazer, do jeito que o Snapdive faz no seu PC.',
 picks=[('notes','Escreve uma lista de compras'),('point','Mostra onde eu desligo o som'),('ask','Responde a Ana'),('draw','Mostra como a Lua gira em volta da gente')],
 again='Fazer de novo',tryalt='Um computador pequeno em que a setinha faz o pedido que você escolher',
 what='O que ele faz',pause='Pausar os vídeos',play='Tocar os vídeos',
 feats=[('draw','Desenha enquanto explica','Pergunte como uma coisa funciona ou onde fica um botão. A setinha desenha a resposta por cima da sua tela, traço por traço.'),
  ('accounts','Você escolhe a inteligência','Use a conta do ChatGPT, do Claude ou do Antigravity, uma chave da API do Claude ou do OpenRouter. Trocar leva um clique.'),
  ('ask','Pergunta antes','Antes de enviar, comprar, apagar ou instalar, ele para e espera o seu sim. Se você mexer o mouse, ele também para.'),
  ('captions','Legenda o que está tocando','Legenda e traduz ao vivo o som do PC. Esta parte precisa de uma chave do OpenRouter.'),
  ('routine','Aprende as suas rotinas','Quando uma tarefa der certo, salve como rotina. Na próxima vez ela roda sozinha, sem modelo e sem custo.')],
 herovid='O Snapdive ouve “toca alguma coisa calma”, leva a setinha até o ícone de Música, abre, procura e toca',
 vids=dict(draw='A setinha desenha a Terra, a órbita e a Lua na tela',accounts='A setinha troca entre ChatGPT, Claude, Antigravity e OpenRouter no menu',ask='O Snapdive escreve uma mensagem para a Ana e espera um sim antes de enviar',captions='Um filme em francês com legenda ao vivo em português',routine='Uma rotina salva abre o e-mail, a agenda e a música'),
 axis='segundos até o primeiro clique',bars=[('Comandos curtos, sem modelo',.1,.5),('Claude Haiku, conta do Claude',1.0,1.3),('GPT-6 Luna, OpenRouter',1.1,1.5),('GPT-6 Luna, conta do ChatGPT',1.6,2.7),('Gemini Hydrogen, Antigravity',3.0,3.0)],to='a',about='cerca de 3 s')

ORG = {"@type": "Organization", "@id": "https://antcodex.pro/#empresa", "name": "AntCodex Studio", "url": "https://antcodex.pro/", "sameAs": ["https://github.com/ant-codex"]}
SITE = {"@type": "WebSite", "@id": B + "#site", "name": "Snapdive", "url": B, "inLanguage": ["en", "pt-BR"], "publisher": {"@id": ORG["@id"]}}
SIZE = dict(music=(1440, 840), draw=(1200, 702), accounts=(858, 702), ask=(858, 702), captions=(1200, 702), routine=(1200, 702))
for k, t in T.items():
    u = t['up']; n = [x[0][1:] for x in t['nav']]; lis = lambda x: ''.join(f'\n      <li>{i}</li>' for i in x)
    num = lambda v: f'{v:.1f}'.replace('.', ',') if k == 'pt' else f'{v:.1f}'
    def video(name, alt, first=False):
        w, h = SIZE[name]; f = f'{u}video/{name}-{k}'
        return f'<video muted loop playsinline preload="{"auto" if first else "none"}" width="{w}" height="{h}" poster="{f}.jpg" src="{f}.mp4" aria-label="{alt}"></video>'
    app = {"@type": "SoftwareApplication", "@id": B + "#app", "name": "Snapdive", "url": t['url'], "description": t['desc'], "applicationCategory": "UtilitiesApplication", "operatingSystem": "Windows 10, Windows 11", "softwareVersion": VERSAO, "datePublished": "2026-12-26", "dateModified": HOJE, "isAccessibleForFree": True, "license": G + "/blob/main/LICENSE", "downloadUrl": D, "fileSize": "60 MB", "releaseNotes": G + "/releases", "image": B + f"video/music-{k}.jpg", "screenshot": B + "screen.png", "sameAs": G, "inLanguage": ["en", "pt", "es", "fr", "de", "it", "ru", "ja", "ko", "zh"], "offers": {"@type": "Offer", "price": "0", "priceCurrency": "USD"}, "author": {"@id": "https://antcodex.pro/#empresa"}, "publisher": {"@id": "https://antcodex.pro/#empresa"}}
    nomes = dict(music=('Snapdive plays music when you ask', 'O Snapdive toca música quando você pede'), **{x[0]: (x[1], x[1]) for x in t['feats']})
    filmes = [{"@type": "VideoObject", "name": nomes[v][k == 'pt'], "description": t['herovid'] if v == 'music' else t['vids'][v], "thumbnailUrl": B + f"video/{v}-{k}.jpg", "contentUrl": B + f"video/{v}-{k}.mp4", "uploadDate": "2026-12-26T12:00:00-03:00", "duration": f"PT{seg}S", "inLanguage": t['lang']} for v, seg in (('music', 11), ('draw', 10), ('accounts', 10), ('ask', 11), ('captions', 11), ('routine', 9))]
    pagina = {"@type": "WebPage", "@id": t['url'], "url": t['url'], "name": t['title'], "description": t['desc'], "inLanguage": t['lang'], "dateModified": HOJE, "isPartOf": {"@id": B + "#site"}, "about": {"@id": B + "#app"}, "video": filmes}
    ld = json.dumps({"@context": "https://schema.org", "@graph": [ORG, SITE, app, pagina]}, ensure_ascii=False)
    bars = ''.join(f'\n      <li><span>{name}</span><span class="track"><i style="left:{a / 3.2 * 100:.1f}%;width:{max(b - a, .05) / 3.2 * 100:.1f}%"></i></span><b>{t["about"] if a == b else f"{num(a)} {t["to"]} {num(b)} s"}</b></li>' for name, a, b in t['bars'])
    p = f"""<!doctype html>
<html lang="{t['lang']}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{t['title']}</title>
<meta name="description" content="{t['desc']}">
<link rel="canonical" href="{t['url']}">
<link rel="alternate" hreflang="en" href="{B}">
<link rel="alternate" hreflang="pt-BR" href="{B}pt-br/">
<link rel="alternate" hreflang="x-default" href="{B}">
<meta property="og:type" content="website">
<meta property="og:site_name" content="Snapdive">
<meta property="og:title" content="{t['title']}">
<meta property="og:description" content="{t['desc']}">
<meta property="og:url" content="{t['url']}">
<meta property="og:image" content="{B}video/music-{k}.jpg">
<meta property="og:image:width" content="1440">
<meta property="og:image:height" content="840">
<meta property="og:image:alt" content="{t['herovid']}">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#160c2e">
<link rel="icon" href="{u}logo.svg" type="image/svg+xml">
<link rel="stylesheet" href="{u}desk.css">
<link rel="stylesheet" href="{u}page.css">
<script type="application/ld+json">{ld}</script>
</head>
<body>
<a class="skip" href="#{n[0]}">{t['skip']}</a>
<header class="pill">
  <a class="mark" href="./"><img src="{u}logo.svg" width="26" height="26" alt="">Snapdive</a>
  {''.join(f'<a class="hide" href="{h}">{x}</a>' for h, x in t['nav'])}
  <a href="{t['other'][0]}" hreflang="{t['other'][2]}" lang="{t['other'][2]}">{t['other'][1]}</a>
  <a class="get" href="{D}">{t['get']}</a>
</header>
<main>
<section class="hero">
  <div class="light" aria-hidden="true"></div>
  <h1>{''.join(t['h1'])}</h1>
  <p class="lead">{t['lead']}</p>
  <p class="acts"><a class="btn" href="{D}">{t['cta']}</a><a class="btn ghost" href="{G}">{t['code']}</a></p>
  <div class="screen">{video('music', t['herovid'], True)}</div>
  <p class="fine">{t['fine']}</p>
</section>

<section id="{n[0]}" class="wrap try">
  <div class="head"><h2>{t['try_']}</h2><p>{t['tryp']}</p></div>
  <div class="picks">{''.join(f'<button type="button" data-scene="{s}" aria-pressed="false">{x}</button>' for s, x in t['picks'])}</div>
  <div class="demo" data-lang="{k}" data-again="{t['again']}" role="group" aria-label="{t['tryalt']}"></div>
</section>

<section class="wrap feats">
  <div class="head"><h2>{t['what']}</h2><button type="button" class="hush" data-play="{t['play']}" data-pause="{t['pause']}">{t['pause']}</button></div>
  <div class="grid">{''.join(f"""
    <article class="f-{s}"><div class="screen">{video(s, t['vids'][s])}</div><div><h3>{x}</h3><p>{y}</p></div></article>""" for s, x, y in t['feats'])}
  </div>
</section>

<section class="wrap speed">
  <div class="head"><h2>{t['speed']}</h2><p>{t['speedp']}</p></div>
  <ul aria-label="{t['axis']}">{bars}
  </ul>
  <p class="fine">0 {t['to']} 3 {t['axis']}</p>
</section>

<section id="{n[1]}" class="wrap">
  <h2>{t['cmp']}</h2>
  <table><caption>{t['cap']}</caption>
    <thead><tr><td></td><th scope="col">Snapdive</th><th scope="col">OpenAI Skydive</th></tr></thead>
    <tbody>{''.join(f"""
      <tr><th scope="row">{r[0]}</th><td data-of="Snapdive">{r[1]}</td><td data-of="Skydive">{r[2]}</td></tr>""" for r in t['rows'])}
    </tbody></table>
  <div class="when"><h3>{t['when']}</h3><p>{t['whenp']}</p></div>
</section>

<section id="{n[2]}" class="wrap"><div class="day">
  <div><h2>{t['start']}</h2>
    <ol>{lis(t['startl'])}
    </ol></div>
  <div class="take"><img src="{u}logo.svg" width="132" height="132" alt=""><a class="btn" href="{D}">{t['cta']}</a><p>{t['fine'].split('. ')[0]}. {t['fine'].split('. ')[1]}.</p></div>
</div></section>

<section id="{n[3]}" class="wrap faq">
  <h2>{t['q']}</h2>
  <div>{''.join(f"""
    <details{' open' if i == 0 else ''}><summary><h3>{x}</h3></summary><p>{y}</p></details>""" for i, (x, y) in enumerate(t['faq']))}
  </div>
</section>
</main>
<footer class="wrap">
  <div><p>{t['foot']}</p><p>{t['upd']}</p></div>
  <div><h2>{t['src']}</h2><ul>{''.join(f'<li>{a(x, y)}</li>' for x, y in t['srcs'])}</ul></div>
</footer>
<script src="{u}desk.js" defer></script>
<script src="{u}page.js" defer></script>
</body>
</html>
"""
    open('docs/' + ('pt-br/' if k == 'pt' else '') + 'index.html', 'w', encoding='utf-8', newline='\n').write(p)
    print(k, len(t['title']), len(t['desc']), len(p))

# as páginas de texto, com o irmão em outra língua
lista = artigos.textos(B, G, D, CC, OR, H1); pares = [(B, B + 'pt-br/')]
for t in lista:
    k = t['k']; h = T[k]; en, pt = (next(x['path'] for x in lista if x['id'] == t['id'] and x['k'] == z) for z in ('en', 'pt')); u = '../' * t['path'].count('/'); casa = '../'
    if k == 'en': pares.append((B + en, B + pt))
    url = B + t['path']; img = B + (f"video/{t['video'][0]}-{k}.jpg" if t.get('video') else 'screen.png')
    grafo = [ORG, SITE, {"@type": "TechArticle", "@id": url, "url": url, "mainEntityOfPage": url, "headline": t['h1'], "description": t['desc'], "inLanguage": h['lang'], "datePublished": "2026-12-26", "dateModified": HOJE, "image": img, "author": {"@id": ORG["@id"]}, "publisher": {"@id": ORG["@id"]}, "isPartOf": {"@id": B + "#site"}},
             {"@type": "BreadcrumbList", "itemListElement": [{"@type": "ListItem", "position": 1, "name": "Snapdive", "item": h['url']}, {"@type": "ListItem", "position": 2, "name": t['h1'], "item": url}]}]
    if t['id'] == 'speed': grafo.append({"@type": "Dataset", "name": t['h1'], "description": t['desc'], "url": url, "creator": {"@id": ORG["@id"]}, "datePublished": "2026-12-26", "isAccessibleForFree": True, "license": G + "/blob/main/LICENSE", "distribution": {"@type": "DataDownload", "encodingFormat": "text/csv", "contentUrl": B + "data/speed-test-2026-12-26.csv"}})
    filme = ''
    if t.get('video'):
        v, alt = t['video']; w, z = SIZE[v]; filme = f'<div class="screen"><video muted loop playsinline controls preload="none" width="{w}" height="{z}" poster="{u}video/{v}-{k}.jpg" src="{u}video/{v}-{k}.mp4" aria-label="{alt}"></video></div>'
    outra = u + (pt if k == 'en' else en)
    p = f"""<!doctype html>
<html lang="{h['lang']}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{t['title']}</title>
<meta name="description" content="{t['desc']}">
<link rel="canonical" href="{url}">
<link rel="alternate" hreflang="en" href="{B}{en}">
<link rel="alternate" hreflang="pt-BR" href="{B}{pt}">
<link rel="alternate" hreflang="x-default" href="{B}{en}">
<meta property="og:type" content="article">
<meta property="og:site_name" content="Snapdive">
<meta property="og:title" content="{t['title']}">
<meta property="og:description" content="{t['desc']}">
<meta property="og:url" content="{url}">
<meta property="og:image" content="{img}">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#160c2e">
<link rel="icon" href="{u}logo.svg" type="image/svg+xml">
<link rel="stylesheet" href="{u}page.css">
<script type="application/ld+json">{json.dumps({"@context": "https://schema.org", "@graph": grafo}, ensure_ascii=False)}</script>
</head>
<body>
<a class="skip" href="#text">{h['skip']}</a>
<header class="pill">
  <a class="mark" href="{casa}"><img src="{u}logo.svg" width="26" height="26" alt="">Snapdive</a>
  {''.join(f'<a class="hide" href="{casa}{x}">{y}</a>' for x, y in h['nav'])}
  <a href="{outra}" hreflang="{h['other'][2]}" lang="{h['other'][2]}">{h['other'][1]}</a>
  <a class="get" href="{D}">{h['get']}</a>
</header>
<main id="text">
<section class="hero text">
  <div class="light" aria-hidden="true"></div>
  <h1>{t['h1']}</h1>
  <p class="lead">{t['lead']}</p>
</section>
<article class="wrap text">
{filme}
{t['body']}
<p class="acts"><a class="btn" href="{D}">{h['cta']}</a><a class="btn ghost" href="{G}">{h['code']}</a></p>
<p class="fine">{h['fine']}</p>
</article>
</main>
<footer class="wrap">
  <div><p>{h['foot']}</p><p>{h['upd']}</p></div>
  <div><h2>{h['src']}</h2><ul>{''.join(f'<li>{a(x, y)}</li>' for x, y in t['srcs'])}</ul></div>
</footer>
<script src="{u}page.js" defer></script>
</body>
</html>
"""
    os.makedirs('docs/' + t['path'], exist_ok=True); open('docs/' + t['path'] + 'index.html', 'w', encoding='utf-8', newline='\n').write(p); print(t['path'], len(t['title']), len(t['desc']), len(p))
urls = [x for par in pares for x in par]
def no_mapa(x):
    e, q = next(par for par in pares if x in par)
    return f'<url><loc>{x}</loc><xhtml:link rel="alternate" hreflang="en" href="{e}"/><xhtml:link rel="alternate" hreflang="pt-BR" href="{q}"/><lastmod>{HOJE}</lastmod></url>\n'
open('docs/sitemap.xml', 'w', encoding='utf-8', newline='\n').write('<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">\n' + ''.join(map(no_mapa, urls)) + '</urlset>\n')
open('docs/robots.txt', 'w', newline='\n').write(f'User-agent: *\nAllow: /\nSitemap: {B}sitemap.xml\n')
