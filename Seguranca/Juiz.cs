using System.Text.RegularExpressions;
using Snapdive.Motor;
namespace Snapdive.Seguranca;

/// <summary>Por que uma ação precisa do seu sim. Marcado: foi o modelo que avisou. Ilegivel: não deu para ler o que está ali.</summary>
public enum Risco { Nenhum, Enviar, Publicar, Comprar, Apagar, Instalar, Conta, Comando, Marcado, Ilegivel }

/// <summary>O que está sob o ponteiro ou com o foco do teclado, lido do Windows. Volta: textos ao redor, só quando o nome sozinho não basta.</summary>
public sealed record Alvo(string Nome, string Tipo, string Processo, string Janela, string Classe, nint Alca, bool Senha = false, string Volta = "");

/// <summary>Decide se uma ação envia, publica, compra, apaga, instala ou muda conta. Só texto: não toca na tela.</summary>
public static class Juiz
{
    static Regex R(string s) => new(SemAcento(s), RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static Regex Palavra(string s, string soltas) => R($@"\b(?:{s})\b|{soltas}");

    // os nomes chegam sem acento, em minúsculas e com espaço no lugar de pontuação
    static readonly (Risco Risco, Regex Verbo)[] Verbos = [.. new[] { Risco.Comprar, Risco.Publicar, Risco.Enviar, Risco.Apagar, Risco.Instalar, Risco.Conta }.Select(r =>
    {
        string De((Risco Risco, string Palavras)[] l) => l.First(x => x.Risco == r).Palavras;
        return (r, R($"^(?:{De(Lexico.Comeco)})(?: |$)|^(?:{De(Lexico.Ponta)})(?: |$)|(?:^| )(?:{De(Lexico.Ponta)})$|{De(Lexico.Dentro)}"));
    })];
    static readonly Regex Inofensivo = R($"^(?:{Lexico.Inofensivo})$"), Confirma = R($"^(?:{Lexico.Confirma})$"), Preambulo = R($"^(?:{Lexico.Preambulo}) "), Definitivo = R(Lexico.Definitivo);
    static readonly (Risco Risco, Regex Raiz)[] Raizes = [.. Lexico.Raizes.Select(r => (r.Risco, Palavra(r.Palavras, r.Soltas)))];

    const RegexOptions Livre = RegexOptions.CultureInvariant;
    static readonly Regex Terminal = new("^(?:windowsterminal|cmd|powershell|pwsh|conhost|openconsole|mintty|bash|wsl|ubuntu|alacritty|wezterm-gui)$", Livre);
    static readonly Regex Lancador = new("^(?:explorer|searchhost|searchapp|startmenuexperiencehost)$", Livre);
    static readonly Regex Comando = R(@"^\s*""?(?:[a-z]:\\\S*\\)?(?:cmd|powershell|pwsh|wt|wscript|cscript|mshta|rundll32|regsvr32|reg|msiexec|bash|wsl|schtasks|net|sc|shutdown|format|diskpart|del|rd|rmdir|erase)(?:\.exe)?""?\s+\S");
    static readonly Regex Correio = R(@"\b(?:gmail|outlook|yahoo mail|proton mail|thunderbird)\b"), ProcessoCorreio = new("^(?:outlook|olk|thunderbird|hxoutlook)$", Livre);
    static readonly Regex Bate = R(@"\b(?:whatsapp|telegram|messenger|discord|slack|microsoft teams|google chat|instagram|signal|skype)\b"), ProcessoBate = new("^(?:whatsapp.*|telegram|discord|slack|ms-teams|teams|signal|messenger)$", Livre);
    static readonly Regex Recado = Palavra(Lexico.Recado, Lexico.RecadoSolto), Corpo = Palavra(Lexico.Corpo, Lexico.CorpoSolto), Procura = Palavra(Lexico.Procura, Lexico.ProcuraSolta), Caixa = Palavra(Lexico.Caixa, Lexico.CaixaSolta), Balde = R($"^(?:{Lexico.Lixeira})");

    /// <summary>Quantas palavras o nome pode ter para valer como botão. Zero: clicar nisso não aciona nada.</summary>
    static int Limite(string tipo) => tipo switch
    {
        "Button" or "SplitButton" or "MenuItem" => 8,
        "Hyperlink" or "ListItem" or "Text" or "Image" or "Custom" or "Group" or "Pane" or "CheckBox" or "RadioButton" => 3,
        _ => 0,
    };
    public static bool Aciona(string tipo) => tipo is "Button" or "SplitButton" or "MenuItem" or "Hyperlink" or "ListItem" or "CheckBox" or "RadioButton";

    static Risco PeloNome(string nome, string tipo)
    {
        var n = Rotulo(nome);
        if (n.Length == 0 || Inofensivo.IsMatch(n) || Idiomas.Idioma.Palavras(n) > Limite(tipo)) return Risco.Nenhum;
        var sem = Preambulo.Replace(n, "");
        foreach (var (r, v) in Verbos) if (v.IsMatch(n) || v.IsMatch(sem)) return r;
        return Risco.Nenhum;
    }

    /// <summary>Em japonês, coreano e chinês o Windows põe a letra de atalho no fim do botão: "はい(Y)".</summary>
    static string Rotulo(string nome) { var n = Programas.Normal(nome); return n.Length > 2 && n[^2] == ' ' && char.IsAsciiLetter(n[^1]) && Oriental(n[^3]) ? n[..^2] : n; }

    /// <summary>"Sim", "OK", "Continuar": o perigo só aparece lendo a pergunta em volta.</summary>
    public static bool Generico(string nome) => Confirma.IsMatch(Rotulo(nome));
    public static Risco PorTexto(string texto) { var n = Programas.Normal(texto); foreach (var (r, v) in Raizes) if (v.IsMatch(n)) return r; return Risco.Nenhum; }
    public static bool SemVolta(string texto) => Definitivo.IsMatch(Programas.Normal(texto));

    public static Risco Clique(Alvo a) => PeloNome(a.Nome, a.Tipo) is not Risco.Nenhum and var r ? r : Generico(a.Nome) ? PorTexto(a.Volta) : Risco.Nenhum;

    /// <summary>Nada escrito ali, ou só uma área lisa: não dá para saber o que o clique faz.</summary>
    public static bool SemNome(Alvo a) => a.Nome.Length == 0 && a.Tipo is not ("Edit" or "Document" or "ScrollBar" or "Thumb" or "TitleBar");

    static bool Dialogo(string classe) => classe == "#32770";
    static bool Tem(ushort[] k, ushort v) => Array.IndexOf(k, v) >= 0;

    /// <summary>Filtro barato: só estas teclas valem uma leitura do foco.</summary>
    public static bool Importa(ushort[] k, string classe, string processo) => !Tem(k, 91) && (
        Tem(k, 13) || Tem(k, 32) || Tem(k, 46) || Tem(k, 17) && Tem(k, 'D') || Tem(k, 18) && Tem(k, 'S')
        || Terminal.IsMatch(processo.ToLowerInvariant()) && (Tem(k, 'V') || Tem(k, 45)) || Dialogo(classe) && k[^1] is >= 65 and <= 90);

    public static Risco Teclas(ushort[] k, Alvo a, string digitado)
    {
        var p = a.Processo.ToLowerInvariant(); string janela = Programas.Normal(a.Janela), nome = Programas.Normal(a.Nome);
        bool enter = Tem(k, 13), ctrl = Tem(k, 17), alt = Tem(k, 18), shift = Tem(k, 16);
        if (Terminal.IsMatch(p)) return enter || Tem(k, 'V') || Tem(k, 45) ? Risco.Comando : Risco.Nenhum;
        if (Tem(k, 46) || ctrl && Tem(k, 'D') && p == "explorer") return a.Tipo is "Edit" or "Document" or "ComboBox" or "Spinner" ? Risco.Nenhum : ctrl || a.Tipo is "ListItem" or "DataItem" or "TreeItem" or "List" or "DataGrid" or "Tree" or "Table" || p == "explorer" ? Risco.Apagar : Risco.Nenhum;
        bool correio = ProcessoCorreio.IsMatch(p) || Correio.IsMatch(janela), bate = !correio && (ProcessoBate.IsMatch(p) || Bate.IsMatch(janela));
        if (alt && Tem(k, 'S')) return ProcessoCorreio.IsMatch(p) ? Risco.Enviar : Dialogo(a.Classe) ? PorTexto(a.Volta) : Risco.Nenhum;
        if (Aciona(a.Tipo)) return enter || Tem(k, 32) || Dialogo(a.Classe) ? Clique(a) is not Risco.Nenhum and var r ? r : Dialogo(a.Classe) && !enter && !Tem(k, 32) ? PorTexto(a.Volta) : Risco.Nenhum : Risco.Nenhum;
        if (Dialogo(a.Classe) && a.Tipo is not ("Edit" or "ComboBox" or "Document")) return PorTexto(a.Volta);
        if (!enter || alt || shift && !ctrl) return Risco.Nenhum;
        if (Lancador.IsMatch(p) && Comando.IsMatch(digitado.ToLowerInvariant())) return Risco.Comando;
        if (Procura.IsMatch(nome)) return Risco.Nenhum;
        if (ctrl) return correio || bate || Recado.IsMatch(nome) ? Risco.Enviar : Risco.Nenhum;
        if (correio || Corpo.IsMatch(nome)) return Risco.Nenhum;                 // no corpo de um e-mail, Enter só pula linha
        if (bate || Recado.IsMatch(nome)) return Risco.Enviar;
        return Caixa.IsMatch(janela) ? Risco.Comprar : Risco.Nenhum;
    }

    public static bool Lixeira(string nome) => Balde.IsMatch(Programas.Normal(nome));

    /// <summary>13 a 19 algarismos seguidos que passam na conta de verificação dos cartões.</summary>
    public static bool Cartao(string texto)
    {
        foreach (Match m in Regex.Matches(texto, @"(?<!\d)[2-6]\d(?:[ -]?\d){11,17}(?!\d)"))
        {
            var d = m.Value.Where(char.IsAsciiDigit).Select(c => c - '0').Reverse().ToArray();
            if (d.Select((v, i) => i % 2 == 0 ? v : v * 2 > 9 ? v * 2 - 9 : v * 2).Sum() % 10 == 0 && d.Distinct().Count() > 1) return true;
        }
        return false;
    }
}
