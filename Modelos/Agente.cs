using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using Snapdive.Interface;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
namespace Snapdive.Modelos;

public enum Final { Feito, Pergunta, Parado, Falhou, Limite, Negado, Descanso, Acompanhar, Continuar }
/// <param name="Onde">Ponto da tela que a fala comenta, em pixels.</param>
public sealed record Desfecho(Final Final, string Falar, Pt? Onde = null);

/// <summary>Olha a tela, pergunta ao cérebro e executa as ações enquanto a resposta ainda chega. Usar só na thread da interface.</summary>
public sealed class Agente(Cabine cabine, Olho olho, Func<Cerebro> cerebro)
{
    const int MaxVoltas = 400, MaxRetomadas = 60, MaxErros = 4, MaxImagens = 14, MaxChamadas = 60, Ficam = 20, MaxIguais = 10;
    sealed record Item(string Json, bool Imagem = false);

    /// <summary>Uma decisão em andamento. As ações se acumulam na fila até alguém executar.</summary>
    sealed class Rodada : IDisposable
    {
        public required string? Pedido;
        public readonly BlockingCollection<string> Fila = [];
        public readonly CancellationTokenSource Cts = new();
        public Task<Decisao> Decisao = null!;
        public Item? Tela;
        /// <summary>A tela em miniatura, para saber se um passo teve efeito.</summary>
        public byte[]? Resumo;
        public Regua Ponto = null!;
        /// <summary>Chegou a primeira ação: há o que fazer.</summary>
        public readonly TaskCompletionSource Agiu = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile string? Nome;
        public Action<string>? AoNome;
        /// <summary>A resposta falada, enquanto ainda está sendo escrita.</summary>
        public volatile Dizendo? Fala;
        public Action<Dizendo>? AoFalar;
        public void Dispose()
        {
            try { Cts.Cancel(); } catch (ObjectDisposedException) { }
            Decisao.ContinueWith(t => { _ = t.Exception; Cts.Dispose(); }, TaskScheduler.Default);
        }
    }

    readonly List<Item> _historico = [];
    readonly List<string> _novas = [], _notas = [];
    int _inicio;
    Rodada? _ensaio; Vigilia? _vigilia;
    CancellationTokenSource? _volta;
    int _feitas;
    long _primeira;
    volatile bool _negado;

    readonly List<Passo> _passos = [];
    /// <summary>O que o modelo mandou fazer e o que voltou, para os testes com modelo de verdade.</summary>
    internal IEnumerable<string> Conversa => _historico.Select(i => System.Text.Encoding.UTF8.GetString(JsonSerializer.SerializeToUtf8Bytes(i.Json, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))).Where(t => t.Contains("function_call"));
    /// <summary>Os passos que deram certo na última tarefa.</summary>
    public IReadOnlyList<Passo> Passos => _passos;
    public bool Ocupado { get; private set; }
    /// <summary>Instante (Stopwatch) da primeira ação da tarefa atual, ou 0.</summary>
    public long PrimeiraAcao => Interlocked.Read(ref _primeira);
    public int Voltas { get; private set; }
    public event Action<string>? Comecou;
    public event Action<string, Pt?>? Falou;

    Dispatcher Interface => cabine.Barra.Dispatcher;

    // ---------- pedidos ----------

    /// <summary>Começa a pensar num pedido que talvez venha. Nada é executado até Cumprir receber o mesmo texto.</summary>
    public void Adiantar(string pedido, bool certo = false)
    {
        if (!certo && !cerebro().Adianta) return;
        if (Ocupado || _ensaio?.Pedido == pedido) return;
        Esquecer();
        _ensaio = Pensar(pedido, [.. _historico, new(Cerebro.Fala(pedido))]);
    }
    /// <summary>Avalia o que o microfone ouviu sem tocar em nada: falso se não era com o Snapdive. A decisão já pronta fica para o Cumprir usar.</summary>
    public async Task<bool> Vale(string pedido)
    {
        Adiantar(pedido, true);
        if (_ensaio is not { } r || r.Pedido != pedido) return true;
        await Task.WhenAny(r.Decisao, r.Agiu.Task);
        if (r.Agiu.Task.IsCompleted) return true;
        if (!r.Decisao.IsCompletedSuccessfully) return !r.Decisao.IsCanceled;      // falha do modelo: o Cumprir tenta de novo e mostra o motivo
        var d = r.Decisao.Result; if (d.Chamada == null) return d.Texto.Trim().Length > 0;
        try { using var j = JsonDocument.Parse(d.Argumentos); var a = j.RootElement; string Ler(string n) => a.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : ""; return Ler("falar").Length > 0 || Ler("situacao") is "perguntar" or "encerrar"; }
        catch (JsonException) { return true; }
    }
    /// <summary>Algo que aconteceu sem o cérebro, para ele saber no próximo pedido.</summary>
    public void Soube(string fato) { if (!Ocupado) _historico.Add(new(Cerebro.Fala("[Snapdive] " + fato))); }
    public void Esquecer() { _ensaio?.Dispose(); _ensaio = null; }
    /// <summary>Conversa nova: outro serviço não entende os identificadores do anterior.</summary>
    public void Recomecar() { Esquecer(); if (!Ocupado) { _historico.Clear(); _notas.Clear(); } }

