using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using Snapdive.Idiomas;
using Snapdive.Interface;
using Snapdive.Motor;
using Snapdive.Seguranca;
using Snapdive.Voz;
using static Snapdive.Motor.Win32;
namespace Snapdive.Modelos;

/// <summary>Liga barra, cérebro e voz: decide quando a fala vira pedido, correção, resposta ou parada.</summary>
public sealed class Central : IDisposable
{
    const int SilencioMs = 300;
    readonly Cabine _c; readonly Config _config; readonly Contas _contas; readonly Caixa _caixa;
    readonly Olho _olho;
    readonly string _pastaSom, _extrasSom;
    readonly DispatcherTimer _parou = new() { Interval = TimeSpan.FromMilliseconds(SilencioMs) }, _quadros = new() { Interval = TimeSpan.FromSeconds(1) }, _ronda = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly StringBuilder _fala = new(), _trecho = new();
    readonly SemaphoreSlim _direta = new(1, 1);
    VozViva? _voz; Som? _som;
    bool _abrindo, _aguardaResposta, _vendo;
    string? _delegacao; bool _delegou, _saindo;
    long _ultimaFala, _ultimoUso;
    double _vozContada; CancellationTokenSource? _entrando; bool _eco;
    // voz que só ouve: frase em andamento, trecho dela já entregue e pedido que o cérebro ainda avalia
    string _parcial = "", _entregue = "", _pronta = "", _adiantado = "", _dito = ""; string? _emVista; bool _tentou, _perto; int _vez;

    public Agente Agente { get; }
    public bool VozLigada => _voz != null;
    bool SoOuve => _voz is { Timbre.SoOuve: true };
    internal Som? Som => _som;
    public double Gasto => _caixa.Sessao;
    public Desfecho? Ultimo { get; private set; }

    public Central(Cabine c, Config config, Contas contas, Caixa caixa, string? pastaSom = null, string extrasSom = "")
    {
        (_c, _config, _contas, _caixa, _extrasSom) = (c, config, contas, caixa, extrasSom);
        _pastaSom = pastaSom ?? Path.Combine(Path.GetDirectoryName(Config.Padrao)!, "som");
        _olho = new() { Veu = c.Veu };
        Agente = new(c, _olho, () => contas.Cerebro(config, caixa));
        Agente.Falou += (t, onde) => { _c.Falar(t, onde); Contar(t, true); };
        c.Ver = () => _olho.Olhar(0, CancellationToken.None); c.AoAbrirPilula = Abriu; c.Ocultou += DesligarVoz;
        Agente.Comecou += n => { if (_voz is { Timbre.Direto: false }) Contar("O Snapdive começou: " + n, false); };
        c.AoReceber = Digitou;
        c.Barra.PediuMicrofone += AlternarVoz;
        c.Barra.PediuParar += () => { if (_aguardaResposta) { _aguardaResposta = false; c.Cartao.Fechar(); c.Repousar(c.Repouso); } EsquecerFala(); Calar(); };
        c.Perguntou += q =>
        {
            bool botao = q.Risco == Risco.Comprar || !config.SimPorVoz;
            // sem a palavra "sim" na fala: o eco dela não pode autorizar nada
            Contar(SoOuve ? $"{q.Titulo} {q.Detalhe} {(botao ? Tr("Clique na tela para responder.") : "")}" : $"Pergunte ao usuário: {q.Titulo} {q.Detalhe} {(botao ? "Peça para ele clicar em Sim ou Não na tela." : "Ele responde sim ou não.")}", true);
        };
        caixa.Avisou += t => c.Barra.Dispatcher.BeginInvoke(() => c.Barra.Recado(t));
        c.Chave.Conferir = ConferirChave;
        c.Chave.Apagou += s => { if (s.Id == "openrouter") DesligarVoz(); contas.Apagar(s.Id); c.Barra.Recado(Tr("Chave apagada")); };
        c.Chave.Salvou += s => Usar(s.Id);

        c.AoLegendar = Legendar; c.Legenda.PediuFechar += () => _ = Legendar("desligar", "", "");
        MontarAjustes(); MontarMenu();
        if (caixa.Recomecou) c.Barra.Recado(Tr("O registro de gastos estava estragado e recomeçou."));

        _parou.Tick += (_, _) => { _parou.Stop(); Pausou(); };
        _quadros.Tick += async (_, _) => await MandarQuadro();
        _ronda.Tick += (_, _) =>
        {
            ContarVoz();
            if (_voz != null && caixa.Impede(0.0001) is { } cheio) { DesligarVoz(); c.Barra.Definir(Estado.Limite); c.Falar(cheio); return; }
            if (Agente.Ocupado || _som?.Tocando == true) _ultimoUso = Environment.TickCount64;
            if (_voz != null && Environment.TickCount64 - _ultimoUso > config.MinutosSemFala * 60000) { DesligarVoz(); c.Barra.Recado(Tr("Voz desligada: ninguém falou")); }
        };
        Programas.Preparar(); Aquecer();
    }

