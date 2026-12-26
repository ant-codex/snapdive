using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Snapdive.Idiomas;
using Snapdive.Motor;
namespace Snapdive.Modelos;

/// <summary>Um passo que deu certo: o que foi pedido, a escala em que foi pedido e o que havia ali.</summary>
/// <param name="Volta">Passos da mesma volta saíram de uma vez só; entre voltas a tela precisa assentar.</param>
public sealed record Passo(string Acao, double L, double A, int Volta, string Nome, string Tipo, string Processo);
public sealed record Rotina(string Nome, List<Passo> Passos);
public sealed record Lembrete(string Programa, string Texto);

/// <summary>Rotinas salvas e anotações por programa. Cifrado pela conta do Windows, porque os passos levam o texto que foi digitado.</summary>
public sealed class Memoria(string? arquivo)
{
    public const int MaxRotinas = 40, MaxPassos = 80, MaxProgramas = 10, PorPrograma = 5, MaxTexto = 200;
    sealed class Dados { public List<Rotina> Rotinas { get; set; } = []; public List<Lembrete> Lembretes { get; set; } = []; }
    readonly Chave _cofre = new(arquivo); readonly Lock _um = new(); Dados? _d;
    Dados D { get { if (_d == null) try { _d = _cofre.Ler() is { } s ? JsonSerializer.Deserialize<Dados>(s) ?? new() : new(); } catch (JsonException) { _d = new(); } return _d; } }
    void Salvar() { try { _cofre.Guardar(JsonSerializer.Serialize(_d)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new InvalidOperationException(Tr("Não consegui salvar.")); } }

    public IReadOnlyList<Rotina> Rotinas { get { lock (_um) return [.. D.Rotinas]; } }
    public IReadOnlyList<Lembrete> Lembretes { get { lock (_um) return [.. D.Lembretes]; } }
    public void Guardar(Rotina r) { lock (_um) { D.Rotinas.RemoveAll(x => Programas.Normal(x.Nome) == Programas.Normal(r.Nome)); if (D.Rotinas.Count >= MaxRotinas) throw new InvalidOperationException(Tr("São {0} rotinas no máximo. Apague uma nas configurações.", MaxRotinas)); D.Rotinas.Add(r); Salvar(); } }
    public void Apagar(Rotina r) { lock (_um) { D.Rotinas.Remove(r); Salvar(); } }
    public void Apagar(Lembrete l) { lock (_um) { D.Lembretes.Remove(l); Salvar(); } }
    public string[] Sobre(string programa) { lock (_um) return [.. D.Lembretes.Where(l => l.Programa == programa).Select(l => l.Texto)]; }
    /// <summary>Guarda uma dica sobre um programa. Cheio, sai a mais antiga.</summary>
    public void Lembrar(string programa, string texto)
    {
        texto = Limpo(texto); if (texto.Length == 0) throw new ArgumentException("\"texto\" vazio: diga o que lembrar."); if (programa.Length == 0) throw new InvalidOperationException("Nenhum programa em foco para anotar.");
        lock (_um)
        {
            var l = D.Lembretes; l.RemoveAll(x => x.Programa == programa && Programas.Normal(x.Texto) == Programas.Normal(texto)); l.Add(new(programa, texto));
            while (l.Count(x => x.Programa == programa) > PorPrograma) l.Remove(l.First(x => x.Programa == programa));
            while (l.Select(x => x.Programa).Distinct().Count() > MaxProgramas) { var velho = l[0].Programa; l.RemoveAll(x => x.Programa == velho); }
            Salvar();
        }
    }
    internal static string Limpo(string t) { t = Regex.Replace(t, @"\s+", " ").Trim(); return t.Length > MaxTexto ? t[..MaxTexto] : t; }

    // ---------- "salva como rotina X", "roda a rotina X" ----------

    const string Rot = @"\b(?:rotinas?|rutinas?|routinen?|routines?|рутин\w*|процедур\w*)\b|ルーチン|ルーティン|루틴|例程|流程",
        Salva = @"\b(?:salv[aeo]r?|guard[ae]r?|grav[ae]r?|save|store|record|enregistre[rz]?|sauvegarde[rz]?|speicher[ne]?|speichere|sichere?|memorizza|registra|сохрани\w*|запиши|запомни)\b|保存して|保存|登録して|登録|覚えて|저장해줘|저장해|저장|기억해줘|存为|记录",
        Roda = @"\b(?:rod[ae]r?|execut[ae]r?|faz|faca|inici[ae]r?|comeca|run|start|do|play|launch|ejecuta|haz|corre|lance|execute|fais|demarre|fuhre?|starte|mach|esegui|avvia|fai|запусти|выполни|сделай)\b|実行して|実行|やって|開始して|실행해줘|실행해|실행|시작해줘|해줘|运行|執行|执行|启动",
        Resto = @"\b(?:snapdive|por favor|please|pode|isso|isto|essa|esse|esta|tarefa|que|voce|acabou|de|fazer|como|o|a|as|do|da|dos|das|uma|um|minha|minhas|meu|chamad[ao]|com|nome|this|that|it|the|task|called|named|name|my|an|esto|eso|tarea|la|el|una|llamada|mi|cette|cet|ca|tache|comme|une|le|appelee|ma|dies|diese|das|die|der|den|aufgabe|als|eine|namens|meine|unter|dem|namen|aus|questo|questa|attivita|come|chiamata|il|это|эту|как|под|названием|задачу|мою|именем)\b|これを|この作業を|この|という名前で|という|として|이 작업을|이걸|이거|라는 이름으로|으로|로|을|를|把这个|把|这个|作为|为|叫做|叫|名为|我的|一下";
    static readonly Regex Palavra = new(Rot, RegexOptions.CultureInvariant), Salvar1 = new(Salva, RegexOptions.CultureInvariant), Roda1 = new(Roda, RegexOptions.CultureInvariant),
        Frente = new($"^(?:{Salva}|{Roda}|{Resto}|の) ?", RegexOptions.CultureInvariant), Fundo = new($" ?(?:{Salva}|{Roda}|として|という|으로|로|を|の|을|를|por favor|please|bitte|per favore|snapdive)$", RegexOptions.CultureInvariant);

    static string Miolo(string s) { s = s.Trim(); for (string antes = ""; s != antes;) { antes = s; s = Fundo.Replace(Frente.Replace(s, "", 1).Trim(), "", 1).Trim(); } return s; }

    /// <summary>Salvar ou rodar, e o nome. Nada se a frase não fala de rotina.</summary>
    internal static (bool Salvar, bool Rodar, string Nome)? Pedido(string texto)
    {
        var n = Programas.Normal(texto); if (n.Length > 120 || Palavra.Match(n) is not { Success: true } m) return null;
        string antes = n[..m.Index], depois = n[(m.Index + m.Length)..]; bool salva = Salvar1.IsMatch(antes) || Salvar1.IsMatch(depois), roda = !salva && (Roda1.IsMatch(antes) || Roda1.IsMatch(depois) || antes.Trim().Length == 0);
        var nome = Miolo(depois); if (nome.Length == 0) nome = Miolo(antes); return (salva, roda, Original(texto, nome));
    }
    /// <summary>O nome como a pessoa escreveu, com acentos e maiúsculas.</summary>
    static string Original(string texto, string nome)
    {
        if (nome.Length == 0) return ""; var p = texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries); int q = nome.Count(c => c == ' ') + 1;
        for (int i = 0; i + q <= p.Length; i++) { var t = string.Join(' ', p.Skip(i).Take(q)); if (Programas.Normal(t) == nome) return t.Trim('"', '\'', '.', ',', '!', '?', '“', '”', '«', '»', '。', '、', ':', ';'); }
        return nome;
    }
    public Rotina? Achar(string nome)
    {
        var n = Miolo(Programas.Normal(nome)); if (n.Length == 0) return null; var l = Rotinas.Select(r => (r, N: Miolo(Programas.Normal(r.Nome)))).ToList();
        if (l.FirstOrDefault(x => x.N == n).r is { } igual) return igual; var perto = l.Where(x => (" " + x.N + " ").Contains(" " + n + " ")).ToList(); return perto.Count == 1 ? perto[0].r : null;
    }

    static readonly Regex Lembra = new(@"\blembr|\banota|\bmemoriz|\bnao esquec|\bguarda que|\bremember|\bnote that|\bdon t forget|\brecuerd|\bapunta|\bno olvid|\bsouvien|\bretiens|\bnote que|\bn oublie|\bmerk|\bvergiss nicht|\bricord|\bnon dimenticare|запомни|не забуд|覚えて|忘れないで|기억해|잊지 마|记住|記住|别忘|別忘", RegexOptions.CultureInvariant);
    /// <summary>A própria pessoa pediu para lembrar: não precisa perguntar de novo.</summary>
    internal static bool PedeLembrar(string pedido) => Lembra.IsMatch(Programas.Normal(pedido));
}
