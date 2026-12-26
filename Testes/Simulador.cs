using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snapdive.Modelos;
using Snapdive.Motor;
namespace Snapdive.Testes;

/// <summary>O que o cérebro simulado recebeu. Volta: quantas chamadas já foram respondidas desde o último pedido do usuário.</summary>
public sealed record Recebido(string Pedido, int Volta, string UltimoResultado, IReadOnlyList<string> Usuario, byte[] Imagem)
{
    /// <summary>Centro da mancha verde na imagem, como um modelo com visão faria.</summary>
    public Pt? Alvo()
    {
        var f = new FormatConvertedBitmap(new JpegBitmapDecoder(new MemoryStream(Imagem), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0], PixelFormats.Bgr32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight; var p = new byte[w * h * 4]; f.CopyPixels(p, w * 4, 0);
        long sx = 0, sy = 0, n = 0;
        for (int i = 0; i < w * h; i++) if (p[i * 4 + 1] > 170 && p[i * 4 + 2] < 90 && p[i * 4] < 120) { sx += i % w; sy += i / w; n++; }
        double tela = w == h ? 1600.0 / w : 1; return n < 50 ? null : new((int)(sx * tela / n), (int)(sy * tela / n));      // quadrada: veio encolhida para quem mede de 0 a 1000
    }
    public int Largura => new JpegBitmapDecoder(new MemoryStream(Imagem), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0].PixelWidth;
}
/// <summary>Um evento do transcritor: p parcial no meio da frase, e parcial com cara de fim (probabilidade alta), c fechado.</summary>
public sealed record Dito(int Ms, char Tipo, string Texto);
public sealed record Fala((int Ms, string Texto)[] Pedacos, int? DelegaMs, int? DeNovoMs = null);

/// <summary>Imita o OpenRouter neste PC, com os formatos da documentação pública. Recusa campo desconhecido, para o erro aparecer aqui e não na chave real.</summary>
public sealed partial class Simulador : IDisposable
{
    public const string Senha = "simulador-local";
    readonly HttpListener _porta = new();
    readonly CancellationTokenSource _fim = new();
    public int Porta { get; }

    public Func<Recebido, string> Pensa { get; set; } = Exemplo;
    public int PrimeiroMs { get; set; } = 900;
    public int PedacosPorSegundo { get; set; } = 60;
    public ConcurrentQueue<int> Falhas { get; } = new();       // códigos HTTP; -1 corta no meio, -2 erro dentro do fluxo
    public double? Custo { get; set; } = 0.004;                // nulo: o serviço não informou
    public Fala? Roteiro { get; set; }
    public Dito[] Ditado { get; set; } = [];
    /// <summary>Recusa a abertura do transcritor com esta mensagem, como o serviço faz com opção inválida.</summary>
    public string? RecusaDitado { get; set; }
    public string Pedido { get; private set; } = "";
    /// <summary>Recita um ditado na conexão aberta, sem depender do microfone.</summary>
    public Func<Dito[], Task>? Recitar { get; private set; }
    public (string Args, int Ms)? ChamadaDireta { get; set; }
    public ConcurrentQueue<string> Erros { get; } = new();
    public ConcurrentQueue<(string Texto, bool EmVoz, string? Id)> Contados { get; } = new();
    public ConcurrentQueue<string> Resultados { get; } = new();
    public string Modelo { get; private set; } = "";
    public int Pensou, Cancelou, Quadros, Audios, Abertas, Fechadas;
    public long FalaComecou, DelegouEm, PediuEm, PrimeiroEm, PrimeiraAcaoEm, TerminouEm;

    public Simulador()
    {
        var t = new TcpListener(IPAddress.Loopback, 0); t.Start(); Porta = ((IPEndPoint)t.LocalEndpoint).Port; t.Stop();
        _porta.Prefixes.Add($"http://127.0.0.1:{Porta}/"); _porta.Start();
        _ = Task.Run(async () => { while (!_fim.IsCancellationRequested) try { var c = await _porta.GetContextAsync(); _ = Task.Run(() => Atender(c)); } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; } });
    }
    internal static long Agora => Stopwatch.GetTimestamp();

