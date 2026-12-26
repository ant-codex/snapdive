using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- tarefa longa: anotações, arquivos e espera ----------
    static async Task Folego(string pasta)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var (s, c) = (m.S, m.C); s.PrimeiroMs = 10; s.PedacosPorSegundo = 4000; var antes = Guarda.Raiz; Guarda.Raiz = Path.Combine(pasta, "guardados");
        try
        {
            // 75 passos, com uma anotação a cada 10
            const int Passos = 75; await p.Zerar(); int maior = 0; bool pedidoFica = true, notas = true; string ultima = "";
            s.Pensa = r =>
            {
                maior = Math.Max(maior, r.Usuario.Count(t => t.StartsWith("[Snapdive] Tela"))); pedidoFica &= r.Usuario.Contains("clica em todos os setenta e cinco"); int feitos = p.Acertos;
                var resumo = r.Usuario.FirstOrDefault(t => t.Contains("O que você anotou:")); if (resumo != null) { ultima = resumo; notas &= resumo.Contains("achei 10") && resumo.Contains("achei 40"); }
                var a = Agir(Clicar(r.Alvo()), feitos + 1 < Passos ? "continuar" : "feito"); return feitos % 10 == 0 && feitos > 0 ? a[..^1] + $",\"anotar\":\"achei {feitos}\"}}" : a;
            };
            var rel = Stopwatch.StartNew(); var d = await m.Pedir("clica em todos os setenta e cinco", 90000);
            Diz(d?.Final == Final.Feito && p.Acertos == Passos, $"fôlego: {p.Acertos}/{Passos} passos em {rel.Elapsed.TotalSeconds:0} s, sem parar nos 40"); Diz(ultima.Length > 0 && notas && pedidoFica, $"passos antigos viram anotações: resumo {Sim(ultima.Length > 0)}, notas inteiras {Sim(notas)}, pedido original sempre lá {Sim(pedidoFica)}, no máximo {maior} telas{m.ErrosDoSimulador}");

            // anotação de uma tarefa serve para o pedido seguinte
            bool lembra = false; s.Pensa = r => { lembra = r.Usuario.Any(t => t.Contains("tarefa anterior") && t.Contains("achei 70")); return Agir("", "feito", "Foram 75."); }; await m.Pedir("quantos foram?"); Diz(lembra, $"o pedido seguinte sabe o que foi anotado: {Sim(lembra)}");

            // guardar texto, tabela e print; nada é sobrescrito nem sai da pasta
            var retornos = new List<string>(); await p.Zerar();
            s.Pensa = r => { if (r.UltimoResultado.Length > 0) retornos.Add(r.UltimoResultado); return r.Volta switch {
                0 => Agir("""{"t":"guardar","nome":"preços.csv","texto":"produto;preço\nmaçã;3,50"},{"t":"guardar","nome":"preços.csv","texto":"outra"}""", "continuar"),
                1 => Agir("""{"t":"guardar","nome":"..\\..\\fora.exe","texto":"x"},{"t":"guardar","nome":"prova","x":100,"y":100,"largura":300,"altura":200}""", "continuar"), _ => Agir("", "feito", "Guardei.") }; };
            d = await m.Pedir("anota os preços e guarda"); var arq = Directory.Exists(Guarda.Raiz) ? Directory.GetFiles(Guarda.Raiz, "*", SearchOption.AllDirectories) : []; var nomes = arq.Select(Path.GetFileName).Order().ToList();
            bool certo = nomes.Contains("preços.csv") && nomes.Contains("preços 2.csv") && nomes.Any(n => n!.EndsWith("fora.exe.txt")) && nomes.Contains("prova.jpg") && arq.Length == 4 && File.ReadAllText(arq.First(a => a.EndsWith("preços.csv"))).Contains("maçã;3,50");
            Diz(certo && Directory.GetFiles(pasta, "*fora*", SearchOption.AllDirectories).All(a => a.StartsWith(Guarda.Raiz)) && retornos.Any(t => t.Contains("Guardado em")), $"arquivos: {string.Join(", ", nomes)}; todos na pasta da tarefa, o cérebro recebeu o caminho {Sim(retornos.Any(t => t.Contains("Guardado em")))}");
            var fora = Path.Combine(pasta, "x.txt"); File.WriteAllText(fora, "x"); Diz(arq.Length > 0 && Guarda.Minha(arq[0]) && Guarda.Minha(Guarda.Raiz) && !Guarda.Minha(fora) && !Guarda.Minha(Guarda.Raiz + "\\..\\x.txt") && !Guarda.Minha(@"C:\Windows\win.ini"), "só abre arquivo que ele mesmo guardou");

            // campos preenchidos com zero, como o modelo real faz, e fim que falhou
            var ditas = new List<string>(); void Ouvir(string t, Pt? o) => ditas.Add(t); m.K.Agente.Falou += Ouvir; string motivo = ""; int cliques = p.Cliques;
            s.Pensa = r => { if (r.Volta == 1) motivo = r.UltimoResultado; return r.Volta == 0 ? Agir("""{"t":"guardar","nome":"zeros.csv","texto":"a;b","largura":0,"altura":0},{"t":"clicar","x":0,"y":0}""", "feito", "Pronto, salvei e cliquei!") : Agir("", "feito", "Só salvei."); };
            d = await m.Pedir("salva a tabela e clica ali"); m.K.Agente.Falou -= Ouvir; Diz(Directory.GetFiles(Guarda.Raiz, "zeros.csv", SearchOption.AllDirectories).Length == 1 && ditas.Count == 0 && d?.Falar == "Só salvei." && motivo.Contains("0,0 não é um alvo") && p.Cliques == cliques, $"zeros sobrando não atrapalham; ação que falhou não vira \"pronto\": disse só \"{d?.Falar}\""); 

            // espera sem gastar: volta quando a tela muda
            string volta = ""; await p.Zerar(); s.Pensa = r => { if (r.Volta > 0) volta = r.UltimoResultado; return r.Volta == 0 ? Agir("""{"t":"esperar","ate_mudar":true,"ms":20000}""", "continuar") : Agir("", "feito", "Terminou."); };
            int pensou = s.Pensou; var fundo = (Canvas)p.Content; var cor = fundo.Background; rel.Restart(); var vai = m.Pedir("me avisa quando o vídeo terminar", 30000); await Task.Delay(4000); fundo.Background = new SolidColorBrush(Color.FromRgb(20, 90, 60)); await vai; fundo.Background = cor;
            Diz(volta.Contains("A tela mudou") && rel.Elapsed.TotalSeconds is > 4 and < 8 && s.Pensou - pensou == 2, $"espera a tela mudar: voltou em {rel.Elapsed.TotalSeconds:0.0} s (mudou aos 4,0) com {s.Pensou - pensou} consultas");
            volta = ""; rel.Restart(); s.Pensa = r => { if (r.Volta > 0) volta = r.UltimoResultado; return r.Volta == 0 ? Agir("""{"t":"esperar","ate_mudar":true,"ms":3000}""", "continuar") : Agir("", "feito", "Nada."); }; await Task.Delay(400); await m.Pedir("e agora?", 15000); Diz(volta.Contains("Nada mudou"), $"tela parada: desiste no prazo ({rel.Elapsed.TotalSeconds:0.0} s){m.ErrosDoSimulador}");
        }
        finally { Guarda.Raiz = antes; p.Close(); }
    }
}
