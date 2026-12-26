using System.Runtime.InteropServices;
namespace Snapdive.Motor;

/// <summary>Chamadas do Windows usadas pelo motor (x64).</summary>
internal static class Win32
{
    /// <summary>Marca posta em tudo que o Snapdive injeta, para separar do que o usuário faz.</summary>
    public const nint Marca = 0x50494C4F;

    [StructLayout(LayoutKind.Sequential)] public struct Ponto { public int X, Y; }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    public struct Entrada
    {
        [FieldOffset(0)] public uint Tipo;
        [FieldOffset(8)] public int Dx;
        [FieldOffset(12)] public int Dy;
        [FieldOffset(16)] public int Dado;
        [FieldOffset(20)] public uint MouseFlags;
        [FieldOffset(32)] public nint MouseMarca;
        [FieldOffset(8)] public ushort Tecla;
        [FieldOffset(10)] public ushort Codigo;
        [FieldOffset(12)] public uint TeclaFlags;
        [FieldOffset(24)] public nint TeclaMarca;
    }

    [StructLayout(LayoutKind.Sequential)] public struct GanchoMouse { public Ponto Pt; public uint Dado, Flags, Hora; public nint Marca; }
    [StructLayout(LayoutKind.Sequential)] public struct GanchoTecla { public uint Tecla, Codigo, Flags, Hora; public nint Marca; }
    [StructLayout(LayoutKind.Sequential)] public struct Mensagem { public nint Janela; public uint Id; public nint W, L; public uint Hora; public Ponto Pt; }
    public delegate nint Gancho(int codigo, nint w, nint l);

    [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, Entrada[] e, int tamanho);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Ponto p);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern nint WindowFromPoint(Ponto p);
    [DllImport("user32.dll")] public static extern nint GetAncestor(nint h, uint qual);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern nint GetKeyboardLayout(uint fio);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern short VkKeyScanExW(char c, nint teclado);
    [DllImport("user32.dll")] public static extern uint MapVirtualKeyExW(uint codigo, uint tipo, nint teclado);
    [DllImport("user32.dll")] public static extern short GetKeyState(int tecla);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll", SetLastError = true)] public static extern nint SetWindowsHookExW(int tipo, Gancho g, nint mod, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(nint h);
    [DllImport("user32.dll")] public static extern nint CallNextHookEx(nint h, int c, nint w, nint l);
    [DllImport("user32.dll")] public static extern int GetMessageW(out Mensagem m, nint h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool PostThreadMessageW(uint thread, uint msg, nint w, nint l);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandleW(string? nome);
    [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
    [DllImport("d3d11.dll")]
    public static extern int D3D11CreateDevice(nint adaptador, int tipo, nint sw, uint flags, nint niveis, uint n, uint sdk, out nint dispositivo, out int nivel, out nint contexto);

    [StructLayout(LayoutKind.Sequential)] public struct Ret { public int E, T, D, B; }
    [DllImport("user32.dll")] public static extern nint GetWindowLongPtrW(nint h, int i);
    [DllImport("user32.dll")] public static extern nint SetWindowLongPtrW(nint h, int i, nint v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint depois, int x, int y, int w, int a, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out Ret r);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowDisplayAffinity(nint h, uint modo);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint tecla);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);

    public delegate void Aviso(nint gancho, uint evento, nint janela, int objeto, int filho, uint thread, uint hora);
    [DllImport("user32.dll")] public static extern nint SetWinEventHook(uint de, uint ate, nint mod, Aviso a, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(nint h);
    [DllImport("user32.dll")] public static extern nint GetWindow(nint h, uint qual);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, char[] texto, int max);
    public static string Titulo(nint h) { var t = new char[200]; return new string(t, 0, GetWindowTextW(h, t, t.Length)); }

    [StructLayout(LayoutKind.Sequential)] public struct Foco { public int Tamanho; public uint Flags; public nint Ativa, ComFoco, Captura, Menu, Move, Cursor; public Ret Area; }
    [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint thread, ref Foco f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, char[] nome, int max);
    public static string Classe(nint h) { var t = new char[100]; return new string(t, 0, GetClassNameW(h, t, t.Length)); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowW(string? classe, string? titulo);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")] public static extern bool PostMessageW(nint h, uint msg, nint w, nint l);

    public static bool JanelaEhNossa(nint h) { GetWindowThreadProcessId(h, out var pid); return h != 0 && pid == (uint)Environment.ProcessId; }
}
