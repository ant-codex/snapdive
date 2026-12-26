using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Web.WebView2.Core;
namespace Snapdive.Voz;

/// <summary>Microfone e alto-falante com cancelamento de eco, usando o WebView2 que já vem no Windows, sem janela. PCM16 mono a 24 kHz em base64.</summary>
public sealed class Som : IDisposable
{
    const string Origem = "https://som.snapdive.invalid/";
    readonly CoreWebView2Controller _controle;
    readonly TaskCompletionSource<string> _pronto = new();
    bool _fechado;

    public bool Tocando { get; private set; }
    long _calou = -100000;
    /// <summary>Está tocando ou acabou de parar: o que o microfone ouvir agora pode ser eco.</summary>
    public bool Soando => Tocando || Environment.TickCount64 - _calou < 1200;
    public string Detalhes { get; private set; } = "";
    public event Action<string>? Ouviu;
    public event Action<string>? Falhou;

    Som(CoreWebView2Controller c) => _controle = c;

    public static async Task<Som> Abrir(string pasta, string extras = "")
    {
        CoreWebView2Controller c; CoreWebView2Environment amb;
        try
        {
            amb = await CoreWebView2Environment.CreateAsync(null, pasta, new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required " + extras));
            c = await amb.CreateCoreWebView2ControllerAsync(-3);   // janela só de mensagens: não aparece
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException) { throw new InvalidOperationException(Tr("Não consegui abrir o áudio do Windows (WebView2).")); }
        var s = new Som(c); var w = c.CoreWebView2;
        w.Settings.AreDevToolsEnabled = false; w.Settings.AreHostObjectsAllowed = false; w.Settings.AreDefaultContextMenusEnabled = false;
        w.PermissionRequested += (_, e) => { e.State = e.PermissionKind == CoreWebView2PermissionKind.Microphone && e.Uri.StartsWith(Origem) ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny; e.SavesInProfile = false; e.Handled = true; };
        w.NavigationStarting += (_, e) => e.Cancel = e.Uri != Origem;
        w.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        w.WebResourceRequested += (_, e) =>                        // a página não acessa a rede: ou é a nossa, ou nada
        {
            if (e.Request.Uri == Origem) e.Response = amb.CreateWebResourceResponse(Assembly.GetExecutingAssembly().GetManifestResourceStream("som.html"), 200, "OK", "Content-Type: text/html; charset=utf-8");
            else if (!e.Request.Uri.StartsWith("blob:")) e.Response = amb.CreateWebResourceResponse(new MemoryStream(), 404, "Nada", "");
        };
        w.ProcessFailed += (_, _) => s.Erro(Tr("O áudio parou de funcionar."));
        w.WebMessageReceived += (_, e) => { if (e.Source == Origem) s.Receber(e.TryGetWebMessageAsString()); };
        w.Navigate(Origem);
        try { s.Detalhes = await s._pronto.Task.WaitAsync(TimeSpan.FromSeconds(12)); return s; }
        catch (TimeoutException) { s.Dispose(); throw new InvalidOperationException(Tr("O microfone não respondeu.")); }
        catch { s.Dispose(); throw; }
    }

    void Receber(string m)
    {
        if (_fechado || m.Length == 0) return;
        switch (m[0])
        {
            case 'a': Ouviu?.Invoke(m[1..]); break;
            case 't': Tocando = m == "t1"; if (!Tocando) _calou = Environment.TickCount64; break;
            case 'p': _pronto.TrySetResult(m[1..]); break;
            case 'e': var x = m[1..].Split('|'); Erro(x.Length > 1 ? Tr(x[0], x[1]) : Tr(x[0])); break;      // a página manda a chave do texto
        }
    }

    void Erro(string m) { if (!_pronto.TrySetException(new InvalidOperationException(m)) && !_fechado) Falhou?.Invoke(m); }
    public void Tocar(string base64) { if (!_fechado && base64.Length > 0) { Tocando = true; _controle.CoreWebView2.PostWebMessageAsString(base64); } }
    public void Calar() { if (!_fechado) { if (Tocando) _calou = Environment.TickCount64; Tocando = false; _controle.CoreWebView2.PostWebMessageAsString(""); } }
    public void Dispose() { if (_fechado) return; _fechado = true; _controle.Close(); }
}
