using System.Windows.Input;
using System.Windows.Interop;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>Atalho global. Trocar por um que já tem dono mantém o anterior.</summary>
public sealed class Atalho : IDisposable
{
    readonly HwndSource _fonte = new(new HwndSourceParameters("Snapdive.Atalho") { ParentWindow = -3, WindowStyle = 0 });
    int _id;
    public string? Atual { get; private set; }
    public event Action? Apertado;

    public Atalho() => _fonte.AddHook((nint h, int msg, nint w, nint l, ref bool feito) =>
    {
        if (msg == 0x312 && (int)w == _id) { feito = true; Apertado?.Invoke(); }
        return 0;
    });

    public bool Trocar(string texto)
    {
        if (texto == Atual) return true;
        if (Ler(texto) is not { } c || !RegisterHotKey(_fonte.Handle, _id + 1, c.Mods | 0x4000, c.Tecla)) return false;
        if (Atual != null) UnregisterHotKey(_fonte.Handle, _id);
        _id++; Atual = texto;
        return true;
    }

    static (uint Mods, uint Tecla)? Ler(string texto)
    {
        uint mods = 0, tecla = 0;
        foreach (var parte in texto.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            switch (parte)
            {
                case "Alt": mods |= 1; break;
                case "Ctrl": mods |= 2; break;
                case "Shift": mods |= 4; break;
                default:
                    var nome = parte switch { "Espaço" => "Space", "Enter" => "Return", _ => parte.Length == 1 && char.IsDigit(parte[0]) ? "D" + parte : parte };
                    if (tecla != 0 || !Enum.TryParse<Key>(nome, out var k)) return null;
                    tecla = (uint)KeyInterop.VirtualKeyFromKey(k); break;
            }
        return tecla != 0 && (mods & 3) != 0 ? (mods, tecla) : null;
    }

    /// <summary>Texto da combinação, ou null se ainda faltar uma tecla ou Ctrl/Alt.</summary>
    public static string? Descrever(Key k, ModifierKeys m)
    {
        if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None) return null;
        if ((m & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return null;
        var nome = k switch { Key.Space => "Espaço", Key.Return => "Enter", >= Key.D0 and <= Key.D9 => ((int)k - (int)Key.D0).ToString(), _ => k.ToString() };
        return (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + nome;
    }

    /// <summary>A combinação como aparece na tela. No arquivo ela fica sempre igual, para valer em qualquer língua.</summary>
    public static string Mostrar(string texto) => texto.Replace("Espaço", Tr("Espaço"));

    public void Dispose() { if (Atual != null) UnregisterHotKey(_fonte.Handle, _id); _fonte.Dispose(); }
}
