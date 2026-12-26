using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Snapdive.Motor;

public sealed record Quadro(int Largura, int Altura, int Passo, byte[] Bgra)
{
    public byte[] Jpeg(int qualidade = 70, double escala = 1)
    {
        BitmapSource img = BitmapSource.Create(Largura, Altura, 96, 96, PixelFormats.Bgr32, null, Bgra, Passo);
        if (escala < 1) img = new TransformedBitmap(img, new ScaleTransform(escala, escala));
        var enc = new JpegBitmapEncoder { QualityLevel = qualidade };
        enc.Frames.Add(BitmapFrame.Create(img));
        using var m = new MemoryStream();
        enc.Save(m);
        return m.ToArray();
    }

    const int Cx = 64, Cy = 36;
    /// <summary>A tela em 64x36 pontos de luz, sem a faixa da barra de tarefas, onde o relógio sempre muda.</summary>
    public byte[] Resumo()
    {
        var r = new byte[Cx * Cy]; int util = Altura - Altura / 18;
        for (int j = 0; j < Cy; j++) for (int i = 0; i < Cx; i++)
        {
            int soma = 0, n = 0; for (int y = j * util / Cy; y < (j + 1) * util / Cy; y += 2) for (int x = i * Largura / Cx; x < (i + 1) * Largura / Cx; x += 2) { int k = y * Passo + x * 4; soma += (Bgra[k] + Bgra[k + 1] * 2 + Bgra[k + 2]) >> 2; n++; }
            r[j * Cx + i] = (byte)(soma / Math.Max(1, n));
        }
        return r;
    }
    /// <summary>Mudou algo de verdade: mais que um cursor de texto piscando.</summary>
    public static bool Mudou(byte[] a, byte[] b) { int leves = 0; for (int i = 0; i < a.Length; i++) { int d = Math.Abs(a[i] - b[i]); if (d > 24) return true; if (d > 5) leves++; } return leves >= 3; }
}

/// <summary>Captura a tela principal pela GPU. Só entrega imagem quando algo muda. Nada é gravado em disco.</summary>
public sealed unsafe class Tela : IDisposable
{
    const int SemNovidade = unchecked((int)0x887A0027), AcessoPerdido = unchecked((int)0x887A0026);
    nint _dev, _ctx, _dup, _copia;
    int _w, _h;

    public Tela() => Abrir();

    static nint Fn(nint o, int i) => (*(nint**)o)[i];
    static void Ok(int hr) => Marshal.ThrowExceptionForHR(hr);
    static nint Como(nint o, string iid) { var g = new Guid(iid); Ok(Marshal.QueryInterface(o, in g, out var r)); return r; }
    static void Soltar(ref nint o) { if (o != 0) { Marshal.Release(o); o = 0; } }

    void Abrir()
    {
        nint dxgi = 0, adaptador = 0, saida = 0, saida1 = 0;
        try
        {
            Ok(Win32.D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out _dev, out _, out _ctx));
            dxgi = Como(_dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Ok(((delegate* unmanaged<nint, nint*, int>)Fn(dxgi, 7))(dxgi, &adaptador));
            Ok(((delegate* unmanaged<nint, uint, nint*, int>)Fn(adaptador, 7))(adaptador, 0, &saida));
            saida1 = Como(saida, "00cddea8-939b-4b83-a340-a685226666cc");
            nint dup;
            Ok(((delegate* unmanaged<nint, nint, nint*, int>)Fn(saida1, 22))(saida1, _dev, &dup));
            _dup = dup;
        }
        catch { Fechar(); throw; }
        finally { Soltar(ref saida1); Soltar(ref saida); Soltar(ref adaptador); Soltar(ref dxgi); }
    }

    /// <summary>Devolve null se a tela não mudou dentro do prazo.</summary>
    public Quadro? Capturar(int prazoMs)
    {
        if (_dup == 0) Abrir();
        byte* info = stackalloc byte[64];
        nint recurso = 0, textura = 0;
        int hr = ((delegate* unmanaged<nint, uint, byte*, nint*, int>)Fn(_dup, 8))(_dup, (uint)prazoMs, info, &recurso);
        if (hr == SemNovidade) return null;
        if (hr == AcessoPerdido) { Fechar(); return null; }      // reabre na próxima chamada
        Ok(hr);
        try
        {
            if (*(long*)info == 0) return null;                  // só o ponteiro mudou
            textura = Como(recurso, "6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            uint* d = stackalloc uint[11];
            ((delegate* unmanaged<nint, uint*, void>)Fn(textura, 10))(textura, d);
            if (d[4] != 87) throw new NotSupportedException(Tr("Formato de tela não suportado (HDR?)."));
            if (_copia == 0 || _w != (int)d[0] || _h != (int)d[1])
            {
                Soltar(ref _copia);
                (_w, _h) = ((int)d[0], (int)d[1]);
                d[2] = 1; d[3] = 1; d[7] = 3; d[8] = 0; d[9] = 0x20000; d[10] = 0;
                nint c;
                Ok(((delegate* unmanaged<nint, uint*, nint, nint*, int>)Fn(_dev, 5))(_dev, d, 0, &c));
                _copia = c;
            }
            ((delegate* unmanaged<nint, nint, nint, void>)Fn(_ctx, 47))(_ctx, _copia, textura);
            nint* mapa = stackalloc nint[2];
            Ok(((delegate* unmanaged<nint, nint, uint, uint, uint, nint*, int>)Fn(_ctx, 14))(_ctx, _copia, 0, 1, 0, mapa));
            try
            {
                int origem = (int)*(uint*)(mapa + 1), passo = _w * 4;
                var px = GC.AllocateUninitializedArray<byte>(passo * _h);
                fixed (byte* q = px)
                    for (int y = 0; y < _h; y++) Buffer.MemoryCopy((byte*)mapa[0] + (long)y * origem, q + (long)y * passo, passo, passo);
                return new Quadro(_w, _h, passo, px);
            }
            finally { ((delegate* unmanaged<nint, nint, uint, void>)Fn(_ctx, 15))(_ctx, _copia, 0); }
        }
        finally
        {
            Soltar(ref textura); Soltar(ref recurso);
            if (_dup != 0) ((delegate* unmanaged<nint, int>)Fn(_dup, 14))(_dup);
        }
    }

    void Fechar() { Soltar(ref _copia); Soltar(ref _dup); Soltar(ref _ctx); Soltar(ref _dev); }
    public void Dispose() => Fechar();
}