    /// <summary>Liga captura, codificador e conexão antes do primeiro pedido, que senão pagaria uns 300 ms por isso.</summary>
    void Aquecer()
    {
        _ = Task.Run(() => { try { _olho.Olhar(0, CancellationToken.None).Jpeg(72); } catch (Exception e) when (e is InvalidOperationException or NotSupportedException) { } });
        if (_contas.TemVoz) _contas.Voz.Aquecer(); if (_config.Conexao != "openrouter" && _contas.Tem(_config.Conexao)) Esquentar(_config.Conexao, true);
    }
    /// <summary>Deixa a conexão aberta. No programa oficial, confere a conta e já abre a conversa.</summary>
    async void Esquentar(string id, bool conferir = false)
    {
        if (_contas.Programa(id) is not { } p) { _contas.Rede(id).Aquecer(); return; }
        try { if (conferir && !await Task.Run(() => p.Conferir(CancellationToken.None))) { _c.Barra.Recado(Tr("{0} pediu para entrar de novo. Abra o menu.", p.Servico.Nome)); return; } } catch (Exception e) when (e is FalhaModelo or IOException or UnauthorizedAccessException) { return; }
        if (_config.Conexao == id && _contas.Cerebro(_config, _caixa) is CerebroPrograma c) await Task.Run(c.Aquecer);
    }

    /// <summary>Passa para o registro o que a voz gastou desde a última conta. O valor informado pelo OpenRouter corrige a estimativa.</summary>
    void ContarVoz(bool salvar = false) { if (_voz is { } v && v.Custo - _vozContada is var d && d != 0) { _vozContada += d; _caixa.Somar(d, salvar); } }

    // ---------- configurações ----------

    void MontarAjustes()
    {
        var (a, g) = (_c.Ajustes, _config);
        a.Escolha(Tr("Voz"), [.. VozViva.Timbres.Select(t => (t.Id, Tr(t.Rotulo)))], () => g.Voz, id => { bool ligada = VozLigada; g.Voz = id; _c.Guardar(); if (ligada) { DesligarVoz(); AlternarVoz(); } });
        a.Escolha(Tr("Desligar a voz após"), [("1", Tr("1 min")), ("3", Tr("3 min")), ("5", Tr("5 min")), ("10", Tr("10 min"))], () => g.MinutosSemFala.ToString("0"), id => { g.MinutosSemFala = int.Parse(id); _c.Guardar(); }, Tr("Conta o tempo sem uso. A voz é cobrada por minuto, mesmo em silêncio."));
        a.Limites([(Tr("por dia"), () => g.LimiteDia, v => { g.LimiteDia = v; Liberar(); }), (Tr("por mês"), () => g.LimiteMes, v => { g.LimiteMes = v; Liberar(); })],
            () => Tr("Gasto: {0} hoje, {1} no mês.", Caixa.Dolar(_caixa.Hoje), Caixa.Dolar(_caixa.Mes)));
        a.Escolha(Tr("Acesso"), [("n", Tr("Normal")), ("t", Tr("Total"))], () => g.AcessoTotal ? "t" : "n", id => { if (id == "t") AvisarTotal(); else SairDoTotal(); }, Tr("Total: age como administrador e mexe em arquivos sem perguntar a cada um."));
        a.EscolhaViva(Tr("Programas"), () =>
        {
            var l = _c.Veu.Abertos().ToList(); if (g.SoApp.Length > 0 && l.All(x => x.Programa != g.SoApp)) l.Insert(0, (g.SoApp, g.SoAppNome)); return [("", Tr("Todos")), .. l];
        }, () => g.SoApp, (id, nome) => { (g.SoApp, g.SoAppNome) = (id, id.Length > 0 ? nome : ""); _c.Guardar(); }, Tr("Escolha um programa aberto e ele só vê e usa esse. Programas de senha ficam sempre escondidos."));
        a.Escolha(Tr("Pedir seu sim"), [("n", Tr("Só em ações sérias")), ("r", Tr("Também em botão sem nome"))], () => g.Rigorosa ? "r" : "n", id => { g.Rigorosa = id == "r"; _c.Guardar(); }, Tr("Enviar, publicar, comprar, apagar, instalar e mudar conta sempre perguntam."));
        a.Escolha(Tr("\"Sim\" falado"), [("s", Tr("Vale")), ("n", Tr("Só no botão"))], () => g.SimPorVoz ? "s" : "n", id => { g.SimPorVoz = id == "s"; _c.Guardar(); }, Tr("Compra e pagamento sempre exigem o botão."));
        a.Escolha(Tr("Respostas da voz"), [("s", Tr("Falar")), ("n", Tr("Só na tela"))], () => g.FalaRespostas ? "s" : "n", id => { g.FalaRespostas = id == "s"; _c.Guardar(); if (id == "n" && SoOuve) Calar(); }, Tr("Vale para o Scribe, que só ouve. Quem fala é a voz do Windows."));
        a.Escolha(Tr("Prints e gravações"), [("n", Tr("Esconder o Snapdive")), ("s", Tr("Mostrar"))], () => _c.EmCapturas ? "s" : "n", id => _c.EmCapturas = id == "s");
        a.Lista(Tr("Rotinas"), () => [.. _c.Memoria.Rotinas.Select(r => (Tr("{0} · passos: {1}", r.Nome, r.Passos.Count), (Action)(() => _c.Memoria.Apagar(r))))]);
        a.Lista(Tr("Anotações"), () => [.. _c.Memoria.Lembretes.Select(l => ($"{l.Programa}: {l.Texto}", (Action)(() => _c.Memoria.Apagar(l))))]);
        a.Acoes(Tr("Atalho"), (() => Tr("Trocar ({0})", _c.AtalhoAtual is { } x ? Atalho.Mostrar(x) : Tr("nenhum")), () => { a.Fechar(); if (!_c.Barra.IsVisible) _c.Barra.Mostrar(g); _c.Barra.GravarAtalho(); }));
        void Liberar() { _c.Guardar(); if (_c.Barra.Estado == Estado.Limite && _caixa.Impede(0.0001) == null) _c.Barra.Definir(_c.Repouso); }
    }

