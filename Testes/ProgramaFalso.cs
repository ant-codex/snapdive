using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Snapdive.Modelos;
namespace Snapdive.Testes;

/// <summary>Imita o claude e o agy pela linha de comando deles, com as respostas do simulador.</summary>
public static class ProgramaFalso
{
    static readonly HttpClient Http = new(); static Stream _sai = Stream.Null; static string _base = "", _quem = "";
    static readonly Lock Um = new();
    static void Diz(string j) { lock (Um) { _sai.Write(Encoding.UTF8.GetBytes(j + "\n")); _sai.Flush(); } }
    static async Task<(int Codigo, string Texto)> Chama(string qual, string corpo, CancellationToken ct = default) { using var r = await Http.PostAsync(_base + qual, new StringContent(corpo), ct); return ((int)r.StatusCode, await r.Content.ReadAsStringAsync(ct)); }
    static string J(string s) => JsonSerializer.Serialize(s);

    public static int Rodar(string quem, int porta, string[] args)
    {
        (_quem, _base, _sai) = (quem, $"http://127.0.0.1:{porta}/programa/{quem}/", Console.OpenStandardOutput()); Http.Timeout = TimeSpan.FromSeconds(60); return Task.Run(() => quem == "antigravity" ? Google(args) : Anthropic(args)).GetAwaiter().GetResult();
    }
    static async IAsyncEnumerable<JsonDocument> Linhas() { using var e = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8); while (await e.ReadLineAsync() is { } l) if (l.Length > 0) yield return JsonDocument.Parse(l); }
    static IEnumerable<string> Pedacos(string s) { for (int i = 0; i < s.Length; i += 9) yield return s[i..Math.Min(s.Length, i + 9)]; }

    static async Task<int> Anthropic(string[] a)
    {
        if (a is ["auth", "status"]) { var (c, _) = await Chama("estado", ""); Diz("{\n \"loggedIn\": " + (c == 200 ? "true" : "false") + ",\n \"authMethod\": \"x\"\n}"); return c == 200 ? 0 : 1; }
        if (a is ["auth", "login", "--claudeai"]) return (await Chama("entrar", "")).Codigo == 200 ? 0 : 1;
        string D(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : "?"; }
        var erros = new List<string>(); foreach (var n in new[] { "-p", "--verbose", "--include-partial-messages", "--strict-mcp-config", "--no-session-persistence", "--disable-slash-commands" }) if (!a.Contains(n)) erros.Add("falta " + n);
        if (D("--tools") != "" || D("--setting-sources") != "" || D("--input-format") != "stream-json" || D("--output-format") != "stream-json") erros.Add("modo"); if (Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") != null || Environment.GetEnvironmentVariable("CLAUDECODE") != null) erros.Add("ambiente");
        await Chama("conversa", string.Join(", ", erros)); var ordens = File.ReadAllText(D("--system-prompt-file")); CancellationTokenSource? cts = null; var esforco = D("--effort");
        await foreach (var j in Linhas())
        {
            var e = j.RootElement;
            if (e.GetProperty("type").GetString() == "control_request")
            {
                var o = e.GetProperty("request"); var sub = o.GetProperty("subtype").GetString(); if (sub == "interrupt") { cts?.Cancel(); continue; }
                if (sub == "apply_flag_settings") esforco = o.GetProperty("settings").GetProperty("effortLevel").GetString()!; Diz($$$"""{"type":"control_response","response":{"subtype":"success","request_id":{{{e.GetProperty("request_id").GetRawText()}}}}}"""); continue;
            }
            var blocos = e.GetProperty("message").GetProperty("content").EnumerateArray().Select(b => b.GetProperty("type").GetString() == "image" ? "I" + b.GetProperty("source").GetProperty("data").GetString() : "T" + b.GetProperty("text").GetString()).ToArray(); cts = new(); var ct = cts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    var (c, t) = await Chama("pensar", JsonSerializer.Serialize(new { modelo = D("--model") + "-" + esforco, ordens, blocos }), ct);
                    if (c != 200) { Diz($$$"""{"type":"assistant","message":{"content":[{"type":"text","text":{{{J(t)}}}}]},"error":"falha"}"""); Diz($$"""{"type":"result","subtype":"success","is_error":true,"result":{{J(t)}}}"""); return; }
                    foreach (var p in Pedacos(t)) { ct.ThrowIfCancellationRequested(); Diz($$$"""{"type":"stream_event","event":{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":{{{J(p)}}} } } }"""); }
                    Diz("""{"type":"result","subtype":"success","is_error":false,"result":"x"}""");
                }
                catch (OperationCanceledException) { await Chama("parou", ""); Diz("""{"type":"result","subtype":"error_during_execution","is_error":true}"""); }
            });
        }
        return 0;
    }

    static async Task<int> Google(string[] a)
    {
        if (a is ["login", "--status"]) return (await Chama("estado", "")).Codigo == 200 ? 0 : 1;
        if (a is ["login"]) return (await Chama("entrar", "")).Codigo == 200 ? 0 : 1;
        var erros = new List<string>(); if (a[0] != "acp" || !a.Any(x => x.StartsWith("--gemini-dir=")) || !a.Contains("--include-default-customizations=false")) erros.Add("argumentos"); var dados = a.First(x => x.StartsWith("--gemini-dir="))[13..];
        try { using var h = JsonDocument.Parse(File.ReadAllText(".agents/hooks.json")); var g = h.RootElement.GetProperty("snapdive").GetProperty("PreToolUse")[0]; if (g.GetProperty("matcher").GetString() != ".*" || !g.GetProperty("hooks")[0].GetProperty("command").GetString()!.Contains("\"decision\":\"deny\"")) erros.Add("tranca"); } catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException) { erros.Add("tranca"); }
        string ordens = "", modelo = ""; int n = 0; CancellationTokenSource? cts = null;
        await foreach (var j in Linhas())
        {
            var e = j.RootElement; string id = e.TryGetProperty("id", out var i) ? i.GetRawText() : "", m = e.TryGetProperty("method", out var q) ? q.GetString()! : ""; var p = e.TryGetProperty("params", out var z) ? z : default; void Resposta(string r) => Diz($$"""{"jsonrpc":"2.0","id":{{id}},"result":{{r}}}""");
            switch (m)
            {
                case "initialize": Resposta("""{"protocolVersion":1}"""); break;
                case "session/new": await Chama("conversa", string.Join(", ", erros)); ordens = p.GetProperty("_meta").GetProperty("antigravity").GetProperty("systemPrompt").GetProperty("append").GetString()!; Resposta($$$"""{"sessionId":"s{{{++n}}}","models":{"availableModels":[{"modelId":"gemini-4-hydrogen-low"},{"modelId":"gemini-4-hydrogen-medium"},{"modelId":"gemini-4-neon-low"},{"modelId":"claude-sonnet-5-5-low"},{"modelId":"claude-opus-5-5-high"}]}}"""); break;
                case "session/set_model": modelo = p.GetProperty("modelId").GetString()!; Resposta("{}"); break;
                case "session/cancel": cts?.Cancel(); break;
                case "session/prompt":
                    var pasta = Path.Combine(dados, "antigravity-cli", "brain", "s" + n); Directory.CreateDirectory(pasta); File.WriteAllText(Path.Combine(pasta, "print.jpg"), "tela");      // o de verdade guarda os prints
                    var blocos = p.GetProperty("prompt").EnumerateArray().Select(b => b.GetProperty("type").GetString() == "image" ? "I" + b.GetProperty("data").GetString() : "T" + b.GetProperty("text").GetString()).ToArray(); cts = new(); var ct = cts.Token; var qual = modelo;
                    _ = Task.Run(async () =>
                    {
                        void Fala(string t) => Diz($$$"""{"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"s","update":{"sessionUpdate":"agent_message_chunk","content":{"type":"text","text":{{{J(t)}}} } } } }""");
                        try
                        {
                            Diz("""{"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"s","update":{"sessionUpdate":"agent_thought_chunk","content":{"type":"text","text":"{ pensando"}}}}""");
                            var (c, t) = await Chama("pensar", JsonSerializer.Serialize(new { modelo = qual, ordens, blocos }), ct); if (c != 200) Fala("\u26A0 " + t); else { Fala("```json\n"); foreach (var x in Pedacos(t)) { ct.ThrowIfCancellationRequested(); Fala(x); } Fala("\n```"); }
                            Resposta("""{"stopReason":"end_turn"}""");
                        }
                        catch (OperationCanceledException) { await Chama("parou", ""); Resposta("""{"stopReason":"cancelled"}"""); }
                    });
                    break;
            }
        }
        return 0;
    }
}

