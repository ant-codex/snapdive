using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>A pílula no topo da tela: é só ela que fica à vista. Tocar nela abre o campo de digitar ali mesmo. A janela tem tamanho fixo e transparente em volta, então nada pisca quando a superfície muda de tamanho.</summary>
public sealed class Barra : JanelaFlutuante
{
    const double LarguraAberta = 360, MaxPilula = 400;
    readonly Instrumento _instrumento = new();
    readonly TextBlock _pergunta = new() { FontSize = Tema.Letra, Foreground = Tema.Pincel(Tema.Texto), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 110, Margin = new(15, 11, 15, 1), Visibility = Visibility.Collapsed };
    readonly TextBlock _titulo = new() { FontSize = Tema.Letra, FontWeight = FontWeights.Medium, Foreground = Tema.Pincel(Tema.Texto), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 36, Margin = new(0, 0, 14, 1), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _dica = new() { FontSize = Tema.Letra, FontWeight = FontWeights.Medium, Foreground = Tema.Pincel(Tema.Fraco), IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(2, 0, 8, 1), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBox _campo = new() { FontSize = Tema.Letra, Background = Brushes.Transparent, BorderThickness = new(0), Padding = new(0), Margin = new(0, 0, 8, 1), Foreground = Tema.Pincel(Tema.Texto), CaretBrush = Tema.Pincel(Tema.Texto), SelectionBrush = Tema.Pincel(Tema.Roxo), VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 2000 };
    readonly Ellipse _luz = new() { Width = 7, Height = 7, Margin = new(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly DispatcherTimer _recado = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly Border _superficie; readonly StackPanel _tudo = new() { MaxWidth = MaxPilula, Background = Brushes.Transparent, Cursor = Cursors.Hand };
    readonly Button _mic, _enviar;
    Config _config = new();
    string _aviso = ""; string? _tarefa;
    bool _gravandoAtalho, _expandida, _embaixo, _ligada;
    sealed record Lugar(double E, double T, double D, double B);
    volatile Lugar? _lugar;                            // área em pixels, lida pela thread do motor

    public Button Parar { get; }
    internal Button Mic => _mic;
    internal Button Mais { get; }
    public Estado Estado { get; private set; }
    public string Aviso => _aviso;
    public string? Tarefa => _tarefa;
    public TextBox Campo => _campo;
    /// <summary>O campo de digitar está aberto.</summary>
    public bool Expandida => _expandida;
    /// <summary>A superfície visível, sem a sombra.</summary>
    public Rect Area { get { UpdateLayout(); var p = _superficie.TranslatePoint(new(0, 0), this); return new(Left + p.X, Top + p.Y, _superficie.ActualWidth, _superficie.ActualHeight); } }

    public event Action<string>? Enviou;
    public event Action? PediuParar, PediuRecolher, PediuMenu, Arrastou, PediuMicrofone, VaiFocar;
    public event Action<string>? EscolheuAtalho;

    public Barra() : base(false)
    {
        Title = "Snapdive"; Width = MaxPilula + 2 + 2 * Tema.Folga; Height = 220;
        _mic = Tema.Bolinha(_instrumento, Tema.Relevo); _mic.Click += (_, _) => PediuMicrofone?.Invoke();
        _enviar = Tema.Bolinha(Marca.Traco("M8,12.5 L8,3.5 M4,7.5 L8,3.5 L12,7.5", Tema.SobreClaro), Tema.Claro); Nomear(_enviar, Tr("Enviar pedido"), Tr("Enviar (Enter)")); _enviar.Click += (_, _) => Enviar();
        Parar = Tema.Bolinha(new Rectangle { Width = 9, Height = 9, RadiusX = 2, RadiusY = 2, Fill = Tema.Pincel(Color.FromRgb(32, 32, 34)) }, Color.FromRgb(236, 236, 238)); Nomear(Parar, Tr("Parar"), Tr("Parar (ou Esc duas vezes)")); Parar.Click += (_, _) => PediuParar?.Invoke();
        var pontos = new StackPanel { Orientation = Orientation.Horizontal }; for (int i = 0; i < 3; i++) pontos.Children.Add(new Ellipse { Width = 3, Height = 3, Margin = new(1.2, 0, 1.2, 0), Fill = Tema.Pincel(Tema.Fraco) });
        Mais = Tema.Bolinha(pontos, Tema.Fundo); Mais.Background = Brushes.Transparent; Nomear(Mais, Tr("Menu"), Tr("Menu")); Mais.Click += (_, _) => PediuMenu?.Invoke();

        var lado = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 4, 0), Children = { _enviar, Parar, _mic, Mais } }; DockPanel.SetDock(lado, Dock.Right);
        _enviar.Margin = Parar.Margin = new(0, 0, 5, 0); Mais.Margin = new(1, 0, 0, 0); DockPanel.SetDock(_luz, Dock.Left);
        var linha = new DockPanel { MinHeight = 34, Margin = new(15, 0, 0, 0), Children = { _luz, lado, new Grid { Children = { _titulo, _dica, _campo } } } };
        _tudo.Children.Add(_pergunta); _tudo.Children.Add(linha);
        AutomationProperties.SetName(_campo, Tr("Pedido para o Snapdive")); AutomationProperties.SetLiveSetting(_titulo, AutomationLiveSetting.Polite); AutomationProperties.SetLiveSetting(_pergunta, AutomationLiveSetting.Assertive);

        _superficie = Tema.Superficie(_tudo); _superficie.HorizontalAlignment = HorizontalAlignment.Center; _superficie.VerticalAlignment = VerticalAlignment.Top; Content = _superficie;

        _superficie.MouseLeftButtonDown += (_, e) => Arrastar(e);
        _superficie.MouseRightButtonUp += (_, e) => { e.Handled = true; PediuMenu?.Invoke(); };
        _campo.PreviewMouseDown += (_, _) => { if (!_campo.IsKeyboardFocused) Focar(); };
        _campo.TextChanged += (_, _) => Rotulo(false);
        _campo.PreviewKeyDown += Tecla;
        Deactivated += (_, _) => { PodeAtivar(false); if (_gravandoAtalho) { _gravandoAtalho = false; Rotulo(); } if (_campo.Text.Length == 0 && Estado != Estado.Confirmar) Expandir(false); };
        _superficie.SizeChanged += (_, _) => Anotar(); LocationChanged += (_, _) => Anotar();
        _recado.Tick += (_, _) => { _recado.Stop(); Rotulo(); };
        MostrarMicrofone(false); Definir(Estado.Pronto); Arrumar();
    }

    static void Nomear(Button b, string nome, string dica) { AutomationProperties.SetName(b, nome); b.ToolTip = dica; }

    // ---------- lugar e forma ----------

    public void Mostrar(Config c) { _config = c; Arrumar(); Show(); Arrumar(); }

    /// <summary>Abre ou fecha o campo de digitar, sem sair do lugar.</summary>
    public void Expandir(bool sim)
    {
        if (_expandida == sim) return;
        double antes = _tudo.ActualWidth; _expandida = sim; Rotulo(false); Arrumar();
        if (!IsVisible || !Tema.Animar) return;
        if (sim) _tudo.BeginAnimation(MinWidthProperty, new DoubleAnimation(antes, LarguraAberta, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase(), FillBehavior = FillBehavior.Stop });
        else _titulo.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(130)) { FillBehavior = FillBehavior.Stop });
    }