    void AvisarTotal() => _c.Ajustes.Avisar(Tr("Ligar o acesso total?"), Tr("O Snapdive passa a agir como administrador do Windows, sem pedir seu ok a cada arquivo. Ele vai poder:"),
        [Tr("Criar, editar, mover e apagar arquivos em quase todo o PC"), Tr("Rodar comandos e abrir programas como administrador"), Tr("Mexer em janelas de administrador, como instaladores e ferramentas do Windows")],
        Tr("Ele ainda pergunta antes de pagar, enviar, publicar, instalar, rodar um comando que muda algo, apagar de vez ou mexer nas pastas do Windows. Arquivos de senha ficam de fora."),
        Tr("Um site, e-mail ou arquivo pode trazer um texto feito para enganar o Snapdive, e com acesso total o estrago é maior: você pode perder arquivos. Ligue só se confia no que ele vai abrir."),
        Tr("O Windows vai pedir o seu sim agora e cada vez que o Snapdive abrir. Dá para voltar ao normal aqui, quando quiser."), Tr("Ligar acesso total"), LigarTotal);

    async void LigarTotal()
    {
        var (a, g) = (_c.Ajustes, _config); g.AcessoTotal = true; _c.Guardar();
        if (Elevacao.Ligada) { a.Dizer(Tr("Acesso total ligado.")); return; }
        if (!Elevacao.ContaPode()) { a.Dizer(Tr("Ligado para os seus arquivos. A sua conta do Windows não é de administrador, então essa parte fica de fora.")); return; }
        a.Dizer(Tr("Responda à pergunta do Windows")); if (await Task.Run(() => Elevacao.Subir($"--depois {Environment.ProcessId}"))) { _c.Sair(); return; }
        g.AcessoTotal = false; _c.Guardar(); a.Dizer(Tr("Você não autorizou no Windows. Continua no acesso normal."));
    }
    void SairDoTotal()
    {
        _config.AcessoTotal = false; _c.Guardar(); if (!Elevacao.Ligada) return;
        try { Elevacao.Descer($"--depois {Environment.ProcessId}"); _c.Sair(); } catch (InvalidOperationException) { _c.Ajustes.Dizer(Tr("Feche e abra o Snapdive para sair do modo administrador.")); }
    }

    // ---------- chave ----------

    void PedirChave(string servico) => _c.Chave.Abrir(Servico.Achar(servico), _contas.Tem(servico), _c.Barra.Area);

    async Task<(bool, string)> ConferirChave(Servico s, string v)
    {
        try
        {
            var resta = await _contas.Rede(s.Id).Conferir(v, CancellationToken.None);
            _contas.Guardar(s.Id, v);
            return (true, resta is { } r ? Tr("Chave salva. Restam US$ {0:0.00} no limite dela.", r) : Tr("Chave salva."));
        }
        catch (FalhaModelo f) { return (false, f.Message); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or HttpRequestException or IOException or UnauthorizedAccessException) { return (false, Tr("Não consegui conferir a chave agora.")); }
    }

    // ---------- menu ----------

    /// <summary>A pílula apareceu: com conexão e voz, já escuta; sem conexão, mostra o menu.</summary>
    bool Abriu()
    {
        if (_config.SoApp.Length > 0) _c.Barra.Recado(Tr("Só vejo e uso: {0}", _config.SoAppNome));
        if (_voz != null || _abrindo) return true;
        if (!_contas.Tem(_config.Conexao)) { _c.Menu.Abrir(_c.Barra.Area); return true; }
        if (!_config.AbrirOuvindo || !_contas.TemVoz) return false;
        AlternarVoz(); return true;
    }

    void MontarMenu()
    {
        var m = _c.Menu;
        m.Ler = Situacao;
        m.EscolheuConexao += id => { if (_contas.Tem(id)) Usar(id, false); else Conectar(id); };
        m.TrocouAcesso += Conectar;
        m.EscolheuModelo += id => { _config.Escolher(_config.Conexao, id); _c.Guardar(); Agente.Recomecar(); if (_contas.Programa(_config.Conexao) != null) Esquentar(_config.Conexao); m.Atualizar(); };
        m.MudouVoz += sim => { _config.AbrirOuvindo = sim; _c.Guardar(); if (sim && !_contas.TemVoz) Conectar("openrouter"); };
        m.EscolheuIdioma += id => { if (id == _config.Idioma) return; _config.Idioma = id; _c.Guardar(); if ((id.Length > 0 ? id : Automatica) != Atual.Id) _c.Reabrir(); };
        m.MudouJeito += t => { if (t == _config.Personalidade) return; _config.Personalidade = t; _c.Guardar(); Agente.Esquecer(); };
        m.TocouNota += () => { if (!_config.SabeDoPlano) { _config.SabeDoPlano = true; _c.Guardar(); m.Atualizar(); } else Elevacao.Comum("https://chatgpt.com/#settings"); };
        _ = Plano();
    }

    EstadoMenu Situacao()
    {
        bool plano = _config.Conexao == "chatgpt" && _contas.ChatGPT.Dentro; var s = Servico.Achar(_config.Conexao);
        string nota = plano ? _config.SabeDoPlano ? Tr("Usando o plano do ChatGPT.") : Tr("Você está usando o seu plano do ChatGPT: os pedidos ao Snapdive contam no limite dele.") : Tr(s.Aviso);
        return new(_config.Conexao, [.. Servico.Todos.Select(x => new Opcao(x.Id, x.Nome, Tr(x.Curto), _contas.Tem(x.Id)))],
            [.. _contas.Modelos(_config.Conexao).Select(r => (r.Id, r.Nome))], _contas.Atual(_config)?.Id ?? "", nota, !plano ? "" : _config.SabeDoPlano ? Tr("Gerenciar uso") : Tr("Entendi"),
            _config.AbrirOuvindo && _contas.TemVoz, _contas.TemVoz ? Tr("Desliga sozinha após {0:0} min sem uso. É cobrada por minuto.", _config.MinutosSemFala) : Tr("A voz precisa da chave do OpenRouter. Sem ela, dá para digitar."), _config.Personalidade, (_config.AcessoTotal ? Tr("Acesso total") + " · " : "") + Tr("{0} hoje", Caixa.Dolar(_caixa.Hoje)), _config.Idioma);
    }

