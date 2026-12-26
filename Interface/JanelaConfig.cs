using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>Configurações. Cada escolha vale e fica salva na hora. O agente não consegue clicar nem digitar aqui.</summary>
public sealed class JanelaConfig : JanelaFlutuante
{
    readonly StackPanel _linhas = new();
    readonly ScrollViewer _rolagem = Tema.Rolagem();
    readonly TextBlock _gasto = Texto(12.5), _aviso = Texto(12.5);
    readonly List<Action> _atualizar = [];
    static string Rodape => Tr("Tudo é salvo na hora.");

    public string Gasto => _gasto.Text;
    public string Aviso => _aviso.Text;

    public JanelaConfig() : base(false)
    {
        Title = "Snapdive · " + Tr("Configurações"); Width = 620 + 2 * Tema.Folga; SizeToContent = SizeToContent.Height;
        AutomationProperties.SetLiveSetting(_aviso, AutomationLiveSetting.Polite);
        _rolagem.Content = _linhas;
        var fechar = Tema.Botao(Tr("Fechar"), true); fechar.Click += (_, _) => Fechar();
        var fim = new DockPanel { Margin = new(0, 14, 0, 0) }; DockPanel.SetDock(fechar, Dock.Right); _aviso.VerticalAlignment = VerticalAlignment.Center; fim.Children.Add(fechar); fim.Children.Add(_aviso);
        var titulo = Texto(16); titulo.Text = Tr("Configurações"); titulo.FontWeight = FontWeights.SemiBold; titulo.Margin = new(0, 0, 0, 8); _aviso.Foreground = _gasto.Foreground = Tema.Pincel(Tema.Fraco);
        _tudo = new StackPanel { Children = { titulo, _rolagem, fim } };
        Content = Tema.Superficie(new Grid { Margin = new(20, 16, 20, 16), Children = { _tudo, _alerta } });
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; if (_alerta.IsVisible) Voltar(); else Fechar(); } };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    static TextBlock Texto(double t) => new() { FontSize = t, TextWrapping = TextWrapping.Wrap, Foreground = Tema.Pincel(Tema.Texto) };

    Border Linha(string rotulo, FrameworkElement controle, string? explica = null)
    {
        var r = Texto(Tema.Letra); r.Text = rotulo; r.Width = 130; r.Margin = new(0, 4, 10, 0); DockPanel.SetDock(r, Dock.Left);
        var direita = new StackPanel { Children = { controle } };
        if (explica != null) { var x = Texto(12); x.Text = explica; x.Foreground = Tema.Pincel(Tema.Fraco); x.Margin = new(0, 4, 0, 0); direita.Children.Add(x); }
        var b = new Border { BorderBrush = Tema.Pincel(Tema.Borda, 0.7), BorderThickness = new(0, 1, 0, 0), Padding = new(0, 8, 0, 8), Child = new DockPanel { Children = { r, direita } } }; _linhas.Children.Add(b); return b;
    }

    public void Escolha(string rotulo, (string Id, string Rotulo)[] opcoes, Func<string> atual, Action<string> escolher, string? explica = null)
    {
        var p = new WrapPanel(); var grupo = Guid.NewGuid().ToString("N");
        foreach (var (id, nome) in opcoes)
        {
            var b = Tema.Ficha(nome, grupo); AutomationProperties.SetName(b, $"{rotulo}: {nome}"); b.Margin = new(0, 0, 6, 4);
            b.Click += (_, _) => { if (atual() != id) escolher(id); Atualizar(); };
            _atualizar.Add(() => b.IsChecked = atual() == id); p.Children.Add(b);
        }
        Linha(rotulo, p, explica);
    }

    /// <summary>Opções que mudam com o que está aberto: são lidas de novo a cada vez.</summary>
    public void EscolhaViva(string rotulo, Func<(string Id, string Rotulo)[]> opcoes, Func<string> atual, Action<string, string> escolher, string explica)
    {
        var p = new WrapPanel(); Linha(rotulo, p, explica);
        _atualizar.Add(() =>
        {
            p.Children.Clear(); var grupo = Guid.NewGuid().ToString("N");
            foreach (var (id, nome) in opcoes()) { var b = Tema.Ficha(nome, grupo); AutomationProperties.SetName(b, $"{rotulo}: {nome}"); b.Margin = new(0, 0, 6, 4); b.IsChecked = atual() == id; b.Click += (_, _) => { if (atual() != id) escolher(id, nome); Atualizar(); }; p.Children.Add(b); }
        });
    }

    /// <summary>Limites em dólar, com o gasto atual embaixo.</summary>
    public void Limites((string Rotulo, Func<double> Atual, Action<double> Mudar)[] campos, Func<string> gasto)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (rotulo, atual, mudar) in campos)
        {
            var r = Texto(Tema.Letra); r.Text = rotulo; r.VerticalAlignment = VerticalAlignment.Center; r.Margin = new(0, 0, 6, 0);
            var c = Tema.Campo(new TextBox { Width = 96, MaxLength = 8, Margin = new(0, 0, 18, 0) });
            AutomationProperties.SetName(c, Tr("Limite em dólares, {0}", rotulo)); Campos.Add(c);
            void Aplicar()
            {
                if (LerValor(c.Text) is not { } v) { _aviso.Text = Tr("Use um valor de 0,10 a 1000 dólares."); c.Text = Escrever(atual()); return; }
                if (Math.Abs(v - atual()) > 1e-9) { mudar(v); _aviso.Text = Tr("Limite salvo."); }
                Atualizar();
            }
            c.LostKeyboardFocus += (_, _) => Aplicar(); c.PreviewKeyDown += (_, e) => { if (e.Key == Key.Return) { e.Handled = true; Aplicar(); } };
            _atualizar.Add(() => { if (!c.IsKeyboardFocused || LerValor(c.Text) == atual()) c.Text = Escrever(atual()); });
            p.Children.Add(r); p.Children.Add(c);
        }
        _gasto.Margin = new(0, 6, 0, 0); _atualizar.Add(() => _gasto.Text = gasto());
        Linha(Tr("Limite de gasto (US$)"), new StackPanel { Children = { p, _gasto } }, Tr("Ao chegar no limite, o Snapdive para e a voz desliga."));
    }
    internal List<TextBox> Campos { get; } = [];
    static string Escrever(double v) => v.ToString("0.00", Cultura);
    public static double? LerValor(string s)
    {
        s = s.Trim().Replace(',', '.');
        return s.Count(c => c == '.') <= 1 && double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v is >= Config.LimiteMinimo and <= Config.LimiteMaximo ? Math.Round(v, 2) : null;
    }

    public void Acoes(string rotulo, params (Func<string> Texto, Action Fazer)[] botoes)
    {
        var p = new WrapPanel();
        foreach (var (texto, fazer) in botoes) { var b = Tema.Botao("", false); b.Margin = new(0, 0, 8, 0); b.Click += (_, _) => fazer(); _atualizar.Add(() => b.Content = texto()); p.Children.Add(b); }
        Linha(rotulo, p);
    }

    /// <summary>Coisas guardadas, cada uma com o seu apagar. Vazia, a linha some.</summary>
    public void Lista(string rotulo, Func<(string Texto, Action Apagar)[]> itens)
    {
        var p = new StackPanel(); var linha = Linha(rotulo, p);
        _atualizar.Add(() =>
        {
            var l = itens(); p.Children.Clear(); linha.Visibility = l.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var (texto, apagar) in l)
            {
                var t = Texto(Tema.Letra); t.Text = texto; t.VerticalAlignment = VerticalAlignment.Center; var b = Tema.Botao(Tr("Apagar"), false); b.Margin = new(8, 0, 0, 4); AutomationProperties.SetName(b, Tr("Apagar") + ": " + texto); DockPanel.SetDock(b, Dock.Right); bool certo = false;
                b.Click += (_, _) => { if (!certo) { certo = true; b.Content = Tr("Apagar mesmo?"); return; } try { apagar(); } catch (InvalidOperationException e) { Dizer(e.Message); return; } Atualizar(); };
                p.Children.Add(new DockPanel { Children = { b, t } });
            }
        });
    }

    readonly StackPanel _tudo, _alerta = new() { Visibility = Visibility.Collapsed };
    internal bool Avisando => _alerta.IsVisible;
    internal IEnumerable<Button> BotoesDoAviso => ((StackPanel)_alerta.Children[^1]).Children.OfType<Button>();
    void Voltar() { _alerta.Visibility = Visibility.Collapsed; _tudo.Visibility = Visibility.Visible; Atualizar(); Centrar(); }
    public void Dizer(string s) { Atualizar(); _aviso.Text = s; }

    /// <summary>A tela de aviso antes de uma escolha séria, no lugar das configurações. Os primeiros cliques não valem: dá tempo de ler.</summary>
    public void Avisar(string titulo, string abre, string[] pode, string pergunta, string perigo, string rodape, string sim, Action aoSim)
    {
        _alerta.Children.Clear(); long desde = Environment.TickCount64;
        TextBlock T(string s, double t, bool fraco, Thickness m) { var b = Texto(t); b.Text = s; b.Margin = m; b.LineHeight = t * 1.42; if (fraco) b.Foreground = Tema.Pincel(Tema.Fraco); return b; }
        var alto = T(titulo, 17, false, new(0, 0, 0, 8)); alto.FontWeight = FontWeights.SemiBold; AutomationProperties.SetLiveSetting(alto, AutomationLiveSetting.Assertive);
        _alerta.Children.Add(alto); _alerta.Children.Add(T(abre, Tema.Letra, false, new(0, 0, 0, 6)));
        foreach (var p in pode) { var ponto = Texto(Tema.Letra); ponto.Text = "•"; ponto.Width = 16; ponto.Foreground = Tema.Pincel(Tema.Claro); DockPanel.SetDock(ponto, Dock.Left); _alerta.Children.Add(new DockPanel { Margin = new(4, 2, 0, 2), Children = { ponto, T(p, Tema.Letra, false, new(0)) } }); }
        _alerta.Children.Add(T(pergunta, Tema.Letra, false, new(0, 10, 0, 0)));
        _alerta.Children.Add(new Border { Margin = new(0, 14, 0, 0), Padding = new(13, 10, 13, 11), CornerRadius = new(10), Background = Tema.Pincel(Color.FromRgb(255, 176, 72), 0.13), BorderBrush = Tema.Pincel(Color.FromRgb(255, 176, 72), 0.5), BorderThickness = new(1), Child = T(perigo, Tema.Letra, false, new(0)) });
        _alerta.Children.Add(T(rodape, 12.5, true, new(0, 12, 0, 0)));
        var nao = Tema.Botao(Tr("Cancelar"), false); var ok = Tema.Botao(sim, true); ok.Margin = new(8, 0, 0, 0); nao.Click += (_, _) => Voltar(); ok.Click += (_, _) => { if (Environment.TickCount64 - desde < 700) return; Voltar(); aoSim(); };
        _alerta.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 16, 0, 0), Children = { nao, ok } });
        _tudo.Visibility = Visibility.Collapsed; _alerta.Visibility = Visibility.Visible; Centrar();
    }
    void Centrar() { UpdateLayout(); var area = SystemParameters.WorkArea; Left = area.Left + (area.Width - Width) / 2; Top = area.Top + Math.Max(0, (area.Height - ActualHeight) / 2); }

    public void Atualizar() { foreach (var a in _atualizar) a(); }

    public void Abrir()
    {
        var area = SystemParameters.WorkArea; _rolagem.MaxHeight = Math.Max(200, area.Height - 170);
        _alerta.Visibility = Visibility.Collapsed; _tudo.Visibility = Visibility.Visible; _aviso.Text = Rodape; Atualizar(); Show(); Centrar();
        PodeAtivar(true); Activate(); SetForegroundWindow(Alca);
    }
    public void Fechar() { if (!IsVisible) return; Keyboard.ClearFocus(); PodeAtivar(false); Hide(); }
}
