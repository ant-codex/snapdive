using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Snapdive.Motor;
namespace Snapdive.Interface;

/// <summary>A legenda ao vivo, embaixo da tela como em filme. Dá para arrastar; o X aparece quando o mouse passa.</summary>
public sealed class Legenda : JanelaFlutuante
{
    readonly TextBlock _antes = Linha(18, 0.62), _agora = Linha(27, 1); readonly Border _papel; readonly Button _x; Point? _base;
    public event Action? PediuFechar;
    internal string Texto => IsVisible ? _agora.Text : ""; internal string Anterior => IsVisible ? _antes.Text : ""; internal Button Fechar => _x;

    static TextBlock Linha(double tamanho, double opaca) => new() { FontSize = tamanho, LineHeight = tamanho * 1.3, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Opacity = opaca, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };

    public Legenda() : base(false)
    {
        Title = "Snapdive · legenda"; SizeToContent = SizeToContent.WidthAndHeight; AutomationProperties.SetLiveSetting(_agora, AutomationLiveSetting.Polite);
        _papel = new Border { Background = Tema.Pincel(Color.FromRgb(16, 16, 19), 0.8), CornerRadius = new(16), Padding = new(22, 10, 22, 13), Margin = new(12), Cursor = Cursors.SizeAll, Child = new StackPanel { Children = { _antes, _agora } } };
        _x = Tema.Bolinha(Marca.Traco("M5,5 L11,11 M11,5 L5,11", Tema.Texto), Tema.Relevo); _x.Width = _x.Height = 24; _x.HorizontalAlignment = HorizontalAlignment.Right; _x.VerticalAlignment = VerticalAlignment.Top; _x.Opacity = 0; _x.Focusable = false; AutomationProperties.SetName(_x, Tr("Desligar a legenda")); _x.Click += (_, _) => PediuFechar?.Invoke();
        Content = new Grid { Children = { _papel, _x } }; MouseEnter += (_, _) => _x.Opacity = 1; MouseLeave += (_, _) => _x.Opacity = 0;
        _papel.MouseLeftButtonDown += (_, _) => { try { DragMove(); } catch (InvalidOperationException) { } _base = new(Left + ActualWidth / 2, Top + ActualHeight); };
        SizeChanged += (_, _) => Assentar();
    }

    /// <summary>Cresce para cima e para os lados, com o pé no mesmo lugar.</summary>
    void Assentar()
    {
        var a = SystemParameters.WorkArea; var b = _base ?? new(a.Left + a.Width / 2, a.Bottom - 34);
        Left = Math.Clamp(b.X - ActualWidth / 2, a.Left, Math.Max(a.Left, a.Right - ActualWidth)); Top = Math.Clamp(b.Y - ActualHeight, a.Top, Math.Max(a.Top, a.Bottom - ActualHeight));
    }

    /// <summary>Frase comprida mostra só o fim, que é o que está sendo dito.</summary>
    static string Fim(string t, int max) { t = t.Trim(); if (t.Length <= max) return t; int i = t.IndexOf(' ', t.Length - max); return "…" + t[(i < 0 ? t.Length - max : i + 1)..]; }

    public void Mostrar(string antes, string agora)
    {
        double max = SystemParameters.WorkArea.Width * 0.62; _antes.MaxWidth = _agora.MaxWidth = max; _antes.Text = Fim(antes, 90); _antes.Visibility = antes.Length > 0 ? Visibility.Visible : Visibility.Collapsed; _agora.Text = Fim(agora, 170);
        if (!IsVisible) { _base = null; Show(); } UpdateLayout(); Assentar(); Subir();
    }
    /// <summary>O papel em pixels, ou nulo sem legenda.</summary>
    internal Area? Onde { get { if (!IsVisible) return null; double e = Escala; return new((int)((Left + 12) * e), (int)((Top + 12) * e), (int)(_papel.ActualWidth * e), (int)(_papel.ActualHeight * e)); } }
}