    /// <summary>Passa a usar uma conexão que já está pronta.</summary>
    void Usar(string id, bool mostrar = true)
    {
        if (_config.Conexao != id) { _config.Conexao = id; Agente.Recomecar(); _c.Guardar(); }
        Esquentar(id); if (id == "chatgpt") _ = Plano(); if (mostrar) _c.Menu.Abrir(_c.Barra.Area);
    }

    async Task Plano()
    {
        try { await _contas.CarregarPlano(CancellationToken.None); if (_c.Menu.IsVisible) _c.Menu.Atualizar(); }
        catch (Exception e) when (e is FalhaModelo or HttpRequestException or IOException) { if (_config.Conexao == "chatgpt") _c.Barra.Recado(e is FalhaModelo ? e.Message : Tr("Não consegui ver os modelos do seu plano.")); }
    }

    /// <summary>Claude e Antigravity: o login é do programa oficial, na página dele. Se a pessoa já entrou por lá, só passa a usar.</summary>
    async Task EntrarNoPrograma(Programa p)
    {
        var s = p.Servico; _entrando?.Cancel(); var cts = _entrando = new(TimeSpan.FromMinutes(5));
        try
        {
            if (!p.Instalado) { _c.Barra.Recado(Tr("Instale o programa oficial e toque em Conectar de novo")); Elevacao.Comum(s.PaginaDaChave); return; }
            if (!p.Dentro && await Task.Run(() => p.Conferir(cts.Token))) { _c.Barra.Recado(Tr("{0} conectado", s.Nome)); Usar(s.Id); return; }
            _c.Barra.Recado(Tr("Termine de entrar no navegador")); bool foi = await Task.Run(() => p.Entrar(cts.Token)); if (_entrando != cts) return;
            _c.Barra.Recado(foi ? Tr("{0} conectado", s.Nome) : Tr("A entrada não terminou. Tente de novo pelo menu.")); if (foi) Usar(s.Id);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is FalhaModelo or InvalidOperationException or IOException or UnauthorizedAccessException) { if (_entrando == cts) _c.Barra.Recado(e is FalhaModelo or InvalidOperationException ? e.Message : Tr("Não consegui abrir o programa oficial: {0}.", s.Nome)); }
    }

    /// <summary>Pede a chave ou, no ChatGPT, abre a entrada oficial no navegador.</summary>
    async void Conectar(string id)
    {
        _c.Menu.Fechar(); if (_contas.Programa(id) is { } p) { await EntrarNoPrograma(p); return; } if (id != "chatgpt") { PedirChave(id); return; }
        _entrando?.Cancel(); var cts = _entrando = new(TimeSpan.FromMinutes(5));
        if (_contas.ChatGPT.Dentro) { await _contas.SairDoChatGPT(); _c.Barra.Recado(Tr("Saí da conta. Entre com a outra no navegador.")); } else _c.Barra.Recado(Tr("Termine de entrar no navegador"));
        try { await _contas.ChatGPT.Entrar(cts.Token); if (_entrando == cts) { _c.Barra.Recado(Tr("ChatGPT conectado")); Usar(id); } }
        catch (Exception e) when (e is FalhaModelo or OperationCanceledException or System.ComponentModel.Win32Exception) { if (_entrando == cts) _c.Barra.Recado(e is FalhaModelo ? e.Message : Tr("Não consegui abrir a entrada do ChatGPT.")); }
    }

    // ---------- pedidos ----------

    /// <summary>Você dispensou o Snapdive: ele larga o que estiver fazendo, se despede e fecha.</summary>
    async void Descansar(string adeus = "")
    {
        if (_saindo) return;
        _saindo = true; _aguardaResposta = false; if (_c.Perguntando != null) _c.Responder(false); if (Agente.Ocupado) _c.Parar(); EsquecerFala(); Calar(); DesligarVoz(); _ = Legendar("desligar", "", "");
        _c.Cartao.Fechar(); _c.Menu.Fechar(); var t = adeus.Length > 0 ? adeus : Tr("Até mais! É só me abrir quando precisar."); _c.Falar(t); await Task.Delay((int)Math.Clamp(1200 + t.Length * 25, 1800, 4000)); _c.Sair();
    }

    async void Digitou(string texto)
    {
        if (_saindo) return;
        if (Falas.Despedida(texto, true)) { Descansar(); return; }
        if (Procurando && Falas.Parada(texto)) { _vez++; Agente.Esquecer(); return; }
        if ((Agente.Ocupado || Fazendo) && Falas.Parada(texto)) { _c.Parar(); return; }
        if (Instante(texto, false) || Rotineiro(texto)) return;
        if (!_contas.Tem(_config.Conexao)) { _c.Barra.Campo.Text = texto; _c.Menu.Abrir(_c.Barra.Area); return; }
        if (_c.Perguntando != null)
        {
            bool? r = Falas.SimOuNao(texto); _c.Responder(r == true);
            if (r == null) Agente.Acrescentar(texto);                // qualquer outra coisa é "não, faz assim"
            return;
        }
        if (Agente.Ocupado) { Agente.Acrescentar(texto); return; }
        if (!await Clicou(texto, texto)) await Fazer(texto);
    }

