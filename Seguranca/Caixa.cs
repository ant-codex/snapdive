using System.Globalization;
using System.IO;
using System.Text.Json;
using Snapdive.Interface;
using Snapdive.Modelos;
namespace Snapdive.Seguranca;

/// <summary>Soma o que foi gasto por dia, guarda em disco e recusa o próximo pedido quando ele passaria do limite. Pode ser usada de qualquer thread.</summary>
public sealed class Caixa
{
    readonly Lock _um = new();
    readonly string? _arquivo; readonly Config _config; readonly Func<DateTime> _agora;
    readonly SortedDictionary<string, double> _dias = new(StringComparer.Ordinal);
    readonly Dictionary<string, double> _ultimo = [];
    double _reservado, _sessao; long _salvo; string _avisado = "";

    /// <summary>Passou de 80% de um dos limites. Uma vez por dia; pode vir de outra thread.</summary>
    public event Action<string>? Avisou;
    /// <summary>O registro anterior estava estragado e foi guardado ao lado.</summary>
    public bool Recomecou { get; }

    /// <param name="arquivo">Nulo: só na memória, para o simulador não sujar o registro de verdade.</param>
    public Caixa(string? arquivo, Config config, Func<DateTime>? agora = null)
    {
        (_arquivo, _config, _agora) = (arquivo, config, agora ?? (() => DateTime.Now));
        if (arquivo == null || !File.Exists(arquivo)) return;
        try { foreach (var (d, v) in JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(arquivo)) ?? []) if (double.IsFinite(v) && v >= 0) _dias[d] = v; }
        catch (JsonException) { Recomecou = true; try { File.Copy(arquivo, arquivo + ".estragado", true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Recomecou = true; }
    }
    public static string Padrao => Path.Combine(Path.GetDirectoryName(Config.Padrao)!, "gasto.json");

    string Dia => _agora().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    double DoDia() => _dias.GetValueOrDefault(Dia);
    double DoMes() { var m = Dia[..8]; return _dias.Where(d => d.Key.StartsWith(m, StringComparison.Ordinal)).Sum(d => d.Value); }
    public double Hoje { get { lock (_um) return DoDia(); } }
    public double Mes { get { lock (_um) return DoMes(); } }
    public double Sessao { get { lock (_um) return _sessao; } }

    public static string Dolar(double v) => "US$ " + v.ToString("0.00", Cultura);

    string? Motivo(double mais)
    {
        const double folga = 1e-9;
        if (DoDia() + _reservado + mais > _config.LimiteDia + folga) return Tr("Limite de hoje: {0}. Mude em Configurações.", Dolar(_config.LimiteDia));
        if (DoMes() + _reservado + mais > _config.LimiteMes + folga) return Tr("Limite do mês: {0}. Mude em Configurações.", Dolar(_config.LimiteMes));
        return null;
    }
    /// <summary>Por que não dá para gastar mais isto agora, ou nulo se dá.</summary>
    public string? Impede(double mais) { lock (_um) return Motivo(mais); }

    /// <summary>Separa o valor provável de uma consulta antes de ela sair.</summary>
    public Reserva Reservar(string quem, double palpite)
    {
        lock (_um)
        {
            double v = _ultimo.TryGetValue(quem, out var u) ? u * 1.2 : palpite;
            if (Motivo(v) is { } m) throw new FalhaModelo(m, limite: true);
            _reservado += v;
            return new(this, quem, v);
        }
    }

    /// <summary>Soma (ou corrige) um valor já gasto.</summary>
    public void Somar(double v, bool salvarJa = true)
    {
        string? aviso = null;
        lock (_um)
        {
            _dias[Dia] = Math.Max(0, DoDia() + v); _sessao = Math.Max(0, _sessao + v);
            if (_avisado != Dia && (DoDia() >= 0.8 * _config.LimiteDia || DoMes() >= 0.8 * _config.LimiteMes)) { _avisado = Dia; aviso = DoDia() >= 0.8 * _config.LimiteDia ? Tr("Já foram {0} de {1} hoje", Dolar(DoDia()), Dolar(_config.LimiteDia)) : Tr("Já foram {0} de {1} no mês", Dolar(DoMes()), Dolar(_config.LimiteMes)); }
            if (salvarJa || Environment.TickCount64 - _salvo > 10000) Salvar();
        }
        if (aviso != null) Avisou?.Invoke(aviso);
    }

    public void Salvar()
    {
        lock (_um)
        {
            _salvo = Environment.TickCount64;
            if (_arquivo == null || _dias.Count == 0) return;
            while (_dias.Count > 400) _dias.Remove(_dias.First().Key);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
                File.WriteAllText(_arquivo + ".novo", JsonSerializer.Serialize(_dias)); File.Move(_arquivo + ".novo", _arquivo, true);   // troca inteira: queda de energia não estraga
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Termina em custo real, em nada (o pedido nem entrou) ou, na dúvida, no valor provável.</summary>
    public sealed class Reserva(Caixa caixa, string quem, double valor) : IDisposable
    {
        bool _fechada;
        public double Fechar(double? custo)
        {
            if (_fechada) return 0;
            _fechada = true; double v = custo ?? valor;
            lock (caixa._um) { caixa._reservado = Math.Max(0, caixa._reservado - valor); if (custo is > 0) caixa._ultimo[quem] = v; }
            if (v > 0) caixa.Somar(v);
            return v;
        }
        public void Soltar() => Fechar(0);
        public void Dispose() => Fechar(null);
    }
}
