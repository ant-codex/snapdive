using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static Snapdive.Motor.Win32;
namespace Snapdive.Motor;

/// <summary>Percebe o usuário no mouse ou no teclado. Só observa: não bloqueia nem guarda o que é digitado.</summary>
public sealed class Vigia : IDisposable
{
    const int LimitePx = 4, JanelaEscMs = 1000;
    readonly Gancho _mouse, _tecla;                    // referências vivas enquanto os ganchos existirem
    readonly ManualResetEventSlim _pronto = new();
    readonly Thread _thread;
    uint _threadId;
    Exception? _falha;
    Ponto _ultimo;
    int _desvio;
    long _ultimoMovimento, _ultimoEsc = long.MinValue / 2;
    bool _escApertado;

    public event Action? UsuarioAssumiu;
    public event Action? ParadaTotal;

    public Vigia()
    {
        _mouse = NoMouse; _tecla = NaTecla;
        GetCursorPos(out _ultimo);
        _thread = new Thread(Laco) { IsBackground = true, Name = "Vigia", Priority = ThreadPriority.Highest };
        _thread.Start();
        _pronto.Wait();
        if (_falha != null) throw _falha;
    }

    void Laco()
    {
        _threadId = GetCurrentThreadId();
        var mod = GetModuleHandleW(null);
        nint a = SetWindowsHookExW(14, _mouse, mod, 0), b = SetWindowsHookExW(13, _tecla, mod, 0);
        if (a == 0 || b == 0) _falha = new Win32Exception(Marshal.GetLastWin32Error(), Tr("Não consegui vigiar mouse e teclado."));
        _pronto.Set();
        if (_falha == null) while (GetMessageW(out _, 0, 0, 0) > 0) { }
        if (a != 0) UnhookWindowsHookEx(a);
        if (b != 0) UnhookWindowsHookEx(b);
    }

    nint NoMouse(int c, nint w, nint l)
    {
        if (c >= 0)
        {
            var e = Marshal.PtrToStructure<GanchoMouse>(l);
            if (e.Marca != Marca)
            {
                long agora = Environment.TickCount64;
                if (w == 0x200)
                {
                    if (agora - _ultimoMovimento > 250) _desvio = 0;
                    _ultimoMovimento = agora;
                    _desvio += Math.Abs(e.Pt.X - _ultimo.X) + Math.Abs(e.Pt.Y - _ultimo.Y);
                    if (_desvio >= LimitePx) { _desvio = 0; UsuarioAssumiu?.Invoke(); }
                }
                else if (w is 0x201 or 0x204 or 0x207 or 0x20A or 0x20B or 0x20E) UsuarioAssumiu?.Invoke();
            }
            _ultimo = e.Pt;
        }
        return CallNextHookEx(0, c, w, l);
    }

    nint NaTecla(int c, nint w, nint l)
    {
        if (c >= 0)
        {
            var e = Marshal.PtrToStructure<GanchoTecla>(l);
            if (e.Marca != Marca)
            {
                bool desceu = w is 0x100 or 0x104;
                if (e.Tecla == 27)
                {
                    if (desceu && !_escApertado)
                    {
                        long agora = Environment.TickCount64;
                        if (agora - _ultimoEsc < JanelaEscMs) { _ultimoEsc = long.MinValue / 2; ParadaTotal?.Invoke(); }
                        else _ultimoEsc = agora;
                    }
                    _escApertado = desceu;
                }
                else if (desceu) UsuarioAssumiu?.Invoke();
            }
        }
        return CallNextHookEx(0, c, w, l);
    }

    public void Dispose() { PostThreadMessageW(_threadId, 0x12, 0, 0); _thread.Join(1000); _pronto.Dispose(); }
}
