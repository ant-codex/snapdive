using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>Uma conexão como o menu mostra.</summary>
public sealed record Opcao(string Id, string Nome, string Curto, bool Pronta);
/// <summary>O que o menu mostra agora.</summary>
/// <param name="Nota">Aviso embaixo do modelo, com um botão opcional.</param>
public sealed record EstadoMenu(string Conexao, IReadOnlyList<Opcao> Conexoes, IReadOnlyList<(string Id, string Nome)> Modelos, string Modelo, string Nota, string BotaoDaNota, bool Ouvindo, string NotaDaVoz, string Personalidade, string Gasto, string Idioma = "");

/// <summary>O menu do "…": conexão, modelo, voz e jeito, num cartão só embaixo da pílula. O agente não consegue clicar nele.</summary>
public sealed class JanelaMenu : JanelaFlutuante
{
    readonly StackPanel _conexoes = new(); readonly WrapPanel _modelos = new() { Margin = new(0, 0, 0, 2) }, _idiomas = new() { Margin = new(0, 4, 0, 0), Visibility = Visibility.Collapsed };
    readonly Button _idioma = Ligacao("");
    readonly TextBlock _nota = Texto(12, Tema.Fraco), _notaVoz = Texto(12, Tema.Fraco), _gasto = Texto(12, Tema.Fraco), _convite = Texto(12.5, Tema.Fraco);
    readonly Button _botaoNota = Ligacao(""); readonly CheckBox _voz = Tema.Interruptor(Tr("Abrir já ouvindo"));
    readonly TextBox _jeito = Tema.Campo(new TextBox { MaxLength = Config.MaxPersonalidade, AcceptsReturn = false, TextWrapping = TextWrapping.Wrap });
    readonly DispatcherTimer _salvar = new() { Interval = TimeSpan.FromMilliseconds(700) };
    readonly ScrollViewer _rolagem = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };      // só rola, com a rodinha, em tela pequena
    /// <summary>Quanto do menu ficou para fora da altura da tela.</summary>
    public double Sobra => _rolagem.ScrollableHeight;
    bool _enchendo; long _fechou;

    internal Func<EstadoMenu>? Ler { get; set; }
    public event Action<string>? EscolheuConexao, TrocouAcesso, EscolheuModelo, MudouJeito, EscolheuIdioma;
    public event Action<bool>? MudouVoz;
    public event Action? TocouNota, PediuOpcoes, PediuLimpar, PediuEsconder, PediuSair;
    internal TextBox Jeito => _jeito;
    internal CheckBox Voz => _voz;
    internal string Nota => _nota.Text;
    internal IEnumerable<RadioButton> Conexoes => _conexoes.Children.OfType<Grid>().Select(g => (RadioButton)g.Children[0]);
    internal IEnumerable<RadioButton> Idiomas => _idiomas.Children.OfType<RadioButton>();
    internal IEnumerable<RadioButton> Modelos => _modelos.Children.OfType<RadioButton>();

    static TextBlock Texto(double t, Color c) => new() { FontSize = t, Foreground = Tema.Pincel(c), TextWrapping = TextWrapping.Wrap };
    static TextBlock Titulo(string t) { var b = Texto(12, Tema.Fraco); b.Text = t; b.FontWeight = FontWeights.SemiBold; b.Margin = new(2, 10, 0, 4); return b; }
    static Button Ligacao(string t) { var b = Tema.Botao(t, false); b.Background = Brushes.Transparent; b.Foreground = Tema.Pincel(Tema.Claro); b.FontSize = 12; b.MinHeight = 22; b.Padding = new(6, 1, 6, 2); b.HorizontalAlignment = HorizontalAlignment.Left; return b; }

    public JanelaMenu() : base(false)
    {
        Title = "Snapdive · " + Tr("Menu"); Width = 320 + 2 * Tema.Folga; SizeToContent = SizeToContent.Height;
        var topo = new DockPanel { Margin = new(2, 0, 0, 0) }; var marca = Marca.Desenho(20); DockPanel.SetDock(marca, Dock.Left); _gasto.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(_gasto, Dock.Right);
        var nome = Texto(15, Tema.Texto); nome.Text = "Snapdive"; nome.FontWeight = FontWeights.SemiBold; nome.Margin = new(9, 0, 0, 1); topo.Children.Add(marca); topo.Children.Add(_gasto); topo.Children.Add(nome);

        _nota.Margin = new(2, 2, 0, 0); _botaoNota.Margin = new(-4, 2, 0, 0); _botaoNota.Click += (_, _) => TocouNota?.Invoke(); _notaVoz.Margin = new(2, 4, 0, 0);
        _voz.Click += (_, _) => { MudouVoz?.Invoke(_voz.IsChecked == true); Atualizar(); };
        _jeito.Height = 48; _jeito.Padding = new(9, 6, 9, 6); _jeito.VerticalContentAlignment = VerticalAlignment.Top; AutomationProperties.SetName(_jeito, Tr("Personalidade"));
        _convite.Text = Tr("Ex.: mais zoeiro, me chama de chefe, fala pouco"); _convite.IsHitTestVisible = false; _convite.Margin = new(12, 8, 10, 0);
        _jeito.TextChanged += (_, _) => { _convite.Visibility = _jeito.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; if (!_enchendo) { _salvar.Stop(); _salvar.Start(); } };
        _salvar.Tick += (_, _) => Gravar();

        // o nome em inglês fica junto: quem caiu numa língua que não lê precisa achar a saída
        var idioma = Titulo(Atual.Id == "en" ? Tr("Idioma") : Tr("Idioma") + " · Language"); idioma.Margin = new(2, 0, 0, 0); idioma.VerticalAlignment = VerticalAlignment.Center; _idioma.Content = Atual.Nome + "  ▾"; _idioma.HorizontalAlignment = HorizontalAlignment.Right; AutomationProperties.SetName(_idioma, Tr("Idioma") + ": " + Atual.Nome);
        _idioma.Click += (_, _) => { _idiomas.Visibility = _idiomas.IsVisible ? Visibility.Collapsed : Visibility.Visible; _rolagem.UpdateLayout(); if (_idiomas.IsVisible) _rolagem.ScrollToEnd(); };
        foreach (var (id, t) in Linguas.Select(l => (l.Id, l.Nome)).Prepend(("", Tr("Do Windows")))) { var b = Tema.Ficha(t, "idioma"); b.Margin = new(0, 0, 5, 5); b.Tag = id; b.Click += (_, _) => EscolheuIdioma?.Invoke(id); _idiomas.Children.Add(b); }

        var fim = new WrapPanel { Margin = new(-4, 12, 0, 0) };
        foreach (var (t, f) in new (string, Action)[] { (Tr("Mais opções"), () => PediuOpcoes?.Invoke()), (Tr("Apagar desenhos"), () => PediuLimpar?.Invoke()), (Tr("Esconder"), () => PediuEsconder?.Invoke()), (Tr("Sair"), () => PediuSair?.Invoke()) })
        { var b = Ligacao(t); b.Foreground = Tema.Pincel(Tema.Fraco); b.Click += (_, _) => { Fechar(); f(); }; fim.Children.Add(b); }

        _rolagem.Content = new StackPanel { Margin = new(14, 13, 14, 10), Children = { topo, Titulo(Tr("Conexão")), _conexoes, Titulo(Tr("Modelo")), _modelos, _nota, _botaoNota, Titulo(Tr("Voz")), _voz, _notaVoz, Titulo(Tr("Personalidade")), new Grid { Children = { _jeito, _convite } }, new Grid { Margin = new(0, 12, 0, 0), Children = { idioma, _idioma } }, _idiomas, fim } };
        Content = Tema.Superficie(_rolagem);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Fechar(); } };
        Deactivated += (_, _) => Fechar();
    }

    void Gravar() { if (!_salvar.IsEnabled) return; _salvar.Stop(); MudouJeito?.Invoke(_jeito.Text.Trim()); }

    /// <summary>Uma conexão: tocar usa; se falta a chave ou a entrada, pede. O texto à direita troca o acesso.</summary>
    Grid Linha(Opcao o, bool atual)
    {
        var nome = Texto(Tema.Letra, Tema.Texto); nome.Text = o.Nome; nome.FontWeight = FontWeights.Medium; var curto = Texto(11.5, Tema.Fraco); curto.Text = o.Pronta ? Tr("Conectado") : o.Curto;
        var r = Tema.Linha(new StackPanel { Margin = new(0, -2, 0, -2), Children = { nome, curto } }, "conexao"); r.IsChecked = atual; r.Tag = o.Id; AutomationProperties.SetName(r, Tr("Conexão: {0}, {1}", o.Nome, curto.Text)); r.Click += (_, _) => { EscolheuConexao?.Invoke(o.Id); Atualizar(); };
        var b = Ligacao(o.Pronta ? Tr("Trocar") : o.Id == "chatgpt" ? Tr("Continuar com ChatGPT") : Tr("Conectar")); b.HorizontalAlignment = HorizontalAlignment.Right; b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new(0, 0, 6, 0); b.Tag = o.Id; AutomationProperties.SetName(b, o.Pronta || o.Id != "chatgpt" ? $"{b.Content} {o.Nome}" : $"{b.Content}"); b.Click += (_, _) => TrocouAcesso?.Invoke(o.Id);
        return new Grid { Margin = new(0, 0, 0, 1), Children = { r, b } };
    }

    public void Atualizar()
    {
        if (Ler?.Invoke() is not { } e) return;
        _conexoes.Children.Clear(); foreach (var o in e.Conexoes) _conexoes.Children.Add(Linha(o, o.Id == e.Conexao));
        _modelos.Children.Clear();
        foreach (var (id, nome) in e.Modelos) { var b = Tema.Ficha(nome, "modelo"); b.Margin = new(0, 0, 5, 5); b.IsChecked = id == e.Modelo; b.Tag = id; AutomationProperties.SetName(b, Tr("Modelo") + ": " + nome); b.Click += (_, _) => { EscolheuModelo?.Invoke(id); Atualizar(); }; _modelos.Children.Add(b); }
        _nota.Text = e.Nota; _nota.Visibility = e.Nota.Length > 0 ? Visibility.Visible : Visibility.Collapsed; _botaoNota.Content = e.BotaoDaNota; _botaoNota.Visibility = e.BotaoDaNota.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _voz.IsChecked = e.Ouvindo; _notaVoz.Text = e.NotaDaVoz; _gasto.Text = e.Gasto; foreach (var b in Idiomas) b.IsChecked = (string)b.Tag == e.Idioma;
        if (!_jeito.IsKeyboardFocused) { _enchendo = true; _jeito.Text = e.Personalidade; _enchendo = false; }
    }

    /// <summary>O clique no "…" com o menu aberto primeiro tira o foco dele: sem esta espera, fecharia e abriria de novo.</summary>
    public void Alternar(Rect pilula) { if (IsVisible) Fechar(); else if (Environment.TickCount64 - _fechou > 250) Abrir(pilula); }

    public void Abrir(Rect pilula)
    {
        _rolagem.MaxHeight = SystemParameters.WorkArea.Height - 70; _idiomas.Visibility = Visibility.Collapsed; Atualizar(); Show(); Encostar(pilula); Subir();
        PodeAtivar(true); Activate(); SetForegroundWindow(Alca);
    }
    public void Fechar() { if (!IsVisible) return; Gravar(); _fechou = Environment.TickCount64; Keyboard.ClearFocus(); PodeAtivar(false); Hide(); }
}