    /// <summary>Correção ou complemento no meio da tarefa. Se nada foi feito nesta volta, ela recomeça já com o texto novo.</summary>
    public void Acrescentar(string texto)
    {
        _novas.Add(texto); cabine.PedidoDele += "\n" + texto;
        if (Volatile.Read(ref _feitas) == 0) try { _volta?.Cancel(); } catch (ObjectDisposedException) { }
        cabine.Retomar();
    }

    /// <param name="continua">Resposta a uma pergunta dele: é a mesma tarefa.</param>
    public async Task<Desfecho> Cumprir(string pedido, bool continua = false)
    {
        if (Ocupado) throw new InvalidOperationException("Já há uma tarefa.");
        Ocupado = true; if (!continua) { _passos.Clear(); _grupo = 0; cabine.PedidoDele = ""; } cabine.PedidoDele += "\n" + pedido; Voltas = 0; Interlocked.Exchange(ref _primeira, 0); _novas.Clear(); cabine.Trava.NovaTarefa(); cabine.NovoAssunto(); cabine.NovaPasta(); _vigilia = null; Sentinela? olhos = null; bool ja = false;
        try
        {
            Enxugar(); if (_notas.Count > 0) { _historico.Add(new(Cerebro.Fala("[Snapdive] O que você anotou na tarefa anterior: " + string.Join(" | ", _notas)))); _notas.Clear(); }
            _inicio = _historico.Count; _historico.Add(new(Cerebro.Fala(pedido)));
            string nome = Tr("Pensando");
            for (int retomadas = 0; ; retomadas++)
            {
                Desfecho? d = null; string? bloqueio = null;
                if (_vigilia is { } v)
                {
                    if (olhos?.Serve(v) == true) olhos.Vigilia = v; else { olhos?.Dispose(); var novos = new Sentinela(olho, v, v.Contar != null ? olhos?.Total ?? 0 : 0); if (v.Contar is { } placar) novos.Contou += n => cabine.Placar(placar, n); olhos = novos; }
                    try { d = await Seguir(pedido, olhos, nome, n => nome = n, ja); } catch (FalhaModelo f) { d = new(f.Limite ? Final.Limite : Final.Falhou, f.Message); } finally { cabine.LargarTela(); }
                    ja = false; if (d != null) return d;           // nulo: a resposta pronta usa o mouse e segue abaixo
                    if (!olhos.Serve(_vigilia)) continue;
                }
                var fim = await cabine.Rodar(nome, async ct =>
                {
                    if (await cabine.LiberarFoco(ct)) { }
                    GetCursorPos(out var antes);
                    try { d = await Voltear(pedido, n => nome = n, ct); }
                    catch (FalhaModelo f) { d = new(f.Limite ? Final.Limite : Final.Falhou, f.Message); }
                    catch (InvalidOperationException e) { bloqueio = e.Message; }
                    await Task.Run(() => cabine.Devolver(new(antes.X, antes.Y), ct), ct);
                });
                if (fim == Fim.Completo && d != null)
                {
                    if (_novas.Count > 0 && d.Final is Final.Feito or Final.Pergunta or Final.Acompanhar) { ja = true; continue; }      // chegou pedido novo enquanto a tarefa fechava
                    if (d.Final == Final.Acompanhar) { retomadas = Voltas = 0; continue; }
                    return d;
                }
                if (fim == Fim.Usuario && _negado && _novas.Count == 0) return Negou();      // disse não e seguiu usando o mouse: não retoma
                if (fim == Fim.Usuario && retomadas < MaxRetomadas && await cabine.Pausa)
                {
                    ja = true; _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário usou o mouse ou o teclado no meio. Olhe a tela de novo e continue de onde parou.")));
                    continue;
                }
                if (fim is Fim.Parado or Fim.Usuario) { _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário mandou parar. Essa tarefa acabou."))); return new(Final.Parado, ""); }
                return new(Final.Falhou, bloqueio ?? (fim == Fim.Ocupado ? Tr("Espere eu terminar o que estou fazendo.") : Tr("Não consegui continuar.")));
            }
        }
        finally { olhos?.Dispose(); Esquecer(); _novas.Clear(); _volta = null; Ocupado = false; }
    }

    Desfecho Negou()
    {
        _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário não autorizou. Essa tarefa acabou.")));
        return new(Final.Negado, cabine.SemResposta ? Tr("Ninguém respondeu, então não fiz.") : Tr("Certo, não fiz."));
    }

    // ---------- de olho na tela ----------

    static readonly string[] SemMouse = ["mostrar", "ajustar_desenho", "apagar_desenhos", "guardar", "arquivo", "comando", "esperar", "legenda"];
    /// <summary>A resposta clica, digita ou abre algo: precisa do mouse.</summary>
    static bool PedeMouse(Decisao d)
    {
        try { using var j = JsonDocument.Parse(d.Argumentos); return j.RootElement.TryGetProperty("acoes", out var l) && l.ValueKind == JsonValueKind.Array && l.EnumerateArray().Any(a => a.ValueKind != JsonValueKind.Object || !a.TryGetProperty("t", out var t) || !SemMouse.Contains(t.GetString())); }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return false; }      // o ciclo mostra o erro
    }

