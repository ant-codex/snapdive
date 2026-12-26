using System.IO;
using Path = System.Windows.Shapes.Path;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace Snapdive.Interface;

/// <summary>A marca do Snapdive: uma nuvem violeta com o cursor dentro. O original em vetor está em docs/logo.svg.</summary>
public static class Marca
{
    static readonly BitmapSource Foto = Abrir();
    internal static ImageSource Imagem => Foto;
    static BitmapSource Abrir()
    {
        using var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")!;
        var b = BitmapFrame.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); b.Freeze(); return b;
    }

    public static Image Desenho(double lado)
    {
        var i = new Image { Source = Foto, Width = lado, Height = lado }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i;
    }

    static byte[] Png(int lado)
    {
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var d = v.RenderOpen()) d.DrawImage(Foto, new(0, 0, lado, lado));
        var r = new RenderTargetBitmap(lado, lado, 96, 96, PixelFormats.Pbgra32); r.Render(v);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); var m = new MemoryStream(); e.Save(m); return m.ToArray();
    }

    /// <summary>Gera o arquivo do ícone. Uso: Snapdive.exe --icone snapdive.ico</summary>
    public static void Gravar(string arquivo)
    {
        int[] lados = [16, 20, 24, 32, 48, 64, 128, 256]; var fotos = lados.Select(Png).ToArray();
        using var b = new BinaryWriter(File.Create(arquivo)); b.Write((short)0); b.Write((short)1); b.Write((short)lados.Length);
        int em = 6 + 16 * lados.Length;
        for (int i = 0; i < lados.Length; i++) { b.Write((byte)(lados[i] % 256)); b.Write((byte)(lados[i] % 256)); b.Write((short)0); b.Write((short)1); b.Write((short)32); b.Write(fotos[i].Length); b.Write(em); em += fotos[i].Length; }
        foreach (var f in fotos) b.Write(f);
    }

    /// <summary>Um desenho de linha de 16 px, do jeito dos botões da pílula.</summary>
    internal static Path Traco(string d, Color cor) => new() { Data = Geometry.Parse(d), Width = 16, Height = 16, LayoutTransform = new ScaleTransform(0.88, 0.88), Stroke = Tema.Pincel(cor), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
}
