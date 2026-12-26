using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Snapdive.Modelos;

/// <summary>"Entrar com ChatGPT", o caminho oficial da OpenAI para apps: OAuth no navegador, com PKCE. O app nunca vê a sua senha.</summary>
public sealed class ContaChatGPT : IDisposable
{
    const string Recurso = "https://api.openai.com/v1", Primeiro = "dynamic_agent_client", Uso = "chatgpt.tokens.use.direct";
    sealed class Dados { public string Host { get; set; } = "urn:uuid:" + Guid.NewGuid(); public string? Cliente { get; set; } public string? Acesso { get; set; } public string? Renova { get; set; } public string? Identidade { get; set; } public DateTime Vence { get; set; } }

    readonly Chave _cofre; readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) }; readonly SemaphoreSlim _um = new(1, 1);
    readonly string _emissor, _autorizar, _token, _revogar, _chaves; Dados _d;
    /// <summary>Abre a página de entrada. O teste troca por um navegador de mentira.</summary>
    internal Action<string> Navegador { get; set; } = u => Process.Start(new ProcessStartInfo(u) { UseShellExecute = true })?.Dispose();

    public ContaChatGPT(Chave cofre, int? portaSimulador = null)
    {
        _cofre = cofre; string b = portaSimulador is { } p ? $"http://127.0.0.1:{p}/entrada" : "https://auth.openai.com";
        (_emissor, _autorizar, _token, _revogar, _chaves) = (b, b + "/api/accounts/authorize", b + "/api/accounts/oauth/token", b + "/api/accounts/oauth/revoke", b + "/.well-known/jwks.json");
        try { _d = cofre.Ler() is { } s ? JsonSerializer.Deserialize<Dados>(s) ?? new() : new(); } catch (JsonException) { _d = new(); }
    }

    public bool Dentro => _d.Renova != null;
    public string? Acesso => _d.Acesso;
    void Guardar() => _cofre.Guardar(JsonSerializer.Serialize(_d));

    static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    static byte[] DeB64(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '=')); }
    static string Sorteio() => B64(RandomNumberGenerator.GetBytes(32));

    /// <summary>Abre o navegador e espera você entrar. Lança FalhaModelo com o motivo se não der.</summary>
    public async Task Entrar(CancellationToken ct)
    {
        var t = new TcpListener(IPAddress.Loopback, 0); t.Start(); int porta = ((IPEndPoint)t.LocalEndpoint).Port; t.Stop();
        using var ouvinte = new HttpListener(); ouvinte.Prefixes.Add($"http://127.0.0.1:{porta}/"); ouvinte.Start();
        string volta = $"http://127.0.0.1:{porta}/auth/callback", estado = Sorteio(), nonce = Sorteio(), verificador = Sorteio(), cliente = _d.Cliente ?? Primeiro;
        var q = new Dictionary<string, string>
        {
            ["client_id"] = cliente, ["ext_agent_host_id"] = _d.Host, ["response_type"] = "code", ["redirect_uri"] = volta, ["scope"] = "openid profile email offline_access resource.invoke " + Uso,
            ["resource"] = Recurso, ["state"] = estado, ["nonce"] = nonce, ["code_challenge"] = B64(SHA256.HashData(Encoding.ASCII.GetBytes(verificador))), ["code_challenge_method"] = "S256",
        };
        if (_d.Cliente == null) q["agent_name_hint"] = "Snapdive"; else if (_d.Identidade != null) q["id_token_hint"] = _d.Identidade;
        Guardar(); Navegador(_autorizar + "?" + string.Join('&', q.Select(p => p.Key + "=" + Uri.EscapeDataString(p.Value))));

        using var liga = ct.Register(ouvinte.Stop); string codigo;
        while (true)
        {
            HttpListenerContext c;
            try { c = await ouvinte.GetContextAsync(); } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) { throw new FalhaModelo(Tr("A entrada no ChatGPT não terminou.")); }
            var r = c.Request; if (r.Url!.AbsolutePath != "/auth/callback") { c.Response.StatusCode = 404; c.Response.Close(); continue; }
            string? erro = r.QueryString["error"], cod = r.QueryString["code"], quem = r.QueryString["client_id"], iss = r.QueryString["iss"];
            bool meu = r.QueryString["state"] == estado && (iss == null || iss == _emissor);
            if (!meu) { await Pagina(c, Tr("Esta página não veio do pedido que o Snapdive fez. Tente de novo pelo menu.")); continue; }
            if (erro != null || cod == null) { await Pagina(c, Tr("A entrada foi cancelada. Pode fechar esta aba.")); throw new FalhaModelo(Tr("A entrada no ChatGPT foi cancelada.")); }
            if (cliente == Primeiro) { if (quem is not { Length: > 0 } || quem == Primeiro) { await Pagina(c, Tr("Faltou um dado na resposta. Tente de novo.")); throw new FalhaModelo(Tr("O ChatGPT não terminou o cadastro do app.")); } cliente = quem; }
            else if (quem != null && quem != cliente) { await Pagina(c, Tr("A resposta veio para outro app.")); throw new FalhaModelo(Tr("O ChatGPT respondeu para outro app.")); }
            await Pagina(c, Tr("Pronto, o Snapdive está conectado. Pode fechar esta aba.")); codigo = cod; break;
        }

        using var j = await Trocar(new() { ["grant_type"] = "authorization_code", ["client_id"] = cliente, ["code"] = codigo, ["code_verifier"] = verificador, ["redirect_uri"] = volta, ["resource"] = Recurso }, ct);
        string id = Txt(j, "id_token") ?? throw new FalhaModelo(Tr("O ChatGPT não mandou a identidade.")), escopo = Txt(j, "scope") ?? "";
        await Validar(id, cliente, nonce, ct);
        if (!escopo.Split(' ').Contains(Uso)) throw new FalhaModelo(Tr("Faltou a permissão de usar o seu plano. Entre de novo e aceite."));
        if (Txt(j, "refresh_token") == null) throw new FalhaModelo(Tr("O ChatGPT não liberou o acesso contínuo. Entre de novo."));
        _d.Cliente = cliente; _d.Identidade = id; Anotar(j); Guardar();
    }

    static async Task Pagina(HttpListenerContext c, string texto)
    {
        c.Response.ContentType = "text/html; charset=utf-8"; c.Response.Headers["Referrer-Policy"] = "no-referrer"; c.Response.Headers["Cache-Control"] = "no-store";
        await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes($"<!doctype html><html lang={Atual.Id}><meta charset=utf-8><title>Snapdive</title><body style='font:17px Segoe UI,sans-serif;background:#2c2c2e;color:#f2f2f3;display:grid;place-items:center;height:95vh'><p>{WebUtility.HtmlEncode(texto)}"));
        c.Response.Close();
    }

    static string? Txt(JsonDocument j, string n) => j.RootElement.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    void Anotar(JsonDocument j)
    {
        _d.Acesso = Txt(j, "access_token") ?? throw new FalhaModelo(Tr("O ChatGPT não mandou o acesso.")); _d.Renova = Txt(j, "refresh_token") ?? _d.Renova;
        _d.Vence = DateTime.UtcNow.AddSeconds(j.RootElement.TryGetProperty("expires_in", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetDouble() : 600);
    }

    async Task<JsonDocument> Trocar(Dictionary<string, string> campos, CancellationToken ct)
    {
        HttpResponseMessage r;
        try { r = await _http.PostAsync(_token, new FormUrlEncodedContent(campos), ct); }
        catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException && !ct.IsCancellationRequested) { throw new FalhaModelo(Tr("Sem conexão com o ChatGPT."), tentarDeNovo: true); }
        using (r)
        {
            JsonDocument? j = null; try { j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct)); } catch (JsonException) { }
            if (r.IsSuccessStatusCode && j != null) return j;
            string erro = ""; if (j != null) { erro = Txt(j, "error") ?? (j.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("code", out var c) ? c.ToString() : ""); j.Dispose(); }
            if (erro is "invalid_grant" or "invalid_refresh_token" or "token_expired" || erro.StartsWith("refresh_token_")) { _d.Acesso = _d.Renova = null; Guardar(); throw new FalhaModelo(Tr("O ChatGPT pediu para entrar de novo. Abra o menu.")); }
            throw new FalhaModelo($"O ChatGPT recusou a entrada ({(int)r.StatusCode}{(erro.Length > 0 ? ", " + erro : "")}).", tentarDeNovo: (int)r.StatusCode >= 500);
        }
    }

    /// <summary>Confere a assinatura e os dados da identidade com as chaves públicas da OpenAI.</summary>
    async Task Validar(string id, string cliente, string nonce, CancellationToken ct)
    {
        try
        {
            var p = id.Split('.'); if (p.Length != 3) throw new FormatException();
            using var cab = JsonDocument.Parse(DeB64(p[0])); using var j = JsonDocument.Parse(DeB64(p[1])); using var ks = JsonDocument.Parse(await _http.GetStringAsync(_chaves, ct)); var d = j.RootElement;
            if (cab.RootElement.GetProperty("alg").GetString() != "RS256") throw new FormatException();
            var kid = cab.RootElement.GetProperty("kid").GetString(); var k = ks.RootElement.GetProperty("keys").EnumerateArray().First(x => x.GetProperty("kid").GetString() == kid);
            using var rsa = RSA.Create(new RSAParameters { Modulus = DeB64(k.GetProperty("n").GetString()!), Exponent = DeB64(k.GetProperty("e").GetString()!) });
            bool ok = rsa.VerifyData(Encoding.ASCII.GetBytes(p[0] + "." + p[1]), DeB64(p[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                && d.GetProperty("iss").GetString() == _emissor && d.GetProperty("nonce").GetString() == nonce && d.GetProperty("exp").GetDouble() > DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 60
                && (d.GetProperty("aud") is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray().Any(x => x.GetString() == cliente) : d.GetProperty("aud").GetString() == cliente);
            if (!ok) throw new FormatException();
        }
        catch (HttpRequestException) { throw new FalhaModelo(Tr("Sem conexão com o ChatGPT.")); }
        catch (Exception e) when (e is FormatException or JsonException or KeyNotFoundException or InvalidOperationException or CryptographicException) { throw new FalhaModelo(Tr("A identidade que voltou do ChatGPT não confere. Não salvei nada.")); }
    }

    /// <summary>Renova o acesso quando falta pouco. Uma renovação por vez: a chave de renovar muda a cada uso.</summary>
    public async Task Renovar(CancellationToken ct)
    {
        if (!Dentro || _d.Acesso != null && _d.Vence > DateTime.UtcNow.AddMinutes(2)) return;
        await _um.WaitAsync(ct);
        try
        {
            if (!Dentro || _d.Acesso != null && _d.Vence > DateTime.UtcNow.AddMinutes(2)) return;
            using var j = await Trocar(new() { ["grant_type"] = "refresh_token", ["client_id"] = _d.Cliente!, ["refresh_token"] = _d.Renova!, ["resource"] = Recurso }, CancellationToken.None);   // cancelar no meio perderia a chave nova
            Anotar(j); Guardar();
        }
        finally { _um.Release(); }
    }

    /// <summary>Sai da conta: cancela o acesso na OpenAI e apaga daqui. O cadastro do app fica, para a próxima entrada.</summary>
    public async Task<bool> Sair()
    {
        var (r, c) = (_d.Renova, _d.Cliente); _d.Acesso = _d.Renova = _d.Identidade = null; Guardar(); if (r == null || c == null) return true;
        try { using var x = await _http.PostAsync(_revogar, new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = r, ["token_type_hint"] = "refresh_token", ["client_id"] = c })); return x.IsSuccessStatusCode; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return false; }
    }

    public void Dispose() { _http.Dispose(); _um.Dispose(); }
}
