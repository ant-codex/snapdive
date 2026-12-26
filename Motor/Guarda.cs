using System.IO;
using System.Text;
namespace Snapdive.Motor;

/// <summary>Os arquivos que o Snapdive cria a seu pedido: textos, tabelas e prints. Tudo fica em Documentos\Snapdive, uma pasta por tarefa, e nada é sobrescrito.</summary>
public static class Guarda
{
    const int MaxTexto = 200_000, MaxArquivos = 300;
    static readonly string[] Tipos = [".txt", ".md", ".csv"];
    public static string Raiz { get; internal set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Snapdive");

    static string Limpo(string nome, string reserva)
    {
        var ruins = Path.GetInvalidFileNameChars(); var s = new string([.. nome.Trim().Select(c => ruins.Contains(c) || char.IsControl(c) ? '-' : c)]).Trim(' ', '.', '-'); if (s.Length > 60) s = s[..60].Trim(' ', '.', '-');
        return s.Length == 0 || s.Split('.')[0].ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" or ['C', 'O', 'M', _] or ['L', 'P', 'T', _] ? reserva : s;
    }

    /// <summary>Pasta nova para uma tarefa.</summary>
    public static string Pasta(string tarefa) { var b = Path.Combine(Raiz, $"{DateTime.Now:yyyy-MM-dd} {Limpo(tarefa, "tarefa")}"); var p = b; for (int i = 2; Directory.Exists(p); i++) p = $"{b} {i}"; Directory.CreateDirectory(p); return p; }

    static string Livre(string pasta, string nome, string tipo)
    {
        if (Directory.GetFiles(pasta).Length >= MaxArquivos) throw new InvalidOperationException("Esta tarefa já guardou arquivos demais.");
        var p = Path.Combine(pasta, nome + tipo); for (int i = 2; File.Exists(p); i++) p = Path.Combine(pasta, $"{nome} {i}{tipo}"); return p;
    }

    /// <summary>Duas linhas ou mais, todas com a mesma quantidade de separadores.</summary>
    static bool Tabela(string t) { var l = t.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); return l.Length > 1 && new[] { ';', ',', '\t' }.Any(s => l[0].Count(c => c == s) is > 0 and var n && l.All(x => x.Count(c => c == s) == n)); }

    /// <param name="nome">Com .txt, .md ou .csv no fim; outro final vira .txt.</param>
    public static string Texto(string pasta, string nome, string texto)
    {
        if (texto.Length > MaxTexto) throw new ArgumentException("\"texto\" longo demais para um arquivo.");
        var tipo = Tipos.FirstOrDefault(t => nome.EndsWith(t, StringComparison.OrdinalIgnoreCase)); if (tipo != null) nome = nome[..^tipo.Length]; else if (Tabela(texto)) { tipo = ".csv"; if (nome.Trim().Length == 0) nome = "tabela"; }      // o modelo às vezes esquece o nome
        var p = Livre(pasta, Limpo(nome, "texto"), tipo ?? ".txt"); File.WriteAllText(p, texto.ReplaceLineEndings(), new UTF8Encoding(true)); return p;      // com a marca que o Excel usa para acertar os acentos
    }

    public static string Print(string pasta, string nome, Quadro q, Area? parte)
    {
        if (parte is { } a)
        {
            int x = Math.Clamp(a.X, 0, q.Largura - 1), y = Math.Clamp(a.Y, 0, q.Altura - 1), w = Math.Clamp(a.L, 1, q.Largura - x), h = Math.Clamp(a.A, 1, q.Altura - y); var b = new byte[w * h * 4];
            for (int i = 0; i < h; i++) Buffer.BlockCopy(q.Bgra, (y + i) * q.Passo + x * 4, b, i * w * 4, w * 4); q = new(w, h, w * 4, b);
        }
        foreach (var t in new[] { ".jpg", ".jpeg", ".png" }) if (nome.EndsWith(t, StringComparison.OrdinalIgnoreCase)) nome = nome[..^t.Length];
        var p = Livre(pasta, Limpo(nome, "print"), ".jpg"); File.WriteAllBytes(p, q.Jpeg(90)); return p;
    }

    /// <summary>Um arquivo ou pasta que ele mesmo guardou: pode abrir.</summary>
    internal static bool Minha(string caminho)
    {
        try { var p = Path.GetFullPath(caminho); return Path.IsPathFullyQualified(caminho) && (p + "\\").StartsWith(Raiz + "\\", StringComparison.OrdinalIgnoreCase) && (Directory.Exists(p) || File.Exists(p) && Path.GetExtension(p).ToLowerInvariant() is ".txt" or ".md" or ".csv" or ".jpg"); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException) { return false; }
    }
}
