using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
namespace Snapdive.Interface;

/// <summary>A pergunta de sim ou não, embaixo da pílula. Não rouba o foco, e o agente não consegue clicar nela.</summary>
public sealed class JanelaConfirma : JanelaFlutuante
{
    /// <summary>Um clique que já vinha a caminho quando a pergunta surgiu não vale como resposta.</summary>
    const int ProtecaoMs = 400;
    readonly TextBlock _titulo = new() { FontSize = Tema.Letra, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = Tema.Pincel(Tema.Texto) };
    readonly TextBlock _detalhe = new() { FontSize = Tema.Letra, TextWrapping = TextWrapping.Wrap, Margin = new(0, 4, 0, 0), Foreground = Tema.Pincel(Tema.Fraco) };
    Action<bool>? _aoResponder; long _desde;

    public Button Sim { get; } = Tema.Botao(Tr("Sim"), true);
    public Button Nao { get; } = Tema.Botao(Tr("Não"), false);
    public string Titulo => _titulo.Text;
    public string Detalhe => _detalhe.Text;

    public JanelaConfirma() : base(false)
    {
        Title = "Snapdive · " + Tr("Esperando seu ok"); Width = 340 + 2 * Tema.Folga; SizeToContent = SizeToContent.Height;
        AutomationProperties.SetLiveSetting(_titulo, AutomationLiveSetting.Assertive);
        foreach (var b in new[] { Sim, Nao }) b.Focusable = false;               // clicar não tira o cursor do seu programa
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 0, 0), Children = { Nao, Sim } }; Sim.Margin = new(8, 0, 0, 0);
        Content = Tema.Superficie(new StackPanel { Margin = new(15, 12, 12, 12), Children = { _titulo, _detalhe, botoes } });
        Sim.Click += (_, _) => Responder(true); Nao.Click += (_, _) => Responder(false);
    }

    void Responder(bool sim) { if (Environment.TickCount64 - _desde >= ProtecaoMs && _aoResponder is { } f) { Fechar(); f(sim); } }

    public void Abrir(Barra barra, string titulo, string detalhe, string sim, Action<bool> aoResponder)
    {
        _titulo.Text = titulo; _detalhe.Text = detalhe; _detalhe.Visibility = detalhe.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Sim.Content = sim; _aoResponder = aoResponder; _desde = Environment.TickCount64;
        Show(); Encostar(barra.Area); Subir();
    }

    public void Fechar() { _aoResponder = null; Hide(); }
}