    async Task Atender(HttpListenerContext c)
    {
        try
        {
            if (await Outros(c)) return;
            if (c.Request.Headers["Authorization"] != "Bearer " + Senha) { await Erro(c, 401, "No auth credentials found"); return; }
            switch (c.Request.Url!.AbsolutePath)
            {
                case "/api/v1/key": await Texto(c, 200, """{"data":{"label":"simulador","limit":5,"limit_remaining":4.5,"usage":0.5,"is_free_tier":false}}"""); break;
                case "/api/v1/responses": await Responder(c); break;
                case "/api/alpha/realtime" when c.Request.IsWebSocketRequest:
                    var m = c.Request.QueryString["model"];
                    if (m == "elevenlabs/scribe-v3-live") { await Ditar(c); break; }
                    if (m is not ("openai/gpt-live-1.2" or "google/gemini-live-duplex-1")) { await Erro(c, 400, "bad model"); return; }
                    if (Falhas.TryDequeue(out int f)) { await Erro(c, f, "recusado"); return; }
                    var ws = (await c.AcceptWebSocketAsync(c.Request.Headers["Sec-WebSocket-Protocol"])).WebSocket;
                    await new Ligacao(this, ws, m.StartsWith("openai")).Rodar(); break;
                default: await Erro(c, 404, "not found"); break;
            }
        }
        catch (Exception e) when (e is HttpListenerException or IOException or WebSocketException or ObjectDisposedException or OperationCanceledException) { Interlocked.Increment(ref Cancelou); }
        catch (Exception e) { Erros.Enqueue(e.ToString()); }
        finally { try { c.Response.Close(); } catch (Exception) { } }
    }