    /// <summary>Espera a tela mudar, pergunta ao cérebro e desenha ou fala sem tocar no seu mouse. Nulo quando a resposta precisa dele: ela fica pronta para o ciclo comum.</summary>
    async Task<Desfecho?> Seguir(string pedido, Sentinela s, string nome, Action<string> aoNome, bool ja)
    {
        for (int falhas = 0; ;)
        {
            var ct = cabine.Acompanhar(nome); bool mudou = false;
            try { if (_novas.Count == 0 && !ja) { mudou = await s.Esperar(ct); if (!mudou) return new(Final.Feito, Tr("Parei de olhar: nada mudou em {0:0} minutos.", Sentinela.SemNada.TotalMinutes)); } } catch (OperationCanceledException) { }
            if (cabine.Desistiu) return Parou();
            ja = false; ct = cabine.Acompanhar(nome); foreach (var n in _novas) _historico.Add(new(Cerebro.Fala(n))); _novas.Clear(); Podar(4); Resumir(); Esquecer();
            var r = _ensaio = Pensar(pedido, [.. _historico], s, mudou);
            using (ct.Register(() => { try { r.Cts.Cancel(); } catch (ObjectDisposedException) { } }))
                try { var d = await r.Decisao; falhas = 0; if (_novas.Count > 0) continue; if (PedeMouse(d)) return null; }
                catch (OperationCanceledException) { Esquecer(); if (cabine.Desistiu) return Parou(); ja = true; continue; }
                catch (FalhaModelo f) when (f.TentarDeNovo && ++falhas < 5) { Esquecer(); try { await Task.Delay(2000 * falhas, ct); } catch (OperationCanceledException) { if (cabine.Desistiu) return Parou(); } ja = true; continue; }
            try
            {
                var fim = await Voltear(pedido, aoNome, ct, true);
                if (_vigilia is { } nova) { if (!s.Serve(nova)) return null; s.Vigilia = nova; }
                if (fim.Final == Final.Continuar) ja = true; else if (fim.Final != Final.Acompanhar) return fim;
                Voltas = 0;
            }
            catch (OperationCanceledException) { if (cabine.Desistiu) return Parou(); ja = true; }
        }
        Desfecho Parou() { _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário mandou parar de acompanhar. Essa tarefa acabou."))); return new(Final.Parado, ""); }
    }

    // ---------- o ciclo ----------

    static Pt? Ponto(Rodada r, Dizendo f) { if (f.X <= 0 && f.Y <= 0) return null; try { return r.Ponto.Em(f.X, f.Y); } catch (ArgumentException) { return null; } }

    async Task<Desfecho> Voltear(string pedido, Action<string> aoNome, CancellationToken ct, bool solto = false)
    {
        bool foi = false; int erros = 0, quedas = 0; (string Acoes, byte[] Tela)? ultimo = null; int iguais = 0;
        while (true)
        {
            if (solto && foi) return new(Final.Continuar, ""); foi = true;      // sem o mouse, uma rodada por vez
            if (++Voltas > MaxVoltas) return new(Final.Falhou, Tr("Parei depois de {0} passos sem terminar.", MaxVoltas));
            foreach (var n in _novas) _historico.Add(new(Cerebro.Fala(n)));
            bool mudou = _novas.Count > 0; _novas.Clear();
            Podar(); Resumir();

            Rodada r;
            if (!mudou && _ensaio is { } pronto && pronto.Pedido == pedido && !pronto.Decisao.IsFaulted) { r = pronto; _ensaio = null; }
            else { Esquecer(); r = Pensar(null, [.. _historico]); }
            using var _ = r;
            void Nome(string n) => Interface.BeginInvoke(() => { if (Ocupado && !ct.IsCancellationRequested) { aoNome(n); cabine.Barra.Nomear(n); Comecou?.Invoke(n); } });
            r.AoNome = Nome; if (r.Nome is { } ja) Nome(ja);
            void Diz(Dizendo f) => Interface.BeginInvoke(() => { if (Ocupado && !ct.IsCancellationRequested) cabine.Dizer(f.Texto, Ponto(r, f)); });
            r.AoFalar = Diz; if (r.Fala is { } dita) Diz(dita);
            if (!r.Agiu.Task.IsCompleted) { cabine.Ponteiro.Pensar(true); var __ = r.Agiu.Task.ContinueWith(_ => cabine.Ponteiro.Pensar(false), TaskScheduler.Default); }

            using var volta = CancellationTokenSource.CreateLinkedTokenSource(ct); _volta = volta; Volatile.Write(ref _feitas, 0); _negado = false;
            using var liga = volta.Token.Register(() => { try { r.Cts.Cancel(); } catch (ObjectDisposedException) { } });
            string? erro; Decisao d;
            try
            {
                erro = await Task.Run(() => Executar(r, volta.Token), volta.Token);
                d = await r.Decisao;
                volta.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException)
            {
                Anotar();
                if (ct.IsCancellationRequested) throw;
                continue;                                          // só o pedido mudou: pensa de novo com ele
            }
            catch (FalhaModelo f) when (_feitas > 0 && f.TentarDeNovo && quedas++ < 2) { Anotar(); continue; }
            void Anotar() { if (_feitas > 0) _historico.Add(new(Cerebro.Fala($"[Snapdive] A rodada foi interrompida depois de {_feitas} ações já feitas. Confira na tela o que ficou pronto."))); }

            quedas = 0;
            if (r.Tela is { } tela) _historico.Add(tela);
            if (d.Chamada == null) { _historico.Add(new(Cerebro.Disse(d.Texto))); return new(Final.Feito, d.Texto.Trim()); }

            string situacao, falar, fez = ""; int total; Pt? onde = null;
            try
            {
                using var j = JsonDocument.Parse(d.Argumentos); var a = j.RootElement;
                situacao = a.TryGetProperty("situacao", out var s) ? s.GetString() ?? "" : "continuar";
                falar = a.TryGetProperty("falar", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString()!.Trim() : "";
                if (a.TryGetProperty("onde", out var o) && o.ValueKind == JsonValueKind.Array && o.GetArrayLength() == 2 && o[0].ValueKind == JsonValueKind.Number && (o[0].GetDouble() > 0 || o[1].ValueKind == JsonValueKind.Number && o[1].GetDouble() > 0) && o[1].ValueKind == JsonValueKind.Number) try { onde = r.Ponto.Em(o[0].GetDouble(), o[1].GetDouble()); } catch (ArgumentException) { }
                if (situacao == "acompanhar") _vigilia = LerVigilia(a, r.Ponto) ?? _vigilia ?? new(pedido, 2, false, null);
                total = a.TryGetProperty("acoes", out var l) && l.ValueKind == JsonValueKind.Array ? l.GetArrayLength() : 0; if (total > 0) fez = l.GetRawText();
                if (a.TryGetProperty("anotar", out var nt) && nt.ValueKind == JsonValueKind.String && nt.GetString()!.Trim() is { Length: > 0 } nota) { _notas.Add(nota.Length > 1500 ? nota[..1500] : nota); if (_notas.Count > 80) _notas.RemoveAt(0); }
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new FalhaModelo(Tr("O modelo mandou uma resposta que não entendi.")); }
            _historico.Add(new(Cerebro.Chamou(d)));
            var conta = new StringBuilder(); while (cabine.Retornos.TryDequeue(out var dito)) conta.Append(' ').Append(dito).Append('.');
            if (cabine.Leu) { cabine.Leu = false; if (situacao == "feito") (situacao, falar) = ("continuar", ""); }      // pediu para ler: ainda não viu a resposta
            bool esperou = fez.Contains("ate_mudar"); if (!esperou && ultimo is { } u && Parecidas(u.Acoes, fez) && r.Resumo != null && !Quadro.Mudou(u.Tela, r.Resumo)) iguais++; else iguais = 0;
            if (r.Resumo != null) ultimo = (fez, r.Resumo); if (iguais == 3) conta.Append(" Você repetiu o mesmo passo e a tela não mudou: tente outro caminho ou pergunte.");
            _historico.Add(new(Cerebro.Resultado(d.Chamada, (erro == null ? $"Feitas {_feitas} de {total}." : $"Feitas {_feitas} de {total}. A ação {_feitas + 1} falhou: {erro} As seguintes não foram feitas, e o que você disse em \"falar\" não foi mostrado se era o fim.") + conta)));

            if (_negado)
            {
                if (_novas.Count > 0) continue;                     // "não, faz assim": segue com a correção
                return Negou();
            }
            erros = erro == null ? 0 : erros + 1; if (erro != null && situacao is "feito" or "encerrar") falar = "";      // falhou: "pronto, salvei" seria mentira
            if (erros >= MaxErros) return new(Final.Falhou, "Não consegui: " + erro);
            if (_novas.Count == 0)
            {
                if (situacao == "perguntar") return new(Final.Pergunta, falar.Length > 0 ? falar : Tr("Posso continuar?"), onde);
                if (situacao == "encerrar" && erro == null) return new(Final.Descanso, falar);
                if (situacao == "acompanhar" && erro == null) { if (falar.Length > 0) Falou?.Invoke(falar, onde); return new(Final.Acompanhar, ""); }
                if (situacao == "feito" && erro == null) return new(Final.Feito, falar, onde);
            }
            if (iguais >= MaxIguais) return new(Final.Falhou, Tr("Parei: repeti o mesmo passo {0} vezes e a tela não mudou.", iguais));
            if (falar.Length > 0) Falou?.Invoke(falar, onde);
            await Task.Delay(total == 0 ? 500 : 110, ct);          // tempo para a tela reagir antes de olhar
        }
    }

    /// <summary>Os mesmos passos, mesmo que o clique tenha caído uns pixels ao lado.</summary>
    internal static bool Parecidas(string a, string b)
    {
        if (a == b) return true; const string N = @"(?<=""(?:x|y)"":)-?\d+(?:\.\d+)?"; if (Regex.Replace(a, N, "#") != Regex.Replace(b, N, "#")) return false;
        static IEnumerable<double> L(string s) => Regex.Matches(s, N).Select(m => double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)); return L(a).Zip(L(b)).All(p => Math.Abs(p.First - p.Second) <= 8);
    }

    static Vigilia? LerVigilia(JsonElement a, Regua regua)
    {
        if (!a.TryGetProperty("vigiar", out var v) || v.ValueKind != JsonValueKind.Object) return null;
        double? N(string n) => v.TryGetProperty(n, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : null; Area? onde = null;
        if (N("x") is { } x && N("y") is { } y && N("largura") is > 8 and var l && N("altura") is > 8 and var h) try { var i = regua.Em(x, y); var f = regua.Em(Math.Min(regua.Imagem.L, x + l), Math.Min(regua.Imagem.A, y + h)); onde = new(i.X, i.Y, f.X - i.X, f.Y - i.Y); } catch (ArgumentException) { }
        return new(v.TryGetProperty("o_que", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString()! : "", Math.Clamp(N("cada") ?? 2, 1, 120), v.TryGetProperty("movimento", out var m) && m.ValueKind == JsonValueKind.True, onde) { Contar = v.TryGetProperty("contar", out var c) && c.ValueKind == JsonValueKind.String && c.GetString()!.Trim() is { Length: > 0 } nome ? nome : null, Ate = N("ate") is >= 1 and <= 100000 and var ate ? (int)ate : null };
    }

    /// <summary>O que ele já desenhou, com nome e lugar, para poder corrigir um só.</summary>
    string Desenhos(double e) => cabine.Lousa.Vazia ? "" : " Seus desenhos: " + string.Join("; ", Interface.Invoke(cabine.Lousa.Lista).Select(d => $"{(d.Nome.Length > 0 ? d.Nome : "sem nome")} de {d.Px.X * e:0},{d.Px.Y * e:0} a {d.Px.D * e:0},{d.Px.B * e:0}")) + ".";

    Rodada Pensar(string? pedido, List<Item> itens, Sentinela? olhos = null, bool mudou = false)
    {
        var r = new Rodada { Pedido = pedido }; var ct = r.Cts.Token; bool nada = pedido != null || Voltas <= 1;      // nada foi mexido ainda: basta o que acabou de mudar chegar à imagem
        var quem = cerebro(); cabine.Trava.Acordar();
        r.Decisao = Task.Run(async () =>
        {
            try
            {
                var limpa = olho.Olhar(olhos != null ? 0 : nada ? 160 : 500, ct); var folha = olhos?.Olhou(); r.Resumo = limpa.Resumo(); var q = cabine.ComDesenhos(limpa);
                double e = Math.Min(1, 1920.0 / q.Largura); int w = (int)(q.Largura * e), h = (int)(q.Altura * e);
                r.Ponto = new(w, h, q.Largura, q.Altura); var vista = q; var tamanho = $", {w}x{h}"; double lido = e, foto = e;
                if (quem.Mil) { double u = 1000.0 / Math.Max(q.Largura, q.Altura); r.Ponto = new(q.Largura * u, q.Altura * u, q.Largura, q.Altura); vista = q.Quadrado(); foto = Math.Min(1, 1024 * u / 1000); lido = u; tamanho = $": x de 0 a {q.Largura * u:0}, y de 0 a {q.Altura * u:0}. O cinza que completa o quadrado não é tela"; }
                r.Tela = new(Cerebro.Tela($"[Snapdive] Tela agora{tamanho}. Janela em foco: {JsonSerializer.Serialize(cabine.Veu.Esconde(GetForegroundWindow()) ? "escondida" : Titulo(GetForegroundWindow()))}{Desenhos(lido)}{Dicas()}{cabine.Veu.Nota()}{(cabine.ComLegenda ? " A legenda ao vivo está ligada." : "")}{(olhos == null ? "" : $" Você está acompanhando: {olhos.Vigilia.Oque} {(olhos.Total is { } conta ? mudou ? olhos.Motivo : $"O app contou {conta} até agora." : mudou ? "A tela mudou." : "")}")}", vista.Jpeg(72, foto)), true);
                if (folha is { } fo) itens.Add(new(Cerebro.Tela($"[Snapdive] Folha com {fo.Fotos} fotos seguidas {(olhos!.Vigilia.Onde == null ? "da tela" : "da parte que você acompanha")}, em {fo.Segundos.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} s, da esquerda para a direita e de cima para baixo. A primeira repete a última da folha anterior. Não use para coordenadas.", fo.Folha.Jpeg(70)), true));
                return await quem.Pensar([.. itens.Append(r.Tela).Select(i => i.Json)], n => { r.Nome = n; r.AoNome?.Invoke(n); }, a => { r.Fila.Add(a, ct); r.Agiu.TrySetResult(); }, ct, f => { r.Fala = f; r.Agiu.TrySetResult(); r.AoFalar?.Invoke(f); });
            }
            finally { r.Fila.CompleteAdding(); }
        }, ct);
        if (r.Decisao.IsCanceled) r.Fila.CompleteAdding();
        return r;
    }

    /// <summary>Roda fora da interface. Devolve o motivo se uma ação falhar; as ações depois dela são descartadas.</summary>
    string? Executar(Rodada r, CancellationToken ct)
    {
        _grupo++;
        IEnumerable<Acao> Fluxo()
        {
            foreach (var a in r.Fila.GetConsumingEnumerable(ct))
            {
                using var j = JsonDocument.Parse(a);
                var partes = Acoes.Ler(j.RootElement, r.Ponto, cabine.Recursos);
                Interlocked.CompareExchange(ref _primeira, Stopwatch.GetTimestamp(), 0);
                cabine.Trava.Visto = null; var frente = cabine.Trava.Programa(GetForegroundWindow());
                foreach (var acao in partes) yield return acao;
                Interlocked.Increment(ref _feitas); Gravar(a, j.RootElement, r.Ponto, frente);
            }
        }
        try { cabine.Maos.Executar(Fluxo(), ct); return null; }
        catch (Recusado e) { _negado = true; return e.Message; }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception or JsonException) { return e.Message; }
    }

    /// <summary>O que ele já anotou sobre o programa em foco.</summary>
    string Dicas() { var p = cabine.Trava.Programa(GetForegroundWindow()); var l = cabine.Memoria.Sobre(p); return l.Length == 0 ? "" : $" O que o usuário mandou lembrar sobre {p}: {string.Join(" | ", l)}."; }

    // ---------- rotinas ----------

    int _grupo;
    void Gravar(string acao, JsonElement a, Regua regua, string frente)
    {
        var t = a.TryGetProperty("t", out var v) ? v.GetString() : ""; if (_passos.Count > Memoria.MaxPassos || t is "legenda" or "lembrar" || t == "arquivo" && a.TryGetProperty("fazer", out var f) && f.ValueKind == JsonValueKind.String && Arquivos.Consulta(f.GetString()!)) return;
        var alvo = t is "clicar" or "tracar" ? cabine.Trava.Visto : null; _passos.Add(new(acao, regua.Imagem.L, regua.Imagem.A, _grupo, alvo?.Nome ?? "", alvo?.Tipo ?? "", alvo != null ? alvo.Processo.ToLowerInvariant() : frente));
    }

    /// <summary>Refaz uma rotina sem modelo, conferindo cada alvo pelo nome. Continuar: parou num passo e o cérebro precisa terminar; o texto diz por quê.</summary>
    public async Task<Desfecho> Repetir(Rotina q)
    {
        if (Ocupado) throw new InvalidOperationException("Já há uma tarefa.");
        Ocupado = true; _negado = false; Voltas = 0; _novas.Clear(); Esquecer(); cabine.PedidoDele = ""; cabine.Trava.NovaTarefa(); cabine.NovoAssunto(); cabine.NovaPasta(); int feitos = 0; string? motivo = null;
        try
        {
            var fim = await cabine.Rodar(Tr("Rotina: {0}", q.Nome), async ct =>
            {
                await cabine.LiberarFoco(ct); GetCursorPos(out var antes); motivo = await Task.Run(() => { var m = Refazer(q, () => feitos++, ct); cabine.Devolver(new(antes.X, antes.Y), ct); return m; }, ct);
            });
            cabine.Retornos.Clear(); cabine.Leu = false;
            if (_negado) { Soubemos($"O usuário não autorizou um passo da rotina \"{q.Nome}\"."); return new(Final.Negado, cabine.SemResposta ? Tr("Ninguém respondeu, então não fiz.") : Tr("Certo, não fiz.")); }
            if (fim != Fim.Completo) { Soubemos($"A rotina \"{q.Nome}\" parou no meio."); return new(fim is Fim.Parado or Fim.Usuario ? Final.Parado : Final.Falhou, ""); }
            if (motivo == null) { Soubemos($"O usuário rodou a rotina \"{q.Nome}\" e o app refez todos os passos."); return new(Final.Feito, ""); }
            var falta = string.Join(", ", q.Passos.Skip(feitos).Select(p => p.Nome.Length > 0 ? p.Acao.TrimEnd('}') + ",\"em\":" + JsonSerializer.Serialize(p.Nome) + "}" : p.Acao)); if (falta.Length > 4000) falta = falta[..4000] + "…";
            return new(Final.Continuar, $"Termine a rotina \"{q.Nome}\". O app já refez {feitos} de {q.Passos.Count} passos e parou: {motivo} Olhe a tela e faça o que falta. Passos que faltam, com coordenadas antigas numa imagem de {q.Passos[0].L:0}x{q.Passos[0].A:0}: {falta}");
        }
        finally { Ocupado = false; }
        void Soubemos(string s) => _historico.Add(new(Cerebro.Fala("[Snapdive] " + s)));
    }
    /// <summary>O que o usuário disse enquanto a rotina rodava.</summary>
    public string Sobrou() { var s = string.Join(" ", _novas); _novas.Clear(); return s; }

    const int EsperaAlvoMs = 5000;
    string? Refazer(Rotina q, Action feito, CancellationToken ct)
    {
        int grupo = -1, l = GetSystemMetrics(0), a = GetSystemMetrics(1);
        foreach (var p in q.Passos)
        {
            if (grupo >= 0 && p.Volta != grupo) { ct.WaitHandle.WaitOne(110); olho.Olhar(1500, ct); } grupo = p.Volta;
            try
            {
                using var j = JsonDocument.Parse(p.Acao); var partes = Acoes.Ler(j.RootElement, new(p.L, p.A, l, a), cabine.Recursos).ToList(); long prazo = Environment.TickCount64 + EsperaAlvoMs;
                if (partes[0] is Clique c)
                {
                    Pt? onde;
                    while ((onde = Onde(c.Em, p, ct)) == null) { if (Environment.TickCount64 > prazo) return p.Nome.Length > 0 ? $"não achei \"{p.Nome}\"." : $"o que está na tela não é mais o {p.Processo}."; ct.ThrowIfCancellationRequested(); ct.WaitHandle.WaitOne(150); }
                    partes[0] = c with { Em = onde.Value };
                }
                else if (partes[0] is Teclas or Digitar or Traco or Rolar && p.Processo.Length > 0)
                    while (cabine.Trava.Programa(GetForegroundWindow()) != p.Processo) { if (Environment.TickCount64 > prazo) return $"o {p.Processo} não está na frente."; ct.ThrowIfCancellationRequested(); ct.WaitHandle.WaitOne(100); }
                cabine.Maos.Executar(partes, ct); feito();
            }
            catch (Recusado) { _negado = true; return ""; }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception or JsonException) { return e.Message; }
        }
        return null;
    }
    /// <summary>No mesmo lugar, se ainda é a mesma coisa; senão, onde ela estiver na janela. Botão sem nome só vale no mesmo programa.</summary>
    Pt? Onde(Pt antigo, Passo p, CancellationToken ct)
    {
        var ali = cabine.Trava.Ver(antigo, ct);
        if (p.Nome.Length == 0) return p.Processo.Length == 0 || ali != null && ali.Processo.Equals(p.Processo, StringComparison.OrdinalIgnoreCase) ? antigo : null;
        return ali != null && ali.Nome == p.Nome && ali.Tipo == p.Tipo ? antigo : cabine.Trava.Procurar(p.Nome, p.Tipo, ct);
    }

    // ---------- modelo de voz que controla direto ----------

    /// <summary>Executa uma chamada de "agir" vinda do modelo ao vivo, com coordenadas de 0 a 1000. Devolve o resultado em texto.</summary>
    public async Task<string> Direto(string argumentos)
    {
        if (Ocupado) return "Não feito: outra tarefa está em andamento.";
        Ocupado = true; _negado = false; Volatile.Write(ref _feitas, 0); Interlocked.Exchange(ref _primeira, 0);
        try
        {
            var r = new Rodada { Pedido = null, Decisao = Task.FromResult<Decisao>(new(null, "", "", 0)), Ponto = new(1000, 1000, GetSystemMetrics(0), GetSystemMetrics(1)) };
            string nome = Tr("Trabalhando"); cabine.Retornos.Clear();
            var leitor = new LeitorAcoes(n => nome = n, a => r.Fila.Add(a)); leitor.Alimentar(argumentos); r.Fila.CompleteAdding();
            int total = r.Fila.Count; string? erro = null;
            var fim = await cabine.Rodar(nome, async ct => { await cabine.LiberarFoco(ct); erro = await Task.Run(() => Executar(r, ct), ct); });
            return fim switch
            {
                Fim.Completo when erro == null => $"Feitas {_feitas} de {total}. {string.Join(". ", cabine.Retornos.ToArray())}",
                Fim.Completo when _negado => $"Feitas {_feitas} de {total}. O usuário não autorizou a ação {_feitas + 1}. Não tente de outro jeito.",
                Fim.Completo => $"Feitas {_feitas} de {total}. A ação {_feitas + 1} falhou: {erro}",
                Fim.Usuario => $"Feitas {_feitas} de {total}. O usuário assumiu o mouse; espere ele pedir.",
                _ => $"Feitas {_feitas} de {total}. O usuário mandou parar.",
            };
        }
        finally { Ocupado = false; }
    }

    // ---------- histórico ----------

    /// <summary>Tarefa longa: tira do histórico os passos antigos e deixa no lugar o que ele anotou. De muitos em muitos, para o cache do modelo valer entre uma poda e outra.</summary>
    void Resumir()
    {
        const string chamada = "{\"type\":\"function_call\"", resposta = "{\"type\":\"function_call_output\""; int n = _historico.Skip(_inicio).Count(i => i.Json.StartsWith(chamada + ",")); if (n <= MaxChamadas) return;
        int tirar = n - Ficam; var fica = new List<Item>(); bool dentro = true;
        for (int i = _inicio; i < _historico.Count; i++)
        {
            var j = _historico[i].Json;
            if (dentro && j.StartsWith(chamada + ",")) { tirar--; continue; }
            if (dentro && j.StartsWith(resposta)) { if (tirar == 0) dentro = false; continue; }
            if (dentro && (_historico[i].Imagem || j.Contains("\"text\":\"[Snapdive]"))) continue;      // telas e avisos antigos; o que o usuário disse fica
            fica.Add(_historico[i]);
        }
        int depois = fica.FindIndex(i => i.Json.StartsWith(chamada + ",") || i.Imagem); if (depois < 0) depois = fica.Count;
        fica.Insert(depois, new(Cerebro.Fala($"[Snapdive] Os passos antigos desta tarefa saíram daqui para caber. {(_notas.Count > 0 ? "O que você anotou: " + string.Join(" | ", _notas) : "Você não anotou nada deles.")}")));
        _historico.RemoveRange(_inicio, _historico.Count - _inicio); _historico.AddRange(fica);
    }

    /// <summary>Joga fora várias imagens antigas de uma vez, para o cache do modelo valer entre uma poda e outra.</summary>
    void Podar(int maximo = MaxImagens)
    {
        int n = _historico.Count(i => i.Imagem);
        if (n <= maximo) return;
        int tirar = maximo == 0 ? n : n - maximo / 3;
        for (int i = 0; i < _historico.Count && tirar > 0; i++)
            if (_historico[i].Imagem) { _historico[i] = new(Cerebro.Fala("[Snapdive] (imagem antiga da tela removida)")); tirar--; }
    }

    /// <summary>Entre tarefas ficam só textos recentes, cortados no começo de um pedido para nenhum resultado ficar sem a chamada.</summary>
    void Enxugar()
    {
        Podar(0);
        _historico.RemoveAll(i => i.Json == Removida);
        int corte = Math.Max(0, _historico.Count - 30);
        while (corte > 0 && corte < _historico.Count && _historico[corte].Json.Contains("\"type\":\"function_call_output\"")) corte++;
        _historico.RemoveRange(0, corte);
    }
    static readonly string Removida = Cerebro.Fala("[Snapdive] (imagem antiga da tela removida)");
}
