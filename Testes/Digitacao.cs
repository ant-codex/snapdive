using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    /// <summary>Texto chega igual mesmo quando o programa que recebe está engasgado. Texto digitado enquanto outra janela tomou a frente não conta.</summary>
    static async Task Digitacao()
    {
        string[] textos = ["feito", "pronto 144", "o rato roeu a roupa do rei de roma", "O João pagou R$ 1.234,56 à vista; ok?", "Ação: \"não\" é 'não' ~ ^ ` ´ ¨ [x] {y} \\ / @ # 100% & (a+b)*2 = 3", "ABC abc XyZ 日本 €"];
        var d = Dispatcher.CurrentDispatcher; var caixa = new TextBox { FontSize = 18, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var j = new Window { Title = "Snapdive · digitação", Width = 900, Height = 300, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = caixa }; j.Show(); j.Activate(); caixa.Focus(); await Task.Delay(600);
        nint h = new WindowInteropHelper(j).Handle; var maos = new Maos(); var sorte = new Random(5);
        void Caps() => Usuario(new Entrada { Tipo = 1, Tecla = 20 }, new Entrada { Tipo = 1, Tecla = 20, TeclaFlags = 2 });
        foreach (var (nome, trava, caps) in new[] { ("programa livre", 0, false), ("programa engasgando até 12 ms", 12, false), ("programa engasgando até 60 ms", 60, false), ("Caps Lock ligado", 12, true) })
        {
            if (caps) { Caps(); await Task.Delay(150); }
            DispatcherTimer? peso = trava == 0 ? null : new(TimeSpan.FromMilliseconds(4), DispatcherPriority.Input, (_, _) => Thread.Sleep(sorte.Next(trava)), d);
            int certos = 0, total = 0, trocados = 0, cortados = 0, fora = 0; string exemplo = ""; long fim = Environment.TickCount64 + (caps ? 6000 : trava == 12 ? 26000 : 14000);
            for (int i = 0; Environment.TickCount64 < fim; i++)
            {
                var x = textos[i % textos.Length]; caixa.Clear(); j.Activate(); caixa.Focus(); await Ate(() => GetForegroundWindow() == h && caixa.IsKeyboardFocused, 1000); await Task.Delay(20);
                bool saiu = GetForegroundWindow() != h; void Perdeu(object? s, EventArgs e) => saiu = true; j.Deactivated += Perdeu;
                await Task.Run(() => maos.Executar([new Digitar(x)], default)); await Ate(() => caixa.Text.Length >= x.Length, 1500); await Task.Delay(20); j.Deactivated -= Perdeu;
                if (saiu) { fora++; continue; }
                total++; if (caixa.Text == x) certos++; else { if (caixa.Text.Length == x.Length) trocados++; else cortados++; if (exemplo.Length < 300) exemplo += $" | \"{x}\" virou \"{caixa.Text}\""; }
            }
            peso?.Stop(); if (caps) Caps(); Diz(certos == total && total > 15, $"{nome}: {certos}/{total} iguais, {trocados} trocados, {cortados} com tamanho diferente, {fora} descartados por perda de foco{exemplo}");
        }
        j.Close();
    }
}
