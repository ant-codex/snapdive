using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Snapdive.Idiomas;
using Snapdive.Modelos;
using Snapdive.Motor;
namespace Snapdive.Voz;

/// <summary>Scribe v3 Live: só transcreve. Quem decide e age é o cérebro; quem fala é a voz que já vem no Windows.</summary>
public sealed class Escuta(Rede rede, Timbre t, bool qualquerLingua = false) : VozViva(rede, t)
{
    // 24 kHz porque é o ritmo do microfone. O OpenRouter não repassa os ajustes finos de fim de frase (conferido em 26/12/2026); por isso o fim provável é decidido aqui.
    protected override string Extras => "&audio_format=pcm_24000" + (qualquerLingua ? "" : "&language_code=" + Atual.Id)
        + "&commit_strategy=turn_prediction&vad_silence_threshold_secs=0.8";
    protected override string? Abertura => null;                       // o servidor abre sozinho com session_started

    /// <summary>Chance de fim a partir da qual uma frase pontuada já vale um raciocínio. Nas gravações reais, pausa entre orações deu 0,45 a 0,6 e meio de oração ficou abaixo de 0,15.</summary>
    const double FimProvavel = 0.3;
    string _cedo = "";
    readonly StringBuilder _junta = new(); int _pedacos, _fala;
    /// <summary>O microfone entrega 40 ms por vez e o serviço pede de 0,1 a 1 s: junta três.</summary>
    public override void Ouvir(string pcm64)
    {
        _junta.Append(pcm64);                                          // 1920 bytes por pedaço: o base64 não tem sobra e emenda direto
        if (++_pedacos < 3 && !pcm64.EndsWith('=')) return;
        Mandar($$"""{"message_type":"input_audio_chunk","audio_base_64":"{{_junta}}","commit":false,"sample_rate":24000}"""); _junta.Clear(); _pedacos = 0;
    }

    public override async void Contar(string? id, string texto, bool emVoz)
    {
        if (!emVoz || texto.Length == 0) return;
        int eu = ++_fala; var som = await Boca.Sintetizar(texto.Length > 300 ? texto[..300] : texto);
        if (eu == _fala && som.Length > 0) EmiteSoou(som);
    }
    public override void Calar() => _fala++;

    protected override void Receber(string tipo, JsonElement e)
    {
        switch (tipo)
        {
            case "session_started": Comecou(); break;
            case "partial_transcript":
                double fim = e.TryGetProperty("turn_probability", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetDouble() : 0; Rastro?.Invoke($"  fim {fim:0.00}: {Txt(e, "text")}");
                var t = Txt(e, "text"); EmiteParcial(t);
                if (fim >= FimProvavel && t.TrimEnd() is [.., '.' or '?' or '!' or '。' or '？' or '！'] && Programas.Normal(t) != _cedo) { _cedo = Programas.Normal(t); EmiteCedo(t); }
                break;
            case "committed_transcript": _cedo = ""; EmiteTurno(Txt(e, "text")); break;
            default: if (Txt(e, "error") is { Length: > 0 } x) Fechou(x); break;
        }
    }

    // ---------- contas com o texto ouvido ----------

    static string[] Separar(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Primeira parte de uma fala longa que já dá para começar: oração fechada por pontuação, igual em dois parciais seguidos e com mais fala depois. Vazio se não houver.</summary>
    internal static string Comeco(string antes, string agora)
    {
        string[] a = Separar(antes), b = Separar(agora); int iguais = 0;
        while (iguais < a.Length && iguais < b.Length && Programas.Normal(a[iguais]) == Programas.Normal(b[iguais])) iguais++;
        for (int i = Math.Min(iguais, b.Length - 1); i >= 4; i--)
            if (b[i - 1][^1] is ',' or '.' or ';' or ':' or '!' or '?' or '…') { var p = string.Join(' ', b[..i]).TrimEnd(',', ';', ':'); return Falas.Condicional(p) ? "" : p; }
        return "";
    }

    /// <summary>A frase que parecia pronta continuou: o que veio antes é uma oração completa e já dá para começar por ela.</summary>
    internal static string Continuou(string pronta, string agora)
    {
        var p = Programas.Normal(pronta); var trecho = pronta.Trim();
        return p.Split(' ').Length >= 4 && Programas.Normal(agora).StartsWith(p + " ", StringComparison.Ordinal) && !Falas.Condicional(p) ? trecho : "";
    }

    /// <summary>O que falta depois do trecho já entregue. Se a transcrição mudou esse trecho, devolve a fala inteira.</summary>
    internal static string Resto(string texto, string entregue)
    {
        texto = texto.Trim(); var feito = Programas.Normal(entregue); if (feito.Length == 0) return texto;
        var p = Separar(texto);
        for (int i = 1; i <= p.Length; i++) if (Programas.Normal(string.Join(' ', p[..i])) == feito) return string.Join(' ', p[i..]);
        if (Oriental(feito)) for (int i = 1; i <= texto.Length; i++) if (Programas.Normal(texto[..i]) == feito) return texto[i..].TrimStart('。', '、', '，', '！', '？', ' ');
        return texto;
    }

    /// <summary>A maior parte do que se ouviu é o que o próprio Snapdive acabou de dizer.</summary>
    internal static bool Repete(string ouvido, string dito)
    {
        var o = Pedacos(Programas.Normal(ouvido)).ToArray(); if (o.Length == 0) return false;
        var d = Pedacos(Programas.Normal(dito)).ToHashSet(); return o.Count(d.Contains) >= 0.7 * o.Length;
    }
}

/// <summary>Voz instalada no Windows, sem rede e sem custo. PCM16 mono a 24 kHz em base64, para tocar na mesma página do microfone e o eco ser cancelado.</summary>
static class Boca
{
    public static Task<string> Sintetizar(string texto)
    {
        var fim = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        int lcid = Cultura.LCID;
        var t = new Thread(() =>
        {
            try
            {
                dynamic v = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", true)!)!, m = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream", true)!)!;
                dynamic todas = v.GetVoices("", ""); dynamic? minha = null; bool exata = false;      // a do seu país, ou outra da mesma língua
                for (int i = 0; i < todas.Count && !exata; i++)
                    foreach (var l in ((string)todas.Item(i).GetAttribute("Language")).Split(';'))
                        if (int.TryParse(l, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n) && ((n ^ lcid) & 0x3FF) == 0 && (minha == null || n == lcid)) { minha = todas.Item(i); exata = n == lcid; }
                if (minha == null) { fim.SetResult(""); return; }        // voz de outra língua leria tudo errado: a resposta já está na tela
                v.Voice = minha;
                m.Format.Type = 26; v.AudioOutputStream = m; v.Rate = 2; v.Speak(texto, 16);    // 26: 24 kHz mono 16 bits; 16: o texto não é XML
                fim.SetResult(Convert.ToBase64String((byte[])m.GetData()));
            }
            catch (Exception e) when (e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { fim.TrySetResult(""); }   // sem voz instalada: a resposta já está na tela
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); return fim.Task;
    }
}