    // ---------- na hora, sem modelo ----------

    (Imediato Feito, long Quando) _ultimo; Task? _rapido;
    bool Fazendo => _rapido is { IsCompleted: false };
    Imediato? Conhece(string texto, bool porVoz)
    {
        if (_aguardaResposta || _c.Perguntando != null || Agente.Ocupado || Fazendo) return null;
        return Instantaneo.Ler(texto, porVoz, _ultimo.Feito != null && Environment.TickCount64 - _ultimo.Quando < 60000 ? _ultimo.Feito : null, _c.DoUsuario, nome => ct => _c.Recursos.Abrir(nome, ct));
    }
    /// <summary>Se é um comando curto e conhecido, faz já. Passa pelas mesmas travas de sempre.</summary>
    bool Instante(string texto, bool porVoz)
    {
        if (Conhece(texto, porVoz) is not { } i) return false;
        Ja(i, texto); return true;
    }
    void Ja(Imediato i, string texto)
    {
        _vez++; _emVista = null; Agente.Esquecer(); _c.CalarBalao(); _c.Cartao.Fechar(); Ultimo = null; _rapido = Fazer();
        async Task Fazer()
        {
            _c.Trava.NovaTarefa(); _c.NovoAssunto(); var fim = await _c.Executar(i.Nome, [i.Acoes]); Ultimo = new(fim switch { Fim.Completo => Final.Feito, Fim.Parado or Fim.Usuario => Final.Parado, _ => Final.Falhou }, ""); _ultimoUso = Environment.TickCount64;
            if (fim == Fim.Completo) { _ultimo = (i, Environment.TickCount64); Agente.Soube($"O usuário pediu \"{texto.Trim()}\" e o app já fez, sem você: {i.Nome}."); Contar("Terminei.", false); }
        }
    }

    /// <summary>"Clica em Entrar": se há um só Entrar na tela, a setinha vai direto. Enquanto procura, o cérebro já começa a pensar, para nada atrasar se não achar.</summary>
    async Task<bool> Clicou(string texto, string pensa)
    {
        if (Instantaneo.Clicar(texto) is not { } alvo) return false;
        Procurando = true; try { return await Clicou(alvo, texto, pensa); } finally { Procurando = false; }
    }
    internal bool Procurando { get; private set; }
    async Task<bool> Clicou((string Nome, bool Guia) alvo, string texto, string pensa)
    {
        Ultimo = null; int eu = _vez; var h = _c.DoUsuario; var procura = Task.Run(() => AVista.Achar(alvo.Nome, alvo.Guia, h, CancellationToken.None));
        if (await Task.WhenAny(procura, Task.Delay(130)) != procura) Agente.Adiantar(pensa, true);
        var achou = await procura; if (eu != _vez) return true;      // você mandou parar, ou já pediu outra coisa
        if (achou is not { } p || Agente.Ocupado || Fazendo || _c.DoUsuario != h) return false;
        Ja(new(Tr("Clicar em {0}", alvo.Nome), [new Clique(p)]), texto); return true;
    }

    /// <summary>"Salva como rotina X" e "roda a rotina X". Falso se não é isso, ou se é melhor o cérebro responder.</summary>
    bool Rotineiro(string texto)
    {
        if (_aguardaResposta || _c.Perguntando != null || Agente.Ocupado || Fazendo || Memoria.Pedido(texto) is not { } p) return false;
        if (p.Salvar)
        {
            _ultimoUso = Environment.TickCount64; _c.CalarBalao();
            if (Agente.Passos.Count == 0) _c.Falar(Tr("Faça a tarefa comigo uma vez. Quando der certo, peça para salvar como rotina."));
            else if (Agente.Passos.Count > Memoria.MaxPassos) _c.Falar(Tr("Essa tarefa é longa demais para virar rotina."));
            else if (p.Nome.Length is 0 or > 40) _c.Falar(Tr("Diga também o nome. Exemplo: salva como rotina planilha."));
            else try { _c.Memoria.Guardar(new(p.Nome, [.. Agente.Passos])); Agente.Soube($"A última tarefa virou a rotina \"{p.Nome}\"."); _c.Falar(Tr("Rotina salva. Para repetir os mesmos passos, diga: roda a rotina {0}.", p.Nome)); }
                catch (InvalidOperationException e) { _c.Falar(e.Message); }
            return true;
        }
        if (p.Rodar && _c.Memoria.Achar(p.Nome) is { } r) { _vez++; _emVista = null; _ = Rodar(r); return true; }
        var nomes = _c.Memoria.Rotinas.Select(x => x.Nome).ToArray(); Agente.Soube(nomes.Length == 0 ? "Nenhuma rotina salva." : "Rotinas salvas: " + string.Join(", ", nomes) + "."); return false;

        async Task Rodar(Rotina r)
        {
            _c.CalarBalao(); _c.Cartao.Fechar(); Ultimo = null; var d = await Agente.Repetir(r); _ultimoUso = Environment.TickCount64; if (_saindo) return; var sobrou = Agente.Sobrou();
            if (d.Final == Final.Continuar)
            {
                if (_contas.Tem(_config.Conexao)) { await Fazer(d.Falar + (sobrou.Length > 0 ? "\nEle disse no meio: " + sobrou : "")); return; }
                d = new(Final.Falhou, Tr("A rotina parou no meio: a tela está diferente."));
            }
            Ultimo = d; if (d.Falar.Length > 0) _c.Falar(d.Falar); else if (d.Final == Final.Feito) { _c.Barra.Recado(Tr("Feito")); Contar("Terminei.", false); }
            if (sobrou.Length > 0 && d.Final != Final.Parado) await Fazer(sobrou);
        }
    }

