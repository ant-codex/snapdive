using System.Windows.Automation;
using Snapdive.Idiomas;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- barra de tarefas e despedida ----------
    static async Task Presencas(string pasta)
    {
        // o que é e o que não é uma despedida para ele, com o app em qualquer língua
        string[] sim = ["Pode descansar.", "Valeu, pode descansar!", "Snapdive, pode ir descansar", "Tchau, Snapdive!", "Fecha o Snapdive", "Obrigado, até mais Snapdive", "Pode descansar agora, obrigado", "You can rest now, thanks", "Bye Snapdive", "Close the Snapdive", "Ya puedes descansar, gracias", "Tu peux te reposer, merci", "Danke, ruh dich aus", "Puoi riposarti, grazie", "Спасибо, можешь отдыхать", "もう休んでいいよ。", "이제 쉬어도 돼", "谢谢，你可以休息了"];
        string[] nao = ["Tchau", "Boa noite, Snapdive", "Fecha a janela", "Fecha", "Pode fechar", "Descansar é bom, coloca uma música", "Tchau, mãe", "Pode descansar o volume em dez", "Desliga o som", "Escreve pode descansar no bloco de notas", "Close the tab", "Para"];
        var erros = sim.Where(t => !Falas.Despedida(t, false)).Select(t => "não entendeu \"" + t + "\"").Concat(nao.Where(t => Falas.Despedida(t, false)).Select(t => "fecharia com \"" + t + "\"")).ToList();
        bool digitado = Falas.Despedida("tchau", true) && !Falas.Despedida("fecha", true) && !Falas.Despedida("boa noite", true);
        Diz(erros.Count == 0 && digitado, $"despedida: {sim.Length} jeitos de dispensar em 10 línguas, {nao.Length} frases parecidas não fecham; \"tchau\" só digitado ou com o nome: {Sim(digitado)} {string.Join("; ", erros)}");

        var p = new Painel(); p.Show(); await Task.Delay(400);
        using (var m = new Mesa(pasta))
        {
            var c = m.C; int saiu = 0; c.Saiu += () => saiu++; c.NaBarraDeTarefas(); var alca = c.Presenca!.Alca; p.Hide(); await Task.Delay(1200);      // o painel cobre a barra de tarefas
            var botao = await Task.Run(() => AutomationElement.FromHandle(FindWindowW("Shell_TrayWnd", null)).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)).Cast<AutomationElement>().Where(b => b.Current.Name.StartsWith("Snapdive", StringComparison.OrdinalIgnoreCase) && !b.Current.IsOffscreen).Select(b => b.Current.BoundingRectangle).FirstOrDefault());
            bool aparece = botao.Width > 0; string clique = "botão não achado na barra";
            if (aparece)
            {
                GetCursorPos(out var casa); var foco = GetForegroundWindow(); Maos.Mover(new((int)(botao.X + botao.Width / 2), (int)(botao.Y + botao.Height / 2))); await Task.Delay(150);
                bool antes = c.Barra.IsVisible; Aperta(); bool escondeu = await Ate(() => !c.Barra.IsVisible, 1500); await Task.Delay(700); Aperta(); bool voltou = await Ate(() => c.Barra.IsVisible, 1500); await Task.Delay(300); Maos.Mover(new(casa.X, casa.Y)); p.Show(); await Task.Delay(200);
                aparece = antes && escondeu && voltou; clique = $"clicar nele esconde {Sim(escondeu)} e mostra {Sim(voltou)}";
            }
            Diz(aparece && saiu == 0, $"botão do Snapdive na barra de tarefas: {clique}");
            c.Barra.Expandir(false); PostMessageW(alca, 0x112, 0xF120, 0); await Ate(() => !c.Barra.IsVisible, 1000); PostMessageW(alca, 0x112, 0xF120, 0); bool mostrou = await Ate(() => c.Barra.IsVisible, 1000);
            PostMessageW(alca, 0x10, 0, 0); bool fechou = await Ate(() => saiu == 1, 1500); Diz(mostrou && fechou, $"\"Fechar janela\" na barra de tarefas encerra o app: {Sim(fechou)}");
        }
        static void Aperta() => Usuario(new Entrada { MouseFlags = 2 }, new Entrada { MouseFlags = 4 });

        using (var m = new Mesa(pasta))
        {
            int saiu = 0; m.C.Saiu += () => saiu++; m.C.AoReceber!("valeu, pode descansar"); await Task.Delay(500); var fala = m.C.Balao.Texto; bool antesDaHora = saiu > 0; bool fim = await Ate(() => saiu > 0, 4000); await Task.Delay(200);
            Diz(fim && !antesDaHora && saiu == 1 && fala.StartsWith("Até mais") && m.S.Pensou == 0, $"\"pode descansar\": despede \"{fala}\" e fecha sozinho: {Sim(fim)}, {m.S.Pensou} consultas");
        }
        using (var m = new Mesa(pasta))
        {
            int saiu = 0; m.C.Saiu += () => saiu++; m.S.PrimeiroMs = 60; m.S.Pensa = _ => Agir("", "encerrar", "Falou, bom descanso pra nós!"); await m.Pedir("olha, por hoje acho que a gente já fez tudo, viu"); await Task.Delay(300); var fala = m.C.Balao.Texto;
            bool fim = await Ate(() => saiu == 1, 5000); Diz(fim && fala.StartsWith("Falou"), $"dispensado com outras palavras, o cérebro encerra: \"{fala}\", fechou: {Sim(fim)}{m.ErrosDoSimulador}");
        }
        using (var m = new Mesa(pasta))
        {
            int saiu = 0; m.C.Saiu += () => saiu++; m.S.PrimeiroMs = 60; await p.Zerar(); m.S.Pensa = _ => Agir(Tracos(20), "continuar"); m.C.AoReceber!("faz vinte traços"); await Ate(() => m.K.Agente.PrimeiraAcao != 0, 4000);
            m.C.AoReceber!("pode descansar"); await Ate(() => !m.K.Agente.Ocupado, 2000); bool parou = !m.K.Agente.Ocupado; bool fim = await Ate(() => saiu == 1, 5000); Diz(parou && fim, $"no meio de uma tarefa: larga na hora {Sim(parou)} e fecha {Sim(fim)}");
        }
        var wav = Fala(pasta, 3, "Pode descansar.");
        using (var m = new Mesa(pasta, Falso(wav), "escuta"))
        {
            int saiu = 0; m.C.Saiu += () => saiu++; m.S.Ditado = []; Microfone(m.C); bool ligou = await Ate(() => m.K.VozLigada, 15000); await Task.Delay(300);
            await m.S.Recitar!([new(50, 'p', "Tchau"), new(200, 'c', "Tchau, mãe.")]); await Task.Delay(700); bool cedo = saiu > 0;
            await m.S.Recitar!([new(50, 'p', "Pode"), new(250, 'e', "Pode descansar."), new(400, 'c', "Pode descansar.")]); bool fim = await Ate(() => saiu == 1, 5000);
            Diz(ligou && !cedo && fim && !m.K.VozLigada, $"falado: \"tchau, mãe\" não fecha: {Sim(!cedo)}; \"pode descansar\" fecha: {Sim(fim)} e desliga o microfone: {Sim(!m.K.VozLigada)}");
        }
        p.Close();
    }
}
