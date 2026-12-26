using System.IO;
using System.Net.Http;
using System.Text.Json;
using Snapdive.Interface;
using Snapdive.Seguranca;
namespace Snapdive.Modelos;

/// <summary>As conexões da pessoa: uma credencial cifrada por serviço, e o cérebro da que estiver escolhida.</summary>
public sealed class Contas : IDisposable
{
    readonly Dictionary<string, Chave> _chaves = []; readonly Dictionary<string, Rede> _redes = []; readonly Dictionary<string, Programa> _programas = [];
    public ContaChatGPT ChatGPT { get; }
    /// <summary>Modelos que o plano da pessoa no ChatGPT oferece: os rápidos primeiro, o resto na ordem da OpenAI.</summary>
    public IReadOnlyList<Receita> DoPlano { get; private set; } = [];
    public bool Simulado { get; }

    /// <param name="pasta">Nula: nada vai para o disco.</param>
    public Contas(string? pasta, int? portaSimulador = null)
    {
        Simulado = portaSimulador != null; string? Em(string n) => pasta == null ? null : Path.Combine(pasta, n);
        if (pasta != null) new Chave(Em("chave-nvidia.bin")).Apagar();      // a conexão com a NVIDIA saiu na 1.4: a chave dela não fica no disco
        ChatGPT = new(new Chave(Em("chatgpt.bin")), portaSimulador);
        foreach (var s in Servico.Todos)
        {
            if (s.Id == "chatgpt") { _redes[s.Id] = new(s, () => ChatGPT.Acesso, portaSimulador) { Antes = ChatGPT.Renovar }; continue; }
            if (s.Conta) { _redes[s.Id] = new(s, () => null, portaSimulador); _programas[s.Id] = s.Id == "antigravity" ? new ProgramaAntigravity(pasta, portaSimulador) : new ProgramaClaude(pasta, portaSimulador); continue; }
            var c = _chaves[s.Id] = new(Em(s.Id == "openrouter" ? "chave.bin" : $"chave-{s.Id}.bin")); _redes[s.Id] = new(s, c.Ler, portaSimulador);
        }
    }
    public static string Pasta => Path.GetDirectoryName(Config.Padrao)!;

    /// <summary>O programa oficial desta conexão, se ela for por conta.</summary>
    public Programa? Programa(string id) => _programas.GetValueOrDefault(id);
    public Rede Rede(string id) => _redes[id];
    /// <summary>A voz só existe pelo OpenRouter.</summary>
    public Rede Voz => _redes["openrouter"];
    public bool TemVoz => Tem("openrouter");
    public bool Tem(string id) => id == "chatgpt" ? ChatGPT.Dentro : _programas.TryGetValue(id, out var p) ? p.Dentro : _chaves[id].Ler() != null;
    public void Guardar(string id, string chave) => _chaves[id].Guardar(chave);
    public void Apagar(string id) => _chaves[id].Apagar();

    public IReadOnlyList<Receita> Modelos(string id) => id == "chatgpt" ? DoPlano : Receita.Todas[id];
    public Receita? Atual(Config c) { var m = Modelos(c.Conexao); var id = c.ModeloDe(c.Conexao); return m.FirstOrDefault(r => r.Id == id) ?? m.FirstOrDefault(); }

    public Cerebro Cerebro(Config c, Caixa caixa)
    {
        var jeito = c.Personalidade; var rede = Rede(c.Conexao);
        if (c.Conexao == "chatgpt") return new CerebroResponses(rede, Atual(c), caixa, jeito, async ct => { await CarregarPlano(ct); return Atual(c) ?? throw new FalhaModelo(Tr("O seu plano do ChatGPT não ofereceu nenhum modelo.")); });
        var r = Atual(c)!; if (_programas.TryGetValue(c.Conexao, out var p)) return new CerebroPrograma(p, rede, r, caixa, jeito);
        return c.Conexao == "claude" ? new CerebroClaude(rede, r, caixa, jeito) : new CerebroResponses(rede, r, caixa, jeito);
    }

    /// <summary>Pergunta à OpenAI quais modelos o plano oferece.</summary>
    public async Task CarregarPlano(CancellationToken ct)
    {
        if (!ChatGPT.Dentro || DoPlano.Count > 0) return;
        using var r = await Rede("chatgpt").Enviar(HttpMethod.Get, "v1/models", null, ct); var l = new List<Receita>();
        try
        {
            using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct)); static string T(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            foreach (var m in j.RootElement.GetProperty("models").EnumerateArray()) if (T(m, "visibility") == "list" && T(m, "slug") is { Length: > 0 } s) l.Add(new(s, T(m, "display_name") is { Length: > 0 } n ? n : s, s, s.Contains("luna") ? "none" : "low", null, 0));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { throw new FalhaModelo(Tr("Não entendi a lista de modelos do ChatGPT.")); }
        DoPlano = [.. l.OrderBy(r => r.Esforco != "none")];      // os Luna na frente: respondem em 1,6 s, contra 3 a 4 s dos outros (26/12/2026)
    }
    public async Task<bool> SairDoChatGPT() { DoPlano = []; return await ChatGPT.Sair(); }

    public void Dispose() { foreach (var p in _programas.Values) p.Dispose(); foreach (var r in _redes.Values) r.Dispose(); ChatGPT.Dispose(); }
}
