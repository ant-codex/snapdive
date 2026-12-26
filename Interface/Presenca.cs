using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
namespace Snapdive.Interface;

/// <summary>O botão do Snapdive na barra de tarefas. É uma janela sempre minimizada: clicar nela mostra ou esconde a pílula, e fechá-la encerra o app.</summary>
public sealed class Presenca : Window
{
    const int ComandoDoSistema = 0x112, Restaurar = 0xF120, Maximizar = 0xF030;
    bool _fim;
    public event Action? Tocou, PediuFechar;
    public nint Alca { get; private set; }

    public Presenca()
    {
        Title = "Snapdive"; Icon = Marca.Imagem; Width = Height = 1; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanMinimize; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = true; ShowActivated = false; WindowState = WindowState.Minimized;
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized || _fim) return; WindowState = WindowState.Minimized; Tocou?.Invoke(); };      // caminho que não passa pelo comando do sistema
        Closing += (_, e) => { if (_fim) return; e.Cancel = true; Dispatcher.BeginInvoke(() => PediuFechar?.Invoke()); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e); var h = new WindowInteropHelper(this); Alca = h.Handle;
        HwndSource.FromHwnd(Alca)!.AddHook((nint _, int msg, nint w, nint _, ref bool feito) =>
        {
            if (msg == ComandoDoSistema && ((int)w & 0xFFF0) is Restaurar or Maximizar) { feito = true; Dispatcher.BeginInvoke(() => Tocou?.Invoke()); }
            return 0;
        });
    }

    public void Encerrar() { _fim = true; Close(); }
}