public sealed partial class Simulador
{
    /// <summary>Contas abertas nos programas oficiais, quantas conversas cada um abriu e quantas foram interrompidas.</summary>
    public readonly ConcurrentDictionary<string, bool> Logados = new(); public int Conversas, Interrompidas; public string? FalhaDoPrograma;
    /// <summary>Quantas imagens e textos vieram na última pergunta.</summary>
    public int Novidades { get; private set; }
    readonly ConcurrentDictionary<string, (int Volta, string Pedido, string Resultado, List<string> Usuario)> _falas = new();

    async Task DoPrograma(HttpListenerContext c, string caminho)
    {
        var (quem, qual) = caminho.Split('/') is [var a, var b] ? (a, b) : ("", ""); using var l = new StreamReader(c.Request.InputStream, Encoding.UTF8); var corpo = await l.ReadToEndAsync();
        switch (qual)
        {
            case "estado": await Texto(c, Logados.ContainsKey(quem) ? 200 : 401, "{}"); return;
            case "entrar": Interlocked.Increment(ref Entradas); if (NegarEntrada) { await Texto(c, 403, "{}"); return; } Logados[quem] = true; await Texto(c, 200, "{}"); return;
            case "conversa": Interlocked.Increment(ref Conversas); if (corpo.Length > 0) Erros.Enqueue(quem + ": " + corpo); _falas[quem] = (0, "", "", []); await Texto(c, 200, "{}"); return;
            case "parou": Interlocked.Increment(ref Interrompidas); await Texto(c, 200, "{}"); return;
        }
        using var j = JsonDocument.Parse(corpo); var r = j.RootElement; Servico = quem; Modelo = r.GetProperty("modelo").GetString()!; Jeito = r.GetProperty("ordens").GetString()!; if (!Jeito.Contains("só um objeto JSON") || !Jeito.Contains("\"acoes\"")) Erros.Enqueue(quem + ": sem o formato da resposta");
        var (volta, pedido, resultado, usuario) = _falas[quem]; byte[] imagem = []; var blocos = r.GetProperty("blocos").EnumerateArray().Select(x => x.GetString()!).ToList(); Novidades = blocos.Count;
        foreach (var t in blocos)
            if (t[0] == 'I') imagem = Convert.FromBase64String(t[1..]);
            else if (t.StartsWith("TResultado: ")) { volta++; resultado = t[12..]; }
            else if (!t.StartsWith("T[Snapdive]") && !t.StartsWith("TVocê ")) { volta = 0; usuario = [.. usuario, pedido = t.StartsWith("TUsuário: ") ? t[10..] : t[1..]]; }
        if (imagem.Length == 0) Erros.Enqueue(quem + ": sem tela"); _falas[quem] = (volta, pedido, resultado, usuario); Pedido = pedido; Interlocked.Increment(ref Pensou);
        if (Interlocked.Exchange(ref FalhaDoPrograma, null) is { } f) { await Texto(c, 500, f); return; }
        var resposta = NaEscala(Pensa(new(pedido, volta, resultado, usuario, imagem)));
        await Task.Delay(PrimeiroMs, _fim.Token); await Texto(c, 200, resposta);
    }

    /// <summary>As duas contas por programa oficial.</summary>
    internal static readonly string[] PorPrograma = ["claude-conta", "antigravity"];
}
