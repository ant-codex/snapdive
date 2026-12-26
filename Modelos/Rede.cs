using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Snapdive.Modelos;

/// <summary>Erro que vale mostrar ao usuário como está. Limite: falta saldo ou estourou a cota.</summary>
public sealed class FalhaModelo(string mensagem, bool limite = false, bool tentarDeNovo = false, TimeSpan? espera = null, bool talvezCobrado = false) : Exception(mensagem)
{
    public bool Limite => limite;
    public bool TentarDeNovo => tentarDeNovo;
    public TimeSpan? Espera => espera;
    /// <summary>O pedido saiu e não se sabe se foi cobrado.</summary>
    public bool TalvezCobrado => talvezCobrado;
}

/// <summary>Um segredo guardado em disco, cifrado pela conta do Windows (DPAPI). Só este usuário, neste PC, consegue abrir. Sem arquivo, fica só na memória.</summary>
public sealed class Chave(string? arquivo)
{
    static readonly byte[] Sal = "Piloto.Chave.1"u8.ToArray();      // não mudar: as chaves já salvas dependem dele
    readonly Lock _um = new();
    string? _valor;

    public string? Ler()
    {
        lock (_um)
        {
            if (_valor != null || arquivo == null) return _valor;
            try { return _valor = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(arquivo), Sal, DataProtectionScope.CurrentUser)); }
            catch (Exception e) when (e is IOException or CryptographicException or UnauthorizedAccessException) { return null; }
        }
    }

    public void Guardar(string v)
    {
        lock (_um)
        {
            if (arquivo != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
                File.WriteAllBytes(arquivo + ".novo", ProtectedData.Protect(Encoding.UTF8.GetBytes(v), Sal, DataProtectionScope.CurrentUser)); File.Move(arquivo + ".novo", arquivo, true);
            }
            _valor = v;
        }
    }

    public void Apagar() { lock (_um) { _valor = null; if (arquivo != null) File.Delete(arquivo); } }
}

/// <summary>Um serviço de modelos. Endereço fixo no código: nenhum pedido vai para outro lugar.</summary>
/// <param name="Curto">Uma linha para o menu.</param>
/// <param name="Aviso">O que você precisa saber antes de usar, ou vazio.</param>
public sealed record Servico(string Id, string Nome, string Curto, string Endereco, string PaginaDaChave, string Comeco, string Aviso = "")
{
    public static readonly Servico[] Todos =
    [
        new("chatgpt", "ChatGPT", TrDepois("Com a sua conta"), "https://api.openai.com/", "", ""),
        new("claude-conta", "Claude", TrDepois("Com a sua conta"), "https://claude.ai/", "https://code.claude.com/docs/en/overview", "",
            TrDepois("Usa o programa oficial Claude Code com o seu plano. A Anthropic não autoriza outros apps a usar o plano e pode limitar a conta. O caminho liberado é a chave.")) { Conta = true },
        new("antigravity", "Antigravity", TrDepois("Com a sua conta Google"), "https://antigravity.google/", "https://antigravity.google/", "",
            TrDepois("Usa o programa oficial do Google com o seu plano. O Google não confirmou que aceita isso em outros apps, e o limite do plano é quem manda.")) { Conta = true },
        new("claude", "Claude API", TrDepois("Chave da Anthropic"), "https://api.anthropic.com/", "https://platform.claude.com/settings/keys", "sk-ant-"),
        new("openrouter", "OpenRouter", TrDepois("Uma chave, com voz"), "https://openrouter.ai/api/", "https://openrouter.ai/settings/keys", "sk-or-"),
        new("nvidia", "NVIDIA Nemotron", TrDepois("Chave grátis da NVIDIA"), "https://integrate.api.nvidia.com/", "https://build.nvidia.com/settings/api-keys", "nvapi-",
            TrDepois("A NVIDIA registra o que recebe no acesso grátis, e isso inclui a imagem da sua tela. Não use com nada particular.")),
    ];
    public static Servico Achar(string id) => Todos.FirstOrDefault(s => s.Id == id) ?? Todos.First(s => s.Id == "openrouter");
    /// <summary>Entra com a conta da pessoa pelo programa oficial, em vez de uma chave. "PaginaDaChave" é onde se baixa o programa.</summary>
    public bool Conta { get; init; }
}

/// <summary>Conversa HTTP com um serviço, com a credencial dele.</summary>
public sealed class Rede : IDisposable
{
    readonly HttpClient _http;
    readonly Func<string?> _chave;
    public Servico Servico { get; }
    public Uri Base { get; }
    public bool Simulado { get; }
    public string? Credencial => _chave();
    /// <summary>Roda antes de cada pedido: renova o acesso quando ele tem prazo.</summary>
    internal Func<CancellationToken, Task>? Antes { get; init; }

