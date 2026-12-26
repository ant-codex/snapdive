global using static Snapdive.Idiomas.Idioma;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
namespace Snapdive.Idiomas;

/// <summary>A língua do app. O texto em português é a chave; as outras línguas vêm de Idiomas/*.json, e o que faltar numa delas sai em inglês.</summary>
public static class Idioma
{
    /// <param name="Fonte">Família para as letras que a Segoe UI não tem.</param>
    public sealed record Lingua(string Id, string Nome, string Cultura, string Fonte = "");
    public static readonly Lingua[] Linguas =
    [
        new("en", "English", "en-US"), new("pt", "Português", "pt-BR"), new("es", "Español", "es-ES"), new("fr", "Français", "fr-FR"), new("de", "Deutsch", "de-DE"),
        new("it", "Italiano", "it-IT"), new("ru", "Русский", "ru-RU"), new("ja", "日本語", "ja-JP", "Yu Gothic UI"), new("ko", "한국어", "ko-KR", "Malgun Gothic"), new("zh", "中文", "zh-CN", "Microsoft YaHei UI"),
    ];

    static readonly string DoWindows = CultureInfo.CurrentUICulture.Name;
    static Dictionary<string, string> _textos = [], _reserva = [];
    public static Lingua Atual { get; private set; } = Linguas[1];
    public static CultureInfo Cultura { get; private set; } = CultureInfo.GetCultureInfo("pt-BR");
    public static string Letras => "Segoe UI Variable Text, Segoe UI" + (Atual.Fonte.Length > 0 ? ", " + Atual.Fonte : "");

    /// <summary>A língua do Windows, se for uma das nossas; senão, inglês.</summary>
    public static string Automatica => Linguas.FirstOrDefault(l => DoWindows.StartsWith(l.Id, StringComparison.OrdinalIgnoreCase))?.Id ?? "en";

    /// <summary>Chamar antes de criar qualquer janela. Vazio ou desconhecida: a do Windows.</summary>
    public static void Usar(string? id)
    {
        Atual = Linguas.FirstOrDefault(l => l.Id == id) ?? Linguas.First(l => l.Id == Automatica);
        Cultura = CultureInfo.GetCultureInfo(DoWindows.StartsWith(Atual.Id + "-", StringComparison.OrdinalIgnoreCase) ? DoWindows : Atual.Cultura);
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = Cultura;
        _textos = Atual.Id == "pt" ? [] : Ler(Atual.Id); _reserva = Atual.Id is "pt" or "en" ? [] : Ler("en");
    }

    internal static Dictionary<string, string> Ler(string id)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(id + ".json");
        return s == null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(s) ?? [];
    }

    /// <summary>O texto na língua do app.</summary>
    public static string Tr(string texto) => texto.Length == 0 ? "" : _textos.GetValueOrDefault(texto) ?? _reserva.GetValueOrDefault(texto) ?? texto;
    public static string Tr(string texto, params object?[] valores) => string.Format(Cultura, Tr(texto), valores);
    /// <summary>Marca um texto de tabela, que só é traduzido na hora de mostrar.</summary>
    public static string TrDepois(string texto) => texto;

    // ---------- contas com texto de qualquer escrita ----------

    /// <summary>Escrita que não separa palavras com espaço, ou que cola as partículas na palavra.</summary>
    internal static bool Oriental(char c) => c is >= '\u3040' and <= '\u30ff' or >= '\u3400' and <= '\u9fff' or >= '\uf900' and <= '\ufaff' or >= '\uac00' and <= '\ud7a3' or >= '\u1100' and <= '\u11ff';
    internal static bool Oriental(string s) => s.Any(Oriental);

    /// <summary>Palavras de um texto; em japonês e chinês, duas letras valem uma.</summary>
    internal static int Palavras(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Sum(p => Oriental(p) ? Math.Max(1, (p.Length + 1) / 2) : 1);

    /// <summary>Pedaços para comparar duas falas: palavras, e pares de letras nas escritas sem espaço.</summary>
    internal static IEnumerable<string> Pedacos(string normal) => normal.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(p => Oriental(p) && p.Length > 2 ? Enumerable.Range(0, p.Length - 1).Select(i => p.Substring(i, 2)) : [p]);

    /// <summary>Tira os acentos do latim e do cirílico, sem desmontar japonês nem coreano. O "й" fica: em russo é outra letra.</summary>
    internal static string SemAcento(string s)
    {
        var b = new StringBuilder(s.Length);
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (c is >= '\u0300' and <= '\u036f' && !(c == '\u0306' && b.Length > 0 && b[^1] is 'и' or 'И')) continue;
            b.Append(c is >= '\uff01' and <= '\uff5e' ? (char)(c - 0xfee0) : c);      // letras de largura inteira do teclado japonês
        }
        return b.ToString().Normalize(NormalizationForm.FormC);
    }
}
