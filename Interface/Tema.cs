using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using static Snapdive.Motor.Win32;
namespace Snapdive.Interface;

/// <summary>Identidade do Snapdive: grafite, cantos bem redondos, letra pequena e um único roxo.</summary>
public static class Tema
{
    public static readonly Color Fundo = Color.FromRgb(44, 44, 46), Relevo = Color.FromRgb(61, 61, 64), Borda = Color.FromRgb(74, 74, 78), Texto = Color.FromRgb(242, 242, 243), Fraco = Color.FromRgb(169, 169, 173),
        Roxo = Color.FromRgb(124, 88, 255), Claro = Color.FromRgb(196, 181, 255), SobreClaro = Color.FromRgb(32, 18, 72), Verde = Color.FromRgb(52, 199, 123), Ambar = Color.FromRgb(245, 176, 65), Vermelho = Color.FromRgb(255, 107, 107), Neutro = Color.FromRgb(142, 142, 147);
    public const double Raio = 18, Letra = 13;
    public static FontFamily Fonte => new(Letras);
    public static bool Animar => SystemParameters.ClientAreaAnimation;
    public static SolidColorBrush Pincel(Color c, double opacidade = 1) { var b = new SolidColorBrush(c) { Opacity = opacidade }; b.Freeze(); return b; }

    const string Espacos = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    /// <summary>Botão em forma de pílula ou círculo: clareia ao passar, afunda ao apertar, contorno roxo no teclado.</summary>
    static ControlTemplate Modelo(string tipo, string gatilhos, double raio) => (ControlTemplate)XamlReader.Parse($$"""
        <ControlTemplate {{Espacos}} TargetType="{{tipo}}">
          <Grid><Border x:Name="f" Background="{TemplateBinding Background}" CornerRadius="{{raio}}"/><Border x:Name="luz" Background="White" Opacity="0" CornerRadius="{{raio}}"/>
            <Border x:Name="foco" BorderThickness="2" BorderBrush="Transparent" CornerRadius="{{raio}}"/>
            <ContentPresenter x:Name="c" HorizontalAlignment="Center" VerticalAlignment="Center" Margin="{TemplateBinding Padding}"/></Grid>
          <ControlTemplate.Triggers>{{gatilhos}}
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="luz" Property="Opacity" Value="0.1"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="foco" Property="BorderBrush" Value="#7C58FF"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="f" Property="Opacity" Value="0.4"/><Setter TargetName="c" Property="Opacity" Value="0.4"/></Trigger>
          </ControlTemplate.Triggers></ControlTemplate>
        """);
    const string Aperta = """<Trigger Property="IsPressed" Value="True"><Setter TargetName="f" Property="Opacity" Value="0.7"/></Trigger>""";
    static readonly ControlTemplate Comum = Modelo("Button", Aperta, 14), Redondo = Modelo("Button", Aperta, 12);
    static readonly ControlTemplate DaFicha = Modelo("RadioButton", """<Trigger Property="IsChecked" Value="True"><Setter TargetName="f" Property="Background" Value="#C4B5FF"/><Setter Property="Foreground" Value="#201248"/></Trigger>""", 13);
    static readonly ControlTemplate DoCampo = (ControlTemplate)XamlReader.Parse($$"""
        <ControlTemplate {{Espacos}} TargetType="Control">
          <Border x:Name="f" Background="#1F1F21" BorderBrush="#4A4A4E" BorderThickness="1" CornerRadius="10"><ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}" VerticalAlignment="Center" Focusable="False"/></Border>
          <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="f" Property="BorderBrush" Value="#7C58FF"/></Trigger></ControlTemplate.Triggers></ControlTemplate>
        """);