    public Rede(Servico servico, Func<string?> chave, int? portaSimulador = null)
    {
        (Servico, _chave, Simulado) = (servico, chave, portaSimulador != null);
        Base = new(portaSimulador is { } p ? $"http://127.0.0.1:{p}/{(servico.Id == "openrouter" ? "api" : servico.Id)}/" : servico.Endereco);
        _http = new(new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All, PooledConnectionIdleTimeout = TimeSpan.FromMinutes(4), ConnectTimeout = TimeSpan.FromSeconds(8), UseProxy = !Simulado }) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>Endereço da voz. Só o OpenRouter tem.</summary>
    public Uri Vivo(string modelo) => new((Simulado ? $"ws://127.0.0.1:{Base.Port}" : "wss://openrouter.ai") + "/api/alpha/realtime?model=" + modelo);

    void Assinar(HttpRequestMessage r, string? chave)
    {
        var c = chave ?? Credencial ?? throw new FalhaModelo(Servico.Id == "chatgpt" ? Tr("Entre na sua conta do ChatGPT pelo menu.") : Tr("Falta a chave: {0}.", Servico.Nome));
        if (Servico.Id == "claude") { r.Headers.Add("x-api-key", c); r.Headers.Add("anthropic-version", "2026-10-21"); }
        else r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", c);
    }

