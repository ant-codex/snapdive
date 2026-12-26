using System.IO;
using Snapdive.Interface;
using Snapdive.Modelos;
namespace Snapdive.Testes;

public static partial class Modelos
{
    // ---------- Claude e Antigravity pelo programa oficial ----------
    static async Task PorConta(string pasta, string? foto)
    {
        var p = new Painel(); p.Show(); await Task.Delay(300); using var m = new Mesa(pasta); var (s, c, k) = (m.S, m.C, m.K); s.PrimeiroMs = 60;
        System.Windows.Controls.RadioButton Linha(string id) => c.Menu.Conexoes.First(r => (string)r.Tag == id);
        async Task Menu() { c.Menu.Fechar(); await Task.Delay(300); c.Menu.Alternar(c.Barra.Area); await Task.Delay(120); }
        foreach (var id in Simulador.PorPrograma)
        {
            m.Cfg.Conexao = "openrouter"; s.NegarEntrada = true; await Menu(); bool fora = Linha(id).IsChecked != true && !m.Contas.Tem(id); int e0 = s.Entradas; Tocar(Linha(id)); await Ate(() => s.Entradas > e0, 8000); await Task.Delay(700); bool nada = !m.Contas.Tem(id) && m.Cfg.Conexao == "openrouter";
            s.NegarEntrada = false; await Menu(); Tocar(Linha(id)); bool usou = await Ate(() => m.Cfg.Conexao == id && c.Menu.IsVisible, 10000); var nota = c.Menu.Nota; if (foto != null) Fotografar(c.Menu, foto + "-" + id); c.Menu.Fechar();
            Diz(fora && nada && usou && nota.Length > 40, $"{id}: entra pelo programa oficial, sem passar senha pelo Snapdive; entrada negada não conecta: {Sim(nada)}; aviso no menu: {Sim(nota.Length > 40)}");
            await Ate(() => s.Conversas > 0, 8000);

            async Task<bool> Tarefa(string nome) { await p.Zerar(); s.Pensa = r => r.Volta < 2 ? Agir(Clicar(r.Alvo()), "continuar") : Agir("""{"t":"clicar","x":200,"y":770},{"t":"digitar","texto":"ação"}""", "feito", "Prontinho."); var d = await m.Pedir(nome, 25000); await Task.Delay(80); return d?.Final == Final.Feito && p.Acertos == 2 && p.Campo.Text == "ação"; }
            await Task.Delay(600); int c0 = s.Conversas; bool um = await Tarefa("primeira"); int depois = s.Novidades; bool dois = await Tarefa("segunda"); int abriu = s.Conversas - c0;
            Diz(um && dois && abriu == 0 && depois <= 3 && s.Servico == id, $"{id}: vê a tela, clica e escreve em 3 voltas, duas tarefas na mesma conversa (abriu {abriu}), mandando só a novidade ({depois} partes por volta){m.ErrosDoSimulador}");
            string soube = ""; s.Pensa = r => { soube = string.Join("|", r.Usuario); return Agir("", "feito", "Lembro."); }; await m.Pedir("e a primeira?", 15000); Diz(soube.Contains("primeira") && soube.Contains("segunda"), $"{id}: lembra dos pedidos anteriores");

            foreach (var r in m.Contas.Modelos(id)) { m.Cfg.Escolher(id, r.Id); s.Pensa = _ => Agir("", "feito", "Oi."); await m.Pedir("oi", 15000); if (!s.Modelo.StartsWith(r.Modelo)) Diz(false, $"{id}: pediu {r.Modelo}, foi {s.Modelo}"); }
            m.Cfg.Escolher(id, m.Contas.Modelos(id)[0].Id); await m.Pedir("desenha um gato na tela", 15000); Diz(s.Modelo.EndsWith("-medium"), $"{id}: troca de modelo vale, e desenho pensa mais: {s.Modelo}");

            // conversa em papo solto, interrupção no meio e recusas
            int i0 = s.Interrompidas; s.PrimeiroMs = 2500; s.Pensa = _ => Agir("", "feito", "Tarde."); c.AoReceber!("demora"); await Task.Delay(900); Esc2(); await Ate(() => !k.Agente.Ocupado, 6000); await Ate(() => s.Interrompidas > i0, 4000); s.PrimeiroMs = 60; bool segue = await Tarefa("depois de parar");
            Diz(s.Interrompidas > i0 && segue, $"{id}: Esc duas vezes interrompe o programa, e o próximo pedido funciona");
            s.FalhaDoPrograma = "Usage limit reached. Resets at 5pm"; var d1 = await m.Pedir("limite", 15000); s.FalhaDoPrograma = "Not signed in. Please run login"; var d2 = await m.Pedir("saiu", 15000); bool fechou = !m.Contas.Tem(id);
            Diz(d1?.Final == Final.Limite && d1.Falar.Contains("5pm") && d2?.Final == Final.Falhou && fechou, $"{id}: limite do plano: \"{d1?.Falar}\"; conta fechada: \"{d2?.Falar}\""); s.Logados.Clear();
        }
        Diz(k.Gasto == 0, "nada disso entra no limite em dólar: quem conta é o plano");

        // nada da conversa sobra no disco
        var cofre = Path.Combine(pasta, "programas-teste"); using (var ct = new Contas(cofre, s.Porta)) { s.Logados["antigravity"] = true; m.Cfg.Conexao = "antigravity"; await ct.Programa("antigravity")!.Conferir(default); s.Pensa = _ => Agir("", "feito", "Oi."); await ct.Cerebro(m.Cfg, m.Cx).Pensar([Cerebro.Fala("oi"), Cerebro.Tela("[Snapdive] Tela", [1, 2, 3])], _ => { }, _ => { }, default); Diz(Directory.GetFiles(cofre, "print.jpg", SearchOption.AllDirectories).Length == 1, "o programa de fato guarda o print enquanto está aberto"); }
        Diz(Directory.GetFiles(cofre, "print.jpg", SearchOption.AllDirectories).Length == 0 && new Contas(cofre, s.Porta).Tem("antigravity"), "ao fechar, os prints que o programa guardou são apagados, e a conexão continua lembrada");
        string junto = ""; var miolo = new CerebroPrograma.Miolo(x => junto += x); foreach (var x in new[] { "Claro:\n``", "`json\n{\"a\":\"}\\\"", "{\",\"b\":[{}]", "}\n``` fim {}" }) miolo.Alimentar(x); Diz(miolo.Fechou && junto == "{\"a\":\"}\\\"{\",\"b\":[{}]}", "resposta com cerca ou conversa em volta: aproveita só o JSON");
        p.Close();
    }
}
