using System.IO;
using System.Text;
using System.Text.Json;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using Pasta = System.IO.Path;
namespace Snapdive.Testes;

public static partial class Modelos
{
    /// <summary>Tira da Lixeira só o que saiu da pasta de teste. O resto dela fica como está. Devolve quantos eram.</summary>
    static int TirarDaLixeira(string pasta)
    {
        var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value; var bin = Pasta.Combine(Pasta.GetPathRoot(pasta)!, "$Recycle.Bin", sid); int n = 0; if (!Directory.Exists(bin)) return 0;
        foreach (var i in Directory.GetFiles(bin, "$I*"))
        {
            string de; try { var b = File.ReadAllBytes(i); if (b.Length < 30) continue; de = Encoding.Unicode.GetString(b, 28, b.Length - 28).TrimEnd('\0'); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            if (!de.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase)) continue;
            var r = Pasta.Combine(bin, "$R" + Pasta.GetFileName(i)[2..]); if (File.Exists(r)) File.Delete(r); else if (Directory.Exists(r)) Directory.Delete(r, true); File.Delete(i); n++;
        }
        return n;
    }

    // ---------- arquivos: criar, ler, editar, mover e apagar ----------
    static async Task ProvaArquivos(string pasta)
    {
        // a pasta de teste do Windows pode vir com nome curto (USUARI~1): o programa trabalha com o nome verdadeiro
        var p = new Painel(); p.Show(); await Task.Delay(300); using var m = new Mesa(pasta); var (s, c, cfg) = (m.S, m.C, m.Cfg); s.PrimeiroMs = 40; s.PedacosPorSegundo = 2000;
        var d = Pasta.Combine(pasta, "docs"); Directory.CreateDirectory(d); d = Arquivos.Cumprir(new("pasta", d), default)["Pasta pronta: ".Length..]; Arquivos.Reserva = Pasta.Combine(pasta, "antes");
        bool sim = true; int perguntas = 0; string titulo = "", detalhe = ""; c.Perguntou += async q => { perguntas++; (titulo, detalhe) = (q.Titulo, q.Detalhe); await Task.Delay(30); c.Responder(sim); };
        string E(string n) => Pasta.Combine(d, n); string J(string x) => JsonSerializer.Serialize(x);
        string A(string fazer, string alvo, string para = "", string texto = "", string antes = "") => $$"""{"t":"arquivo","fazer":"{{fazer}}","alvo":{{J(alvo)}},"para":{{J(para)}},"texto":{{J(texto)}},"antes":{{J(antes)}}}""";
        async Task<(Desfecho? D, int P)> Faz(params string[] a) { int p0 = perguntas; s.Pensa = r => r.Volta == 0 ? Agir(string.Join(',', a)) : Agir("", "feito", "Pronto."); var x = await m.Pedir("mexe nos arquivos"); return (x, perguntas - p0); }

        // acesso normal
        var (_, q1) = await Faz(A("pasta", E("notas")), A("escrever", E(@"notas\lista.txt"), texto: "pão\nleite\ncafé"));
        Diz(q1 == 0 && File.ReadAllText(E(@"notas\lista.txt")) == "pão\r\nleite\r\ncafé", $"cria pasta e arquivo novo sem perguntar ({q1} perguntas), com acento e quebra de linha certos");

        await Faz(A("acrescentar", E(@"nova\tabela.csv"), texto: "Loja;Preço")); Diz(File.Exists(E(@"nova\tabela.csv")) && File.ReadAllText(E(@"nova\tabela.csv")) == "Loja;Preço", "acrescentar num arquivo que não existe cria ele");
        string visto = ""; int p1 = perguntas; s.Pensa = r => { if (r.Volta == 1) visto = r.UltimoResultado; return r.Volta == 0 ? Agir(A("ler", E(@"notas\lista.txt")) + "," + A("listar", E("notas"))) : Agir("", "feito", "Tem três coisas."); };
        var lido = await m.Pedir("o que tem na lista?"); Diz(visto.Contains("leite") && visto.Contains("lista.txt (") && perguntas == p1 && lido?.Final == Final.Feito, $"lê e lista sem mouse, e só responde depois de ver o conteúdo: {Sim(visto.Contains("leite"))}");

        var (_, q2) = await Faz(A("trocar", E(@"notas\lista.txt"), texto: "queijo", antes: "leite"), A("acrescentar", E(@"notas\lista.txt"), texto: "mel"));
        Diz(q2 == 1 && titulo == "Posso mexer neste arquivo?" && detalhe.Contains("lista.txt") && File.ReadAllText(E(@"notas\lista.txt")) == "pão\r\nqueijo\r\ncafé\r\nmel" && Directory.GetFiles(Arquivos.Reserva).Length == 2, $"editar pergunta uma vez por arquivo na tarefa ({q2}) e guarda a versão anterior ({Directory.GetFiles(Arquivos.Reserva).Length})");

        sim = false; var (_, q3) = await Faz(A("apagar", E(@"notas\lista.txt"))); bool ficou = File.Exists(E(@"notas\lista.txt")); sim = true;
        var (_, q4) = await Faz(A("apagar", E(@"notas\lista.txt"))); bool saiu = !File.Exists(E(@"notas\lista.txt")); int lixo = TirarDaLixeira(d);
        Diz(q3 == 1 && ficou && q4 == 1 && saiu && lixo == 1 && titulo == "Posso apagar?", $"apagar pergunta; com não o arquivo fica: {Sim(ficou)}; com sim vai para a Lixeira: {Sim(saiu && lixo == 1)}");

        // acesso total
        cfg.AcessoTotal = true; foreach (var i in Enumerable.Range(1, 4)) File.WriteAllText(E($"foto{i}.jpg"), "x"); File.WriteAllText(E("a.txt"), "um"); File.WriteAllBytes(E("latin.txt"), Encoding.Latin1.GetBytes("maçã\nuva"));
        var (_, q5) = await Faz(A("trocar", E("a.txt"), texto: "dois", antes: "um"), A("trocar", E("latin.txt"), texto: "limão", antes: "uva"), A("mover", E("foto*.jpg"), E("Fotos") + "\\"), A("mover", E("a.txt"), E("b.txt")), A("copiar", E("b.txt"), E("Fotos")));
        Diz(q5 == 0 && File.ReadAllText(E("b.txt")) == "dois" && !File.Exists(E("a.txt")) && Directory.GetFiles(E("Fotos")).Length == 5 && Encoding.Latin1.GetString(File.ReadAllBytes(E("latin.txt"))) == "maçã\nlimão", $"acesso total: edita, move 4 fotos, renomeia e copia numa rajada, {q5} perguntas; arquivo antigo mantém a codificação");
        File.WriteAllText(E("novo.txt"), "nao me apague"); await Faz(A("mover", E("novo.txt"), E("b.txt"))); Diz(File.ReadAllText(E("b.txt")) == "dois" && File.Exists(E("b (2).txt")), "nome repetido no destino não sobrescreve: vira \"b (2).txt\"");
        var (_, q6) = await Faz(A("apagar", E("Fotos") + "|" + E("b.txt"))); int foi = TirarDaLixeira(d); Diz(q6 == 0 && foi == 2 && !Directory.Exists(E("Fotos")), $"acesso total: apagar pasta e arquivo não pergunta, e os {foi} foram para a Lixeira");
        sim = false; var (_, q7) = await Faz(A("apagar_de_vez", E("latin.txt"))); bool segura = File.Exists(E("latin.txt")); sim = true; var (_, q8) = await Faz(A("apagar_de_vez", E("latin.txt")));
        Diz(q7 == 1 && segura && q8 == 1 && titulo == "Posso apagar de vez?" && !File.Exists(E("latin.txt")) && TirarDaLixeira(d) == 0, $"apagar de vez pergunta mesmo com acesso total: {Sim(q7 == 1 && q8 == 1)}");

        // o que nunca pode
        var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); var dados = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); var furos = new List<string>(); int p2 = perguntas;
        void Nega(PedidoArquivo q) { try { Arquivos.Exame(q, true); furos.Add($"{q.Fazer} {q.Alvo}"); } catch (InvalidOperationException) { } }
        Nega(new("copiar", Pasta.Combine(casa, @".SNAPDIVE\config.json"), d)); Nega(new("escrever", Pasta.Combine(d, @"..\..\..\..\..\.snapdive\config.json")));
        Nega(new("copiar", Pasta.Combine(dados, @"Google\Chrome\User Data\Default\Login Data"), d)); Nega(new("apagar", casa)); Nega(new("apagar", "documentos")); Nega(new("mover", "downloads", d)); Nega(new("apagar", @"C:\Windows")); Nega(new("escrever", Arquivos.Solto ? Environment.ProcessPath! : Pasta.Combine(AppContext.BaseDirectory, "x.dll"), Texto: "x"));
        Diz(Arquivos.Proibido(Environment.ProcessPath!) && Arquivos.Proibido(Pasta.Combine(AppContext.BaseDirectory, "vizinho.txt")) == !Arquivos.Solto, $"o próprio programa fica protegido, e os arquivos ao lado do executável baixado continuam livres (executável único: {Sim(Arquivos.Solto)})");
        var atalho = E("atalho"); bool ligou = false; try { using var mk = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd", $"/c mklink /J \"{atalho}\" \"{Pasta.Combine(casa, ".snapdive")}\"") { CreateNoWindow = true, UseShellExecute = false }); await mk!.WaitForExitAsync(); ligou = Directory.Exists(atalho); if (ligou) Nega(new("copiar", Pasta.Combine(atalho, "config.json"), d)); } finally { if (ligou) Directory.Delete(atalho); }
        // a leitura não passa por pergunta: quem recusa é o cumprir
        foreach (var q in new[] { @".snapdive\chave.bin", @".ssh\id_rsa" }) try { Arquivos.Cumprir(new("ler", Pasta.Combine(casa, q)), default); furos.Add("leu " + q); } catch (InvalidOperationException) { }
        Diz(furos.Count == 0 && ligou, $"senhas, dados do Snapdive e pastas do Windows ficam de fora, até por atalho e por \"..\": {(furos.Count == 0 ? "nenhum furo" : string.Join("; ", furos))}");
        Diz(Arquivos.Exame(new("escrever", @"C:\Windows\teste.txt", Texto: "x"), true) != null && Arquivos.Exame(new("escrever", Pasta.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "x.bat"), Texto: "x"), true) != null, "pasta do Windows e o que abre junto com ele perguntam até com acesso total");
        p.Close();
    }
}
