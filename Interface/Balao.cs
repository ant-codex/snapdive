using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Snapdive.Motor;
namespace Snapdive.Interface;

/// <summary>A fala do Snapdive. Aparece perto do assunto ou num canto livre, some sozinha e tem um X quando o mouse passa.</summary>
public sealed class Balao : JanelaFlutuante
{
    const double Largura = 320;
    readonly TextBlock _texto = new() { FontSize = 14, LineHeight = 20, Foreground = Tema.Pincel(Tema.Texto), TextWrapping = TextWrapping.Wrap, MaxWidth = Largura, Margin = new(15, 9, 16, 11) };
    readonly DispatcherTimer _some = new();
    readonly Button _x; readonly Border _papel; readonly Grid _tudo;
    volatile Lugar? _lugar; sealed record Lugar(Area Px);
    int _vez;

    public string Texto => IsVisible ? _texto.Text : "";
    /// <summary>O papel do balão em pixels da tela, ou nulo se não há balão.</summary>
    public Area? Onde => _lugar?.Px;
    internal Button Fechar => _x;

    public Balao() : base(false)
    {
        Title = "Snapdive · fala"; SizeToContent = SizeToContent.WidthAndHeight;
        _papel = Tema.Superficie(_texto); AutomationProperties.SetLiveSetting(_texto, AutomationLiveSetting.Polite);
        _x = Tema.Bolinha(Marca.Traco("M5,5 L11,11 M11,5 L5,11", Tema.Texto), Tema.Relevo); _x.Width = _x.Height = 22; _x.HorizontalAlignment = HorizontalAlignment.Left; _x.VerticalAlignment = VerticalAlignment.Top; _x.Margin = new(Tema.Folga - 8, Tema.Folga - 8, 0, 0); _x.Opacity = 0; _x.Focusable = false;
        AutomationProperties.SetName(_x, Tr("Fechar mensagem")); _x.Click += (_, _) => Sumir();
        Content = _tudo = new Grid { Children = { _papel, _x } };
        MouseEnter += (_, _) => { _some.Stop(); _x.Opacity = 1; }; MouseLeave += (_, _) => { _x.Opacity = 0; if (IsVisible) { _some.Interval = TimeSpan.FromSeconds(2.5); _some.Start(); } };
        _some.Tick += (_, _) => { _some.Stop(); Apagar(); };
    }

    /// <summary>Tempo de leitura folgado: frase curta fica 5 s, texto longo até 20 s.</summary>
    internal static double Segundos(string t) => Math.Clamp(3 + t.Length * 0.07, 5, 20);

    /// <summary>Mede o texto sem mostrar. Devolve o tamanho do papel em pixels.</summary>
    internal (int L, int A) Medir(string texto)
    {
        var t = new TextBlock { Text = texto, FontFamily = FontFamily, FontSize = 14, LineHeight = 20, TextWrapping = TextWrapping.Wrap, MaxWidth = Largura, Margin = _texto.Margin };
        t.Measure(new(Largura + 31, 2000)); double e = Escala; return ((int)Math.Ceiling((t.DesiredSize.Width + 2) * e), (int)Math.Ceiling((t.DesiredSize.Height + 2) * e));
    }

    internal void Mostrar(string texto, Area em)
    {
        _vez++; _tudo.BeginAnimation(OpacityProperty, null); _texto.Text = texto; double e = Escala, f = Tema.Folga;
        Left = em.X / e - f; Top = em.Y / e - f; Show(); UpdateLayout(); Subir();
        _lugar = new(new(em.X, em.Y, (int)(_papel.ActualWidth * e), (int)(_papel.ActualHeight * e)));
        if (Tema.Animar)
        {
            _tudo.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
            var sobe = new TranslateTransform(); _tudo.RenderTransform = sobe; sobe.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(190)) { EasingFunction = new CubicEase() });
        }
        _some.Stop(); _some.Interval = TimeSpan.FromSeconds(Segundos(texto)); _some.Start();
    }

    void Apagar()
    {
        if (!Tema.Animar) { Sumir(); return; }
        int eu = _vez; var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)); a.Completed += (_, _) => { if (eu == _vez) Sumir(); }; _tudo.BeginAnimation(OpacityProperty, a);
    }

    public void Sumir() { _vez++; _some.Stop(); _lugar = null; if (IsVisible) Hide(); }

    /// <summary>Se o Snapdive vai agir debaixo do balão, ele some. Chamado pela thread do motor.</summary>
    internal void Desviar(Pt p) { if (_lugar is { Px: var a } && p.X >= a.X - 10 && p.X <= a.D + 10 && p.Y >= a.Y - 10 && p.Y <= a.B + 10) Dispatcher.Invoke(Sumir); }
}