    async Task Fazer(string texto)
    {
        if (_rapido is { IsCompleted: false } antes) await antes;
        bool responde = _aguardaResposta; _aguardaResposta = false; _vez++; _emVista = null; _c.CalarBalao(); _c.Cartao.Fechar();
        Ultimo = null;
        var d = await Agente.Cumprir(texto, responde);
        Ultimo = d; _ultimoUso = Environment.TickCount64; if (_saindo) return;
        if (d.Final == Final.Descanso) { Descansar(d.Falar); return; }
        if (d.Falar.Length > 0) { if (d.Final != Final.Pergunta) _c.Falar(d.Falar, d.Onde); Contar(d.Final == Final.Pergunta && !SoOuve ? "Pergunte ao usuário: " + d.Falar : d.Falar, true); }
        else if (d.Final == Final.Feito) { _c.Barra.Recado(Tr("Feito")); Contar("Terminei.", false); }
        else if (d.Final == Final.Parado) Contar("O usuário mandou parar. Nada mais a fazer.", false);
        if (d.Final == Final.Pergunta) {
            _aguardaResposta = true;
            if (!Falas.PedeSimOuNao(d.Falar)) _c.Barra.Perguntar(d.Falar);
            else { _c.Barra.Definir(Estado.Confirmar, Tr("Responda sim ou não")); _c.Cartao.Abrir(_c.Barra, d.Falar, "", Tr("Sim"), s => Digitou(s ? Tr("sim") : Tr("não"))); }
        }
        else if (d.Final == Final.Limite) _c.Barra.Definir(Estado.Limite);
        if (_delegou && _fala.Length > 0 && !_aguardaResposta && !_parou.IsEnabled) Comecar();
        else if (_fala.Length == 0) _delegou = false;
    }

    // ---------- voz ----------

    async void AlternarVoz()
    {
        if (_abrindo) return;
        if (_voz != null) { DesligarVoz(); return; }
        if (!_contas.TemVoz) { _c.Barra.Recado(Tr("A voz usa a chave do OpenRouter")); PedirChave("openrouter"); return; }
        if (_caixa.Impede(VozViva.Achar(_config.Voz).PorMinuto) is { } cheio) { _c.Barra.Definir(Estado.Limite); _c.Falar(cheio); return; }
        _abrindo = true; _c.Barra.Recado(Tr("Ligando a voz…")); Aquecer();
        VozViva? voz = null; Task<Som>? abrir = null;
        try
        {
            abrir = Som.Abrir(_pastaSom, _extrasSom);
            voz = VozViva.Criar(_contas.Voz, _config.Voz, _config.Personalidade);
            var v = voz;
            v.Ouviu += Ouviu; v.Delegou += Delegou; v.Chamou += Chamou;
            v.Parcial += Parcial; v.Cedo += Cedo; v.Turno += Turno;
            v.Soou += s => _som?.Tocar(s); v.Interrompeu += Calar;
            v.Avisou += t => _c.Barra.Recado(t);
            v.Caiu += f => { if (_voz != v) return; DesligarVoz(); if (f.Limite) _c.Barra.Definir(Estado.Limite); _c.Barra.Recado(f.Message); };
            var som = await abrir;
            await v.Abrir(CancellationToken.None);
            if (!_c.Barra.IsVisible) throw new InvalidOperationException(Tr("Voz desligada"));      // você escondeu a pílula enquanto a voz ligava
            som.Ouviu += v.Ouvir;
            som.Falhou += m => { if (_som != som) return; DesligarVoz(); _c.Barra.Recado(m); };
            _som = som; _voz = v; _vozContada = 0; _eco = false; _fala.Clear(); _trecho.Clear(); _delegacao = null; _delegou = false; EsquecerFala(); _dito = "";
            _ultimoUso = Environment.TickCount64; _ronda.Start(); if (v.Timbre.Direto) _quadros.Start();
            _c.Barra.MostrarMicrofone(true); _c.Repousar(Estado.Ouvindo);
        }
        catch (Exception e) when (e is FalhaModelo or InvalidOperationException)
        {
            if (voz != null) await voz.DisposeAsync();
            if (abrir != null) try { (await abrir).Dispose(); } catch (InvalidOperationException) { }
            if (e is FalhaModelo { Limite: true }) _c.Barra.Definir(Estado.Limite);
            _c.Barra.Recado(e.Message);
        }
        finally { _abrindo = false; }
    }

    void DesligarVoz()
    {
        if (_voz is not { } v) return;
        ContarVoz(true); double contada = _vozContada; _voz = null; _ronda.Stop(); _quadros.Stop(); _parou.Stop();
        _som?.Dispose(); _som = null; _fala.Clear(); _trecho.Clear(); _delegou = false; _delegacao = null; EsquecerFala();
        if (!Agente.Ocupado) Agente.Esquecer();
        Encerrar();
        _c.Barra.MostrarMicrofone(false);
        if (_aguardaResposta) _c.Barra.Definir(Estado.Confirmar); else _c.Repousar(Estado.Pronto);
        if (_c.Repouso != Estado.Pronto) _c.Repousar(Estado.Pronto);
        async void Encerrar() { await v.DisposeAsync(); if (v.Custo != contada) _caixa.Somar(v.Custo - contada); }   // o custo final chega na despedida
    }