    public static Button Botao(string texto, bool principal) => new() { Template = Comum, Content = texto, FontSize = Letra, FontWeight = principal ? FontWeights.SemiBold : FontWeights.Normal, MinHeight = 28, Padding = new(14, 4, 14, 5), Background = Pincel(principal ? Claro : Relevo), Foreground = Pincel(principal ? SobreClaro : Texto), Cursor = Cursors.Hand };
    /// <summary>Botão redondo de 24 px com um desenho dentro.</summary>
    public static Button Bolinha(UIElement desenho, Color fundo) => new() { Template = Redondo, Content = desenho, Width = 24, Height = 24, Background = Pincel(fundo), Cursor = Cursors.Hand };
    /// <summary>Uma opção entre várias.</summary>
    public static RadioButton Ficha(string texto, string grupo) => new() { Template = DaFicha, Content = texto, GroupName = grupo, FontSize = 12.5, MinHeight = 26, Padding = new(11, 3, 11, 4), Background = Pincel(Relevo), Style = EstiloFicha, Cursor = Cursors.Hand };
    static readonly Style EstiloFicha = new(typeof(RadioButton)) { Setters = { new Setter(Control.ForegroundProperty, Pincel(Texto)) } };
    /// <summary>Barra de rolagem fina, só o puxador, no lugar da branca do Windows.</summary>
    public static ScrollViewer Rolagem()
    {
        var v = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        v.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), (Style)XamlReader.Parse($$"""
            <Style {{Espacos}} TargetType="ScrollBar"><Setter Property="Width" Value="12"/><Setter Property="MinWidth" Value="12"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
              <Grid Background="Transparent"><Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb">
                <Border Background="Transparent"><Border x:Name="p" Width="5" HorizontalAlignment="Right" CornerRadius="2.5" Background="#5A5A60"/></Border>
                <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="p" Property="Background" Value="#8E8E93"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid>
            </ControlTemplate></Setter.Value></Setter></Style>
            """));
        return v;
    }
    static readonly ControlTemplate DaLinha = (ControlTemplate)XamlReader.Parse($$"""
        <ControlTemplate {{Espacos}} TargetType="RadioButton">
          <Border x:Name="f" Background="Transparent" BorderBrush="Transparent" BorderThickness="1" CornerRadius="11" Padding="10,5,10,6"><DockPanel>
            <Grid DockPanel.Dock="Left" Width="16" Height="16" Margin="0,0,10,0" VerticalAlignment="Center"><Ellipse x:Name="aro" Stroke="#8E8E93" StrokeThickness="1.4"/><Ellipse x:Name="ponto" Width="8" Height="8" Fill="#C4B5FF" Visibility="Hidden"/></Grid>
            <ContentPresenter VerticalAlignment="Center"/></DockPanel></Border>
          <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="f" Property="Background" Value="#353538"/></Trigger>
            <Trigger Property="IsChecked" Value="True"><Setter TargetName="f" Property="Background" Value="#3D3D40"/><Setter TargetName="aro" Property="Stroke" Value="#C4B5FF"/><Setter TargetName="ponto" Property="Visibility" Value="Visible"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="f" Property="BorderBrush" Value="#7C58FF"/></Trigger></ControlTemplate.Triggers></ControlTemplate>
        """), DoInterruptor = (ControlTemplate)XamlReader.Parse($$"""
        <ControlTemplate {{Espacos}} TargetType="CheckBox">
          <DockPanel Background="Transparent"><Border x:Name="f" DockPanel.Dock="Right" Width="36" Height="21" CornerRadius="10.5" Background="#55555A" BorderBrush="Transparent" BorderThickness="1.5"><Ellipse x:Name="b" Width="14" Height="14" Fill="White" HorizontalAlignment="Left" Margin="2,0,2,0"/></Border>
            <ContentPresenter VerticalAlignment="Center"/></DockPanel>
          <ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True"><Setter TargetName="f" Property="Background" Value="#7C58FF"/><Setter TargetName="b" Property="HorizontalAlignment" Value="Right"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="f" Property="BorderBrush" Value="#C4B5FF"/></Trigger></ControlTemplate.Triggers></ControlTemplate>
        """);
    /// <summary>Uma opção que ocupa a linha inteira, com uma bolinha de escolha.</summary>
    public static RadioButton Linha(UIElement dentro, string grupo) => new() { Template = DaLinha, Content = dentro, GroupName = grupo, Cursor = Cursors.Hand };
    /// <summary>Chave de liga e desliga.</summary>
    public static CheckBox Interruptor(string texto) => new() { Template = DoInterruptor, Content = texto, FontSize = Letra, Foreground = Pincel(Texto), Margin = new(2, 0, 2, 0), Cursor = Cursors.Hand };
    /// <summary>Veste uma caixa de texto ou de senha.</summary>
    public static T Campo<T>(T c) where T : Control
    {
        c.Template = DoCampo; c.Foreground = Pincel(Texto); c.FontSize = Letra; c.Height = 32; c.Padding = new(8, 0, 8, 0); c.VerticalContentAlignment = VerticalAlignment.Center;
        if (c is TextBox t) (t.CaretBrush, t.SelectionBrush) = (Pincel(Texto), Pincel(Roxo)); else if (c is PasswordBox s) (s.CaretBrush, s.SelectionBrush) = (Pincel(Texto), Pincel(Roxo));
        return c;
    }

    /// <summary>Espaço em volta da superfície para a sombra caber.</summary>
    public const double Folga = 16;
    /// <summary>A superfície de todas as janelas: grafite, borda fina, sombra leve.</summary>
    public static Border Superficie(UIElement dentro) => new()
    {
        Background = Pincel(Fundo), BorderBrush = Pincel(Borda), BorderThickness = new(1), CornerRadius = new(Raio), Margin = new(Folga), Child = dentro,
        Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Direction = 270, Opacity = 0.35 },
    };
}

