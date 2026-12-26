using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
namespace Snapdive.Modelos;

/// <summary>Uma conta usada pelo programa oficial do serviço. O login acontece no site dele e fica guardado por ele: o Snapdive não vê nem copia a credencial, só conversa com o programa.</summary>
public abstract class Programa : IDisposable
{
    /// <summary>Uma parte do que vai na pergunta: texto ou imagem JPEG em base64.</summary>
    protected sealed record Bloco(string Texto, string? Jpeg = null);
    const int MaxTelas = 40;
    static readonly TimeSpan Silencio = TimeSpan.FromSeconds(90);

    readonly SemaphoreSlim _vez = new(1, 1); readonly string _pasta; readonly int? _porta; readonly bool _descartavel;
    string _instrucoes = "", _jeito = ""; string? _ancora; bool _cortada; int _telas; bool _aberta, _usada;

    protected Programa(Servico servico, string? pasta, int? porta)
    {
        (Servico, _porta, _descartavel) = (servico, porta, pasta == null); _pasta = Path.Combine(pasta ?? Path.Combine(Path.GetTempPath(), "snapdive-programas-" + Guid.NewGuid().ToString("N")), "programas", servico.Id);
        Dentro = File.Exists(Marca);
    }
    public Servico Servico { get; }
    /// <summary>Na última conferência, a pessoa estava com a conta aberta no programa.</summary>
    public bool Dentro { get; private set; }
    string Marca => Path.Combine(_pasta, "entrou");
    protected string Pasta(string nome) { var p = Path.Combine(_pasta, nome); Directory.CreateDirectory(p); return p; }

    // ---------- o programa ----------

    protected abstract string Arquivo { get; }
    protected abstract string[] Lugares { get; }
    protected abstract string[] Estado { get; }
    protected abstract string[] Entrada { get; }
    protected abstract bool Entrou(int codigo, string saida);
    protected virtual void Ambiente(IDictionary<string, string?> a) { }

