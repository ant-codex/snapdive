namespace Snapdive.Motor;

/// <summary>Guarda a última imagem da tela e espera ela assentar antes de mostrar ao cérebro. Pode ser usado de qualquer thread.</summary>
public sealed class Olho : IDisposable
{
    readonly Lock _um = new();
    Tela? _tela;
    Quadro? _ultimo; bool _fechado;
    /// <summary>Tapa o que não pode ser visto. Toda imagem que sai daqui passa por ele.</summary>
    public Veu? Veu { get; init; }

    /// <summary>Espera a tela ficar parada por 90 ms, no máximo pelo prazo. Tela que nunca para (vídeo) devolve o quadro mais novo. O que não aparece na imagem, como a setinha girando, não conta como movimento.</summary>
    public Quadro Olhar(int prazoMs, CancellationToken ct)
    {
        lock (_um)
        {
            ObjectDisposedException.ThrowIf(_fechado, this); Veu?.Preparar(ct); long fim = Environment.TickCount64 + prazoMs, limite = fim + 1500, visto = 0; byte[]? antes = null;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var q = Pegar(90);
                if (q != null) _ultimo = q;
                long agora = Environment.TickCount64;
                bool parou = q == null; if (q != null && agora < fim && agora - visto >= 90) { var r = q.Resumo(); parou = antes != null && !Quadro.Mudou(antes, r); (antes, visto) = (r, agora); }
                if (_ultimo != null && (parou || agora >= fim)) return Veu?.Cobrir(_ultimo) ?? _ultimo;
                if (agora > limite) throw new InvalidOperationException(Tr("Não consegui ver a tela."));
            }
        }
    }

    Quadro? Pegar(int ms)
    {
        try { return (_tela ??= new()).Capturar(ms); }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException)
        {
            _tela?.Dispose(); _tela = null; Thread.Sleep(60);      // tela de senha do Windows ou troca de resolução: tenta de novo até o prazo
            return null;
        }
    }

    public void Dispose() { lock (_um) { _fechado = true; _tela?.Dispose(); _tela = null; _ultimo = null; } }
}
