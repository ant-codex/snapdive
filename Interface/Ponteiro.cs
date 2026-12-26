using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Snapdive.Motor;
namespace Snapdive.Interface;

/// <summary>Enquanto o Snapdive trabalha, o próprio cursor do Windows ganha o desenho dele: existe um ponteiro só, sem atraso. Esta janela só mostra o anel de cada clique.</summary>
public sealed class Ponteiro : JanelaFlutuante
{
    const int Meio = 24;
    readonly Ellipse _anel = new() { Width = 34, Height = 34, Stroke = Tema.Pincel(Tema.Roxo), StrokeThickness = 2.5, Opacity = 0, RenderTransformOrigin = new(0.5, 0.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly ScaleTransform _abre = new(0.3, 0.3);
    long _alvo, _cliques, _vistos;
    TimeSpan _antes;
    static bool _trocado;

    /// <summary>O cursor do Windows está com o desenho do Snapdive.</summary>
    public bool Ligado { get; private set; }

    public Ponteiro() : base(true)
    {
        Title = "Snapdive · clique"; Width = Height = 2 * Meio; _anel.RenderTransform = _abre; Content = new Grid { Children = { _anel } };
    }

    /// <summary>Podem ser chamados de qualquer thread; nunca esperam.</summary>
    public void Ir(Pt p) => Interlocked.Exchange(ref _alvo, ((long)p.X << 32) | (uint)p.Y);
    public void Apertar(bool sim) { if (sim) Interlocked.Increment(ref _cliques); }

    public void Ligar()
    {
        if (Ligado) return;
        Ligado = true; Vestir(); _antes = default; _vistos = Interlocked.Read(ref _cliques);
        if (Tema.Animar) CompositionTarget.Rendering += Passo;
    }

    public void Desligar()
    {
        if (!Ligado) return;
        Ligado = false; Restaurar(); CompositionTarget.Rendering -= Passo; Hide();
    }

    void Passo(object? quem, EventArgs e)
    {
        var agora = ((RenderingEventArgs)e).RenderingTime; if (agora == _antes) return; _antes = agora;
        long c = Interlocked.Read(ref _cliques); if (c == _vistos) return;
        _vistos = c; long v = Interlocked.Read(ref _alvo); int b = (int)(Meio * Escala);
        if (!IsVisible) Show();
        Colocar((int)(v >> 32) - b, (int)v - b);
        var t = TimeSpan.FromMilliseconds(240); var cresce = new DoubleAnimation(0.3, 1, t);
        _abre.BeginAnimation(ScaleTransform.ScaleXProperty, cresce); _abre.BeginAnimation(ScaleTransform.ScaleYProperty, cresce);
        _anel.BeginAnimation(OpacityProperty, new DoubleAnimation(0.85, 0, t));
    }

    // ---------- cursor do Windows ----------

    static readonly uint[] Papeis = [32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650, 32651];   // seta, texto, espera, cruz, tamanhos, proibido, mão, abrindo, ajuda
    [DllImport("user32.dll")] static extern nint CreateIconFromResourceEx(byte[] dados, uint tamanho, bool icone, uint versao, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern nint CopyImage(nint h, uint tipo, int w, int a, uint flags);
    [DllImport("user32.dll")] static extern bool SetSystemCursor(nint cursor, uint papel);
    [DllImport("user32.dll")] static extern bool DestroyCursor(nint cursor);
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint acao, uint p, nint dado, uint flags);

    static void Vestir()
    {
        int lado = Win32.GetSystemMetrics(13); var dados = Desenhar(lado);
        nint seta = CreateIconFromResourceEx(dados, (uint)dados.Length, false, 0x30000, lado, lado, 0);
        if (seta == 0) return;                          // sem desenho próprio, fica o cursor de sempre: continua sendo um só
        _trocado = true;
        foreach (var papel in Papeis) if (CopyImage(seta, 2, 0, 0, 0) is var copia && copia != 0 && !SetSystemCursor(copia, papel)) DestroyCursor(copia);     // o Windows fica com a cópia
        DestroyCursor(seta);
    }

    /// <summary>Devolve os cursores que você escolheu no Windows. Também roda ao abrir, caso o Snapdive tenha sido encerrado à força no meio de uma tarefa.</summary>
    public static void Restaurar(bool sempre = false) { if (!_trocado && !sempre) return; _trocado = false; SystemParametersInfoW(0x57, 0, 0, 0); }

    internal static readonly Geometry Seta = Geometry.Parse("M3,3 L23,11.6 L14.2,15.2 L10.6,24 Z");
    /// <summary>Seta preta com contorno branco. Formato de recurso do Windows: ponto quente (2 x 16 bits) e o PNG.</summary>
    internal static byte[] Desenhar(int lado)
    {
        var v = new DrawingVisual(); double k = lado / 32.0;
        using (var d = v.RenderOpen())
        {
            d.PushTransform(new ScaleTransform(k, k));
            d.DrawGeometry(Tema.Pincel(Color.FromRgb(17, 18, 20)), new Pen(Brushes.White, 2.2) { LineJoin = PenLineJoin.Round }, Seta);
        }
        var b = new RenderTargetBitmap(lado, lado, 96, 96, PixelFormats.Pbgra32); b.Render(v);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0)));
        var m = new MemoryStream(); short ponta = (short)Math.Round(2 * k); m.Write(BitConverter.GetBytes(ponta)); m.Write(BitConverter.GetBytes(ponta)); e.Save(m);
        return m.ToArray();
    }
}
