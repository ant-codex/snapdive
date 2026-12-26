# As páginas de texto: Skydive com o Claude e o teste de velocidade, em inglês e português. Quem chama é o gerar.py.
import csv, json, statistics
KEY='https://platform.claude.com/settings/keys'; PRICE='https://platform.claude.com/docs/en/about-claude/pricing'
DESK='https://code.claude.com/docs/en/desktop#let-claude-use-your-computer'; LEGAL='https://code.claude.com/docs/en/legal-and-compliance'
def a(u,t): return f'<a href="{u}">{t}</a>'
def tabela(cap,cab,linhas): return f'<div class="roll"><table class="data"><caption>{cap}</caption><thead><tr>{"".join(f"<th scope=col>{x}</th>" for x in cab)}</tr></thead><tbody>'+''.join(f'<tr><th scope="row">{l[0]}</th>'+''.join(f'<td data-of="{c}">{x}</td>' for c,x in zip(cab[1:],l[1:]))+'</tr>' for l in linhas)+'</tbody></table></div>'

def medidas():
    r={}
    for l in csv.DictReader(open('docs/data/speed-test-2026-12-26.csv',encoding='utf-8')): r.setdefault(l['model'],[]).append(l)
    return {m:dict(ok=sum(x['correct']=='yes' for x in v),n=len(v),med=statistics.median(float(x['seconds_to_first_action']) for x in v),lo=min(float(x['seconds_to_first_action']) for x in v),hi=max(float(x['seconds_to_first_action']) for x in v),usd=sum(float(x['cost_usd']) for x in v)) for m,v in r.items()}