    void Ouviu(string pedaco)
    {
        long agora = Environment.TickCount64;
        if (agora - _ultimaFala > 30000 && !_delegou) _fala.Clear(); else if (agora - _ultimaFala > 2000 && _fala.Length > 0) _fala.Append('\n');
        _ultimaFala = _ultimoUso = agora;
        _fala.Append(pedaco); _trecho.Append(pedaco);
        if (_som?.Tocando == true) _eco = true;                             // pode ser a voz do próprio Snapdive
        if (_som?.Tocando == true && Palavras(_trecho.ToString()) >= 2) Calar();   // você falou por cima: ele se cala na hora
        _parou.Stop(); _parou.Start();
    }

    string Texto() { var t = _fala.ToString().Trim(); return t.Length > 800 ? t[^800..] : t; }

    /// <summary>A transcrição parou de chegar por um instante.</summary>
    void Pausou()
    {
        if (SoOuve) { if (Falas.Parada(Escuta.Resto(_parcial, _entregue))) PararPorVoz(); return; }
        var trecho = Programas.Normal(_trecho.ToString()); bool eco = _eco; _trecho.Clear(); _eco = false;
        if (!eco && Falas.Despedida(trecho, false)) { Descansar(); return; }
        if (Agente.Ocupado && Falas.Parada(trecho)) { _fala.Clear(); _delegou = false; Calar(); _c.Parar(); return; }
        if (_c.Perguntando is { } q)
        {
            bool? r = Falas.SimOuNao(trecho); bool delegou = _delegou; var tudo = Texto();
            if (r == null && !delegou && !Falas.Nega(trecho)) return;    // conversa solta não responde nada
            _fala.Clear(); _delegou = false;
            if (r == true && (eco || !_config.SimPorVoz || q.Risco == Risco.Comprar)) { if (eco) _c.Barra.Recado(Tr("Repita quando eu parar de falar")); else Contar("Para isto, peça ao usuário que clique em Sim na tela.", true); return; }
            _c.Responder(r == true); if (r == null) Agente.Acrescentar("[Fala durante a tarefa] " + tudo);
            return;
        }
        if (_voz is not { Timbre.Direto: false } || Texto().Length == 0) { if (_voz?.Timbre.Direto == true) _fala.Clear(); return; }
        if (Agente.Ocupado) { Agente.Acrescentar("[Fala durante a tarefa] " + Texto()); _fala.Clear(); _delegou = false; }
        else if (_delegou || _aguardaResposta) Comecar();
        else if (Palavras(_fala.ToString()) >= 3) Agente.Adiantar(Texto());
    }

    void Delegou(string id)
    {
        _delegacao = id; _delegou = true;
        if (!Agente.Ocupado && Texto().Length > 0) Comecar();         // começa com o que já foi dito; o resto entra como complemento
    }

    async void Comecar()
    {
        var t = Texto(); _fala.Clear(); _delegou = false; if (Instante(t, true) || Rotineiro(t)) return;
        if (!await Clicou(t, t)) await Fazer(t);
    }

    // ---------- voz que só ouve ----------

    /// <summary>Avisa o cérebro de que o texto veio do microfone aberto: pode não ser com ele.</summary>
    const string Marca = "[Voz] ";

    void Contar(string t, bool emVoz)
    {
        if (_voz is not { } v || SoOuve && (!emVoz || !_config.FalaRespostas)) return;
        if (_legenda is { DoPc: true }) return;      // a própria fala entraria na legenda
        if (emVoz) _dito = t;
        v.Contar(_delegacao, t, emVoz);
    }
    void Calar() { _som?.Calar(); _voz?.Calar(); }
    void EsquecerFala() { _vez++; _emVista = null; _parcial = _entregue = _pronta = _adiantado = ""; _tentou = _eco = _perto = false; }

    /// <summary>A frase ainda está sendo dita. Aqui só se cala, se prepara a parada ou se começa uma fala longa.</summary>
    void Parcial(string texto)
    {
        var n = Programas.Normal(texto); if (n.Length == 0 || n == Programas.Normal(_parcial)) return;     // repetição de manutenção
        var antes = _parcial; _parcial = texto; var resto = Escuta.Resto(texto, _entregue);
        if (_som?.Tocando == true) _eco = true;
        if (_som?.Soando == true) _perto = true;
        bool eco = EhEco(resto);
        if (_eco && !eco && Palavras(resto) >= 2) Calar();                    // você falou por cima: ele se cala na hora
        _parou.Stop(); _parou.Start();
        if (_tentou || eco || _emVista != null || Agente.Ocupado || _aguardaResposta || _c.Perguntando != null) return;
        if ((Escuta.Continuou(_pronta, texto) is { Length: > 0 } oracao ? oracao : Escuta.Comeco(antes, texto)) is { Length: > 0 } comeco) { _tentou = true; _entregue = comeco; Avaliar(comeco, true); }
        else if (Escuta.Comeco(texto, texto) is { Length: > 0 } talvez) { _adiantado = Marca + talvez; Agente.Adiantar(_adiantado); }   // já vai pensando; só age se o próximo parcial confirmar
    }
    bool EhEco(string texto) => _perto && Escuta.Repete(texto, _dito) || _legenda?.EhDoPc(texto) == true;

    /// <summary>Parece que a frase acabou: o cérebro já vai pensando. Nada é executado.</summary>
    void Cedo(string texto)
    {
        var resto = Escuta.Resto(texto, _entregue);
        if (_emVista != null || Agente.Ocupado || _c.Perguntando != null || EhEco(resto) || Palavras(Programas.Normal(resto)) < 2 || Conhece(resto, true) != null || Memoria.Pedido(resto) != null) return;
        _pronta = texto; _adiantado = Marca + resto; Agente.Adiantar(_adiantado, true);
    }

