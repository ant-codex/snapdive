using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using Snapdive.Interface;
using Snapdive.Motor;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
namespace Snapdive.Modelos;

public enum Final { Feito, Pergunta, Parado, Falhou, Limite, Negado, Descanso }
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
        public void Dispose()
        {
            try { Cts.Cancel(); } catch (ObjectDisposedException) { }
            Decisao.ContinueWith(t => { _ = t.Exception; Cts.Dispose(); }, TaskScheduler.Default);
        }
    }

    readonly List<Item> _historico = [];
    readonly List<string> _novas = [], _notas = [];
    int _inicio;
    Rodada? _ensaio;
    CancellationTokenSource? _volta;
    int _feitas;
    long _primeira;
    volatile bool _negado;

    public bool Ocupado { get; private set; }
    /// <summary>Instante (Stopwatch) da primeira ação da tarefa atual, ou 0.</summary>
    public long PrimeiraAcao => Interlocked.Read(ref _primeira);
    public int Voltas { get; private set; }
    public event Action<string>? Comecou;
    public event Action<string, Pt?>? Falou;

    Dispatcher Interface => cabine.Barra.Dispatcher;

    // ---------- pedidos ----------

    /// <summary>Começa a pensar num pedido que talvez venha. Nada é executado até Cumprir receber o mesmo texto.</summary>
    public void Adiantar(string pedido)
    {
        if (Ocupado || _ensaio?.Pedido == pedido) return;
        Esquecer();
        _ensaio = Pensar(pedido, [.. _historico, new(Cerebro.Fala(pedido))]);
    }
    /// <summary>Avalia o que o microfone ouviu sem tocar em nada: falso se não era com o Snapdive. A decisão já pronta fica para o Cumprir usar.</summary>
    public async Task<bool> Vale(string pedido)
    {
        Adiantar(pedido);
        if (_ensaio is not { } r || r.Pedido != pedido) return true;
        await Task.WhenAny(r.Decisao, r.Agiu.Task);
        if (r.Agiu.Task.IsCompleted) return true;
        if (!r.Decisao.IsCompletedSuccessfully) return !r.Decisao.IsCanceled;      // falha do modelo: o Cumprir tenta de novo e mostra o motivo
        var d = r.Decisao.Result; if (d.Chamada == null) return d.Texto.Trim().Length > 0;
        try { using var j = JsonDocument.Parse(d.Argumentos); var a = j.RootElement; string Ler(string n) => a.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : ""; return Ler("falar").Length > 0 || Ler("situacao") is "perguntar" or "encerrar"; }
        catch (JsonException) { return true; }
    }
    public void Esquecer() { _ensaio?.Dispose(); _ensaio = null; }
    /// <summary>Conversa nova: outro serviço não entende os identificadores do anterior.</summary>
    public void Recomecar() { Esquecer(); if (!Ocupado) { _historico.Clear(); _notas.Clear(); } }

    /// <summary>Correção ou complemento no meio da tarefa. Se nada foi feito nesta volta, ela recomeça já com o texto novo.</summary>
    public void Acrescentar(string texto)
    {
        _novas.Add(texto);
        if (Volatile.Read(ref _feitas) == 0) try { _volta?.Cancel(); } catch (ObjectDisposedException) { }
        cabine.Retomar();
    }

    public async Task<Desfecho> Cumprir(string pedido)
    {
        if (Ocupado) throw new InvalidOperationException("Já há uma tarefa.");
        Ocupado = true; Voltas = 0; Interlocked.Exchange(ref _primeira, 0); _novas.Clear(); cabine.Trava.NovaTarefa(); cabine.NovoAssunto(); cabine.NovaPasta();
        try
        {
            Enxugar(); if (_notas.Count > 0) { _historico.Add(new(Cerebro.Fala("[Snapdive] O que você anotou na tarefa anterior: " + string.Join(" | ", _notas)))); _notas.Clear(); }
            _inicio = _historico.Count; _historico.Add(new(Cerebro.Fala(pedido)));
            string nome = Tr("Pensando");
            for (int retomadas = 0; ; retomadas++)
            {
                Desfecho? d = null; string? bloqueio = null;
                var fim = await cabine.Rodar(nome, async ct =>
                {
                    if (await cabine.LiberarFoco(ct)) { }
                    GetCursorPos(out var antes);
                    try { d = await Voltear(pedido, n => nome = n, ct); }
                    catch (FalhaModelo f) { d = new(f.Limite ? Final.Limite : Final.Falhou, f.Message); }
                    catch (InvalidOperationException e) { bloqueio = e.Message; }
                    Maos.Mover(new(antes.X, antes.Y));
                });
                if (fim == Fim.Completo && d != null)
                {
                    if (_novas.Count > 0 && d.Final is Final.Feito or Final.Pergunta) continue;      // chegou pedido novo enquanto a tarefa fechava
                    return d;
                }
                if (fim == Fim.Usuario && _negado && _novas.Count == 0) return Negou();      // disse não e seguiu usando o mouse: não retoma
                if (fim == Fim.Usuario && retomadas < MaxRetomadas && await cabine.Pausa)
                {
                    _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário usou o mouse ou o teclado no meio. Olhe a tela de novo e continue de onde parou.")));
                    continue;
                }
                if (fim is Fim.Parado or Fim.Usuario) { _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário mandou parar. Essa tarefa acabou."))); return new(Final.Parado, ""); }
                return new(Final.Falhou, bloqueio ?? (fim == Fim.Ocupado ? Tr("Espere eu terminar o que estou fazendo.") : Tr("Não consegui continuar.")));
            }
        }
        finally { Esquecer(); _novas.Clear(); _volta = null; Ocupado = false; }
    }

    Desfecho Negou()
    {
        _historico.Add(new(Cerebro.Fala("[Snapdive] O usuário não autorizou. Essa tarefa acabou.")));
        return new(Final.Negado, cabine.SemResposta ? Tr("Ninguém respondeu, então não fiz.") : Tr("Certo, não fiz."));
    }

    // ---------- o ciclo ----------

    async Task<Desfecho> Voltear(string pedido, Action<string> aoNome, CancellationToken ct)
    {
        int erros = 0, quedas = 0; (string Acoes, byte[] Tela)? ultimo = null; int iguais = 0;
        while (true)
        {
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
                if (a.TryGetProperty("onde", out var o) && o.ValueKind == JsonValueKind.Array && o.GetArrayLength() == 2 && o[0].ValueKind == JsonValueKind.Number && o[1].ValueKind == JsonValueKind.Number) try { onde = r.Ponto.Em(o[0].GetDouble(), o[1].GetDouble()); } catch (ArgumentException) { }
                total = a.TryGetProperty("acoes", out var l) && l.ValueKind == JsonValueKind.Array ? l.GetArrayLength() : 0; if (total > 0) fez = l.GetRawText();
                if (a.TryGetProperty("anotar", out var nt) && nt.ValueKind == JsonValueKind.String && nt.GetString()!.Trim() is { Length: > 0 } nota) { _notas.Add(nota.Length > 1500 ? nota[..1500] : nota); if (_notas.Count > 80) _notas.RemoveAt(0); }
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException) { throw new FalhaModelo(Tr("O modelo mandou uma resposta que não entendi.")); }
            _historico.Add(new(Cerebro.Chamou(d)));
            var conta = new StringBuilder(); while (cabine.Retornos.TryDequeue(out var dito)) conta.Append(' ').Append(dito).Append('.');
            bool esperou = fez.Contains("ate_mudar"); if (!esperou && ultimo is { } u && u.Acoes == fez && r.Resumo != null && !Quadro.Mudou(u.Tela, r.Resumo)) iguais++; else iguais = 0;
            if (r.Resumo != null) ultimo = (fez, r.Resumo); if (iguais == 3) conta.Append(" Você repetiu o mesmo passo e a tela não mudou: tente outro caminho ou pergunte.");
            _historico.Add(new(Cerebro.Resultado(d.Chamada, (erro == null ? $"Feitas {_feitas} de {total}." : $"Feitas {_feitas} de {total}. A ação {_feitas + 1} falhou: {erro} As seguintes não foram feitas.") + conta)));

            if (_negado)
            {
                if (_novas.Count > 0) continue;                     // "não, faz assim": segue com a correção
                return Negou();
            }
            erros = erro == null ? 0 : erros + 1;
            if (erros >= MaxErros) return new(Final.Falhou, "Não consegui: " + erro);
            if (_novas.Count == 0)
            {
                if (situacao == "perguntar") return new(Final.Pergunta, falar.Length > 0 ? falar : Tr("Posso continuar?"), onde);
                if (situacao == "encerrar" && erro == null) return new(Final.Descanso, falar);
                if (situacao == "feito" && erro == null) return new(Final.Feito, falar, onde);
            }
            if (iguais >= MaxIguais) return new(Final.Falhou, Tr("Parei: repeti o mesmo passo {0} vezes e a tela não mudou.", iguais));
            if (falar.Length > 0) Falou?.Invoke(falar, onde);
            await Task.Delay(total == 0 ? 500 : 110, ct);          // tempo para a tela reagir antes de olhar
        }
    }

    /// <summary>O que ele já desenhou, com nome e lugar, para poder corrigir um só.</summary>
    string Desenhos(double e) => cabine.Lousa.Vazia ? "" : " Seus desenhos: " + string.Join("; ", Interface.Invoke(cabine.Lousa.Lista).Select(d => $"{(d.Nome.Length > 0 ? d.Nome : "sem nome")} de {d.Px.X * e:0},{d.Px.Y * e:0} a {d.Px.D * e:0},{d.Px.B * e:0}")) + ".";

    Rodada Pensar(string? pedido, List<Item> itens)
    {
        var r = new Rodada { Pedido = pedido }; var ct = r.Cts.Token; var quem = cerebro(); cabine.Trava.Acordar();
        r.Decisao = Task.Run(async () =>
        {
            try
            {
                var limpa = olho.Olhar(700, ct); r.Resumo = limpa.Resumo(); var q = cabine.ComDesenhos(limpa);
                double e = Math.Min(1, 1920.0 / q.Largura); int w = (int)(q.Largura * e), h = (int)(q.Altura * e);
                r.Ponto = new(w, h, q.Largura, q.Altura);
                r.Tela = new(Cerebro.Tela($"[Snapdive] Tela agora, {w}x{h}. Janela em foco: {JsonSerializer.Serialize(Titulo(GetForegroundWindow()))}{Desenhos(e)}", q.Jpeg(72, e)), true);
                return await quem.Pensar([.. itens.Append(r.Tela).Select(i => i.Json)], n => { r.Nome = n; r.AoNome?.Invoke(n); }, a => { r.Fila.Add(a, ct); r.Agiu.TrySetResult(); }, ct);
            }
            finally { r.Fila.CompleteAdding(); }
        }, ct);
        if (r.Decisao.IsCanceled) r.Fila.CompleteAdding();
        return r;
    }

    /// <summary>Roda fora da interface. Devolve o motivo se uma ação falhar; as ações depois dela são descartadas.</summary>
    string? Executar(Rodada r, CancellationToken ct)
    {
        IEnumerable<Acao> Fluxo()
        {
            foreach (var a in r.Fila.GetConsumingEnumerable(ct))
            {
                using var j = JsonDocument.Parse(a);
                var partes = Acoes.Ler(j.RootElement, r.Ponto, cabine.Recursos);
                Interlocked.CompareExchange(ref _primeira, Stopwatch.GetTimestamp(), 0);
                foreach (var acao in partes) yield return acao;
                Interlocked.Increment(ref _feitas);
            }
        }
        try { cabine.Maos.Executar(Fluxo(), ct); return null; }
        catch (Recusado e) { _negado = true; return e.Message; }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception or JsonException) { return e.Message; }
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
            string nome = Tr("Trabalhando");
            var leitor = new LeitorAcoes(n => nome = n, a => r.Fila.Add(a)); leitor.Alimentar(argumentos); r.Fila.CompleteAdding();
            int total = r.Fila.Count; string? erro = null;
            var fim = await cabine.Rodar(nome, async ct => { await cabine.LiberarFoco(ct); erro = await Task.Run(() => Executar(r, ct), ct); });
            return fim switch
            {
                Fim.Completo when erro == null => $"Feitas {_feitas} de {total}.",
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
