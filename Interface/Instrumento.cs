using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace Snapdive.Interface;

public enum Estado { Pronto, Ouvindo, Mudo, Trabalhando, Acompanhando, VoceNoControle, Confirmar, Limite, Encerrado }

/// <summary>O desenho dentro do botão de voz: microfone cortado quando desligada, ondas quando está ouvindo.</summary>
public sealed class Instrumento : Grid
{
    const string Microfone = "M8,1.5 A2.4,2.4 0 0 1 10.4,3.9 L10.4,7.6 A2.4,2.4 0 0 1 5.6,7.6 L5.6,3.9 A2.4,2.4 0 0 1 8,1.5 Z M3.2,7.4 A4.8,4.8 0 0 0 12.8,7.4 M8,12.2 L8,14.6 M2.5,1.8 L13.5,14.2";
    readonly Path _mudo = Marca.Traco(Microfone, Tema.Texto);
    readonly StackPanel _ondas = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly ScaleTransform[] _alturas = [new(1, 0.4), new(1, 0.8), new(1, 0.55), new(1, 0.3)];

    public Instrumento()
    {
        Width = Height = 24; IsHitTestVisible = false;
        foreach (var a in _alturas) _ondas.Children.Add(new Border { Width = 2, Height = 12, Margin = new(0.9, 0, 0.9, 0), CornerRadius = new(1), Background = Brushes.White, RenderTransformOrigin = new(0.5, 0.5), RenderTransform = a });
        Children.Add(_mudo); Children.Add(_ondas); Mostrar(false, false);
    }

    /// <param name="ligada">A voz está ligada.</param>
    /// <param name="ouvindo">Ligada e à sua espera: as ondas se mexem.</param>
    public void Mostrar(bool ligada, bool ouvindo)
    {
        _mudo.Visibility = ligada ? Visibility.Hidden : Visibility.Visible; _ondas.Visibility = ligada ? Visibility.Visible : Visibility.Hidden;
        for (int i = 0; i < 4; i++) Mexer(_alturas[i], ScaleTransform.ScaleYProperty, ligada && ouvindo, 0.25, i % 2 == 0 ? 0.75 : 1, 300 + i * 70);
    }

    internal static void Mexer(IAnimatable t, DependencyProperty p, bool sim, double de, double ate, int ms)
    {
        if (!sim || !Tema.Animar) { t.BeginAnimation(p, null); return; }
        var a = new DoubleAnimation(de, ate, TimeSpan.FromMilliseconds(ms)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        Timeline.SetDesiredFrameRate(a, 30); t.BeginAnimation(p, a);
    }
}
