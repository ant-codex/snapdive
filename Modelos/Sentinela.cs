using System.Diagnostics;
using Snapdive.Motor;
namespace Snapdive.Modelos;

/// <summary>O que acompanhar na tela.</summary>
/// <param name="Cada">Segundos, no mínimo, entre uma consulta ao cérebro e outra.</param>
/// <param name="Movimento">Junta as fotos do intervalo numa folha, para contar repetições ou entender um gesto.</param>
/// <param name="Onde">Só esta parte da tela conta como mudança. Nula: a tela toda.</param>
public sealed record Vigilia(string Oque, double Cada, bool Movimento, Area? Onde)
{
    /// <summary>O app conta as repetições sozinho e escreve o total no desenho com este nome.</summary>
    public string? Contar { get; init; }
    /// <summary>Meta da contagem: chama o cérebro ao chegar.</summary>
    public int? Ate { get; init; }
}

/// <summary>Olha a tela o tempo todo, sem gastar nada, e avisa quando ela muda. Continua olhando enquanto o cérebro pensa.</summary>
sealed class Sentinela : IDisposable
{
    const int MaxFotos = 16, LarguraFoto = 320, Colunas = 4; internal static TimeSpan SemNada = TimeSpan.FromMinutes(20);
    readonly Lock _um = new(); readonly CancellationTokenSource _fim = new(); readonly Olho _olho; readonly List<(long Ms, Quadro Q)> _fotos = [];
    readonly Stopwatch _r = Stopwatch.StartNew(); byte[]? _base, _atual; long _desde = -1, _olhada = -60000, _ultima; bool _parada;
    public Vigilia Vigilia { get; set; }
    /// <summary>O combinado mudou só no texto: dá para seguir com os mesmos olhos.</summary>
    public bool Serve(Vigilia v) => Vigilia with { Oque = "", Ate = null } == v with { Oque = "", Ate = null };
    readonly Contador? _conta; int _mostrado; bool _avisou, _pausou;
    /// <summary>Repetições contadas até agora. Nulo se não está contando.</summary>
    public int? Total => _conta?.Total;
    public event Action<int>? Contou;

    public Sentinela(Olho olho, Vigilia v, int inicio = 0) { (_olho, Vigilia, _mostrado) = (olho, v, inicio); if (v.Contar != null) _conta = new() { Inicio = inicio }; _ = Task.Run(Rondar); }

    async Task Rondar()
    {
        int passo = _conta != null ? 80 : Vigilia.Movimento ? 200 : 300;
        while (!_fim.IsCancellationRequested)
        {
            long t = _r.ElapsedMilliseconds;
            try
            {
                var q = _olho.Olhar(0, _fim.Token); var s = q.Resumo(Vigilia.Onde); var foto = Vigilia.Movimento ? q.Reduzir(Vigilia.Onde, LarguraFoto) : null;
                lock (_um)
                {
                    _parada = _atual != null && !Quadro.Mudou(_atual, s); _atual = s; _base ??= s;
                    if (!Quadro.Mudou(_base, s)) _desde = -1; else if (_desde < 0) _desde = _ultima = t;
                    if (foto != null) { _fotos.Add((t, foto)); if (_fotos.Count > 60) _fotos.RemoveAt(0); }
                }
                if (_conta != null)
                {
                    _conta.Ver(t, Contador.Olhar(q, Vigilia.Onde)); int n = _conta.Total; if (n != _mostrado) { _mostrado = n; Contou?.Invoke(n); }
                }
            }
            catch (InvalidOperationException) { }                   // tela de senha do Windows: tenta de novo
            catch (OperationCanceledException) { return; }
            await Task.Delay((int)Math.Max(20, passo - (_r.ElapsedMilliseconds - t))).ConfigureAwait(false);
        }
    }

    /// <summary>Por que chamou, quando está contando.</summary>
    public string Motivo { get; private set; } = "";
    /// <summary>Volta quando algo mudou e assentou, ou segue mudando. Falso se nada mudou por muito tempo.</summary>
    public async Task<bool> Esperar(CancellationToken ct)
    {
        while (true)
        {
            lock (_um)
            {
                long agora = _r.ElapsedMilliseconds;
                if (_conta != null)
                {
                    if (_conta.Mexendo) _pausou = false;
                    if (Vigilia.Ate is { } meta && _conta.Total >= meta) { if (!_avisou) { _avisou = true; Motivo = $"O app contou {_conta.Total} e chegou na meta."; return true; } }
                    else { _avisou = false; if (!_pausou && !_conta.Mexendo && _conta.Total > 0) { _pausou = true; Motivo = $"O app contou {_conta.Total} até aqui e o movimento parou."; return true; } }
                    if (agora - _ultima > SemNada.TotalMilliseconds) return false; goto dorme;
                }
                if (_desde >= 0 && agora - _olhada >= Vigilia.Cada * 1000 && (Vigilia.Movimento || _parada || agora - _desde > 1200)) return true;
                if (agora - _ultima > SemNada.TotalMilliseconds) return false;
            }
            dorme: await Task.Delay(80, ct);
        }
    }

    /// <summary>O cérebro vai olhar agora: a partir daqui, mudança é em relação a esta tela. Devolve a folha de fotos desde a última olhada.</summary>
    public (Quadro Folha, int Fotos, double Segundos)? Olhou()
    {
        List<(long Ms, Quadro Q)> l; lock (_um) { _base = _atual; _desde = -1; _olhada = _ultima = _r.ElapsedMilliseconds; l = [.. _fotos]; if (_fotos.Count > 1) _fotos.RemoveRange(0, _fotos.Count - 1); }
        if (l.Count < 3) return null;
        if (l.Count > MaxFotos) l = [.. Enumerable.Range(0, MaxFotos).Select(i => l[i * (l.Count - 1) / (MaxFotos - 1)])];
        int w = l[0].Q.Largura, h = l[0].Q.Altura, linhas = (l.Count + Colunas - 1) / Colunas, passo = (w + 4) * Colunas * 4; var b = new byte[passo * (h + 4) * linhas];
        for (int i = 0; i < l.Count; i++) for (int y = 0; y < h; y++) Buffer.BlockCopy(l[i].Q.Bgra, y * l[i].Q.Passo, b, (i / Colunas * (h + 4) + y) * passo + i % Colunas * (w + 4) * 4, w * 4);
        return (new(passo / 4, (h + 4) * linhas, passo, b), l.Count, (l[^1].Ms - l[0].Ms) / 1000.0);
    }

    public void Dispose() => _fim.Cancel();
}