    void Arrumar()
    {
        _tudo.MinWidth = _expandida ? LarguraAberta : 0;
        var area = SystemParameters.WorkArea; double f = Tema.Folga, meio = Width / 2;
        double x = Math.Clamp(_config.PilulaX ?? area.Left + area.Width / 2, area.Left + LarguraAberta / 2, Math.Max(area.Left + LarguraAberta / 2, area.Right - LarguraAberta / 2));
        double y = Math.Clamp(_config.PilulaY ?? area.Top + 8, area.Top, Math.Max(area.Top, area.Bottom - 40));
        Left = x - meio; Top = (_embaixo ? y > area.Top + area.Height / 2 ? area.Top + 8 : area.Bottom - 44 : y) - f;
        Anotar();
    }

    void Anotar() { if (!IsVisible) { _lugar = null; return; } var a = Area; double e = Escala, f = 12; _lugar = new((a.Left - f) * e, (a.Top - f) * e, (a.Right + f) * e, (a.Bottom + f) * e); }

    /// <summary>Se o Snapdive vai agir embaixo da pílula, ela sai da frente. Chamado pela thread do motor.</summary>
    internal void Desviar(Pt p)
    {
        bool Cobre() => _lugar is { } l && p.X >= l.E && p.X <= l.D && p.Y >= l.T && p.Y <= l.B;
        if (Cobre()) Dispatcher.Invoke(() => { Expandir(false); if (Cobre()) { _embaixo = !_embaixo; Arrumar(); } });
    }

    void Arrastar(MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        double x = Left, y = Top; DragMove();
        if (Math.Abs(Left - x) + Math.Abs(Top - y) < 3) { Focar(); return; }        // só um toque: abre o campo
        _embaixo = false; (_config.PilulaX, _config.PilulaY) = (Left + Width / 2, Top + Tema.Folga); Arrumar(); Arrastou?.Invoke();
    }

    // ---------- conteúdo ----------

    public void MostrarMicrofone(bool ligado)
    {
        _ligada = ligado; _mic.Background = Tema.Pincel(ligado ? Tema.Roxo : Tema.Relevo); _instrumento.Mostrar(ligado, Estado == Estado.Ouvindo);
        Nomear(_mic, ligado ? Tr("Desligar a voz") : Tr("Ligar a voz"), ligado ? Tr("Desligar a voz") : Tr("Falar com o Snapdive"));
    }

