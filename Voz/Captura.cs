using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Snapdive.Voz;

/// <summary>O som que o PC está tocando, ou o microfone, direto do Windows. PCM16 mono a 24 kHz em base64, 40 ms por vez, com silêncio quando nada toca.</summary>
public sealed class Captura : IDisposable
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerador { [PreserveSig] int Listar(int fluxo, uint estado, out nint l); [PreserveSig] int Padrao(int fluxo, int papel, out IAparelho a); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAparelho { [PreserveSig] int Ativar(in Guid iid, int contexto, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Propriedades(int modo, out nint p); [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string id); }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICliente
    {
        [PreserveSig] int Iniciar(int modo, uint opcoes, long buffer, long periodo, in Formato f, nint sessao); [PreserveSig] int Tamanho(out uint n); [PreserveSig] int Latencia(out long l); [PreserveSig] int Pendente(out uint n);
        [PreserveSig] int Aceita(int modo, nint f, out nint perto); [PreserveSig] int Mistura(out nint f); [PreserveSig] int Periodo(out long a, out long b); [PreserveSig] int Comecar(); [PreserveSig] int Parar(); [PreserveSig] int Zerar(); [PreserveSig] int Evento(nint e);
        [PreserveSig] int Servico(in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILeitor { [PreserveSig] int Pegar(out nint dados, out uint quadros, out uint marcas, out long pos, out long tempo); [PreserveSig] int Devolver(uint quadros); [PreserveSig] int Proximo(out uint quadros); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMedidor { [PreserveSig] int Pico(out float p); }
    /// <summary>Se sai som do PC agora. Olha por até 0,15 s, para um instante de silêncio não enganar.</summary>
    public static bool PcTocando()
    {
        try
        {
            var lista = (IEnumerador)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!; if (lista.Padrao(0, 0, out var ap) < 0 || ap.Ativar(typeof(IMedidor).GUID, 23, 0, out var o) < 0) return false;
            for (int i = 0; i < 8; i++) { if (((IMedidor)o).Pico(out float p) >= 0 && p > 0.0005f) return true; Thread.Sleep(20); }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { }
        return false;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Formato { public ushort Tipo, Canais; public uint Ritmo, PorSegundo; public ushort Bloco, Bits, Extra; }

    const int Pedaco = 1920, PorSegundo = 48000;
    readonly bool _pc; readonly CancellationTokenSource _fim = new(); readonly TaskCompletionSource _pronto = new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>Um pedaço de áudio. Chega fora da thread da interface.</summary>
    public event Action<string>? Ouviu;
    /// <summary>Parou de vez.</summary>
    public event Action? Falhou;

    /// <param name="pc">O que o PC toca; falso para o microfone.</param>
    Captura(bool pc) => _pc = pc;
    public static async Task<Captura> Abrir(bool pc)
    {
        var c = new Captura(pc); new Thread(c.Rodar) { IsBackground = true, Name = "Captura de som" }.Start();
        try { await c._pronto.Task.WaitAsync(TimeSpan.FromSeconds(6)); return c; }
        catch (Exception e) when (e is COMException or TimeoutException) { c.Dispose(); throw new InvalidOperationException(pc ? Tr("Não consegui ouvir o som do PC.") : Tr("O microfone não respondeu.")); }
    }

    static void Ok(int hr) { if (hr < 0) throw new COMException("áudio", hr); }

    void Rodar()
    {
        var junta = new List<byte>(Pedaco * 4); var rel = new Stopwatch(); long saiu = 0; int quedas = 0;
        while (!_fim.IsCancellationRequested)
            try
            {
                var lista = (IEnumerador)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!; Ok(lista.Padrao(_pc ? 0 : 1, 0, out var ap)); Ok(ap.Id(out var id));
                Ok(ap.Ativar(typeof(ICliente).GUID, 23, 0, out var o)); var cl = (ICliente)o; var f = new Formato { Tipo = 1, Canais = 1, Ritmo = 24000, PorSegundo = PorSegundo, Bloco = 2, Bits = 16 };
                Ok(cl.Iniciar(0, 0x88000000u | (_pc ? 0x20000u : 0), 2_000_000, 0, f, 0));      // o Windows converte para o nosso formato
                Ok(cl.Servico(typeof(ILeitor).GUID, out var o2)); var le = (ILeitor)o2; Ok(cl.Comecar()); _pronto.TrySetResult(); if (!rel.IsRunning) rel.Start(); quedas = 0;
                try
                {
                    for (long confere = rel.ElapsedMilliseconds; !_fim.IsCancellationRequested;)
                    {
                        Thread.Sleep(15);
                        while (true)
                        {
                            Ok(le.Proximo(out uint n)); if (n == 0) break;
                            Ok(le.Pegar(out var dados, out n, out uint marcas, out _, out _)); var b = new byte[n * 2]; if ((marcas & 2) == 0) Marshal.Copy(dados, b, 0, b.Length); Ok(le.Devolver(n)); junta.AddRange(b);
                        }
                        long devia = rel.ElapsedMilliseconds * PorSegundo / 1000, falta = devia - saiu - junta.Count; if (falta > PorSegundo / 5) junta.AddRange(new byte[(falta - PorSegundo / 20) / 2 * 2]);      // nada tocando: o Windows não manda nada
                        while (junta.Count >= Pedaco) { Ouviu?.Invoke(Convert.ToBase64String(CollectionsMarshal.AsSpan(junta)[..Pedaco])); junta.RemoveRange(0, Pedaco); saiu += Pedaco; }
                        if (rel.ElapsedMilliseconds - confere < 2000) continue;
                        confere = rel.ElapsedMilliseconds; Ok(lista.Padrao(_pc ? 0 : 1, 0, out var agora)); Ok(agora.Id(out var outro)); Marshal.ReleaseComObject(agora); if (outro != id) break;      // trocou de fone para caixa: segue no novo
                    }
                }
                finally { cl.Parar(); Marshal.ReleaseComObject(le); Marshal.ReleaseComObject(cl); Marshal.ReleaseComObject(ap); Marshal.ReleaseComObject(lista); }
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                if (!_pronto.Task.IsCompleted) { _pronto.TrySetException(e as COMException ?? new COMException(e.Message)); return; }
                if (++quedas > 10) { Falhou?.Invoke(); return; }
                Thread.Sleep(500);                                   // o aparelho foi desligado: espera o próximo
            }
    }
    public void Dispose() => _fim.Cancel();
}