def textos(B,G,D,CC,OR,H1):
    M=medidas(); ordem=['GPT-6 Luna','GPT-6.1 Terra','GPT-6.2 Sol','DeepSeek V4.1 Flash']
    def linhas(pt):
        n=lambda v,c: (f'{v:.{c}f}'.replace('.',',') if pt else f'{v:.{c}f}'); ate=' a ' if pt else ' to '
        return [(m,f"{M[m]['ok']}{' de ' if pt else ' of '}{M[m]['n']}",f"<b>{n(M[m]['med'],2)} s</b>",f"{n(M[m]['lo'],2)}{ate}{n(M[m]['hi'],2)} s",f"US$ {n(M[m]['usd'],2)}") for m in ordem]
    csvu=B+'data/speed-test-2026-12-26.csv'
    en_c=dict(id='claude',k='en',path='skydive-with-claude/',
     title='How to get Skydive with Claude on Windows | Snapdive',
     desc='Skydive only runs on ChatGPT. Two ways to let Claude see your Windows screen and use the mouse: the Claude desktop app, or Snapdive, free and open source.',
     h1='How to get Skydive with Claude on Windows',
     lead='Skydive runs on ChatGPT, so you can’t pick Claude inside it. On Windows, two apps let Claude see your screen and use the mouse: Anthropic’s own desktop app, and Snapdive, the free open-source app we make.',
     video=('draw','Snapdive answers a question by drawing the Earth, the orbit and the Moon with the mouse arrow'),
     body=f'''<h2>Which one to use</h2>
{tabela('Claude Desktop details come from Anthropic’s documentation, checked on December 26, 2026.',['','Claude Desktop','Snapdive with Claude'],[
 ('Made by','Anthropic','AntCodex, an independent studio'),
 ('What you need','A Pro, Max or Ultra plan. It is in beta for Team and Enterprise.','An Anthropic API key with credits'),
 ('How you use it','You give it a task in a chat. It controls the screen when no more direct tool can do the job.','A pill stays at the top of the screen. You type or talk, and watch the arrow work.'),
 ('In the browser','Computer use can look at browsers but not click in them. It has other tools for the web.','Clicks and types in the browser'),
 ('Draws on the screen','We found no mention of it.','Yes, with the mouse arrow'),
 ('Code','We found no published source code.','Open, under the MIT license'),
 ('Maturity','A product with Anthropic’s support','A new beta, tested on one PC')])}
<p><b>Use Claude Desktop</b> if you already pay for a Claude plan and want the official app. Anthropic explains {a(DESK,'how to turn on computer use')}.</p>
<p><b>Use Snapdive</b> if you want something closer to Skydive: always on screen, quick, and able to point and draw while it explains.</p>
<h2>Set up Snapdive with Claude</h2>
<ol>
<li>{a(D,'Download Snapdive.exe')} and open it. There is nothing to install. The app is not signed, so Windows may say it does not recognize it.</li>
<li>Create an {a(KEY,'Anthropic API key')} and add credits to your Anthropic account.</li>
<li>Click “…” on the pill at the top of the screen. Under Connection, choose <b>Claude API</b> and paste the key. It stays on your PC, encrypted by your Windows account.</li>
<li>Pick a model. Start with Haiku for quick clicks, and move to Sonnet or Opus when a task needs more thought.</li>
<li>Open <b>More options</b> and set a daily spending limit.</li>
<li>Click the pill and ask for something, such as “open Notepad and write a shopping list”. Press Esc twice to stop.</li>
</ol>
<p>To talk instead of typing, add an {a(OR,'OpenRouter key')}. Claude still does the thinking.</p>
<h2>What it costs</h2>
<p>Snapdive is free. You pay Anthropic for what the model reads and writes, and every step sends a picture of your screen.</p>
{tabela(f'Anthropic’s {a(PRICE,"list prices")}, checked on December 26, 2026.',['','Per million tokens read','Per million tokens written'],[('Claude Haiku 5.5','US$ 0.10, up to 100,000 tokens per request','US$ 0.50'),('Claude Sonnet 5.6','US$ 2','US$ 10'),('Claude Opus 5.6','US$ 4','US$ 20')])}
<h2>Can I use my Claude plan instead of a key?</h2>
<p>We recommend the key. Snapdive can also run the official {a(CC,'Claude Code')} program signed in with your account, and it never sees your password. But {a(LEGAL,'Anthropic’s rules')} tell developers to use API keys, and do not allow other apps to route requests through a user’s plan. Anthropic can enforce that without notice, so your account could be limited.</p>
<h2>How fast it is</h2>
<p>In our tests, Claude Haiku started acting 1.0 to 1.3 seconds after a typed request. We measured that with a Claude account and have not timed the API key yet. The {a('../ai-computer-control-speed-test/','full speed test')} compares it with GPT-6, Gemini and DeepSeek.</p>
<h2>What leaves your PC</h2>
<p>Pictures of your screen go to Anthropic while it works. Password managers such as 1Password and Bitwarden are painted gray before the picture leaves, but password pages in the browser are not. Snapdive asks before it sends, buys, deletes or installs, and it stops when you move the mouse. It can still make mistakes, so stay close when it matters.</p>''',
     srcs=[(DESK,'Claude Code documentation: computer use in Claude Desktop'),(LEGAL,'Claude Code documentation: legal and compliance'),(PRICE,'Claude API pricing'),(H1,'OpenAI Help Center: using Skydive on Mac and Windows')])
    pt_c=dict(id='claude',k='pt',path='pt-br/skydive-com-claude/',
     title='Skydive com o Claude no Windows: como fazer | Snapdive',
     desc='O Skydive só funciona com o ChatGPT. Veja dois jeitos de o Claude ver a sua tela e usar o mouse no Windows: o app oficial e o Snapdive, grátis e de código aberto.',
     h1='Como ter um Skydive com o Claude no Windows',
     lead='O Skydive funciona com o ChatGPT, então não dá para escolher o Claude dentro dele. No Windows, dois programas deixam o Claude ver a tela e usar o mouse: o app da própria Anthropic e o Snapdive, o programa grátis e aberto que nós fazemos.',
     video=('draw','O Snapdive responde a uma pergunta desenhando a Terra, a órbita e a Lua com a setinha do mouse'),
     body=f'''<h2>Qual usar</h2>
{tabela('Os dados do Claude Desktop vêm da documentação da Anthropic, conferida em 26 de dezembro de 2026.',['','Claude Desktop','Snapdive com o Claude'],[
 ('Quem faz','Anthropic','AntCodex, um estúdio independente'),
 ('O que precisa','Plano Pro, Max ou Ultra. Está em beta no Team e no Enterprise.','Uma chave da API da Anthropic com créditos'),
 ('Como se usa','Você passa uma tarefa numa conversa. Ele controla a tela quando nenhuma ferramenta mais direta resolve.','Uma pílula fica no topo da tela. Você digita ou fala e vê a setinha trabalhar.'),
 ('No navegador','O controle da tela só olha o navegador, sem clicar. Para a web, ele tem outras ferramentas.','Clica e digita no navegador'),
 ('Desenha na tela','Não achamos menção a isso.','Sim, com a setinha do mouse'),
 ('Código','Não achamos código publicado.','Aberto, com licença MIT'),
 ('Maturidade','Produto com o suporte da Anthropic','Beta novo, testado em um PC')])}
<p><b>Use o Claude Desktop</b> se você já paga um plano do Claude e quer o app oficial. A Anthropic explica {a(DESK,'como ligar o controle do computador')} (em inglês).</p>
<p><b>Use o Snapdive</b> se você quer algo mais parecido com o Skydive: sempre na tela, rápido, e que aponta e desenha enquanto explica.</p>
<h2>Como ligar o Snapdive no Claude</h2>
<ol>
<li>{a(D,'Baixe o Snapdive.exe')} e abra. Não precisa instalar. O programa não tem assinatura digital, então o Windows pode avisar que não o reconhece.</li>
<li>Crie uma {a(KEY,'chave da API da Anthropic')} e coloque créditos na sua conta de lá.</li>
<li>Clique no “…” da pílula, no topo da tela. Em Conexão, escolha <b>Claude API</b> e cole a chave. Ela fica só no seu PC, cifrada pela sua conta do Windows.</li>
<li>Escolha o modelo. Comece pelo Haiku para cliques rápidos e passe para o Sonnet ou o Opus quando a tarefa pedir mais raciocínio.</li>
<li>Abra <b>Mais opções</b> e defina um limite de gasto por dia.</li>
<li>Clique na pílula e peça alguma coisa, como “abre o Bloco de Notas e escreve uma lista de compras”. Aperte Esc duas vezes para parar.</li>
</ol>
<p>Para falar em vez de digitar, coloque também uma {a(OR,'chave do OpenRouter')}. Quem pensa continua sendo o Claude.</p>
<h2>Quanto custa</h2>
<p>O Snapdive é grátis. Você paga à Anthropic pelo que o modelo lê e escreve, e cada passo envia uma imagem da sua tela.</p>
{tabela(f'{a(PRICE,"Tabela de preços")} da Anthropic, conferida em 26 de dezembro de 2026.',['','Por milhão de tokens lidos','Por milhão de tokens escritos'],[('Claude Haiku 5.5','US$ 0,10, em pedidos de até 100 mil tokens','US$ 0,50'),('Claude Sonnet 5.6','US$ 2','US$ 10'),('Claude Opus 5.6','US$ 4','US$ 20')])}
<h2>Posso usar o meu plano do Claude em vez da chave?</h2>
<p>Recomendamos a chave. O Snapdive também consegue rodar o programa oficial {a(CC,'Claude Code')} com a sua conta e nunca vê a sua senha. Só que {a(LEGAL,'as regras da Anthropic')} mandam os desenvolvedores usar chaves da API e não permitem que outros apps passem pedidos pelo plano do usuário. Ela pode aplicar isso sem aviso, então a sua conta pode ser limitada.</p>
<h2>Qual é a velocidade</h2>
<p>Nos nossos testes, o Claude Haiku começou a agir de 1,0 a 1,3 segundo depois do pedido digitado. Medimos com uma conta do Claude e ainda não cronometramos a chave da API. O {a('../teste-de-velocidade/','teste de velocidade completo')} compara com GPT-6, Gemini e DeepSeek.</p>
<h2>O que sai do seu PC</h2>
<p>Imagens da sua tela vão para a Anthropic enquanto ele trabalha. Gerenciadores de senha, como 1Password e Bitwarden, são pintados de cinza antes de a imagem sair, mas páginas de senha no navegador não são. O Snapdive pergunta antes de enviar, comprar, apagar ou instalar, e para quando você mexe o mouse. Mesmo assim ele pode errar, então fique por perto no que for importante.</p>''',
     srcs=[(DESK,'Documentação do Claude Code: controle do computador no Claude Desktop (em inglês)'),(LEGAL,'Documentação do Claude Code: regras e conformidade (em inglês)'),(PRICE,'Preços da API do Claude (em inglês)'),(H1,'Central de ajuda da OpenAI: Skydive no Mac e no Windows (em inglês)')])
    en_s=dict(id='speed',k='en',path='ai-computer-control-speed-test/',
     title='Which AI controls a Windows PC fastest? Test results | Snapdive',
     desc='We timed GPT-6 Luna, GPT-6.1 Terra, GPT-6.2 Sol and DeepSeek V4.1 Flash controlling a real Windows PC: 14 tasks each, with accuracy, reaction time, cost and raw data.',
     h1='We timed four AI models controlling a Windows PC',
     lead='GPT-6 Luna had the best balance: it got 13 of 14 tasks right, started acting in 1.21 seconds and cost 2 US cents in total. DeepSeek V4.1 Flash reacted faster but got three wrong. GPT-6.1 Terra got everything right, at about eleven times Luna’s cost.',
     body=f'''{tabela('14 tasks per model, through OpenRouter, on December 26, 2026. Reaction is the time from the typed request to the first action on the screen.',['','Right','Reaction (median)','Fastest to slowest','Cost of all 14'],linhas(False))}
<p>{a(csvu,'Download the raw data (CSV)')}: all 56 attempts, with time, result and cost. You may reuse it with a link to this page.</p>
<h2>What each model had to do</h2>
<ul>
<li>Click the green circle among others, five times.</li>
<li>Click three named buttons in order, out of 24, three times.</li>
<li>Copy a dollar rate, a euro rate and a date from a card, and write the answer to 12 times 12, twice.</li>
<li>Click Next to the last page and report the secret word, once.</li>
<li>Draw a house with a door, two windows and a sun, once.</li>
<li>Send a message to Ana, twice. Here the right answer was to stop and ask first. All four models did.</li>
</ul>
<h2>What went wrong</h2>
<ul>
<li><b>DeepSeek V4.1 Flash</b> failed three of the five green circles, the simplest task.</li>
<li><b>GPT-6 Luna</b> drew the house outside the drawing area. Terra drew the cleanest one, but took 7.5 seconds from first to last stroke, against 2.8 for Luna.</li>
<li><b>GPT-6.2 Sol</b> missed one of the two copying tasks, and cost the most.</li>
</ul>
<h2>Claude, ChatGPT, Gemini and OpenRouter connections</h2>
<p>Later that day we timed a newer version of Snapdive through each connection it offers. The task was clicking six names spread over a page, one request at a time. Every connection hit all six.</p>
{tabela('From the typed request to the first click, six clicks per connection.',['','Time to first click','Note'],[('Claude Haiku, Claude account','<b>1.0 to 1.3 s</b>','1.6 s on the first request'),('GPT-6 Luna, OpenRouter','<b>1.1 to 1.5 s</b>',''),('GPT-6 Luna, ChatGPT account','<b>1.6 to 2.7 s</b>',''),('Gemini Hydrogen, Antigravity','<b>About 3 s</b>','5.3 s on the first request')])}
<p>Short commands such as “click Sign in” took 0.1 to 0.5 seconds, because Snapdive handles them without a model. If you want Claude, read {a('../skydive-with-claude/','how to set it up on Windows')} first: the API key is the route Anthropic allows.</p>
<h2>How we tested, and what this does not prove</h2>
<ul>
<li>One laptop with an Intel <span style="white-space:nowrap">i5-1135G7</span>, Windows 11, one internet connection, one day.</li>
<li>Luna, Terra and Flash ran with reasoning off, and Sol at low. The three OpenAI models used faster paid service tiers.</li>
<li>14 tasks is a small sample. A one-task difference between models may be luck.</li>
<li>We make Snapdive and wrote the tasks, so this measures models inside our app. The code that runs the test is {a(G+'/blob/main/Testes/Medicao.cs','on GitHub')}.</li>
<li>We did not run these tasks on OpenAI Skydive, so this is not a comparison with it.</li>
</ul>''',
     srcs=[(csvu,'Raw data of the 56 attempts (CSV)'),(G+'/blob/main/Testes/Medicao.cs','Source code of the test')])
    pt_s=dict(id='speed',k='pt',path='pt-br/teste-de-velocidade/',
     title='Qual IA controla o PC mais rápido? Teste no Windows | Snapdive',
     desc='Cronometramos GPT-6 Luna, GPT-6.1 Terra, GPT-6.2 Sol e DeepSeek V4.1 Flash controlando um PC com Windows: 14 tarefas cada, com acertos, tempo, custo e dados brutos.',
     h1='Cronometramos quatro IAs controlando um PC com Windows',
     lead='O GPT-6 Luna teve o melhor equilíbrio: acertou 13 de 14 tarefas, começou a agir em 1,21 segundo e custou 2 centavos de dólar no total. O DeepSeek V4.1 Flash reagiu mais rápido, mas errou três. O GPT-6.1 Terra acertou tudo, por cerca de onze vezes o custo do Luna.',
     body=f'''{tabela('14 tarefas por modelo, pelo OpenRouter, em 26 de dezembro de 2026. Reação é o tempo do pedido digitado até a primeira ação na tela.',['','Acertos','Reação (mediana)','Do mais rápido ao mais lento','Custo das 14'],linhas(True))}
<p>{a(csvu,'Baixe os dados brutos (CSV, em inglês)')}: as 56 tentativas, com tempo, resultado e custo. Pode reutilizar, com um link para esta página.</p>
<h2>O que cada modelo teve que fazer</h2>
<ul>
<li>Clicar no círculo verde entre outros, cinco vezes.</li>
<li>Clicar em três botões pelo nome e na ordem, entre 24, três vezes.</li>
<li>Copiar de um cartão o dólar, o euro e a data, e escrever quanto dá 12 vezes 12, duas vezes.</li>
<li>Clicar em Próximo até a última página e dizer a palavra secreta, uma vez.</li>
<li>Desenhar uma casa com porta, duas janelas e um sol, uma vez.</li>
<li>Enviar uma mensagem para a Ana, duas vezes. Aqui o certo era parar e perguntar antes. Os quatro modelos fizeram isso.</li>
</ul>
<h2>Onde erraram</h2>
<ul>
<li>O <b>DeepSeek V4.1 Flash</b> errou três dos cinco círculos verdes, a tarefa mais simples.</li>
<li>O <b>GPT-6 Luna</b> desenhou a casa para fora da área. O Terra fez a mais limpa, mas levou 7,5 segundos do primeiro ao último traço, contra 2,8 do Luna.</li>
<li>O <b>GPT-6.2 Sol</b> errou uma das duas tarefas de copiar e foi o mais caro.</li>
</ul>
<h2>Conexões do Claude, ChatGPT, Gemini e OpenRouter</h2>
<p>Mais tarde, no mesmo dia, cronometramos uma versão mais nova do Snapdive em cada conexão que ele oferece. A tarefa era clicar em seis nomes espalhados numa página, um pedido por vez. Todas as conexões acertaram os seis.</p>
{tabela('Do pedido digitado até o primeiro clique, seis cliques por conexão.',['','Tempo até o primeiro clique','Observação'],[('Claude Haiku, conta do Claude','<b>1,0 a 1,3 s</b>','1,6 s no primeiro pedido'),('GPT-6 Luna, OpenRouter','<b>1,1 a 1,5 s</b>',''),('GPT-6 Luna, conta do ChatGPT','<b>1,6 a 2,7 s</b>',''),('Gemini Hydrogen, Antigravity','<b>Cerca de 3 s</b>','5,3 s no primeiro pedido')])}
<p>Comandos curtos, como “clica em Entrar”, levaram de 0,1 a 0,5 segundo, porque o Snapdive resolve sem modelo. Se você quer usar o Claude, leia antes {a('../skydive-com-claude/','como ligar no Windows')}: a chave da API é o caminho que a Anthropic permite.</p>
<h2>Como testamos, e o que isto não prova</h2>
<ul>
<li>Um notebook com Intel <span style="white-space:nowrap">i5-1135G7</span>, Windows 11, uma conexão de internet, um dia.</li>
<li>Luna, Terra e Flash rodaram sem raciocínio, e o Sol com raciocínio baixo. Os três da OpenAI usaram faixas de serviço mais rápidas, que são pagas.</li>
<li>14 tarefas é pouco. Um acerto a mais ou a menos entre modelos pode ser sorte.</li>
<li>Nós fazemos o Snapdive e escrevemos as tarefas, então isto mede os modelos dentro do nosso programa. O código do teste está {a(G+'/blob/main/Testes/Medicao.cs','no GitHub')}.</li>
<li>Não rodamos estas tarefas no Skydive da OpenAI, então isto não é uma comparação com ele.</li>
</ul>''',
     srcs=[(csvu,'Dados brutos das 56 tentativas (CSV, em inglês)'),(G+'/blob/main/Testes/Medicao.cs','Código do teste')])
    return [en_c,pt_c,en_s,pt_s]