    /// <summary>Atualiza o nome da tarefa em andamento.</summary>
    public void Nomear(string tarefa) { if (Estado is not (Estado.Trabalhando or Estado.Acompanhando)) return; _tarefa = tarefa; Rotulo(false); }

    public void Focar() { VaiFocar?.Invoke(); Expandir(true); PodeAtivar(true); Activate(); SetForegroundWindow(Alca); _campo.Focus(); Keyboard.Focus(_campo); }

    public void Definir(Estado e, string? tarefa = null)
    {
        Estado = e; _tarefa = tarefa; _recado.Stop(); _gravandoAtalho = false;
        bool para = e is Estado.Trabalhando or Estado.Acompanhando or Estado.Confirmar or Estado.VoceNoControle;
        Parar.IsEnabled = para; Parar.Visibility = para ? Visibility.Visible : Visibility.Collapsed;
        _luz.Visibility = e is Estado.Pronto or Estado.Ouvindo ? Visibility.Collapsed : Visibility.Visible;
        _luz.Fill = Tema.Pincel(e switch { Estado.Trabalhando or Estado.Acompanhando => Tema.Roxo, Estado.Confirmar or Estado.Limite => Tema.Ambar, _ => Tema.Neutro });
        _instrumento.Mostrar(_ligada, e == Estado.Ouvindo); Instrumento.Mexer(_luz, OpacityProperty, e == Estado.Trabalhando, 1, 0.25, 700); Rotulo();
        if (e == Estado.Trabalhando && _campo.Text.Length == 0) Expandir(false);
        if (e is Estado.Pronto or Estado.Ouvindo && _embaixo) { _embaixo = false; Arrumar(); }
    }

    /// <summary>Pergunta aberta do Snapdive: o campo abre com ela em cima, pronto para a sua resposta, sem tirar o foco do seu programa.</summary>
    public void Perguntar(string texto) { Definir(Estado.Confirmar); _aviso = texto; Expandir(true); Rotulo(false); }

    /// <summary>Troca o rótulo por alguns segundos, sem mudar o estado.</summary>
    public void Recado(string texto) { _aviso = texto; Rotulo(false); _recado.Stop(); _recado.Start(); }

    static string Nome(Estado e) => e switch
    {
        Estado.Ouvindo => Tr("Ouvindo"), Estado.Mudo => Tr("Microfone desligado"), Estado.Trabalhando => Tr("Trabalhando"), Estado.Acompanhando => Tr("De olho na tela"), Estado.VoceNoControle => Tr("Você no controle"),
        Estado.Confirmar => Tr("Esperando seu ok"), Estado.Limite => Tr("Limite atingido"), Estado.Encerrado => Tr("Sessão encerrada"), _ => Tr("Pronto"),
    };
    static string Convite => Tr("Bora fazer o quê?");

    void Rotulo(bool limpar = true)
    {
        if (limpar) _aviso = Nome(Estado);
        bool comum = _aviso == Nome(Estado), pergunta = _expandida && !comum;        // com o campo aberto, o recado vai em cima dele
        _titulo.Text = !comum ? _aviso : _tarefa ?? Estado switch { Estado.Pronto => Convite, Estado.Ouvindo => Tr("Pode falar"), _ => _aviso };
        _pergunta.Text = pergunta ? _aviso : ""; _pergunta.Visibility = pergunta ? Visibility.Visible : Visibility.Collapsed;
        _dica.Text = _gravandoAtalho ? Tr("Aperte a nova combinação") : Estado switch { Estado.Ouvindo => Tr("Fale ou digite"), Estado.Confirmar => Tr("Sua resposta"), Estado.Trabalhando => _tarefa ?? Convite, _ => Convite };
        _titulo.Visibility = _expandida ? Visibility.Collapsed : Visibility.Visible; _campo.Visibility = _expandida ? Visibility.Visible : Visibility.Collapsed;
        _dica.Visibility = _expandida && _campo.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _enviar.Visibility = _expandida && _campo.Text.Trim().Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void GravarAtalho() { _campo.Clear(); Focar(); _gravandoAtalho = true; _recado.Stop(); _aviso = Tr("Novo atalho (Esc cancela)"); Rotulo(false); }

    void Enviar() { var t = _campo.Text.Trim(); if (t.Length > 0) { _campo.Clear(); Enviou?.Invoke(t); } }

    void Tecla(object quem, KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_gravandoAtalho)
        {
            e.Handled = true;
            if (k == Key.Escape) { _gravandoAtalho = false; Rotulo(); }
            else if (Atalho.Descrever(k, Keyboard.Modifiers) is { } nova) { _gravandoAtalho = false; Rotulo(); EscolheuAtalho?.Invoke(nova); }
        }
        else if (k == Key.Return && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Enviar(); }
        else if (k == Key.Escape && Estado != Estado.Trabalhando) { e.Handled = true; if (_campo.Text.Length > 0) _campo.Clear(); else PediuRecolher?.Invoke(); }
    }
}