    string? Achar() => _porta != null ? Environment.ProcessPath : Lugares.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(Path.IsPathFullyQualified)).Select(d => Path.Combine(d, Arquivo)).FirstOrDefault(File.Exists);
    public bool Instalado => Achar() != null;

    protected Process Ligar(IEnumerable<string> args, string sala)
    {
        var i = new ProcessStartInfo(Achar() ?? throw new FalhaModelo(Tr("Falta o programa oficial: {0}. Conecte de novo pelo menu.", Servico.Nome))) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = sala };
        if (_porta is { } p) foreach (var a in new[] { "--falso", Servico.Id, p.ToString() }) i.ArgumentList.Add(a);
        foreach (var a in args) i.ArgumentList.Add(a); Ambiente(i.Environment);
        try { return Process.Start(i)!; } catch (System.ComponentModel.Win32Exception) { throw new FalhaModelo(Tr("Não consegui abrir o programa oficial: {0}.", Servico.Nome)); }
    }
    async Task<(int Codigo, string Saida)> Chamar(string[] args, TimeSpan prazo, CancellationToken ct)
    {
        using var p = Ligar(args, Pasta("sala")); p.StandardInput.Close(); using var fim = CancellationTokenSource.CreateLinkedTokenSource(ct); fim.CancelAfter(prazo);
        var (o, e) = (p.StandardOutput.ReadToEndAsync(fim.Token), p.StandardError.ReadToEndAsync(fim.Token));
        try { await p.WaitForExitAsync(fim.Token); return (p.ExitCode, await o + await e); }
        catch (OperationCanceledException) { Canal.Matar(p); ct.ThrowIfCancellationRequested(); return (-1, ""); }
    }

    /// <summary>Pergunta ao programa se há conta aberta. Não gasta nada.</summary>
    public async Task<bool> Conferir(CancellationToken ct)
    {
        if (!Instalado) return Marcar(false); var (c, s) = await Chamar(Estado, TimeSpan.FromSeconds(20), ct); return c == -1 ? Dentro : Marcar(Entrou(c, s));
    }
    /// <summary>Abre a entrada oficial no navegador e espera a pessoa terminar.</summary>
    public async Task<bool> Entrar(CancellationToken ct) { await Fechar(); await Chamar(Entrada, TimeSpan.FromMinutes(5), ct); return await Conferir(ct); }
    bool Marcar(bool sim) { Dentro = sim; if (sim) { Directory.CreateDirectory(_pasta); File.WriteAllText(Marca, ""); } else if (File.Exists(Marca)) File.Delete(Marca); return sim; }

    // ---------- a conversa ----------

    /// <summary>Abre uma conversa nova, com estas instruções.</summary>
    protected abstract Task Abrir(Receita r, string instrucoes, CancellationToken ct);
    /// <summary>Uma pergunta e a resposta, em pedaços.</summary>
    protected abstract Task Perguntar(Receita r, List<Bloco> blocos, Action<string> aoPedaco, CancellationToken ct);
    /// <summary>Interrompe a resposta em andamento. Falso se o programa não obedeceu a tempo.</summary>
    protected abstract Task<bool> Parar();
    protected abstract void Largar();
    /// <summary>O que muda aqui exige conversa nova.</summary>
    protected abstract string Jeito(Receita r);

    /// <summary>A última resposta desta conversa: o que vier depois dela no histórico é novidade.</summary>
    public void Respondeu(string item) => _ancora = item;

    public async Task Pensar(Receita r, string instrucoes, IReadOnlyList<string> itens, Action<string> aoPedaco, CancellationToken ct)
    {
        await _vez.WaitAsync(ct);
        try
        {
            bool serve = _aberta && _instrucoes == instrucoes && _jeito == Jeito(r) && _telas < MaxTelas; int k = serve && _ancora != null ? Ultimo(itens, _ancora) : -1; var ancora = _ancora; bool nova = serve && ancora == null && _cortada;
            if (!serve || _usada && k < 0 && !nova) { await Comecar(r, instrucoes, ct); k = -1; }
            var blocos = Blocos(itens.Skip(k + 1).ToList(), k < 0); if (_cortada) blocos.Insert(0, new("[Snapdive] O que veio antes foi cortado no meio. Vale só o que segue:")); _cortada = false; _telas += blocos.Count(b => b.Jpeg != null); _usada = true; _ancora = null;
            try { await Perguntar(r, blocos, aoPedaco, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { bool parou = false; try { parou = await Parar(); } catch (Exception e) when (e is IOException or FalhaModelo or InvalidOperationException or OperationCanceledException) { } if (!parou) Soltar(); else (_ancora, _cortada) = (k >= 0 ? ancora : null, true); throw; }      // a conversa continua servindo: reabrir custava de 0,7 a 2 s
            catch (Exception e) when (e is IOException or InvalidOperationException or JsonException or KeyNotFoundException) { Soltar(); throw new FalhaModelo(Tr("O programa oficial fechou no meio: {0}.", Servico.Nome), tentarDeNovo: true); }
            catch (FalhaModelo) { Soltar(); throw; }
        }
        finally { _vez.Release(); }
    }
    async Task Comecar(Receita r, string instrucoes, CancellationToken ct)
    {
        (_aberta, _usada, _telas, _ancora, _cortada) = (false, false, 0, null, false);
        try { await Abrir(r, instrucoes, ct); } catch (Exception e) when (e is IOException or InvalidOperationException or JsonException or KeyNotFoundException) { Soltar(); throw new FalhaModelo(Tr("O programa oficial não respondeu: {0}.", Servico.Nome), tentarDeNovo: true); } catch { Soltar(); throw; }
        (_aberta, _instrucoes, _jeito) = (true, instrucoes, Jeito(r));
    }
    /// <summary>Deixa o programa aberto e a conversa pronta, para o primeiro pedido não esperar por isso.</summary>
    public async Task Aquecer(Receita r, string instrucoes)
    {
        if (!Dentro || !await _vez.WaitAsync(0)) return;
        try { if (!_aberta || _usada || _instrucoes != instrucoes || _jeito != Jeito(r)) await Comecar(r, instrucoes, new CancellationTokenSource(20000).Token); } catch (Exception e) when (e is FalhaModelo or OperationCanceledException) { } finally { _vez.Release(); }
    }
    void Soltar() { _aberta = false; Largar(); }
    async Task Fechar() { await _vez.WaitAsync(); try { Soltar(); } finally { _vez.Release(); } }

    static int Ultimo(IReadOnlyList<string> itens, string qual) { for (int i = itens.Count - 1; i >= 0; i--) if (itens[i] == qual) return i; return -1; }
    static List<Bloco> Blocos(IReadOnlyList<string> itens, bool comeco)
    {
        bool conversa = comeco && itens.Any(i => i.StartsWith("{\"type\":\"function_call") || i.Contains("\"role\":\"assistant\"")); var l = new List<Bloco>(); if (conversa) l.Add(new("[Snapdive] A conversa até aqui, do mais antigo ao mais novo:"));
        foreach (var t in itens)
        {
            using var d = JsonDocument.Parse(t); var i = d.RootElement; static string T(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            switch (T(i, "type"))
            {
                case "function_call": l.Add(new("Você respondeu: " + T(i, "arguments"))); break;
                case "function_call_output": l.Add(new("Resultado: " + T(i, "output"))); break;
                default:
                    bool eu = T(i, "role") == "user";
                    foreach (var c in i.GetProperty("content").EnumerateArray())
                        if (T(c, "image_url") is { Length: > 0 } u) l.Add(new("", u[(u.IndexOf(',') + 1)..]));
                        else if (T(c, "text") is { Length: > 0 } s && !s.StartsWith("[Snapdive] (imagem antiga")) l.Add(new(!eu ? "Você disse: " + s : conversa && !s.StartsWith('[') ? "Usuário: " + s : s));
                    break;
            }
        }
        return l;
    }

    /// <summary>Traduz a recusa do programa para uma frase que serve à pessoa.</summary>
    protected FalhaModelo Recusou(string texto, string codigo = "")
    {
        var t = (codigo + " " + texto).ToLowerInvariant(); bool Tem(params string[] p) => p.Any(t.Contains); var curto = texto.Trim(' ', '\n', '\r', '\u26A0', '\uFE0F').ReplaceLineEndings(" "); if (curto.Length > 180) curto = curto[..179] + "…";
        if (Tem("authenticat", "log in", "login", "sign in", "signed in", "unauthorized", "verification required", "credentials")) { Marcar(false); return new(Tr("{0} pediu para entrar de novo. Abra o menu.", Servico.Nome)); }
        if (Tem("limit reached", "quota", "hit your", "usage limit", "resource_exhausted", "rate limit", "too many requests", "429")) return new(Tr("O limite do seu plano acabou por agora: {0}.", Servico.Nome) + " " + curto, limite: true);
        return new((Tr("O modelo falhou.") + " " + curto).Trim(), tentarDeNovo: Tem("overloaded", "unavailable", "capacity", "timeout", "deadline", "connection", "500", "502", "503", "529"));
    }

    public void Dispose()
    {
        Soltar(); if (_descartavel) try { Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(_pasta)!)!, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>O programa aberto, trocando uma linha de JSON por vez.</summary>
    protected sealed class Canal : IDisposable
    {
        readonly Process _p; readonly Channel<string> _linhas = Channel.CreateUnbounded<string>(); string _erro = "";
        public Canal(Process p)
        {
            _p = p; _ = Task.Run(async () => { try { while (await p.StandardOutput.ReadLineAsync() is { } l) if (l.StartsWith('{')) _linhas.Writer.TryWrite(l); } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { } _linhas.Writer.TryComplete(); });
            _ = Task.Run(async () => { try { while (await p.StandardError.ReadLineAsync() is { } l) if (l.Trim().Length > 0) _erro = l; } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { } });
        }
        public async Task Enviar(string json, CancellationToken ct = default) { var s = _p.StandardInput.BaseStream; await s.WriteAsync(Encoding.UTF8.GetBytes(json + "\n"), ct); await s.FlushAsync(ct); }
        /// <summary>A próxima linha. Quieto demais ou fechado vira erro.</summary>
        public async Task<JsonDocument> Ler(CancellationToken ct, TimeSpan? prazo = null)
        {
            using var fim = CancellationTokenSource.CreateLinkedTokenSource(ct); fim.CancelAfter(prazo ?? Silencio);
            try { return JsonDocument.Parse(await _linhas.Reader.ReadAsync(fim.Token)); }
            catch (ChannelClosedException) { throw new IOException(_erro); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new FalhaModelo(Tr("O modelo parou de responder no meio."), tentarDeNovo: true); }
        }
        public static void Matar(Process p) { try { p.Kill(true); p.WaitForExit(3000); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { } }
        public void Dispose() { Matar(_p); _p.Dispose(); }
    }
}

/// <summary>Claude Code oficial, sem nenhuma das ferramentas dele: só pensa. Quem age é o Snapdive, com as mesmas travas de sempre.</summary>
public sealed class ProgramaClaude(string? pasta, int? porta) : Programa(Servico.Achar("claude-conta"), pasta, porta)
{
    static readonly string Casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    protected override string Arquivo => "claude.exe";
    protected override string[] Lugares => [Path.Combine(Casa, @".local\bin"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\node_modules\@anthropic-ai\claude-code\bin")];
    protected override string[] Estado => ["auth", "status"];
    protected override string[] Entrada => ["auth", "login", "--claudeai"];
    protected override bool Entrou(int codigo, string saida)
    {
        int i = saida.IndexOf('{'), f = saida.LastIndexOf('}'); if (i < 0 || f < i) return false;
        try { using var j = JsonDocument.Parse(saida[i..(f + 1)]); return j.RootElement.TryGetProperty("loggedIn", out var v) && v.ValueKind == JsonValueKind.True; } catch (JsonException) { return false; }
    }
    /// <summary>Tira as variáveis que trocariam a conta por uma chave, ou que são de outra sessão do Claude Code. O programa se apresenta como aberto pelo Snapdive.</summary>
    protected override void Ambiente(IDictionary<string, string?> a)
    {
        foreach (var n in a.Keys.Where(k => k.StartsWith("CLAUDE", StringComparison.OrdinalIgnoreCase) && !k.Equals("CLAUDE_CONFIG_DIR", StringComparison.OrdinalIgnoreCase) || k.ToUpperInvariant() is "ANTHROPIC_API_KEY" or "ANTHROPIC_AUTH_TOKEN" or "ANTHROPIC_BASE_URL").ToList()) a.Remove(n);
        a["CLAUDE_CODE_ENTRYPOINT"] = "snapdive"; a["DISABLE_AUTOUPDATER"] = "1";
    }

    Canal? _c; int _n; string _esforco = "";
    protected override string Jeito(Receita r) => r.Modelo;
    protected override async Task Abrir(Receita r, string instrucoes, CancellationToken ct)
    {
        Largar(); var sala = Pasta("sala"); var arq = Path.Combine(Pasta("ordens"), "instrucoes.txt"); await File.WriteAllTextAsync(arq, instrucoes, ct);
        _c = new(Ligar(["-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--include-partial-messages", "--tools", "", "--strict-mcp-config", "--setting-sources", "", "--disable-slash-commands", "--no-session-persistence", "--model", r.Modelo, "--effort", r.Esforco, "--system-prompt-file", arq], sala)); _esforco = r.Esforco;
        await Mandar("""{"subtype":"initialize"}""", ct);        // só volta com o programa pronto: o primeiro pedido não espera ele abrir
    }
    /// <summary>Uma ordem ao programa, fora da conversa. Falso se ele recusou.</summary>
    async Task<bool> Mandar(string ordem, CancellationToken ct)
    {
        var id = $"ordem-{++_n}"; await _c!.Enviar($$"""{"type":"control_request","request_id":"{{id}}","request":{{ordem}}}""", ct);
        while (true) { using var j = await _c.Ler(ct, TimeSpan.FromSeconds(20)); if (Txt(j.RootElement, "type") == "control_response" && j.RootElement.GetProperty("response") is var r && Txt(r, "request_id") == id) return Txt(r, "subtype") == "success"; }
    }
    protected override async Task Perguntar(Receita r, List<Bloco> blocos, Action<string> aoPedaco, CancellationToken ct)
    {
        // desenho pensa mais: muda na mesma conversa, sem reabrir o programa. Se a versão dele não aceitar, segue como está
        if (_esforco != r.Esforco) { await Mandar($$$"""{"subtype":"apply_flag_settings","settings":{"effortLevel":"{{{r.Esforco}}}"}}""", ct); _esforco = r.Esforco; }
        var partes = blocos.Select(b => b.Jpeg == null ? $$"""{"type":"text","text":{{JsonSerializer.Serialize(b.Texto)}}}""" : $$$"""{"type":"image","source":{"type":"base64","media_type":"image/jpeg","data":"{{{b.Jpeg}}}"}}""");
        await _c!.Enviar($$$"""{"type":"user","message":{"role":"user","content":[{{{string.Join(',', partes)}}}]},"parent_tool_use_id":null}""", ct); string erro = "", codigo = "";
        while (true)
        {
            using var j = await _c.Ler(ct); var e = j.RootElement;
            switch (Txt(e, "type"))
            {
                case "stream_event" when e.GetProperty("event") is var v && Txt(v, "type") == "content_block_delta" && v.GetProperty("delta") is var d && Txt(d, "type") == "text_delta": aoPedaco(Txt(d, "text")); break;
                case "assistant" when e.TryGetProperty("error", out var x) && x.ValueKind == JsonValueKind.String: (codigo, erro) = (x.GetString()!, Texto(e)); break;
                case "result":
                    if (e.TryGetProperty("is_error", out var ruim) && ruim.ValueKind == JsonValueKind.True) throw Recusou(erro.Length > 0 ? erro : Txt(e, "result") is { Length: > 0 } t ? t : Txt(e, "subtype"), codigo);
                    return;
            }
        }
        static string Texto(JsonElement e) => e.TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.Array ? string.Join(' ', c.EnumerateArray().Select(b => Txt(b, "text"))) : "";
    }
    static string Txt(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    protected override async Task<bool> Parar()
    {
        await _c!.Enviar($$$"""{"type":"control_request","request_id":"parar-{{{++_n}}}","request":{"subtype":"interrupt"}}"""); long fim = Environment.TickCount64 + 3000;
        while (Environment.TickCount64 < fim) { using var j = await _c.Ler(default, TimeSpan.FromSeconds(3)); if (Txt(j.RootElement, "type") == "result") return true; }
        return false;
    }
    protected override void Largar() { _c?.Dispose(); _c = null; }
}

/// <summary>Antigravity oficial do Google, pelo protocolo que ele oferece a editores. As ferramentas próprias dele ficam todas trancadas, e a conversa com os prints é apagada ao fechar.</summary>
public sealed class ProgramaAntigravity(string? pasta, int? porta) : Programa(Servico.Achar("antigravity"), pasta, porta)
{
    protected override string Arquivo => "agy.exe";
    protected override string[] Lugares => [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"agy\bin")];
    protected override string[] Estado => ["login", "--status"];
    protected override string[] Entrada => ["login"];
    protected override bool Entrou(int codigo, string saida) => codigo == 0;

    /// <summary>Toda ferramenta que ele tentar usar é negada antes de rodar: um texto malicioso na tela não pode agir por fora das travas do Snapdive.</summary>
    const string Tranca = """{"snapdive":{"PreToolUse":[{"matcher":".*","hooks":[{"type":"command","command":"echo {\"decision\":\"deny\",\"reason\":\"Snapdive: no tools here. Answer with the JSON only.\"}","timeout":5}]}]}}""";
    Canal? _c; int _n; string _sessao = "", _modelo = ""; List<string> _modelos = [];
    protected override string Jeito(Receita r) => "";
    protected override async Task Abrir(Receita r, string instrucoes, CancellationToken ct)
    {
        var sala = Pasta("sala"); Directory.CreateDirectory(Path.Combine(sala, ".agents")); await File.WriteAllTextAsync(Path.Combine(sala, ".agents", "hooks.json"), Tranca, ct);
        if (_c == null)
        {
            Limpar(); _c = new(Ligar(["acp", "--gemini-dir=" + Pasta("dados"), "--include-default-customizations=false", "--disable-telemetry"], sala));
            using var _ = await Pedir("initialize", """{"protocolVersion":1,"clientCapabilities":{},"clientInfo":{"name":"snapdive","version":"1"}}""", null, ct);
        }
        using var s = await Pedir("session/new", $$$$"""{"cwd":{{{{J(sala)}}}},"mcpServers":[],"_meta":{"antigravity":{"systemPrompt":{"append":{{{{J(instrucoes)}}}} } } } }""", null, ct); var q = s.RootElement.GetProperty("result"); _sessao = q.GetProperty("sessionId").GetString()!; _modelo = "";
        _modelos = q.TryGetProperty("models", out var m) && m.TryGetProperty("availableModels", out var l) ? [.. l.EnumerateArray().Select(x => x.GetProperty("modelId").GetString()!)] : [];
    }
    /// <summary>O modelo com o esforço pedido. Se a conta não tem mais aquele, vale o parente mais próximo.</summary>
    string Escolher(Receita r) { var quer = $"{r.Modelo}-{r.Esforco}"; return _modelos.Contains(quer) ? quer : _modelos.FirstOrDefault(m => m.StartsWith(r.Modelo)) ?? _modelos.FirstOrDefault(m => m.EndsWith("-low")) ?? ""; }
    protected override async Task Perguntar(Receita r, List<Bloco> blocos, Action<string> aoPedaco, CancellationToken ct)
    {
        if (Escolher(r) is { Length: > 0 } m && m != _modelo) { using var _ = await Pedir("session/set_model", $$"""{"sessionId":{{J(_sessao)}},"modelId":{{J(m)}}}""", null, ct); _modelo = m; }
        var partes = blocos.Select(b => b.Jpeg == null ? $$"""{"type":"text","text":{{J(b.Texto)}}}""" : $$"""{"type":"image","mimeType":"image/jpeg","data":"{{b.Jpeg}}"}"""); var tudo = new StringBuilder(); bool objeto = false;
        using var f = await Pedir("session/prompt", $$"""{"sessionId":{{J(_sessao)}},"prompt":[{{string.Join(',', partes)}}]}""", p => { tudo.Append(p); objeto |= p.Contains('{'); aoPedaco(p); }, ct);
        // cota e login vêm como se fossem resposta
        var t = tudo.ToString().TrimStart(); if (!objeto && (t.Length == 0 || t.StartsWith('\u26A0') || t.StartsWith("Agent execution") || t.StartsWith("Usage Limit") || t.StartsWith("Verification Required") || t.StartsWith("Agent connection"))) throw Recusou(t);
    }
    static string J(string s) => JsonSerializer.Serialize(s);
    async Task<JsonDocument> Pedir(string metodo, string dados, Action<string>? aoPedaco, CancellationToken ct)
    {
        int id = ++_n; await _c!.Enviar($$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{metodo}}","params":{{dados}}}""", ct);
        while (true)
        {
            var j = await _c.Ler(ct); bool fica = false;
            try
            {
                var e = j.RootElement; bool pede = e.TryGetProperty("method", out var nome); e.TryGetProperty("id", out var de);
                if (!pede && de.ValueKind == JsonValueKind.Number && de.GetInt32() == id) { if (e.TryGetProperty("error", out var x)) throw Recusou(x.GetRawText()); fica = true; return j; }
                if (pede && de.ValueKind != JsonValueKind.Undefined) await _c.Enviar($$$"""{"jsonrpc":"2.0","id":{{{de.GetRawText()}}},"result":{"outcome":{"outcome":"cancelled"} } }""", ct);      // ele pediu licença para uma ferramenta: não
                else if (aoPedaco != null && pede && nome.GetString() == "session/update" && e.GetProperty("params").GetProperty("update") is var u && u.GetProperty("sessionUpdate").GetString() == "agent_message_chunk" && u.GetProperty("content").TryGetProperty("text", out var t)) aoPedaco(t.GetString()!);
            }
            finally { if (!fica) j.Dispose(); }
        }
    }
    protected override async Task<bool> Parar()
    {
        int id = _n; await _c!.Enviar($$"""{"jsonrpc":"2.0","method":"session/cancel","params":{"sessionId":{{J(_sessao)}} } }"""); long fim = Environment.TickCount64 + 3000;
        while (Environment.TickCount64 < fim) { using var j = await _c.Ler(default, TimeSpan.FromSeconds(3)); if (!j.RootElement.TryGetProperty("method", out _) && j.RootElement.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.Number && i.GetInt32() == id) return true; }
        return false;
    }
    protected override void Largar() { if (_c == null) return; _c.Dispose(); _c = null; Limpar(); }
    /// <summary>O programa grava em disco cada conversa, com os prints da tela. Aqui elas não sobram.</summary>
    void Limpar()
    {
        var d = Path.Combine(Pasta("dados"), "antigravity-cli"); if (!Directory.Exists(d)) return;
        foreach (var n in new[] { "brain", "conversations", "media_cas", "implicit", "annotations", "log", "crashes" }) Tirar(() => { var p = Path.Combine(d, n); if (Directory.Exists(p)) Directory.Delete(p, true); });
        foreach (var a in Directory.GetFiles(d, "conversation_summaries.db*")) Tirar(() => File.Delete(a));
        static void Tirar(Action f) { for (int i = 0; i < 5; i++) try { f(); return; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(60); } }
    }
}

/// <summary>O cérebro por trás do programa oficial. Ali não há como oferecer a ferramenta "agir", então a resposta vem como o JSON dela.</summary>
public sealed class CerebroPrograma(Programa programa, Rede rede, Receita receita, Seguranca.Caixa caixa, string jeito) : Cerebro(rede, receita, caixa, jeito)
{
    protected override string Caminho => throw new NotSupportedException(); protected override string Corpo(Receita r, IReadOnlyList<string> itens) => throw new NotSupportedException(); protected override void Evento(Receita r, JsonElement e, Leitura l) => throw new NotSupportedException();
    /// <summary>Cada pergunta conta no plano da pessoa: só pensa antes quando a frase parece completa.</summary>
    public override bool Adianta => false;
    readonly Receita _minha = receita;
    string Ordens => Instrucoes + $"\n\nComo responder aqui\n- Você não tem ferramentas. Onde está escrito \"chamar agir\", escreva só um objeto JSON com os campos de agir, começando em {{ e terminando em }}, sem cerca de código e sem nada em volta, mesmo quando for só falar.\n- {Acoes.Descricao}\n- Esquema dos campos: {Campos.ReplaceLineEndings("")}";
    public Task Aquecer() => programa.Aquecer(_minha, Ordens);

    protected override async Task<Decisao> Uma(Receita r, IReadOnlyList<string> itens, Action<string> aoNome, Action<string> aoAcao, Action<Dizendo>? aoFalar, CancellationToken ct)
    {
        var leitor = new LeitorAcoes(aoNome, aoAcao, aoFalar); var so = new Miolo(leitor.Alimentar); var cru = new StringBuilder();
        await programa.Pensar(r, Ordens, itens, t => { cru.Append(t); so.Alimentar(t); }, ct);
        if (leitor.Vazio) { var fala = cru.ToString().Trim(); programa.Respondeu(Disse(fala)); return new(null, "", fala, 0); }
        if (!so.Fechou) throw new FalhaModelo(Cortada, tentarDeNovo: true);
        try { using var _ = JsonDocument.Parse(leitor.Tudo); } catch (JsonException) { throw new FalhaModelo(Tr("O modelo mandou uma resposta que não entendi."), tentarDeNovo: true); }
        var d = new Decisao("prog_" + Guid.NewGuid().ToString("N")[..16], leitor.Tudo, "", 0); programa.Respondeu(Chamou(d)); return d;
    }

    /// <summary>Deixa passar só o primeiro objeto JSON, sem o que vier antes ou depois.</summary>
    internal sealed class Miolo(Action<string> passa)
    {
        int _nivel; bool _texto, _escape; public bool Fechou { get; private set; }
        public void Alimentar(string s)
        {
            if (Fechou) return; int de = _nivel > 0 ? 0 : -1;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (_texto) { if (_escape) _escape = false; else if (c == '\\') _escape = true; else if (c == '"') _texto = false; }
                else if (_nivel > 0 && c == '"') _texto = true;
                else if (c == '{' || c == '[' && _nivel > 0) { if (_nivel++ == 0) de = i; }
                else if (c is '}' or ']' && _nivel > 0 && --_nivel == 0) { Fechou = true; passa(s[de..(i + 1)]); return; }
            }
            if (de >= 0) passa(s[de..]);
        }
    }
}
