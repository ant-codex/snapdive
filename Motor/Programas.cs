using System.Diagnostics;
using System.Globalization;
using System.Text;
using Snapdive.Seguranca;
using static Snapdive.Motor.Win32;
namespace Snapdive.Motor;

/// <summary>Abre o que está no menu Iniciar, um endereço http(s), uma pasta ou um documento. Não aceita argumentos.</summary>
public static class Programas
{
    static readonly Lazy<Task<List<(string Nome, string Id)>>> Menu = new(() => Task.Run(Listar));
    public static void Preparar() { _ = Menu.Value; AVista.Preparar(); }
    internal static Task Pronto() => Menu.Value;

    static List<(string, string)> Listar()
    {
        var lista = new List<(string, string)>();
        var t = new Thread(() =>
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
                foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) lista.Add(((string)i.Name, (string)i.Path));
            }
            catch (Exception e) when (e is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        return lista;
    }

    /// <summary>Sem acento, em minúsculas e com espaço no lugar de pontuação. É assim que todo texto é comparado aqui.</summary>
    public static string Normal(string s)
    {
        var b = new StringBuilder();
        foreach (var c in SemAcento(s)) b.Append(char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark ? char.ToLowerInvariant(c) : ' ');
        return string.Join(' ', b.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Acha o programa pelo nome: igual, começo e depois trecho. Entre iguais, o nome mais curto.</summary>
    public static (string Nome, string Id)? Achar(string pedido, IReadOnlyList<(string Nome, string Id)> menu)
    {
        var p = Normal(pedido);
        if (p.Length < 2) return null;
        return menu.Select(m => (m, n: Normal(m.Nome)))
            .Select(x => (x.m, nota: x.n == p ? 0 : x.n.StartsWith(p + " ") ? 1 : (" " + x.n + " ").Contains(" " + p + " ") ? 2 : x.n.StartsWith(p) ? 3 : 9, x.n.Length))
            .Where(x => x.nota < 9).OrderBy(x => x.nota).ThenBy(x => x.Length).Select(x => ((string, string)?)x.m).FirstOrDefault();
    }

    /// <summary>O nome do programa só quando não há dúvida: igual, ou igual sem o nome da empresa ("chrome", "code"). Até três palavras.</summary>
    public static string? Exato(string pedido) => Menu.IsValueCreated && Menu.Value.IsCompletedSuccessfully ? Exato(pedido, Menu.Value.Result) : null;
    static readonly HashSet<string> Empresas = ["google", "microsoft", "microsoft office", "adobe", "mozilla", "visual studio", "windows", "apple", "autodesk", "jetbrains", "brave", "opera"];
    internal static string? Exato(string pedido, IReadOnlyList<(string Nome, string Id)> menu)
    {
        var p = Normal(pedido); if (p.Length < 2 || p.Count(c => c == ' ') > 2) return null;
        if (menu.FirstOrDefault(m => Normal(m.Nome) == p).Nome is { } igual) return igual;
        var fim = menu.Where(m => Normal(m.Nome) is var n && n.EndsWith(" " + p) && Empresas.Contains(n[..^(p.Length + 1)])).Select(m => m.Nome).Distinct().ToArray(); return fim.Length == 1 ? fim[0] : null;
    }

    /// <param name="admin">Como administrador. Sem isso abre com os poderes normais, mesmo que o Snapdive tenha mais.</param>
    /// <param name="maos">Com elas, abre à vista: a setinha vai ao ícone e clica. Se não der, abre direto.</param>
    public static void Abrir(string alvo, bool admin, CancellationToken ct, Maos? maos = null)
    {
        if (admin && !Elevacao.Ligada) throw new InvalidOperationException("Abrir como administrador precisa do acesso total. O usuário liga em \"…\" > Mais opções > Acesso.");
        var antes = GetForegroundWindow(); var titulo = Titulo(antes);
        if (alvo.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) alvo = "https://" + alvo;
        var doc = Arquivos.PodeAbrir(alvo); if (doc != null || Guarda.Minha(alvo)) Elevacao.Comum(doc ?? alvo);
        else if (Uri.TryCreate(alvo, UriKind.Absolute, out var u) && u.Scheme is "http" or "https") { if (maos == null || !AVista.Site(maos, u.AbsoluteUri, ct)) Elevacao.Comum(u.AbsoluteUri); }
        else
        {
            Menu.Value.Wait(ct);
            var m = Achar(alvo, Menu.Value.Result) ?? throw new InvalidOperationException(Tr("Não achei \"{0}\" no menu Iniciar.", alvo));
            if (admin) Process.Start(new ProcessStartInfo("shell:AppsFolder\\" + m.Id) { UseShellExecute = true, Verb = "runas" })?.Dispose(); else if (maos == null || !AVista.Programa(maos, m.Nome, m.Id, ct)) Elevacao.Comum("explorer.exe", $"\"shell:AppsFolder\\{m.Id}\"");
        }
        // as próximas ações da rajada precisam cair na janela nova, já pronta para o teclado
        long fim = Environment.TickCount64 + 6000, visto = 0, pronto = 0; nint nova = 0;
        while (Environment.TickCount64 < fim)
        {
            ct.WaitHandle.WaitOne(20); ct.ThrowIfCancellationRequested();
            long agora = Environment.TickCount64; var f = GetForegroundWindow(); var t = f == 0 ? "" : Titulo(f);
            if (t.Length == 0 || f == antes && t == titulo) { nova = 0; continue; }
            if (f != nova) { nova = f; visto = agora; pronto = 0; }
            if (!TecladoPronto() && agora - visto < 1500) { pronto = 0; continue; }
            if (pronto == 0) pronto = agora;
            if (agora - pronto >= 120) return;
        }
        throw new InvalidOperationException(Tr("A janela não veio para a frente. Confira na tela."));
    }

    /// <summary>Apps da Loja mostram a moldura antes de o conteúdo aceitar teclas.</summary>
    static bool TecladoPronto()
    {
        var g = new Foco { Tamanho = System.Runtime.InteropServices.Marshal.SizeOf<Foco>() };
        return GetGUIThreadInfo(0, ref g) && g.ComFoco != 0 && !Classe(g.ComFoco).StartsWith("ApplicationFrame");
    }
}
