using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using Snapdive.Modelos;
namespace Snapdive.Testes;

/// <summary>As outras conexões, imitadas pela documentação de cada serviço. Campo ou ordem fora da regra vira erro, como no serviço real.</summary>
public sealed partial class Simulador
{
    public const string SenhaClaude = "sk-ant-simulada", SenhaNvidia = "nvapi-simulada";
    /// <summary>Último serviço que respondeu.</summary>
    public string Servico { get; private set; } = "";
    public string Jeito { get; private set; } = "";
    /// <summary>Segundos de vida do acesso ao ChatGPT.</summary>
    public int VidaDoAcesso { get; set; } = 3600;
    public bool NegarEntrada { get; set; }
    /// <summary>Assina a identidade com outra chave, como um impostor faria.</summary>
    public bool Impostor { get; set; }
    public int Renovacoes, Entradas, Revogados;
    readonly RSA _rsa = RSA.Create(2048), _outra = RSA.Create(2048); string _acesso = "", _renova = "", _codigo = "", _desafio = "", _nonce = "", _cliente = "";

    static void Exige(bool ok, string m) { if (!ok) throw new FormatException(m); }
    static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Verdadeiro se o caminho era de uma destas conexões.</summary>
    async Task<bool> Outros(HttpListenerContext c)
    {
        var p = c.Request.Url!.AbsolutePath; string auth = c.Request.Headers["Authorization"] ?? "";
        if (p.StartsWith("/programa/")) { await DoPrograma(c, p[10..]); return true; }
        if (p.StartsWith("/entrada/")) { await Entrada(c, p[8..]); return true; }
        if (p.StartsWith("/claude/"))
        {
            if (c.Request.Headers["x-api-key"] != SenhaClaude) { await Texto(c, 401, """{"type":"error","error":{"type":"authentication_error","message":"invalid x-api-key"}}"""); return true; }
            if (c.Request.Headers["anthropic-version"] != "2026-10-21") { Erros.Enqueue("claude: anthropic-version"); await Erro(c, 400, "version"); return true; }
            if (p == "/claude/v1/models") await Texto(c, 200, """{"data":[{"type":"model","id":"claude-opus-5-6"}],"has_more":true}"""); else await Fluxo(c, "claude", DoClaude, FalaClaude); return true;
        }
        if (p.StartsWith("/nvidia/")) { if (auth != "Bearer " + SenhaNvidia) await Texto(c, 401, """{"status":401,"title":"Unauthorized","detail":"Authentication failed"}"""); else if (SemImagem) { using var l = new System.IO.StreamReader(c.Request.InputStream); if ((await l.ReadToEndAsync()).Contains("\"image_url\"")) await Texto(c, 503, """{"error":{"message":"content safety screening is temporarily unavailable"}}"""); else await Texto(c, 200, """{"choices":[{"message":{"role":"assistant","content":"o"}}]}"""); } else await Fluxo(c, "nvidia", DaNvidia, FalaNvidia); return true; }
        if (p.StartsWith("/chatgpt/"))
        {
            if (_acesso.Length == 0 || auth != "Bearer " + _acesso) { await Texto(c, 401, """{"error":{"code":"subscription_sharing_invalid_user","message":"invalid"}}"""); return true; }
            if (p == "/chatgpt/v1/models") await Texto(c, 200, """{"models":[{"slug":"oculto","display_name":"Oculto","visibility":"hide"},{"slug":"gpt-6.1-terra","display_name":"GPT-6.1 Terra","visibility":"list"},{"slug":"gpt-6-luna","display_name":"GPT-6 Luna","visibility":"list"}]}""");
            else await Fluxo(c, "chatgpt", DoPlano, FalaPlano);
            return true;
        }
        return false;
    }

