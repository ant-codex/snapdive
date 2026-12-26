using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- texto solto, letreiro e correção de um desenho só ----------
    static async Task Escritos(string pasta, string? foto)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var (s, c) = (m.S, m.C); var l = c.Lousa; s.PrimeiroMs = 60; s.PedacosPorSegundo = 600; await p.Zerar(); var fundo = (Canvas)p.Content;

        p.Campo.Visibility = Visibility.Hidden;      // senão ele acha ali o único pedaço liso
        // a fala muda de cor conforme o que está atrás, inclusive se a tela mudar depois
        var erros = new List<string>(); var tons = new List<string>();
        var xadrez = new DrawingBrush(new DrawingGroup { Children = { new GeometryDrawing(Brushes.Black, null, Geometry.Parse("M0,0H24V24H0Z")), new GeometryDrawing(Brushes.White, null, Geometry.Parse("M0,0H12V12H0Z M12,12H24V24H12Z")) } }) { TileMode = TileMode.Tile, Viewport = new(0, 0, 24, 24), ViewportUnits = BrushMappingMode.Absolute };
        foreach (var (nome, pincel, certo) in new (string, Brush, Tom)[] { ("escuro", new SolidColorBrush(Color.FromRgb(24, 28, 40)), Tom.Claro), ("claro", new SolidColorBrush(Color.FromRgb(238, 240, 244)), Tom.Escuro), ("confuso", xadrez, Tom.Placa) })
        {
            c.CalarBalao(); fundo.Background = pincel; await Task.Delay(250); c.Falar("Tudo bem! E você?", new(700, 450)); await Ate(() => c.Balao.Onde != null, 2000); await Task.Delay(120);
            tons.Add($"{nome}: {c.Balao.Tom}"); if (c.Balao.Tom != certo) erros.Add(nome); if (foto != null) Quadrinho(c, p, $"{foto}-fala-{nome}.png", pincel);
        }
        fundo.Background = new SolidColorBrush(Color.FromRgb(24, 28, 40)); bool mudou = await Ate(() => c.Balao.Tom == Tom.Claro, 3000);
        Diz(erros.Count == 0 && mudou, $"fala sem balão, legível em qualquer fundo: {string.Join(", ", tons)}; a tela mudou e a cor foi junto: {Sim(mudou)}"); c.CalarBalao();

        // letreiro: revela da esquerda para a direita atrás da setinha
        p.Campo.Visibility = Visibility.Visible; fundo.Background = new SolidColorBrush(Color.FromRgb(86, 104, 120)); await Task.Delay(200); l.Limpar();
        double antes = -1; bool cresce = true, junto = true; int olhadas = 0, n = 0; var rosa = Color.FromRgb(255, 94, 158);
        Task vai = c.Rodar("Escrevendo", async ct => { await c.Mostrar(new Letreiro(new(800, 420), "Oi, Maria Eduarda,\ntudo bem?", 120, Enfeite: true) { Nome = "recado" }, ct, rosa); }); await Ate(() => l.Riscando, 1000);
        while (l.Riscando)
        {
            var folhas = ((Canvas)((Canvas)((Grid)l.Content).Children[0]).Children[0]).Children.OfType<Canvas>().ToList(); double feito = folhas.Sum(f => f.Clip is RectangleGeometry { Rect.IsEmpty: false } r ? r.Rect.Width : 0); if (feito < antes - 0.5) cresce = false; antes = feito; olhadas++;
            Win32.GetCursorPos(out var seta); if (feito > 0 && l.Riscando) junto &= (new Point(seta.X, seta.Y) - new Point(l.Ponta.X * l.Escala, l.Ponta.Y * l.Escala)).Length < 8; if (foto != null && olhadas % 45 == 0) Quadrinho(c, p, $"{foto}-letreiro-{++n}.png"); await Task.Delay(15);
        }
        await vai; if (foto != null) Quadrinho(c, p, $"{foto}-letreiro-fim.png"); var a = l.Lista().Single();
        Diz(cresce && junto && olhadas > 40 && a.Px is { X: >= 0, Y: >= 0, D: <= 1600, B: <= 900 }, $"letreiro: revela sem voltar {Sim(cresce)}, setinha junto {Sim(junto)}, {olhadas} olhadas, em {a.Px.X},{a.Px.Y} com {a.Px.L}x{a.Px.A}");
        l.Limpar(); await c.Mostrar(new Letreiro(new(1590, 5), "Um texto comprido demais para caber numa linha só da tela, de propósito", 160), CancellationToken.None); var grande = l.Lista().Single().Px; Diz(grande is { X: >= 0, Y: >= 0, D: <= 1600, B: <= 900 }, $"texto grande demais no canto: quebra, encolhe e fica inteiro na tela ({grande.X},{grande.Y} a {grande.D},{grande.B})"); l.Limpar();

        // "do lado esquerdo", "e maior": mexe só no coração
        const string coracao = """{"t":"mostrar","nome":"coração","forma":"desenho","caminho":"M900,560 C780,470 720,410 720,340 C720,280 765,250 810,250 C850,250 885,270 900,300 C915,270 950,250 990,250 C1035,250 1080,280 1080,340 C1080,410 1020,470 900,560 Z","cor":"vermelho","grossura":7},{"t":"mostrar","nome":"estrela","forma":"desenho","caminho":"M1300,200 L1330,280 L1410,280 L1345,330 L1370,410 L1300,360 L1230,410 L1255,330 L1190,280 L1270,280 Z","cor":"amarelo"}""";
        s.Pensa = r => r.Volta == 0 ? Agir(coracao, "feito", "Tá aí.") : Agir("", "feito"); await m.Pedir("desenha um coração e uma estrela"); var um = l.Lista(); string lista = "";
        s.Pensa = r => { lista = r.Usuario.LastOrDefault(t => t.Contains("Seus desenhos")) ?? ""; return Agir("""{"t":"ajustar_desenho","nome":"Coração","x":300,"y":450,"escala":1.6,"cor":"rosa"}""", "feito", "Assim?"); };
        await m.Pedir("coloca o coração do lado esquerdo, e grande"); var dois = l.Lista(); var (c1, c2) = (um.First(d => d.Nome == "coracao").Px, dois.First(d => d.Nome == "coracao").Px); if (foto != null) Quadrinho(c, p, $"{foto}-ajuste.png");
        bool lugar = Math.Abs(c2.X + c2.L / 2 - 300) < 6 && Math.Abs(c2.Y + c2.A / 2 - 450) < 6 && Math.Abs(c2.L / (double)c1.L - 1.6) < 0.05, outra = um.First(d => d.Nome == "estrela").Px == dois.First(d => d.Nome == "estrela").Px;
        Diz(lugar && outra && dois.Count == 2 && lista.Contains("coracao de") && lista.Contains("estrela de"), $"corrigir um desenho: foi para o lugar e tamanho pedidos {Sim(lugar)}, o outro nem se mexeu {Sim(outra)}, o cérebro sabe o nome e o lugar de cada um {Sim(lista.Contains("coracao de"))}");
        string motivo = ""; s.Pensa = r => { motivo = r.UltimoResultado.Length > 0 ? r.UltimoResultado : motivo; return r.Volta == 0 ? Agir("""{"t":"apagar_desenhos","nome":"lua"}""", "continuar") : r.Volta == 1 ? Agir("""{"t":"apagar_desenhos","nome":"estrela"}""", "continuar") : Agir("", "feito", "Foi."); };
        await m.Pedir("apaga a estrela"); Diz(l.Lista() is [{ Nome: "coracao" }] && motivo.Length > 0, $"apagar um só pelo nome: sobrou {string.Join(", ", l.Lista().Select(d => d.Nome))}; nome errado é avisado ao cérebro{m.ErrosDoSimulador}");
        l.Limpar(); p.Close();
    }
}