    public async Task<HttpResponseMessage> Enviar(HttpMethod metodo, string caminho, string? corpo, CancellationToken ct, string? chave = null, int prazoMs = 0)
    {
        if (Antes != null && chave == null) await Antes(ct);
        var req = new HttpRequestMessage(metodo, new Uri(Base, caminho)); Assinar(req, chave);
        if (corpo != null) { req.Content = new StringContent(corpo, Encoding.UTF8, "application/json"); req.Headers.Accept.ParseAdd("text/event-stream"); }
        HttpResponseMessage r;
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct); prazo.CancelAfter(Servico.Id == "nvidia" ? 10000 : prazoMs > 0 ? prazoMs : 30000);      // a NVIDIA fora do ar não responde nada
        try { r = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, prazo.Token); }
        catch (HttpRequestException) { throw new FalhaModelo(Tr("Sem conexão com {0}.", Servico.Nome), tentarDeNovo: true); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new FalhaModelo(Tr("{0} não respondeu a tempo.", Servico.Nome), tentarDeNovo: prazoMs > 0 && Servico.Id != "nvidia", talvezCobrado: true); }
        if (r.IsSuccessStatusCode) return r;
        using (r)
        {
            string detalhe = "", codigo = "";
            try { using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(prazo.Token)); (detalhe, codigo) = Explicar(j.RootElement); }
            catch (Exception e) when (e is JsonException or InvalidOperationException or HttpRequestException or IOException) { }
            throw Falha((int)r.StatusCode, detalhe, r.Headers.RetryAfter?.Delta, Servico, codigo);
        }
    }

    /// <summary>Texto e código do erro. Cada serviço põe num lugar: error.message, error, detail ou message.</summary>
    static (string Texto, string Codigo) Explicar(JsonElement j)
    {
        static string T(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        if (j.ValueKind == JsonValueKind.Object && j.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object) return (T(e, "message"), T(e, "code") is { Length: > 0 } c ? c : T(e, "type"));
        return (T(j, "error") is { Length: > 0 } s ? s : T(j, "detail") is { Length: > 0 } d ? d : T(j, "message"), T(j, "code"));
    }

    /// <summary>A conexão de voz só devolve o código. Repete o pedido como HTTP comum para ler o motivo da recusa.</summary>
    public async Task<string> Motivo(string modelo, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, new Uri(Base, "alpha/realtime?model=" + modelo)); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Credencial);
            req.Headers.Connection.Add("Upgrade"); req.Headers.Upgrade.ParseAdd("websocket"); req.Headers.Add("Sec-WebSocket-Version", "13"); req.Headers.Add("Sec-WebSocket-Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)));
            using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct); prazo.CancelAfter(5000);
            using var r = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, prazo.Token);
            if ((int)r.StatusCode < 400) return "";
            using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(prazo.Token)); return Explicar(j.RootElement).Texto;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IOException) { return ""; }
    }

    public static FalhaModelo Falha(int http, string detalhe, TimeSpan? espera = null, Servico? servico = null, string codigo = "")
    {
        var s = servico ?? Servico.Achar("openrouter"); bool plano = s.Id == "chatgpt";
        if (codigo.EndsWith("usage_limit_exceeded")) return new(Tr("O limite do seu plano do ChatGPT acabou por agora. Veja o uso pelo menu."), limite: true);
        if (codigo.EndsWith("user_not_eligible")) return new(Tr("Sua conta do ChatGPT não pode ser usada em outros apps."));
        if (http == 400 && detalhe.Contains("credit balance", StringComparison.OrdinalIgnoreCase)) return new(Tr("Sem saldo: {0}.", s.Nome), limite: true);
        if (http == 400 && detalhe.Contains("retention", StringComparison.OrdinalIgnoreCase)) return new(Tr("Este modelo exige guardar dados por 30 dias, e a sua conta não permite. Escolha outro no menu."));
        if (http == 503 && detalhe.Contains("screening", StringComparison.OrdinalIgnoreCase)) return new(Tr("A parte de imagem da NVIDIA está fora do ar agora. A sua chave está certa; use outra conexão por enquanto."));
        return http switch
        {
            401 when plano => new(Tr("O ChatGPT pediu para entrar de novo. Abra o menu.")),
            401 => new(Tr("{0} recusou a chave. Confira no menu.", s.Nome)),
            402 => new(Tr("Sem saldo: {0}.", s.Nome), limite: true),
            403 when detalhe.Contains("moderat", StringComparison.OrdinalIgnoreCase) => new(Tr("O OpenRouter não libera esta voz para a sua conta (regra de moderação). Escolha outra em Configurações.")),
            403 when plano => new(Tr("Sua conta do ChatGPT não tem acesso a isto.") + Curto(detalhe)),
            403 => new(Tr("Sua chave não tem acesso a este modelo.") + Curto(detalhe)),
            429 => new(Tr("Muitos pedidos seguidos. Tente daqui a pouco."), limite: true, tentarDeNovo: true, espera: espera),
            408 or >= 500 => new(Tr("O modelo está fora do ar agora."), tentarDeNovo: true, espera: espera),
            _ => new(Tr("{0} recusou o pedido ({1}).", s.Nome, http) + Curto(detalhe)),
        };
    }
    static string Curto(string s) => s.Length == 0 ? "" : " " + (s.Length > 160 ? s[..160] + "…" : s);

    /// <summary>Confere a chave sem gastar. Devolve quanto falta do limite dela, ou null se o serviço não diz.</summary>
    public async Task<double?> Conferir(string chave, CancellationToken ct)
    {
        switch (Servico.Id)
        {
            case "claude": using (await Enviar(HttpMethod.Get, "v1/models?limit=1", null, ct, chave)) return null;
            // a lista de modelos da NVIDIA abre sem chave: só um pedido de verdade prova que ela vale
            case "nvidia": using (await Enviar(HttpMethod.Post, "v1/chat/completions", $$"""{"model":"{{Receita.Todas["nvidia"][0].Modelo}}","messages":[{"role":"user","content":"oi"}],"max_tokens":1}""", ct, chave)) return null;
        }
        using var r = await Enviar(HttpMethod.Get, "v1/key", null, ct, chave);
        using var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
        return j.RootElement.GetProperty("data").TryGetProperty("limit_remaining", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    }

    /// <summary>Confere se o modelo está enxergando: na NVIDIA o texto pode funcionar com a imagem fora do ar. Devolve o motivo, ou nulo se está tudo bem.</summary>
    public async Task<string?> SemImagem(string chave, CancellationToken ct)
    {
        if (Servico.Id != "nvidia") return null; var foto = Convert.ToBase64String(new Motor.Quadro(64, 64, 256, new byte[64 * 256]).Jpeg());
        try { using (await Enviar(HttpMethod.Post, "v1/chat/completions", $$$"""{"model":"{{{Receita.Todas["nvidia"][0].Modelo}}}","messages":[{"role":"user","content":[{"type":"text","text":"oi"},{"type":"image_url","image_url":{"url":"data:image/jpeg;base64,{{{foto}}}"}}]}],"max_tokens":1}""", ct, chave)) return null; }
        catch (FalhaModelo f) { return f.Message; }
    }

    /// <summary>Deixa a conexão aberta para o primeiro pedido não pagar o aperto de mão.</summary>
    public async void Aquecer()
    {
        if (Credencial == null || Servico.Id == "nvidia") return;
        try { using var r = await Enviar(HttpMethod.Get, Servico.Id == "openrouter" ? "v1/key" : "v1/models", null, new CancellationTokenSource(8000).Token); }
        catch (Exception e) when (e is FalhaModelo or OperationCanceledException or JsonException or HttpRequestException or IOException) { }
    }

    public void Dispose() => _http.Dispose();
}