    /// <summary>A frase acabou e o texto não muda mais.</summary>
    void Turno(string texto)
    {
        _parou.Stop(); var resto = Escuta.Resto(texto, _entregue); bool tocava = _eco, eco = EhEco(resto);
        _parcial = _entregue = _pronta = ""; _tentou = _eco = _perto = false;
        var n = Programas.Normal(resto); if (n.Length == 0) return;
        if (!eco && Falas.Despedida(resto, false)) { Descansar(); return; }
        if (Falas.Parada(n) && (Agente.Ocupado || Fazendo || _emVista != null || tocava)) { PararPorVoz(); return; }
        bool? r = Falas.SimOuNao(resto);
        if (r == true && tocava && (_c.Perguntando != null || _aguardaResposta)) { _c.Barra.Recado(Tr("Repita quando eu parar de falar")); return; }
        if (eco) return;
        if (_c.Perguntando is { } q)
        {
            _ultimoUso = Environment.TickCount64;
            if (r == null && !Falas.Nega(n)) { _c.Barra.Recado(Tr("Responda sim ou não")); return; }      // conversa solta não responde nada
            if (r == true && (!_config.SimPorVoz || q.Risco == Risco.Comprar)) { _c.Barra.Recado(Tr("Clique em Sim na tela")); Contar(Tr("Para isto, clique na tela."), true); return; }
            _c.Responder(r == true); if (r == null) Agente.Acrescentar(Marca + resto);
        }
        else if (Agente.Ocupado) Agente.Acrescentar(Marca + resto);
        else if (_aguardaResposta && r != null) Responder(resto);
        else if (_emVista != null || !Instante(resto, true) && !Rotineiro(resto)) OuAvaliar(resto);
        async void Responder(string t) => await Fazer(t);
        async void OuAvaliar(string t) { if (_emVista != null || !await Clicou(t, _adiantado.Length > 0 ? _adiantado : Marca + t)) Avaliar(t, false); }
    }

    /// <summary>O cérebro vê se é com ele antes de qualquer coisa se mexer. Fala que chega durante a avaliação se junta ao pedido.</summary>
    async void Avaliar(string texto, bool comeco)
    {
        var t = _emVista == null ? Marca + texto : _emVista + " " + texto; int eu = ++_vez;
        if (Programas.Normal(t) == Programas.Normal(_adiantado)) t = _adiantado;      // só mudou a pontuação: aproveita o que já foi pensado
        _emVista = t;
        bool vale = await Agente.Vale(t);
        if (eu != _vez) return;
        _emVista = null;
        if (!vale) { Agente.Esquecer(); if (comeco) _entregue = ""; return; }           // o começo não bastou: a frase inteira ainda vem
        if (_voz != null && !Agente.Ocupado) await Fazer(t);
    }

    void PararPorVoz()
    {
        bool fazendo = Agente.Ocupado || Fazendo, pensando = _emVista != null, falando = _som?.Tocando == true; if (!fazendo && !pensando && !falando) return;
        _vez++; _emVista = null; _entregue = _parcial; Calar();
        if (fazendo) _c.Parar(); else if (pensando) { Agente.Esquecer(); _c.Barra.Recado(Tr("Parei")); }
    }

    // ---------- legenda ao vivo ----------

    Legendador? _legenda;
    async Task Legendar(string fonte, string para, string volta)
    {
        if (_legenda is { } velha) { _legenda = null; _c.ComLegenda = false; _c.Legenda.Hide(); await velha.DisposeAsync(); if (fonte == "desligar") _c.Barra.Recado(Tr("Legenda desligada")); }
        if (fonte == "desligar") return;
        if (!_contas.TemVoz) { PedirChave("openrouter"); throw new InvalidOperationException(Tr("A voz usa a chave do OpenRouter")); }
        if (_caixa.Impede(VozViva.Timbres[0].PorMinuto) is { } cheio) throw new InvalidOperationException(cheio);
        var l = new Legendador(_contas.Voz, _caixa, fonte == "pc", para, volta);
        l.Mudou += (antes, agora) => { if (_legenda == l) _c.Legenda.Mostrar(antes, agora); };
        l.Parou += async m => { if (_legenda != l) return; await Legendar("desligar", "", ""); _c.Barra.Recado(m); };
        _legenda = l; _c.ComLegenda = true;
        try { await l.Abrir(); if (_legenda == l) { _c.Barra.Recado(Tr("Legenda ligada")); _c.Legenda.Mostrar("", Tr("Ouvindo…")); } }
        catch (Exception e) when (e is FalhaModelo or InvalidOperationException) { if (_legenda == l) { _legenda = null; _c.ComLegenda = false; _c.Legenda.Hide(); } await l.DisposeAsync(); throw new InvalidOperationException(e.Message); }
    }

    // ---------- modelo que controla direto ----------

    async void Chamou(string id, string argumentos)
    {
        var v = _voz;
        await _direta.WaitAsync();
        try { if (_voz == v && v != null) v.Contar(id, await Agente.Direto(argumentos), true); }
        finally { _direta.Release(); }
    }

    async Task MandarQuadro()
    {
        if (_vendo || _voz is not { } v) return;
        _vendo = true;
        try { v.Ver(await Task.Run(() => { var q = _olho.Olhar(0, CancellationToken.None); return q.Jpeg(60, Math.Min(1, 1280.0 / q.Largura)); })); }
        catch (InvalidOperationException) { }
        finally { _vendo = false; }
    }

    public void Dispose() { DesligarVoz(); if (_legenda is { } l) { _legenda = null; _ = l.DisposeAsync().AsTask(); } Agente.Esquecer(); _entrando?.Cancel(); _olho.Dispose(); }
}
