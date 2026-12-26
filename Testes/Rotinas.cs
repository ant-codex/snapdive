using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Seguranca;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- rotinas e anotações ----------
    static async Task Rotinas(string pasta, string? foto)
    {
        (string Frase, bool Salvar, bool Rodar, string Nome)[] frases =
        [
            ("Salva isso como rotina Relatório Diário.", true, false, "Relatório Diário"), ("roda a rotina relatório diário", false, true, "relatório diário"), ("salva como rotina", true, false, ""), ("Snapdive, executa a rotina da planilha", false, true, "planilha"), ("guarda essa tarefa como uma rotina chamada Notas", true, false, "Notas"),
            ("save this as the morning routine", true, false, "morning"), ("run my morning routine", false, true, "morning"), ("save this as a routine called Weekly Report", true, false, "Weekly Report"), ("guarda esto como rutina Correo", true, false, "Correo"), ("ejecuta la rutina correo", false, true, "correo"),
            ("enregistre ça comme routine Matin", true, false, "Matin"), ("lance la routine matin", false, true, "matin"), ("speichere das als Routine Morgen", true, false, "Morgen"), ("starte die Routine Morgen", false, true, "Morgen"), ("salva questo come routine Posta", true, false, "Posta"), ("esegui la routine posta", false, true, "posta"),
            ("сохрани это как рутину Отчёт", true, false, "Отчёт"), ("запусти рутину отчёт", false, true, "отчёт"), ("これを朝のルーチンとして保存して", true, false, "朝"), ("朝のルーチンを実行して", false, true, "朝"), ("이 작업을 아침 루틴으로 저장해줘", true, false, "아침"), ("아침 루틴 실행해줘", false, true, "아침"), ("把这个保存为早晨流程", true, false, "早晨"), ("运行早晨流程", false, true, "早晨"),
        ];
        var ruins = frases.Where(f => Memoria.Pedido(f.Frase) != (f.Salvar, f.Rodar, f.Nome)).Select(f => $"{f.Frase} → {Memoria.Pedido(f.Frase)}").ToList(); Diz(ruins.Count == 0 && Memoria.Pedido("abre o chrome") == null && Memoria.Pedido("quais são as minhas rotinas?") is { Salvar: false, Rodar: false }, $"salvar e rodar rotina nas dez línguas: {frases.Length - ruins.Count}/{frases.Length} {string.Join("; ", ruins)}");

        var p = new Balcao(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var (s, c, k) = (m.S, m.C, m.K); await p.Zerar();
        async Task<bool> Pede(string t, int ms = 15000) { int antes = s.Pensou; c.AoReceber!(t); await Task.Delay(80); await Ate(() => !k.Agente.Ocupado && k.Ultimo != null, ms); await Task.Delay(120); return s.Pensou == antes; }
        c.AoReceber!("salva como rotina Teste"); await Task.Delay(100); bool nada = c.Memoria.Rotinas.Count == 0;
        s.Pensa = r => r.Volta == 0 ? Agir(p.C("Cancelar"), "continuar") : Agir(p.Dispatcher.Invoke(() => Clicar(p.Em(p.Recado))) + """,{"t":"digitar","texto":"olá, açaí"}""", "feito", "Pronto."); await m.Pedir("faz a tarefa"); int pensou = s.Pensou;
        c.AoReceber!("salva isso como rotina Relatório Diário"); await Task.Delay(150); var rot = c.Memoria.Rotinas.FirstOrDefault(); Diz(nada && s.Pensou == pensou && rot is { Nome: "Relatório Diário", Passos.Count: 3 } && rot.Passos[0].Nome == "Cancelar", $"depois de dar certo, vira rotina com {rot?.Passos.Count} passos; sem tarefa antes, explica {(rot?.Passos.Count == 3 ? "" : $"[{k.Ultimo}; texto \"{p.Recado.Text}\"; cliques {p.N("Cancelar")}; pensou {pensou}; {string.Join(" / ", k.Agente.Passos)}]")}");

        await p.Zerar(); Canvas.SetLeft(p.B["Cancelar"], 1000); Canvas.SetTop(p.B["Cancelar"], 200); await Task.Delay(200); var rel = System.Diagnostics.Stopwatch.StartNew(); bool local = await Pede("roda a rotina relatório diário"); double seg = rel.Elapsed.TotalSeconds;
        Diz(local && p.N("Cancelar") == 1 && p.Recado.Text == "olá, açaí" && k.Ultimo?.Final == Final.Feito, $"refaz sem modelo em {seg:0.0} s, achando o botão que mudou de lugar: {p.N("Cancelar")} clique, \"{p.Recado.Text}\"");

        await p.Zerar(); s.Pensa = _ => Agir(p.C("Enviar")); var t1 = m.Pedir("envia"); await Ate(() => c.Perguntando != null, 6000); c.Responder(true); await t1; c.AoReceber!("salva como rotina enviar"); await Task.Delay(100); await p.Zerar(); pensou = s.Pensou; c.AoReceber!("roda a rotina enviar"); bool pergunta = await Ate(() => c.Perguntando != null, 6000); bool antesDoSim = p.N("Enviar") == 0; c.Responder(true); await Ate(() => !k.Agente.Ocupado, 5000); await Task.Delay(100);
        bool foi = p.N("Enviar") == 1; await p.Zerar(); c.AoReceber!("roda a rotina enviar"); await Ate(() => c.Perguntando != null, 6000); c.Responder(false); await Ate(() => !k.Agente.Ocupado, 5000); await Task.Delay(100); Diz(pergunta && antesDoSim && foi && p.N("Enviar") == 0 && k.Ultimo?.Final == Final.Negado && s.Pensou == pensou, "enviar dentro de rotina pergunta toda vez; o não vale");

        await p.Zerar(); p.B["Cancelar"].Visibility = Visibility.Collapsed; string veio = ""; s.Pensa = r => { veio = r.Pedido; return Agir("", "feito", "Terminei por outro caminho."); }; bool so = await Pede("roda a rotina relatório diário", 20000); p.B["Cancelar"].Visibility = Visibility.Visible;
        Diz(!so && veio.Contains("0 de 3") && veio.Contains("não achei \"Cancelar\"") && k.Ultimo?.Falar.Contains("outro caminho") == true, "se o botão sumiu, o cérebro assume dali sabendo o que falta");
        string ouviu = ""; s.Pensa = r => { ouviu = string.Join(" ", r.Usuario); return Agir("", "feito", "Duas."); }; await m.Pedir("quais são as minhas rotinas?"); Diz(ouviu.Contains("Rotinas salvas: Relatório Diário, enviar"), "pergunta sobre rotinas vai para o cérebro, com a lista");

        // anotações
        await p.Zerar(); s.Pensa = _ => Agir("""{"t":"lembrar","texto":"O botão certo é o segundo."}""", "feito", "Anotado."); var t2 = m.Pedir("clica aí"); bool quis = await Ate(() => c.Perguntando != null, 5000); c.Responder(false); await t2; bool vazio = c.Memoria.Lembretes.Count == 0;
        await m.Pedir("lembra que o botão certo é o segundo"); var lem = c.Memoria.Lembretes; string tela = ""; s.Pensa = r => { tela = r.Usuario.Last(u => u.Contains("Tela agora")); return Agir("", "feito", "Ok."); }; await m.Pedir("e agora?");
        Diz(quis && vazio && lem is [{ Programa: "snapdive" }] && tela.Contains("O botão certo é o segundo."), $"anotação: pergunta se a ideia não foi sua, guarda na hora se foi, e volta com o programa na frente: {lem.FirstOrDefault()?.Programa}");
        for (int i = 0; i < 9; i++) c.Memoria.Lembrar("x", "dica " + i); Diz(c.Memoria.Sobre("x").Length == Memoria.PorPrograma && c.Memoria.Sobre("x")[^1] == "dica 8", "cheio, sai a mais antiga");
        var arq = Path.ChangeExtension(m.Cfg.Arquivo, ".memoria"); var cru = Encoding.UTF8.GetString(File.ReadAllBytes(arq)); var outra = new Memoria(arq); Diz(!cru.Contains("Cancelar") && !cru.Contains("botão") && outra.Rotinas.Count == 2 && outra.Achar("RELATORIO diario") != null, "fica cifrado no disco e volta ao abrir");

        c.Ajustes.Abrir(); await Task.Delay(200); if (foto != null) Fotografar(c.Ajustes, foto + "-ajustes.png"); int n0 = c.Memoria.Rotinas.Count; Button B() => Achar<Button>(c.Ajustes).First(b => System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("Apagar: Relatório")); Tocar(B()); int n1 = c.Memoria.Rotinas.Count; Tocar(B()); int n2 = c.Memoria.Rotinas.Count; c.Ajustes.Fechar();
        Diz(n0 == 2 && n1 == 2 && n2 == 1, "apaga nas configurações com dois toques"); if (m.ErrosDoSimulador.Length > 0) Diz(false, m.ErrosDoSimulador); p.Close();
    }
}
