using System.ComponentModel;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using static Snapdive.Motor.Win32;
namespace Snapdive.Seguranca;

/// <summary>O lado de administrador do acesso total. Quem autoriza é sempre você, na tela do próprio Windows, a cada vez que o Snapdive abre: nada fica instalado para subir sozinho.</summary>
public static class Elevacao
{
    /// <summary>O Snapdive está rodando como administrador.</summary>
    public static bool Ligada { get; } = Ler(-1, 20) is > 0;
    /// <summary>A sua conta do Windows é de administrador. Senão o Windows pediria a senha de outra pessoa, e o Snapdive abriria com os dados dela.</summary>
    internal static Func<bool> ContaPode { get; set; } = () => Ligada || Ler(-1, 18) == 3;
    /// <summary>Abre outro Snapdive como administrador. Falso se você disse não na tela do Windows.</summary>
    internal static Func<string, bool> Subir { get; set; } = args =>
    {
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, args) { UseShellExecute = true, Verb = "runas" })?.Dispose(); return true; }
        catch (Win32Exception) { return false; }
    };
    /// <summary>Volta a abrir sem administrador.</summary>
    internal static Action<string> Descer { get; set; } = args => Comum(Environment.ProcessPath!, args);

    /// <summary>Abre um programa, endereço ou documento com os poderes normais, mesmo quando o Snapdive é administrador: quem abre é a área de trabalho.</summary>
    public static void Comum(string alvo, string args = "")
    {
        if (!Ligada) { Process.Start(new ProcessStartInfo(alvo, args) { UseShellExecute = true })?.Dispose(); return; }
        Exception? erro = null;
        var t = new Thread(() =>
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; object vazio = 0, onde = 0; int h = 0;
                dynamic mesa = shell.Windows().FindWindowSW(ref vazio, ref onde, 8, out h, 1); mesa.Document.Application.ShellExecute(alvo, args, "", "open", 1);
            }
            catch (Exception e) { erro = e; }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); if (!t.Join(8000) || erro != null) throw new InvalidOperationException(Tr("O Windows não abriu: {0}", alvo));
    }

    static readonly ConcurrentDictionary<uint, bool> Vistos = new();
    /// <summary>A janela é de um programa com mais poder que o Snapdive: o Windows joga fora os cliques e teclas que ele mandar.</summary>
    public static bool Acima(nint janela)
    {
        if (Ligada || janela == 0) return false; GetWindowThreadProcessId(janela, out var id); if (id == 0) return false; if (Vistos.Count > 500) Vistos.Clear();
        return Vistos.GetOrAdd(id, i =>
        {
            nint p = OpenProcess(0x1000, false, i); if (p == 0) return false;
            try { return Ler(p, 20) is 1 or -5; } finally { CloseHandle(p); }        // -5: nem deixam perguntar, e isso só acontece com quem está acima
        });
    }
    public const string Falta = "Esta janela é de administrador e o Windows não deixa mexer nela sem o acesso total. O usuário liga em \"…\" > Mais opções > Acesso.";

    /// <summary>Um dado do processo: 20 é se está elevado, 18 é o tipo de conta. Negativo: o Windows recusou.</summary>
    static int Ler(nint processo, int qual)
    {
        if (!OpenProcessToken(processo, 8, out var t)) return Marshal.GetLastWin32Error() == 5 ? -5 : -1;
        try { return GetTokenInformation(t, qual, out int v, 4, out _) ? v : -1; } finally { CloseHandle(t); }
    }

    /// <summary>O aviso de "já estou aberto". Aceita o toque de um Snapdive comum mesmo quando quem está aberto é administrador; só serve para mostrar a pílula.</summary>
    public static EventWaitHandle Campainha(string nome, out bool primeiro)
    {
        var quem = WindowsIdentity.GetCurrent().User!.Value; if (!ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:(A;;GA;;;{quem})(A;;GA;;;SY)S:(ML;;NW;;;ME)", 1, out var d, 0)) throw new Win32Exception();
        try
        {
            var a = new Atributos { Tamanho = Marshal.SizeOf<Atributos>(), Descricao = d }; nint h = CreateEventW(ref a, false, false, nome); int e = Marshal.GetLastWin32Error(); if (h == 0) throw new Win32Exception(e);
            primeiro = e != 183; return new(false, EventResetMode.AutoReset) { SafeWaitHandle = new SafeWaitHandle(h, true) };
        }
        finally { LocalFree(d); }
    }

    [StructLayout(LayoutKind.Sequential)] struct Atributos { public int Tamanho; public nint Descricao; public int Herda; }
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(nint p, uint acesso, out nint t);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(nint t, int qual, out int v, int tam, out int usado);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string s, uint v, out nint d, nint tam);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern nint CreateEventW(ref Atributos a, bool manual, bool aceso, string nome);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint acesso, bool herda, uint id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll")] static extern nint LocalFree(nint h);
}
