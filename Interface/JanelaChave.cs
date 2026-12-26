using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Snapdive.Modelos;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>Onde você cola a chave de um serviço. Fica fora das capturas e o agente não consegue clicar nem digitar aqui.</summary>
public sealed class JanelaChave : JanelaFlutuante
{
    readonly PasswordBox _campo = Tema.Campo(new PasswordBox { MaxLength = 400 });
    readonly TextBlock _titulo = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 10), Foreground = Tema.Pincel(Tema.Texto) };
    readonly TextBlock _alerta = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 10), Foreground = Tema.Pincel(Tema.Ambar) };
    readonly TextBlock _aviso = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MinHeight = 34, Margin = new(0, 8, 0, 8), Foreground = Tema.Pincel(Tema.Fraco) };
    readonly Button _salvar = Tema.Botao(Tr("Salvar"), true), _pegar = Tema.Botao(Tr("Pegar uma chave"), false), _apagar = Tema.Botao(Tr("Apagar"), false);
    static string Padrao => Tr("Ela fica só neste PC, cifrada pela sua conta do Windows.");
    Servico _servico = Servico.Todos[2];

    /// <summary>Confere e guarda. Devolve o que dizer, e se deu certo.</summary>
    public Func<Servico, string, Task<(bool Ok, string Texto)>>? Conferir { get; set; }
    public event Action<Servico>? Apagou, Salvou;
    public PasswordBox Campo => _campo;
    public string Aviso => _aviso.Text;
    public Servico Servico => _servico;

    public JanelaChave() : base(false)
    {
        Title = "Snapdive"; Width = 380 + 2 * Tema.Folga; SizeToContent = SizeToContent.Height;
        AutomationProperties.SetLiveSetting(_aviso, AutomationLiveSetting.Polite);
        var botoes = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_pegar, Dock.Left); DockPanel.SetDock(_salvar, Dock.Right); DockPanel.SetDock(_apagar, Dock.Right); _apagar.Margin = new(0, 0, 8, 0);
        botoes.Children.Add(_pegar); botoes.Children.Add(_salvar); botoes.Children.Add(_apagar);
        Content = Tema.Superficie(new StackPanel { Margin = new(18, 14, 18, 16), Children = { _titulo, _alerta, _campo, _aviso, botoes } });
        _salvar.Click += (_, _) => Salvar(); _apagar.Click += (_, _) => { Apagou?.Invoke(_servico); Fechar(); };
        _pegar.Click += (_, _) => Process.Start(new ProcessStartInfo(_servico.PaginaDaChave) { UseShellExecute = true })?.Dispose();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Fechar(); } else if (e.Key == Key.Return && _campo.IsKeyboardFocused) { e.Handled = true; Salvar(); } };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    /// <param name="perto">A pílula: a janela abre embaixo dela.</param>
    public void Abrir(Servico s, bool temChave, Rect perto)
    {
        _servico = s; _titulo.Text = Tr("Chave: {0}", s.Nome); AutomationProperties.SetName(_campo, _titulo.Text); _alerta.Text = Tr(s.Aviso); _alerta.Visibility = s.Aviso.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _campo.Clear(); _aviso.Text = Padrao; _apagar.Visibility = temChave ? Visibility.Visible : Visibility.Collapsed; _salvar.IsEnabled = true;
        Show(); Encostar(perto); PodeAtivar(true); Activate(); SetForegroundWindow(Alca); _campo.Focus();
    }

    void Fechar() { _campo.Clear(); PodeAtivar(false); Hide(); }

    async void Salvar()
    {
        var v = _campo.Password.Trim(); var s = _servico;
        if (v.Length < 8) { _aviso.Text = Tr("Cole a chave inteira. Ela costuma começar com {0}", s.Comeco); return; }
        _salvar.IsEnabled = false; _aviso.Text = Tr("Conferindo…");
        var (ok, texto) = await Conferir!(s, v);
        if (_servico != s) return;
        _aviso.Text = texto; _salvar.IsEnabled = true;
        if (ok) { _campo.Clear(); await Task.Delay(1100); if (IsVisible && _aviso.Text == texto) Fechar(); Salvou?.Invoke(s); }
    }
}