    static async Task Texto(HttpListenerContext c, int codigo, string json) { c.Response.StatusCode = codigo; c.Response.ContentType = "application/json"; await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(json)); }
    static Task Erro(HttpListenerContext c, int codigo, string m) => Texto(c, codigo, $$$"""{"error":{"code":{{{codigo}}},"message":"{{{m}}}"}}""");

    // ---------- Responses ----------

    static readonly HashSet<string> Aceitos = ["model", "instructions", "input", "tools", "tool_choice", "parallel_tool_calls", "reasoning", "max_output_tokens", "stream", "service_tier", "session_id", "provider", "prompt_cache_key", "models"];

    /// <summary>A imagem antes da tela atual, como a folha de fotos.</summary>
    public byte[]? Penultima;
    Recebido Conferir(JsonElement b)
    {
        foreach (var p in b.EnumerateObject()) Exige(Aceitos.Contains(p.Name), "campo desconhecido: " + p.Name);
        Exige(b.GetProperty("stream").GetBoolean() && b.GetProperty("instructions").GetString()!.Length > 100, "stream/instructions");
        Jeito = b.GetProperty("instructions").GetString()!; Servico = "openrouter"; var modelo = Modelo = b.GetProperty("model").GetString()!; var esforco = b.GetProperty("reasoning").GetProperty("effort").GetString();
        Exige(esforco is "none" or "low" or "medium" or "high" && !(modelo.Contains("sol") && esforco == "none"), "effort");
        if (b.TryGetProperty("service_tier", out var camada)) Exige(camada.GetString() is "fast" or "ultrafast" or "priority" or "default" or "auto" or "flex", "service_tier");
        foreach (var t in b.GetProperty("tools").EnumerateArray())
        {
            Exige(t.GetProperty("type").GetString() == "function" && !t.TryGetProperty("function", out _), "ferramenta precisa ser plana");
            Exige(t.GetProperty("parameters").GetProperty("type").GetString() == "object", "parameters"); Exige(t.GetProperty("strict").ValueKind == JsonValueKind.False, "strict ligado: o modelo escreve todos os campos vazios");
        }
        bool gratis = modelo.EndsWith(":free"); Exige(gratis != b.TryGetProperty("provider", out _), "provider"); if (gratis) Exige(b.GetProperty("models").EnumerateArray().Select(x => x.GetString()).ToArray() is [var m1, _, ..] && m1 == modelo, "models");
        var usuario = new List<string>(); var abertas = new HashSet<string>(); string pedido = "", resultado = ""; int volta = 0; byte[]? img = null;
        foreach (var i in b.GetProperty("input").EnumerateArray())
            switch (i.GetProperty("type").GetString())
            {
                case "message":
                    bool eu = i.GetProperty("role").GetString() == "user";
                    foreach (var q in i.GetProperty("content").EnumerateArray())
                        switch (q.GetProperty("type").GetString())
                        {
                            case "input_text" when eu: var s = q.GetProperty("text").GetString()!; usuario.Add(s); if (!s.StartsWith("[Snapdive]")) { pedido = s; volta = 0; } break;
                            case "output_text" when !eu: break;
                            case "input_image" when eu:
                                Exige(q.GetProperty("detail").GetString() is "low" or "high" or "auto" or "original", "detail");
                                var u = q.GetProperty("image_url").GetString()!; Exige(u.StartsWith("data:image/jpeg;base64,"), "image_url"); Penultima = img; img = Convert.FromBase64String(u[23..]); break;
                            default: throw new FormatException("conteúdo desconhecido");
                        }
                    break;
                case "function_call": using (JsonDocument.Parse(i.GetProperty("arguments").GetString()!)) { } Exige(abertas.Add(i.GetProperty("call_id").GetString()!), "call_id repetido"); break;
                case "function_call_output": resultado = i.GetProperty("output").GetString()!; volta++; Exige(abertas.Remove(i.GetProperty("call_id").GetString()!), "resultado sem chamada"); break;
                default: throw new FormatException("item desconhecido");
            }
        Exige(abertas.Count == 0, "chamada sem resultado"); Exige(img != null, "sem imagem");
        return new(pedido, volta, resultado, usuario, img!);
    }

    public Func<string, string> Traduz { get; set; } = t => t; public int TraduzMs { get; set; } = 250; public ConcurrentQueue<string> ParaTraduzir { get; } = new(); public string ComoTraduz { get; private set; } = "";
    /// <summary>Tradução de legenda: só texto, sem ferramentas e sem fluxo.</summary>
    async Task Legendar(HttpListenerContext c, JsonElement b)
    {
        var t = b.GetProperty("input")[0].GetProperty("content")[0].GetProperty("text").GetString()!; ParaTraduzir.Enqueue(t); ComoTraduz = b.GetProperty("instructions").GetString()!; if (b.GetProperty("stream").GetBoolean()) Erros.Enqueue("legenda com fluxo");
        var r = Traduz(t); await Task.Delay(TraduzMs); c.Response.ContentType = "application/json"; await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes($$$"""{"status":"completed","output":[{"type":"reasoning","summary":[]},{"type":"message","role":"assistant","content":[{"type":"output_text","text":{{{JsonSerializer.Serialize(r)}}}}]}],"usage":{"input_tokens":200,"output_tokens":20,"cost":0.0001}}""")); c.Response.Close();
    }

    async Task Responder(HttpListenerContext c)
    {
        Interlocked.Increment(ref Pensou); PediuEm = Agora;
        using var j = await JsonDocument.ParseAsync(c.Request.InputStream);
        if (!j.RootElement.TryGetProperty("tools", out _)) { await Legendar(c, j.RootElement); return; }
        Recebido r;
        try { r = Conferir(j.RootElement); Pedido = r.Pedido; }
        catch (Exception e) when (e is FormatException or KeyNotFoundException or InvalidOperationException or JsonException) { Erros.Enqueue("pedido inválido: " + e.Message); await Erro(c, 400, "invalid_prompt"); return; }
        Falhas.TryDequeue(out int falha);
        if (falha > 0) { if (falha == 429) c.Response.Headers["Retry-After"] = "1"; await Erro(c, falha, "falha simulada"); return; }
        c.Response.ContentType = "text/event-stream"; c.Response.SendChunked = true;
        async Task Ev(string s) { await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(s + "\n\n")); await c.Response.OutputStream.FlushAsync(); }
        static string J(string s) => JsonSerializer.Serialize(s);
        await Ev(": OPENROUTER PROCESSING"); if (falha == -3) { for (int i = 0; i < 40; i++) { await Task.Delay(100, _fim.Token); await Ev(": OPENROUTER PROCESSING"); } return; }      // travado: só sinal de vida
        var args = NaEscala(Pensa(r));
        await Task.Delay(PrimeiroMs, _fim.Token);
        if (falha == -2) { await Ev("data: {\"type\":\"error\",\"code\":\"server_error\",\"message\":\"falha simulada\",\"param\":null,\"sequence_number\":1}"); return; }
        string id = "fc_" + Guid.NewGuid().ToString("N")[..8], call = "call_" + id;
        await Ev("data: {\"type\":\"response.created\",\"response\":{\"status\":\"in_progress\"}}");
        await Ev($$$"""data: {"type":"response.output_item.added","output_index":0,"item":{"type":"function_call","id":"{{{id}}}","call_id":"{{{call}}}","name":"agir","arguments":""}}""");
        int fecha = args.IndexOf('}'); PrimeiroEm = Agora; var rel = Stopwatch.StartNew(); int n = 0;
        for (int i = 0; i < args.Length; i += 4, n++)
        {
            if (falha == -1 && i > args.Length / 2) return;
            await Ev($$"""data: {"type":"response.function_call_arguments.delta","item_id":"{{id}}","output_index":0,"delta":{{J(args.Substring(i, Math.Min(4, args.Length - i)))}}}""");
            if (fecha >= i && fecha < i + 4) PrimeiraAcaoEm = Agora;
            double falta = n * 1000.0 / PedacosPorSegundo - rel.Elapsed.TotalMilliseconds; if (falta > 12) await Task.Delay((int)falta, _fim.Token);
        }
        await Ev($$"""data: {"type":"response.function_call_arguments.done","item_id":"{{id}}","output_index":0,"arguments":{{J(args)}}}""");
        await Ev($$$"""data: {"type":"response.output_item.done","output_index":0,"item":{"type":"function_call","id":"{{{id}}}","call_id":"{{{call}}}","name":"agir","arguments":{{{J(args)}}}}}""");
        TerminouEm = Agora;
        var custo = Custo is { } cu ? ",\"cost\":" + JsonSerializer.Serialize(cu) : "";
        await Ev("data: {\"type\":\"response.completed\",\"response\":{\"status\":\"completed\",\"usage\":{\"input_tokens\":2500,\"output_tokens\":80,\"total_tokens\":2580" + custo + "}}}");
        await Ev("data: [DONE]");
    }

    // ---------- transcritor ----------

    static string? OpcaoErrada(System.Collections.Specialized.NameValueCollection q)
    {
        double? N(string n) => q[n] is { } v ? double.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : double.NaN : null;
        bool Fora(string n, double a, double b) => N(n) is { } v && !(v >= a && v <= b);
        foreach (var k in q.AllKeys) if (k is not ("model" or "audio_format" or "language_code" or "commit_strategy" or "vad_silence_threshold_secs")) return "opção desconhecida " + k;
        if (q["audio_format"] != "pcm_24000") return "audio_format";
        if (q["language_code"] is not (null or { Length: 2 })) return "language_code";
        if (q["commit_strategy"] != "turn_prediction") return "commit_strategy";
        return Fora("vad_silence_threshold_secs", 0.192, 3) ? "faixa" : null;
    }

    async Task Ditar(HttpListenerContext c)
    {
        if (Falhas.TryDequeue(out int f)) { await Erro(c, f, "recusado"); return; }
        if (OpcaoErrada(c.Request.QueryString) is { } errada) { Erros.Enqueue("transcritor: " + errada); await Erro(c, 400, "Unknown realtime connection parameter."); return; }      // como o OpenRouter real
        var ws = (await c.AcceptWebSocketAsync(c.Request.Headers["Sec-WebSocket-Protocol"])).WebSocket; using var um = new SemaphoreSlim(1, 1); Interlocked.Increment(ref Abertas);
        async Task Diz(string j) { await um.WaitAsync(); try { if (ws.State == WebSocketState.Open) await ws.SendAsync(Encoding.UTF8.GetBytes(j), WebSocketMessageType.Text, true, default); } catch (WebSocketException) { } finally { um.Release(); } }
        if (RecusaDitado is { } ruim)
        {
            await Diz($$"""{"message_type":"invalid_request","error":{{JsonSerializer.Serialize(ruim)}}}"""); await ws.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "client_frame_rejected", default); return;
        }
        await Task.Delay(150); await Diz("""{"message_type":"session_started","session_id":"s","config":{"sample_rate":24000,"audio_format":"pcm_24000"}}"""); await Diz("""{"type":"openrouter.session.started","session_id":"x"}""");
        Recitar = x => { FalaComecou = Agora; return Falar(x); };
        var buf = new byte[1 << 20]; var tudo = new MemoryStream();
        while (ws.State == WebSocketState.Open)
        {
            var r = await ws.ReceiveAsync(buf, _fim.Token); if (r.MessageType == WebSocketMessageType.Close) break;
            tudo.Write(buf, 0, r.Count); if (!r.EndOfMessage) continue;
            using var d = JsonDocument.Parse(tudo.ToArray()); tudo.SetLength(0); var e = d.RootElement;
            if (e.EnumerateObject().Any(p => p.Name is not ("message_type" or "audio_base_64" or "commit" or "sample_rate")) || e.GetProperty("message_type").GetString() != "input_audio_chunk" || e.GetProperty("commit").GetBoolean() || e.GetProperty("sample_rate").GetInt32() != 24000) { Erros.Enqueue("transcritor: mensagem " + e.GetRawText()[..80]); continue; }
            var pcm = Convert.FromBase64String(e.GetProperty("audio_base_64").GetString()!); Interlocked.Increment(ref Audios);
            if (pcm.Length % 2 != 0 || pcm.Length is < 4800 or > 48000) Erros.Enqueue($"transcritor: pedaço de {pcm.Length} bytes");
            double soma = 0; for (int i = 0; i + 1 < pcm.Length; i += 2) { double v = BitConverter.ToInt16(pcm, i); soma += v * v; }
            if (Math.Sqrt(soma / Math.Max(1, pcm.Length / 2)) > 600 && Interlocked.CompareExchange(ref FalaComecou, Agora, 0) == 0) _ = Falar(Ditado);
        }
        if (ws.State == WebSocketState.CloseReceived) await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client_closed", default);
        Interlocked.Increment(ref Fechadas);

        async Task Falar(Dito[] ditado)
        {
            var rel = Stopwatch.StartNew();
            foreach (var x in ditado.OrderBy(x => x.Ms))
            {
                double falta = x.Ms - rel.Elapsed.TotalMilliseconds; if (falta > 1) await Task.Delay((int)falta);
                var tipo = x.Tipo == 'c' ? "committed_transcript" : "partial_transcript";
                if (x.Tipo == 'c') DelegouEm = Agora;
                var j = $$"""{"message_type":"{{tipo}}","text":{{JsonSerializer.Serialize(x.Texto)}}{{(x.Tipo switch { 'p' => ",\"turn_probability\":0.12", 'e' => ",\"turn_probability\":0.49", _ => "" })}}}"""; await Diz(j);
                if (x.Tipo == 'p') await Diz(j);                       // o serviço repete parciais como sinal de vida
                if (x.Tipo == 'c') await Diz("""{"message_type":"partial_transcript","text":"","turn_probability":0}""");
            }
        }
    }

    // ---------- voz ----------

    sealed class Ligacao(Simulador s, WebSocket ws, bool live)
    {
        readonly SemaphoreSlim _um = new(1, 1);
        async Task Diz(string j) { await _um.WaitAsync(); try { if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived) await ws.SendAsync(Encoding.UTF8.GetBytes(j), WebSocketMessageType.Text, true, default); } finally { _um.Release(); } }
        static string J(string t) => JsonSerializer.Serialize(t);
        static readonly HashSet<string> CamposLive = ["instructions", "input", "audio", "speech_eagerness", "delegation", "store", "model", "safety_identifier"], CamposDuplex = ["type", "instructions", "output_modalities", "audio", "reasoning", "tools", "tool_choice"];

        public async Task Rodar()
        {
            var buf = new byte[1 << 20]; bool aberta = false; var tudo = new MemoryStream(); var ids = new HashSet<string>();
            while (ws.State == WebSocketState.Open)
            {
                var r = await ws.ReceiveAsync(buf, s._fim.Token);
                if (r.MessageType == WebSocketMessageType.Close) break;
                tudo.Write(buf, 0, r.Count); if (!r.EndOfMessage) continue;
                using var d = JsonDocument.Parse(tudo.ToArray()); tudo.SetLength(0); var e = d.RootElement; var tipo = e.GetProperty("type").GetString()!;
                void Reclama(string m) => s.Erros.Enqueue($"voz: {m} ({tipo})");
                if (!aberta)
                {
                    if (tipo != (live ? "session.start" : "session.update")) { Reclama("primeiro evento errado"); continue; }
                    var ss = e.GetProperty("session");
                    foreach (var p in ss.EnumerateObject()) if (!(live ? CamposLive : CamposDuplex).Contains(p.Name)) Reclama("campo desconhecido " + p.Name);
                    var formato = live ? ss.GetProperty("audio").GetProperty("format") : ss.GetProperty("audio").GetProperty("input").GetProperty("format");
                    if (formato.GetProperty("type").GetString() != "audio/pcm" || formato.GetProperty("rate").GetInt32() != 24000) Reclama("formato");
                    if (live && ss.GetProperty("delegation").GetProperty("type").GetString() != "client") Reclama("delegation");
                    await Task.Delay(150);
                    aberta = true; await Diz(live ? """{"type":"session.started","event_id":"e0","session":{"id":"s1","status":"active"}}""" : """{"type":"session.updated","session":{}}""");
                    continue;
                }
                switch (tipo)
                {
                    case "session.input_audio.append" when live:
                    case "input_audio_buffer.append" when !live:
                        var pcm = Convert.FromBase64String(e.GetProperty("audio").GetString()!); Interlocked.Increment(ref s.Audios);
                        if (pcm.Length == 0 || pcm.Length % 2 != 0) Reclama("áudio ímpar ou vazio");
                        double soma = 0; for (int i = 0; i + 1 < pcm.Length; i += 2) { double v = BitConverter.ToInt16(pcm, i); soma += v * v; }
                        if (Math.Sqrt(soma / (pcm.Length / 2)) > 600 && Interlocked.CompareExchange(ref s.FalaComecou, Agora, 0) == 0) _ = Falar(ids);
                        break;
                    case "session.commentary.append" or "session.thinking.append" when live:
                        var id = e.GetProperty("delegation_id").ValueKind == JsonValueKind.Null ? null : e.GetProperty("delegation_id").GetString();
                        if (id != null) lock (ids) if (!ids.Contains(id)) Reclama("delegação desconhecida");
                        bool voz = tipo.Contains("commentary"); var texto = e.GetProperty("content").GetString()!;
                        s.Contados.Enqueue((texto, voz, id)); await Diz($$"""{"type":"{{tipo}}ed"}""");
                        if (voz) await Tocar(texto, 1200);
                        break;
                    case "session.close" when live: await Diz("""{"type":"session.closed","reason":"close_requested","usage":{"seconds":3}}"""); Interlocked.Increment(ref s.Fechadas); break;
                    case "input_video_buffer.append" when !live:
                        if (Convert.FromBase64String(e.GetProperty("video").GetString()!) is not [0xFF, 0xD8, ..]) Reclama("quadro não é JPEG");
                        Interlocked.Increment(ref s.Quadros); break;
                    case "conversation.item.create" when !live:
                        var item = e.GetProperty("item"); if (item.GetProperty("type").GetString() != "function_call_output" || item.GetProperty("call_id").GetString() != "call_d") Reclama("item");
                        s.Resultados.Enqueue(item.GetProperty("output").GetString()!); await Tocar("Pronto.", 400); break;
                    default: Reclama("evento desconhecido"); break;
                }
            }
            if (ws.State == WebSocketState.CloseReceived) await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client_closed", default);
            if (!live) Interlocked.Increment(ref s.Fechadas);
        }

        async Task Tocar(string texto, int ms)
        {
            await Diz(live ? $$"""{"type":"session.output_transcript.delta","delta":{{J(texto)}},"start_ms":0,"end_ms":1}""" : $$"""{"type":"response.output_audio_transcript.delta","delta":{{J(texto)}}}""");
            var p = new byte[4800];
            for (int i = 0; i < 2400; i++) BitConverter.TryWriteBytes(p.AsSpan(i * 2), (short)(Math.Sin(i * 0.11) * 5000));
            for (int t = 0; t < ms; t += 100) await Diz($$"""{"type":"{{(live ? "session" : "response")}}.output_audio.delta","delta":"{{Convert.ToBase64String(p)}}"}""");
        }

        /// <summary>Solta a transcrição no ritmo do roteiro, contado a partir do momento em que ouviu som de verdade.</summary>
        async Task Falar(HashSet<string> ids)
        {
            var rel = Stopwatch.StartNew(); var f = s.Roteiro;
            async Task Ate(int ms) { double falta = ms - rel.Elapsed.TotalMilliseconds; if (falta > 1) await Task.Delay((int)falta); }
            if (live && f != null)
            {
                var passos = f.Pedacos.Select(p => (p.Ms, (string?)p.Texto)).ToList(); if (f.DelegaMs is { } q) passos.Add((q, null)); if (f.DeNovoMs is { } q2) passos.Add((q2, null));
                foreach (var (ms, t) in passos.OrderBy(x => x.Item1))
                {
                    await Ate(ms);
                    if (t != null) await Diz($$"""{"type":"session.input_transcript.delta","event_id":"t","delta":{{J(t)}},"start_ms":{{ms}},"end_ms":{{ms + 100}}}""");
                    else { var id = "item_" + Guid.NewGuid().ToString("N")[..6]; lock (ids) ids.Add(id); s.DelegouEm = Agora; await Diz($$$"""{"type":"session.delegation.created","event_id":"d","offset_ms":{{{ms}}},"delegation":{"id":"{{{id}}}","type":"delegation","target":"client"}}"""); }
                }
            }
            else if (!live && s.ChamadaDireta is { } c) { await Ate(c.Ms); s.DelegouEm = Agora; await Diz($$"""{"type":"response.function_call_arguments.done","call_id":"call_d","name":"agir","arguments":{{J(c.Args)}}}"""); }
        }
    }

    /// <summary>Cérebro de brinquedo do modo --simulador: responde a poucas frases, sem internet.</summary>
    static string Exemplo(Recebido r)
    {
        var p = Programas.Normal(r.Pedido);
        if (p.Contains("calculadora")) return """{"tarefa":"Fazer uma conta","acoes":[{"t":"abrir","alvo":"Calculadora"},{"t":"digitar","texto":"12*12="}],"situacao":"feito","falar":"12 vezes 12 dá 144."}""";
        if (p.Contains("mostr") || p.Contains("desenh")) return """{"tarefa":"Desenhar na tela","acoes":[{"t":"mostrar","forma":"desenho","caminho":"M500,500 L700,350 L900,500 L900,700 L500,700 Z","fundo":"#F2D6A2"},{"t":"mostrar","forma":"destaque","x":660,"y":580,"largura":80,"altura":120,"cor":"verde"},{"t":"mostrar","forma":"nota","x":930,"y":480,"texto":"Uma casa, desenhada por cima da tela."}],"situacao":"feito","falar":"Desenhei uma casa."}""";
        if (p.Contains("confirma")) return """{"tarefa":"Testar a confirmação","acoes":[{"t":"mostrar","forma":"circulo","x":800,"y":450,"rx":90,"ry":60,"confirmar":"Vou desenhar um círculo na tela. É só um teste."}],"situacao":"feito","falar":"Você autorizou, então desenhei."}""";
        return """{"tarefa":"Responder","acoes":[],"situacao":"feito","falar":"Este é o simulador. Tente: abre a calculadora, desenha uma casa, ou testa a confirmação."}""";
    }

    public void Dispose() { _fim.Cancel(); _porta.Close(); }
}