    async Task Fluxo(HttpListenerContext c, string quem, Func<JsonElement, Recebido?> ler, Func<Func<string, Task>, string, Task> falar)
    {
        using var j = await JsonDocument.ParseAsync(c.Request.InputStream); Recebido? r; Servico = quem;
        try { r = ler(j.RootElement); }
        catch (Exception e) when (e is FormatException or KeyNotFoundException or InvalidOperationException or JsonException) { Erros.Enqueue($"{quem}: {e.Message}"); await Erro(c, 400, e.Message); return; }
        if (r == null) { await Texto(c, 200, """{"id":"x","choices":[{"message":{"role":"assistant","content":"o"}}]}"""); return; }     // só a conferência da chave
        Pedido = r.Pedido; Interlocked.Increment(ref Pensou); c.Response.ContentType = "text/event-stream"; c.Response.SendChunked = true;
        if (Falhas.TryDequeue(out int f) && f > 0) { await Erro(c, f, "falha simulada"); return; }
        async Task Ev(string s) { await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(s + "\n\n")); await c.Response.OutputStream.FlushAsync(); }
        var args = NaEscala(Pensa(r)); await Task.Delay(PrimeiroMs, _fim.Token); await falar(Ev, args);
    }
    /// <summary>A NVIDIA com a parte de imagem fora do ar.</summary>
    public bool SemImagem { get; set; }
    /// <summary>Gemini e Nemotron medem de 0 a 1000 numa tela de 1600.</summary>
    string NaEscala(string t) => Modelo.StartsWith("gemini") || Modelo.Contains("nemotron") ? System.Text.RegularExpressions.Regex.Replace(t, "\"([xy])\":(\\d+)", x => $"\"{x.Groups[1].Value}\":{(int.Parse(x.Groups[2].Value) / 1.6).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}") : t;
    static IEnumerable<string> Pedacos(string s) { for (int i = 0; i < s.Length; i += 9) yield return s.Substring(i, Math.Min(9, s.Length - i)); }
    static string Q(string s) => JsonSerializer.Serialize(s);

    /// <summary>Junta o que todos os formatos têm em comum: último pedido, voltas desde ele e a última imagem.</summary>
    sealed class Resumo
    {
        string _pedido = "", _resultado = ""; int _volta; readonly List<string> _usuario = []; byte[]? _img;
        public void Texto(string s) { _usuario.Add(s); if (!s.StartsWith("[Snapdive]")) { _pedido = s; _volta = 0; } }
        public void Resultado(string s) { _resultado = s; _volta++; }
        public void Imagem(string b64) => _img = Convert.FromBase64String(b64);
        public Recebido Fim() { Exige(_img != null, "sem imagem"); return new(_pedido, _volta, _resultado, _usuario, _img!); }
    }

    // ---------- Claude ----------

    static readonly HashSet<string> CamposClaude = ["model", "max_tokens", "stream", "cache_control", "output_config", "thinking", "tool_choice", "tools", "system", "messages"];
    Recebido DoClaude(JsonElement b)
    {
        foreach (var p in b.EnumerateObject()) Exige(CamposClaude.Contains(p.Name), "campo desconhecido: " + p.Name);
        var modelo = Modelo = b.GetProperty("model").GetString()!; Exige(modelo is "claude-sonnet-5-6" or "claude-opus-5-6" or "claude-haiku-5-5", "model"); Exige(b.GetProperty("stream").GetBoolean() && b.GetProperty("max_tokens").GetInt32() > 1000, "stream");
        if (b.TryGetProperty("thinking", out var th)) Exige(modelo.Contains("haiku") && th.GetProperty("type").GetString() == "disabled", "thinking.type: disabled is not supported on this model");
        Exige(b.GetProperty("tool_choice").GetProperty("type").GetString() == "auto", "tool_choice forces tool use"); Exige(b.GetProperty("output_config").GetProperty("effort").GetString() is "low" or "medium" or "high", "effort");
        foreach (var t in b.GetProperty("tools").EnumerateArray()) { Exige(t.GetProperty("input_schema").GetProperty("type").GetString() == "object" && t.EnumerateObject().All(p => p.Name is "name" or "description" or "eager_input_streaming" or "input_schema"), "tools"); }
        Jeito = b.GetProperty("system").GetString()!; var r = new Resumo(); string? antes = null; List<string> abertas = [];
        foreach (var m in b.GetProperty("messages").EnumerateArray())
        {
            var papel = m.GetProperty("role").GetString(); Exige(papel is "user" or "assistant" && papel != antes && (antes != null || papel == "user"), "papéis fora de ordem"); antes = papel; bool texto = false; List<string> novas = [];
            foreach (var q in m.GetProperty("content").EnumerateArray())
                switch (q.GetProperty("type").GetString())
                {
                    case "text": Exige(q.GetProperty("text").GetString()!.Trim().Length > 0, "texto vazio"); if (papel == "user") { texto = true; r.Texto(q.GetProperty("text").GetString()!); } break;
                    case "image" when papel == "user": var s = q.GetProperty("source"); Exige(s.GetProperty("type").GetString() == "base64" && s.GetProperty("media_type").GetString() == "image/jpeg", "imagem"); r.Imagem(s.GetProperty("data").GetString()!); texto = true; break;
                    case "tool_use" when papel == "assistant": Exige(q.GetProperty("input").ValueKind == JsonValueKind.Object && q.GetProperty("name").GetString() == "agir", "input precisa ser objeto"); novas.Add(q.GetProperty("id").GetString()!); break;
                    case "tool_result" when papel == "user": Exige(!texto, "tool_result precisa vir antes do texto"); Exige(abertas.Remove(q.GetProperty("tool_use_id").GetString()!), "tool_result sem tool_use"); r.Resultado(q.GetProperty("content").GetString()!); break;
                    default: throw new FormatException("bloco desconhecido");
                }
            Exige(abertas.Count == 0, "tool_use sem tool_result logo depois"); abertas = novas;
        }
        Exige(antes == "user", "a última mensagem precisa ser do usuário"); return r.Fim();
    }
    static async Task FalaClaude(Func<string, Task> ev, string args)
    {
        async Task E(string tipo, string resto) => await ev($$"""event: {{tipo}}{{"\n"}}data: {"type":"{{tipo}}"{{resto}}}""");
        await E("message_start", ",\"message\":{\"id\":\"m\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[],\"usage\":{\"input_tokens\":1000,\"cache_read_input_tokens\":2000,\"cache_creation_input_tokens\":400,\"output_tokens\":1}}");
        await E("content_block_start", ",\"index\":0,\"content_block\":{\"type\":\"thinking\",\"thinking\":\"\",\"signature\":\"\"}"); await E("ping", ""); await E("content_block_delta", ",\"index\":0,\"delta\":{\"type\":\"signature_delta\",\"signature\":\"abc\"}"); await E("content_block_stop", ",\"index\":0");
        await E("content_block_start", ",\"index\":1,\"content_block\":{\"type\":\"tool_use\",\"id\":\"toolu_" + Guid.NewGuid().ToString("N")[..12] + "\",\"name\":\"agir\",\"input\":{}}"); await E("content_block_delta", ",\"index\":1,\"delta\":{\"type\":\"input_json_delta\",\"partial_json\":\"\"}");
        foreach (var p in Pedacos(args)) await E("content_block_delta", ",\"index\":1,\"delta\":{\"type\":\"input_json_delta\",\"partial_json\":" + Q(p) + "}");
        await E("content_block_stop", ",\"index\":1"); await E("message_delta", ",\"delta\":{\"stop_reason\":\"tool_use\",\"stop_sequence\":null},\"usage\":{\"output_tokens\":300}"); await E("message_stop", "");
    }

    // ---------- NVIDIA ----------

    static readonly HashSet<string> CamposNvidia = ["model", "stream", "max_tokens", "chat_template_kwargs", "tool_choice", "tools", "messages"];
    Recebido? DaNvidia(JsonElement b)
    {
        foreach (var p in b.EnumerateObject()) Exige(CamposNvidia.Contains(p.Name), "campo desconhecido: " + p.Name);
        Modelo = b.GetProperty("model").GetString()!; Exige(Modelo.StartsWith("nvidia/nemotron-"), "model"); if (!b.TryGetProperty("tools", out var ts)) return null;
        foreach (var t in ts.EnumerateArray()) Exige(t.GetProperty("type").GetString() == "function" && t.GetProperty("function").GetProperty("parameters").GetProperty("type").GetString() == "object", "ferramenta precisa ser aninhada");
        var r = new Resumo(); HashSet<string> abertas = []; bool primeira = true;
        foreach (var m in b.GetProperty("messages").EnumerateArray())
        {
            var papel = m.GetProperty("role").GetString(); Exige(primeira == (papel == "system"), "system vai primeiro"); primeira = false; Exige(papel is "tool" or "system" || abertas.Count == 0, "chamada sem resultado");
            switch (papel)
            {
                case "system": Jeito = m.GetProperty("content").GetString()!; break;
                case "tool": Exige(abertas.Remove(m.GetProperty("tool_call_id").GetString()!), "resultado sem chamada"); r.Resultado(m.GetProperty("content").GetString()!); break;
                case "assistant": if (m.TryGetProperty("tool_calls", out var cs)) foreach (var x in cs.EnumerateArray()) { using (JsonDocument.Parse(x.GetProperty("function").GetProperty("arguments").GetString()!)) { } abertas.Add(x.GetProperty("id").GetString()!); } break;
                case "user":
                    foreach (var q in m.GetProperty("content").EnumerateArray())
                        if (q.GetProperty("type").GetString() == "text") r.Texto(q.GetProperty("text").GetString()!); else { var u = q.GetProperty("image_url").GetProperty("url").GetString()!; Exige(u.StartsWith("data:image/jpeg;base64,"), "image_url"); r.Imagem(u[23..]); }
                    break;
                default: throw new FormatException("papel desconhecido");
            }
        }
        return r.Fim();
    }
    static async Task FalaNvidia(Func<string, Task> ev, string args)
    {
        Task D(string delta, string fim = "null") => ev($$$"""data: {"id":"c","object":"chat.completion.chunk","choices":[{"index":0,"delta":{{{delta}}},"finish_reason":{{{fim}}}}]}""");
        await D("""{"role":"assistant","content":""}"""); await D("""{"tool_calls":[{"index":0,"id":"chatcmpl-tool-1","type":"function","function":{"name":"agir","arguments":""}}]}""");
        foreach (var p in Pedacos(args)) await D($$$"""{"tool_calls":[{"index":0,"function":{"arguments":{{{Q(p)}}}}}]}""");
        await D("{}", "\"tool_calls\""); await ev("data: [DONE]");
    }

    // ---------- plano do ChatGPT ----------

    static readonly HashSet<string> CamposPlano = ["model", "instructions", "input", "tools", "tool_choice", "reasoning", "stream", "store"];
    Recebido DoPlano(JsonElement b)
    {
        foreach (var p in b.EnumerateObject()) Exige(CamposPlano.Contains(p.Name), "o plano não aceita: " + p.Name);
        Exige(!b.GetProperty("store").GetBoolean() && b.GetProperty("stream").GetBoolean(), "store/stream"); Modelo = b.GetProperty("model").GetString()!; Exige(Modelo is "gpt-6.1-terra" or "gpt-6-luna", "model"); Jeito = b.GetProperty("instructions").GetString()!;
        string grupo = ""; foreach (var t in b.GetProperty("tools").EnumerateArray()) { Exige(t.GetProperty("type").GetString() == "namespace" && t.GetProperty("tools")[0].GetProperty("type").GetString() == "function", "função fora de namespace"); Exige(t.GetProperty("tools")[0].GetProperty("strict").ValueKind == JsonValueKind.False, "strict"); grupo = t.GetProperty("name").GetString()!; }
        var r = new Resumo(); HashSet<string> abertas = [];
        foreach (var i in b.GetProperty("input").EnumerateArray())
            switch (i.GetProperty("type").GetString())
            {
                case "message":
                    var papel = i.GetProperty("role").GetString(); Exige(papel is "user" or "assistant", "papel");
                    foreach (var q in i.GetProperty("content").EnumerateArray()) if (papel == "user") { if (q.GetProperty("type").GetString() == "input_text") r.Texto(q.GetProperty("text").GetString()!); else r.Imagem(q.GetProperty("image_url").GetString()![23..]); }
                    break;
                case "function_call": Exige(i.GetProperty("namespace").GetString() == grupo, "namespace não voltou"); abertas.Add(i.GetProperty("call_id").GetString()!); break;
                case "function_call_output": Exige(abertas.Remove(i.GetProperty("call_id").GetString()!), "resultado sem chamada"); r.Resultado(i.GetProperty("output").GetString()!); break;
                default: throw new FormatException("item desconhecido");
            }
        Exige(abertas.Count == 0, "chamada sem resultado"); return r.Fim();
    }
    static async Task FalaPlano(Func<string, Task> ev, string args)
    {
        string id = "fc_" + Guid.NewGuid().ToString("N")[..8]; string Item(string a) => $$"""{"type":"function_call","id":"{{id}}","call_id":"call_{{id}}","namespace":"snapdive","name":"agir","arguments":{{Q(a)}}}""";
        await ev($$"""data: {"type":"response.output_item.added","output_index":0,"item":{{Item("")}}}""");
        foreach (var p in Pedacos(args)) await ev($$"""data: {"type":"response.function_call_arguments.delta","item_id":"{{id}}","delta":{{Q(p)}}}""");
        await ev($$"""data: {"type":"response.output_item.done","output_index":0,"item":{{Item(args)}}}"""); await ev("""data: {"type":"response.completed","response":{"status":"completed","usage":{"input_tokens":2500,"output_tokens":80}}}""");
    }

    // ---------- entrada do ChatGPT ----------

    async Task Entrada(HttpListenerContext c, string p)
    {
        void Reclama(string m) => Erros.Enqueue("entrada: " + m);
        if (p == "/api/accounts/authorize")
        {
            var q = c.Request.QueryString; Interlocked.Increment(ref Entradas); bool nova = q["client_id"] == "dynamic_agent_client";
            if (!nova && q["client_id"] != _cliente) Reclama("client_id"); if (nova != (q["agent_name_hint"] == "Snapdive")) Reclama("agent_name_hint"); if (q["ext_agent_host_id"]?.StartsWith("urn:uuid:") != true) Reclama("ext_agent_host_id");
            if (q["response_type"] != "code" || q["code_challenge_method"] != "S256" || q["resource"] != "https://api.openai.com/v1") Reclama("parâmetros"); foreach (var e in new[] { "openid", "offline_access", "resource.invoke", "chatgpt.tokens.use.direct" }) if (!q["scope"]!.Split(' ').Contains(e)) Reclama("scope " + e);
            var volta = new Uri(q["redirect_uri"]!); if (volta.Host != "127.0.0.1" || volta.AbsolutePath != "/auth/callback") Reclama("redirect_uri");
            (_desafio, _nonce, _codigo) = (q["code_challenge"]!, q["nonce"]!, Guid.NewGuid().ToString("N")); if (nova) _cliente = "oaiapp_" + Guid.NewGuid().ToString("N")[..8];
            string iss = Uri.EscapeDataString($"http://127.0.0.1:{Porta}/entrada"), est = Uri.EscapeDataString(q["state"]!); c.Response.StatusCode = 302; c.Response.RedirectLocation = NegarEntrada ? $"{volta}?error=access_denied&state={est}&iss={iss}" : $"{volta}?code={_codigo}&state={est}&client_id={_cliente}&iss={iss}"; return;
        }
        if (p == "/.well-known/jwks.json") { var k = _rsa.ExportParameters(false); await Texto(c, 200, $$"""{"keys":[{"kty":"RSA","kid":"k1","use":"sig","alg":"RS256","n":"{{B64(k.Modulus!)}}","e":"{{B64(k.Exponent!)}}"}]}"""); return; }
        using var leitor = new System.IO.StreamReader(c.Request.InputStream); var f = HttpUtility.ParseQueryString(await leitor.ReadToEndAsync());
        if (p == "/api/accounts/oauth/revoke") { if (f["token"] == _renova && f["token_type_hint"] == "refresh_token") Interlocked.Increment(ref Revogados); else Reclama("revoke"); _acesso = _renova = ""; return; }
        if (f["resource"] != "https://api.openai.com/v1" || f["client_id"] != _cliente) Reclama("troca");
        if (f["grant_type"] == "refresh_token") { if (f["scope"] != null) Reclama("scope na renovação"); if (f["refresh_token"] != _renova) { await Texto(c, 400, """{"error":"refresh_token_reused"}"""); return; } Interlocked.Increment(ref Renovacoes); }
        else if (f["code"] != _codigo || B64(SHA256.HashData(Encoding.ASCII.GetBytes(f["code_verifier"] ?? ""))) != _desafio) { Reclama("PKCE"); await Texto(c, 400, """{"error":"invalid_grant"}"""); return; }
        (_acesso, _renova) = ("acesso-" + Guid.NewGuid().ToString("N"), "renova-" + Guid.NewGuid().ToString("N"));
        string cab = B64("""{"alg":"RS256","kid":"k1","typ":"JWT"}"""u8.ToArray()), corpo = B64(Encoding.UTF8.GetBytes($$"""{"iss":"http://127.0.0.1:{{Porta}}/entrada","aud":["{{_cliente}}"],"sub":"u1","nonce":"{{_nonce}}","exp":{{DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 600}}}"""));
        var ass = B64((Impostor ? _outra : _rsa).SignData(Encoding.ASCII.GetBytes(cab + "." + corpo), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        await Texto(c, 200, $$"""{"access_token":"{{_acesso}}","refresh_token":"{{_renova}}","id_token":"{{cab}}.{{corpo}}.{{ass}}","token_type":"Bearer","expires_in":{{VidaDoAcesso}},"scope":"openid profile email offline_access resource.invoke chatgpt.tokens.use.direct"}""");
    }
}