/// <summary>Janela sem moldura, sempre no topo, que não rouba o foco e por padrão não aparece em capturas.</summary>
public abstract class JanelaFlutuante : Window
{
    const int EstiloEx = -20; const long Atravessa = 0x20, Ferramenta = 0x80, NaoAtiva = 0x08000000;
    readonly bool _atravessa;
    bool _emCapturas;
    public nint Alca { get; private set; }

    protected JanelaFlutuante(bool atravessa)
    {
        _atravessa = atravessa;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = Tema.Fonte; UseLayoutRounding = true;
    }

    public void Preparar() => new WindowInteropHelper(this).EnsureHandle();
    public double Escala => VisualTreeHelper.GetDpi(this).DpiScaleX;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Alca = new WindowInteropHelper(this).Handle;
        SetWindowLongPtrW(Alca, EstiloEx, (nint)((long)GetWindowLongPtrW(Alca, EstiloEx) | Ferramenta | NaoAtiva | (_atravessa ? Atravessa : 0)));
        EmCapturas = _emCapturas;
    }

    public bool EmCapturas
    {
        get => _emCapturas;
        set { _emCapturas = value; if (Alca != 0) Protegida = SetWindowDisplayAffinity(Alca, value ? 0u : 0x11u) && !value; }
    }
    /// <summary>O Windows confirmou que a janela fica fora das capturas.</summary>
    public bool Protegida { get; private set; }

    protected void PodeAtivar(bool sim)
    {
        long s = (long)GetWindowLongPtrW(Alca, EstiloEx);
        SetWindowLongPtrW(Alca, EstiloEx, (nint)(sim ? s & ~NaoAtiva : s | NaoAtiva));
    }

    /// <summary>Volta para cima das outras janelas fixas no topo, sem tirar o foco de ninguém.</summary>
    public void Subir() { if (IsVisible) SetWindowPos(Alca, -1, 0, 0, 0, 0, 0x13); }

    protected void Colocar(int x, int y, int w = 0, int a = 0) => SetWindowPos(Alca, -1, x, y, w, a, 0x10u | (w == 0 ? 1u : 0));

    /// <summary>Põe a janela logo abaixo de uma área da tela, centrada nela; se não couber embaixo, em cima.</summary>
    protected void Encostar(Rect em)
    {
        UpdateLayout(); var area = SystemParameters.WorkArea; double f = Tema.Folga, embaixo = em.Bottom + 8 - f;
        Left = Math.Clamp(em.Left + em.Width / 2 - Width / 2, area.Left - f, Math.Max(area.Left - f, area.Right - Width + f));
        Top = embaixo + ActualHeight - f <= area.Bottom ? embaixo : Math.Max(area.Top - f, em.Top - 8 - ActualHeight + f);
    }
}
