using System.Text;
using System.Text.Json;
using System.Windows.Media;
using Snapdive.Interface;
using Snapdive.Motor;
namespace Snapdive.Modelos;

/// <summary>O que o cérebro pode pedir além de mouse e teclado.</summary>
public sealed record Recursos(Action<string, CancellationToken> Abrir, Action<Desenho, Color?, CancellationToken> Mostrar, Action<string> Apagar, Action<string, Pt?, double, Color?, CancellationToken> Ajustar,
    Action<string, string, Area?> Guardar, Action<int, CancellationToken> AteMudar, Action<string, string, string> Legendar)
{
    public required Func<PedidoArquivo, Seguranca.Pergunta?> ExameArquivo { get; init; }
    public required Action<PedidoArquivo, CancellationToken> Arquivo { get; init; }
    public required Func<string, Seguranca.Pergunta?> ExameComando { get; init; }
    public required Action<string, int, CancellationToken> Comando { get; init; }
    public required Action<string, CancellationToken> AbrirAdmin { get; init; }
    public required Func<string, Seguranca.Pergunta?> ExameLembrar { get; init; }
    public required Action<string> Lembrar { get; init; }
}

/// <summary>A ferramenta "agir": descrição para os modelos e tradução de cada item para o motor.</summary>
public static class Acoes
{
    public const string Nome = "agir";
    public const string Descricao = "Faz uma rajada de ações no PC, na ordem, e diz o que vem depois.";

    /// <summary>A ordem dos campos importa: o modelo escreve nela. As ações e a fala vêm antes de tudo, porque a pessoa espera por elas; o nome da tarefa na frente custava 0,45 s em cada resposta.</summary>
    public static string Esquema(string unidade) => """
        {"type":"object","properties":{
        "plano":{"type":"string","description":"Só antes de desenhar (vista, caixa e partes com posição e tamanho) ou quando o pedido descreve algo sem dizer o nome (o nome exato que você identificou). Poucas palavras. Omita no resto."},
        "acoes":{"type":"array","maxItems":24,"description":"Até 12 ações por rajada (24 se forem traços). Vazio se só for falar.","items":{"type":"object","properties":{
        "t":{"type":"string","enum":["clicar","tracar","rolar","digitar","teclas","abrir","esperar","mostrar","ajustar_desenho","apagar_desenhos","guardar","arquivo","comando","legenda","lembrar"]},
        "x":{"type":"number","description":"UNIDADE"},"y":{"type":"number"},
        "vezes":{"type":"integer","description":"clicar: 2 para clique duplo"},
        "direito":{"type":"boolean","description":"clicar com o botão direito"},
        "pontos":{"type":"array","items":{"type":"number"},"description":"tracar para arrastar algo, ou mostrar com seta: x1,y1,x2,y2,..."},
        "caminho":{"type":"string","description":"Desenho com curvas: o atributo d do SVG (M L H V C S Q T A Z), em pixels da imagem. Em tracar, cada M começa um traço novo do mouse. Em mostrar, use com a forma desenho."},
        "passos":{"type":"integer","description":"rolar: positivo desce, negativo sobe"},
        "texto":{"type":"string","description":"digitar, guardar em arquivo, comando do PowerShell (até 500 letras), lembrar (até 200 letras, sobre o programa em foco), ou mostrar com nota (até 200 letras) ou texto (até 120)"},
        "teclas":{"type":"string","description":"Ex.: ctrl+s, enter, win, alt+tab, volume+, play"},
        "alvo":{"type":"string","description":"abrir: nome do programa no menu Iniciar ou endereço http(s), ou um arquivo ou pasta do PC. arquivo: o caminho inteiro, ou começando por desktop, documentos, downloads, imagens, videos ou musicas; vários separados por |; o nome aceita *"},
        "fazer":{"type":"string","enum":["listar","procurar","ler","escrever","acrescentar","trocar","pasta","mover","copiar","apagar","apagar_de_vez"],"description":"arquivo: o que fazer. procurar: palavras do nome em texto. escrever: arquivo novo ou inteiro, com texto, num lugar que ele disse (sem lugar dito, use t guardar). trocar: sai antes, entra texto. pasta: cria. mover (ou renomear) e copiar: com para. apagar: vai para a Lixeira. apagar_de_vez: só se ele pedir assim"},
        "para":{"type":"string","description":"arquivo: pasta de destino, ou caminho com o nome novo"},
        "antes":{"type":"string","description":"arquivo com trocar: o trecho exato que sai, que só pode aparecer uma vez"},
        "admin":{"type":"boolean","description":"abrir: como administrador. Só com o acesso total ligado e quando for preciso"},
        "linha":{"type":"integer","description":"arquivo com ler: a partir de qual linha"},
        "ms":{"type":"integer","description":"esperar, até 3000; com ate_mudar, até 300000"},
        "ate_mudar":{"type":"boolean","description":"esperar: volta assim que a tela mudar. Use quando algo demora: download, render, outro programa trabalhando"},
        "forma":{"type":"string","enum":["desenho","circulo","seta","destaque","nota","texto"],"description":"mostrar: desenha por cima da tela, sem clicar. desenho: caminho. circulo: x,y,rx,ry. destaque: x,y,largura,altura. nota: x,y do que ela explica; o app a põe ao lado. texto: letreiro grande com o meio em x,y"},
        "nome":{"type":"string","description":"guardar: para tabela, texto ou print que ele pediu para guardar sem dizer onde; nome do arquivo, com .txt, .md ou .csv se tiver texto; sem texto, salva um print da tela, ou só da parte em x,y,largura,altura. mostrar: nome desta figura, igual em todas as partes dela e diferente das outras figuras (coração, estrela). ajustar_desenho: qual. apagar_desenhos: qual; vazio apaga todos"},
        "escala":{"type":"number","description":"ajustar_desenho: 1.5 aumenta, 0.7 diminui. Com x,y, leva o meio dele para lá; com cor, repinta"},
        "tamanho":{"type":"number","description":"mostrar com texto: altura da letra em pixels. Normal 72, bem grande 140"},
        "letra":{"type":"string","enum":["reta","mao"],"description":"mostrar com texto: mao é letra de mão"},
        "enfeite":{"type":"boolean","description":"mostrar com texto: sublinhado e brilhos, para algo bonito ou carinhoso"},
        "fonte":{"type":"string","enum":["pc","microfone","desligar"],"description":"legenda: ao vivo, do som que o PC toca (vídeo, aula, chamada) ou do microfone (gente falando perto). Fica ligada até desligar"},
        "lingua":{"type":"string","description":"legenda: para qual língua traduzir, por extenso. Vazio só transcreve"},
        "volta":{"type":"string","description":"legenda em conversa de duas línguas: a outra língua, para traduzir nos dois sentidos"},
        "rx":{"type":"number"},"ry":{"type":"number"},"largura":{"type":"number"},"altura":{"type":"number"},
        "cor":{"type":"string","description":"mostrar: cor da linha. roxo (a sua cor, use na dúvida), azul, rosa, verde, amarelo, laranja, vermelho, cinza, preto, branco ou #RRGGBB"},
        "fundo":{"type":"string","description":"mostrar com desenho: cor de dentro; sem isto, só o contorno. Com texto: cor da placa atrás; sem isto, o app decide"},
        "grossura":{"type":"number","description":"mostrar com desenho: largura da linha em pixels, normal 4"},
        "confirmar":{"type":"string","description":"Obrigatório na ação que envia, publica, compra, paga, apaga, instala ou muda conta ou segurança: uma frase com o que vai acontecer. O app pede o sim do usuário antes de fazer."}
        },"required":["t"]}},
        "situacao":{"type":"string","enum":["continuar","acompanhar","feito","perguntar","encerrar"],"description":"continuar: quero ver a tela de novo. acompanhar: fico de olho e sou chamado quando a tela mudar, enquanto ele usa o PC. feito: terminou. perguntar: preciso da resposta do usuário. encerrar: ele dispensou você e o Snapdive fecha"},
        "vigiar":{"type":"object","description":"Só com acompanhar, na primeira vez ou para mudar","properties":{
        "o_que":{"type":"string","description":"O que esperar e o que fazer quando acontecer, numa frase"},
        "cada":{"type":"number","description":"Segundos, no mínimo, entre uma olhada e outra: 2 para jogo, aula ou câmera, 10 para algo lento"},
        "contar":{"type":"string","description":"Contar repetições de um movimento (agachamento, flexão, polichinelo): o nome do desenho com o número. O app conta sozinho, troca o número e só chama você na meta, quando o movimento parar ou quando ele falar"},
        "ate":{"type":"integer","description":"com contar: a meta, se ele disse"},
        "movimento":{"type":"boolean","description":"true para entender um gesto ou contar o que não é um movimento repetido: você recebe também uma folha com as fotos do intervalo"},
        "x":{"type":"number"},"y":{"type":"number"},"largura":{"type":"number"},"altura":{"type":"number","description":"x,y,largura,altura: só esta parte conta como mudança. Omita para a tela toda"}}},
        "onde":{"type":"array","items":{"type":"number"},"description":"x,y na imagem do que a fala comenta, para o texto aparecer perto. Omita se não for sobre algo na tela."},
        "falar":{"type":"string","description":"O que dizer ao usuário, ou vazio."},
        "tarefa":{"type":"string","description":"Só na primeira resposta de uma tarefa que vai continuar, ou quando o andamento muda: nome curto, até 6 palavras, já com o nome exato do que você identificou. Omita no resto."},
        "anotar":{"type":"string","description":"Só em tarefa longa: o que você acabou de descobrir ou concluir e vai precisar depois (nomes, preços, endereços, o que já foi feito e o que falta). As imagens antigas somem; o anotado fica."}
        },"required":["acoes","situacao","falar"]}
        """.ReplaceLineEndings("").Replace("UNIDADE", unidade);

    /// <summary>O mesmo, para o modelo que mede de 0 a 1000.</summary>
    public static string EsquemaEmMil => Esquema("De 0 a 1000 na imagem").Replace("em pixels da imagem", "de 0 a 1000").Replace("altura da letra em pixels. Normal 72, bem grande 140", "altura da letra. Normal 45, bem grande 90").Replace("largura da linha em pixels, normal 4", "largura da linha, normal 2.5");

    static readonly Dictionary<string, ushort> Mapa = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 17, ["control"] = 17, ["alt"] = 18, ["shift"] = 16, ["win"] = 91, ["windows"] = 91, ["enter"] = 13, ["return"] = 13, ["esc"] = 27, ["escape"] = 27,
        ["tab"] = 9, ["espaco"] = 32, ["espaço"] = 32, ["space"] = 32, ["backspace"] = 8, ["delete"] = 46, ["del"] = 46, ["insert"] = 45, ["home"] = 36, ["end"] = 35,
        ["pageup"] = 33, ["pagedown"] = 34, ["esquerda"] = 37, ["left"] = 37, ["cima"] = 38, ["up"] = 38, ["direita"] = 39, ["right"] = 39, ["baixo"] = 40, ["down"] = 40,
        ["mudo"] = 173, ["volume-"] = 174, ["volume+"] = 175, ["proxima"] = 176, ["próxima"] = 176, ["anterior"] = 177, ["play"] = 179, ["pause"] = 179, ["printscreen"] = 44,
        ["+"] = 187, ["-"] = 189, [","] = 188, ["."] = 190,
    };

    public static ushort[] LerTeclas(string s)
    {
        var l = new List<ushort>();
        s = s.Trim().Replace("volume+", "volume\u0001", StringComparison.OrdinalIgnoreCase);
        if (s == "+" || s.EndsWith("++")) s = s[..^1] + "\u0001";
        foreach (var bruto in s.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var n = bruto.Replace('\u0001', '+');
            if (Mapa.TryGetValue(n, out var v)) l.Add(v);
            else if (n.Length == 1 && char.IsAsciiLetterOrDigit(n[0])) l.Add(char.ToUpperInvariant(n[0]));
            else if (n.Length is 2 or 3 && n[0] is 'f' or 'F' && int.TryParse(n[1..], out int f) && f is >= 1 and <= 24) l.Add((ushort)(111 + f));
            else throw new ArgumentException($"Tecla desconhecida: {n}");
        }
        return l.Count is > 0 and <= 5 ? [.. l] : throw new ArgumentException("Combinação de teclas inválida.");
    }

    static Color? LerCor(string? s) => s?.ToLowerInvariant() switch
    {
        null or "" => null, "roxo" => Tema.Roxo, "azul" => Color.FromRgb(47, 140, 255), "rosa" => Color.FromRgb(255, 94, 158), "verde" => Tema.Verde, "amarelo" => Color.FromRgb(255, 209, 64), "laranja" => Tema.Ambar, "vermelho" => Tema.Vermelho, "cinza" => Tema.Neutro,
        { Length: 7 } h when h[0] == '#' && uint.TryParse(h[1..], System.Globalization.NumberStyles.HexNumber, null, out var v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v),
        "preto" => Color.FromRgb(28, 28, 30), "branco" => Colors.White, _ => null,
    };

    /// <summary>Traduz um item, que pode virar várias ações. Lança ArgumentException com um motivo que o modelo entende.</summary>
    public static IReadOnlyList<Acao> Ler(JsonElement a, Regua regua, Recursos r)
    {
        if (a.ValueKind == JsonValueKind.Object && a.TryGetProperty("t", out var t0) && t0.ValueEquals("tracar") && a.TryGetProperty("caminho", out var d) && d.ValueKind == JsonValueKind.String && d.GetString()!.Trim().Length > 0)
        {
            var l = Curvas.Tracos(regua.Curva(d.GetString()!), regua.Largura, regua.Altura); l[0] = Avisar(a, l[0]); return l;
        }
        return [Avisar(a, Traduzir(a, regua, r))];
    }
    static Acao Avisar(JsonElement a, Acao acao) => a.TryGetProperty("confirmar", out var c) && c.ValueKind == JsonValueKind.String && c.GetString()!.Trim() is { Length: > 0 } t ? acao with { Aviso = t.Length > 300 ? t[..300] : t } : acao;

    static Acao Traduzir(JsonElement a, Regua regua, Recursos r)
    {
        var ponto = regua.Em;
        double? Num(string n) => a.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
        string Txt(string n) => a.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        double Exige(string n) => Num(n) ?? throw new ArgumentException($"Falta \"{n}\" em \"{Txt("t")}\".");
        Pt Em() => ponto(Exige("x"), Exige("y"));
        int Tam(string n, bool vertical) { var o = ponto(0, 0); var p = ponto(vertical ? 0 : Exige(n), vertical ? Exige(n) : 0); return Math.Max(4, vertical ? p.Y - o.Y : p.X - o.X); }
        List<Pt> Pontos()
        {
            if (!a.TryGetProperty("pontos", out var v) || v.ValueKind != JsonValueKind.Array) throw new ArgumentException("Falta \"pontos\".");
            var n = v.EnumerateArray().Select(i => i.ValueKind == JsonValueKind.Number ? i.GetDouble() : throw new ArgumentException("\"pontos\" aceita só números.")).ToArray();
            if (n.Length < 4 || n.Length % 2 != 0 || n.Length > 800) throw new ArgumentException("\"pontos\" precisa de pares x,y, com pelo menos dois pontos.");
            return [.. n.Chunk(2).Select(c => ponto(c[0], c[1]))];
        }
        if (a.ValueKind != JsonValueKind.Object) throw new ArgumentException("Cada ação precisa ser um objeto.");
        switch (Txt("t"))
        {
            case "clicar": if (Num("x") == 0 && Num("y") == 0) throw new ArgumentException("0,0 não é um alvo: diga onde clicar."); return new Clique(Em(), a.TryGetProperty("direito", out var d) && d.ValueKind == JsonValueKind.True, (int)Math.Clamp(Num("vezes") ?? 1, 1, 3));
            case "tracar": return new Traco(Pontos());
            case "rolar": return new Rolar(Em(), (int)Math.Clamp(Exige("passos"), -30, 30));
            case "digitar": var t = Txt("texto"); return t.Length is > 0 and <= 6000 ? new Digitar(t) : throw new ArgumentException("\"texto\" vazio ou longo demais.");
            case "teclas": return new Teclas(LerTeclas(Txt("teclas")));
            case "esperar" when a.TryGetProperty("ate_mudar", out var am) && am.ValueKind == JsonValueKind.True: int prazo = (int)Math.Clamp(Num("ms") ?? 60000, 1000, 300000); return new Local(ct => r.AteMudar(prazo, ct));
            case "esperar": return new Esperar((int)Math.Clamp(Num("ms") ?? 300, 0, 3000));
            case "abrir": var alvo = Txt("alvo"); bool admin = a.TryGetProperty("admin", out var ad) && ad.ValueKind == JsonValueKind.True; return new Local(ct => (admin ? r.AbrirAdmin : r.Abrir)(alvo, ct));
            case "comando": var ordem = Txt("texto"); int limite = Num("ms") is > 0 and var lm ? (int)Math.Clamp(lm, 5000, 300000) : 60000; return new Local(ct => r.Comando(ordem, limite, ct)) { Pede = () => r.ExameComando(ordem) };
            case "lembrar": var dica = Memoria.Limpo(Txt("texto")); return new Local(_ => r.Lembrar(dica)) { Pede = () => r.ExameLembrar(dica) };
            case "legenda":
                var (fonte, lingua, outra) = (Txt("fonte"), Lingua(Txt("lingua")), Lingua(Txt("volta"))); if (fonte is not ("pc" or "microfone" or "desligar")) throw new ArgumentException("\"fonte\" precisa ser pc, microfone ou desligar.");
                return new Local(_ => r.Legendar(fonte, lingua, outra));
                static string Lingua(string s) => new([.. s.Trim().Where(c => char.IsLetter(c) || c is ' ' or '-' or '(' or ')').Take(40)]);
            case "guardar":
                var (arquivo, escrito) = (Txt("nome"), Txt("texto"));      // o modelo às vezes preenche com zero os campos que não usa
                Area? parte = null; if (escrito.Length == 0 && Num("largura") is >= 8 and var lp && Num("altura") is >= 8 and var ap && Num("x") != null && Num("y") != null) { var i = Em(); var f = ponto(Math.Min(regua.Imagem.L, Exige("x") + lp), Math.Min(regua.Imagem.A, Exige("y") + ap)); parte = new(i.X, i.Y, f.X - i.X, f.Y - i.Y); }
                return new Local(_ => r.Guardar(arquivo, escrito, parte));
            case "arquivo":
                var doc = new PedidoArquivo(Txt("fazer"), Txt("alvo"), Txt("para"), Txt("texto"), Txt("antes"), (int)Math.Clamp(Num("linha") ?? 1, 1, 10_000_000)); if (!Arquivos.Pedidos.Contains(doc.Fazer)) throw new ArgumentException($"\"fazer\" precisa ser um destes: {string.Join(", ", Arquivos.Pedidos)}.");
                return new Local(ct => r.Arquivo(doc, ct)) { Pede = () => r.ExameArquivo(doc) };
            case "apagar_desenhos": var qual = Txt("nome"); return new Local(_ => r.Apagar(qual));
            case "ajustar_desenho":
                var alvoDele = Txt("nome"); Pt? novo = Num("x") is > 0 || Num("y") is > 0 ? Em() : null; double escala = Num("escala") is > 0 and var es ? Math.Clamp(es, 0.1, 10) : 1; var tinta = LerCor(Txt("cor"));
                return new Local(ct => r.Ajustar(alvoDele, novo, escala, tinta, ct));
            case "mostrar":
                Desenho q = Txt("forma") switch
                {
                    "circulo" => new Circulo(Em(), Tam("rx", false), Tam(Num("ry") == null ? "rx" : "ry", true)),
                    "destaque" => new Destaque(Em(), ponto(Exige("x") + Exige("largura"), Exige("y") + Exige("altura"))),
                    "seta" => Pontos() is var s ? new Seta(s[0], s[^1]) : null!,
                    "desenho" => new Caminho(regua.Curva(Txt("caminho")), Txt("fundo").Length == 0 ? null : LerCor(Txt("fundo")) ?? Tema.Roxo, Math.Clamp(Num("grossura") ?? 4, 1, 40) * regua.X),
                    "rabisco" => new Rabisco(Pontos()),
                    "nota" => Txt("texto") is { Length: > 0 and <= 400 } n ? new Nota(Num("x") != null && Num("y") != null ? Em() : SemLugar, n) : throw new ArgumentException("A nota precisa de texto curto."),
                    "texto" => Txt("texto").Trim() is { Length: > 0 and <= 160 } n ? new Letreiro(Em(), n, Math.Clamp(Num("tamanho") ?? 72, 18, 400) * regua.Y, LerCor(Txt("fundo")), Txt("letra") == "mao", a.TryGetProperty("enfeite", out var z) && z.ValueKind == JsonValueKind.True) : throw new ArgumentException("O letreiro precisa de até 120 letras."),
                    var f => throw new ArgumentException($"Forma desconhecida: {f}"),
                };
                q = q with { Nome = Txt("nome") }; var cor = LerCor(Txt("cor")) ?? (q is Caminho ? Color.FromRgb(28, 28, 30) : null);
                return new Local(ct => r.Mostrar(q, cor, ct));
            case var outro: throw new ArgumentException($"Ação desconhecida: {outro}");
        }
    }

    /// <summary>Nota sem ponto: o app escolhe onde.</summary>
    internal static readonly Pt SemLugar = new(int.MinValue, 0);
}

/// <summary>Converte coordenadas da imagem que o modelo viu para a tela.</summary>
public sealed class Regua(double larguraImagem, double alturaImagem, int largura, int altura)
{
    public int Largura => largura;
    public int Altura => altura;
    public (double L, double A) Imagem => (larguraImagem, alturaImagem);
    public double X => largura / larguraImagem;
    public double Y => altura / alturaImagem;
    /// <summary>Fora da imagem é erro do modelo, não um clique na borda.</summary>
    public Pt Em(double x, double y)
    {
        if (!double.IsFinite(x + y) || x < 0 || y < 0 || x > larguraImagem || y > alturaImagem) throw new ArgumentException($"Ponto fora da tela: {x:0},{y:0}. O máximo é {larguraImagem:0},{alturaImagem:0}.");
        return new(Math.Min(largura - 1, (int)Math.Round(x * X)), Math.Min(altura - 1, (int)Math.Round(y * Y)));
    }
    public Geometry Curva(string d) => Curvas.Ler(d, X, Y);
}

/// <summary>O que ele está dizendo, ainda pela metade, e o ponto da imagem de que fala.</summary>
public sealed record Dizendo(string Texto, double X, double Y);

/// <summary>Lê o JSON da ferramenta enquanto ele chega e entrega cada ação assim que o objeto dela fecha.</summary>
/// <param name="aoFalar">Recebe a fala enquanto é escrita, só quando é resposta pura: com ações no meio, "pronto, salvei" apareceria antes de salvar.</param>
public sealed class LeitorAcoes(Action<string> aoNome, Action<string> aoAcao, Action<Dizendo>? aoFalar = null)
{
    readonly StringBuilder _tudo = new(), _texto = new();
    string _chave = "", _situacao = ""; (double X, double Y) _onde;
    int _nivel, _inicio = -1, _acoes, _dito;
    bool _emTexto, _escape, _emAcoes, _valor;
    public string Tudo => _tudo.ToString();
    public bool Vazio => _tudo.Length == 0;

    public void Alimentar(string pedaco)
    {
        foreach (char c in pedaco)
        {
            _tudo.Append(c);
            if (_emTexto)
            {
                if (_escape) { _escape = false; _texto.Append(c); }
                else if (c == '\\') { _escape = true; _texto.Append(c); }
                else if (c != '"') _texto.Append(c);
                else
                {
                    if (_nivel == 1 && _valor && _chave == "falar") Falar();
                    _emTexto = false;
                    if (_nivel != 1) continue;
                    if (!_valor) _chave = _texto.ToString();
                    else if (_chave == "tarefa") { if (Ler(_texto.ToString()) is { Length: > 0 } n) aoNome(n); }
                    else if (_chave == "situacao") _situacao = _texto.ToString();
                }
                continue;
            }
            switch (c)
            {
                case '"': _emTexto = true; _texto.Clear(); _dito = 0; break;
                case ':' when _nivel == 1: _valor = true; break;
                case ',' when _nivel == 1: _valor = false; break;
                case '{' or '[':
                    _nivel++;
                    if (_nivel == 2) { _emAcoes = c == '[' && _chave == "acoes"; if (_chave == "onde") _inicio = _tudo.Length - 1; }
                    else if (_nivel == 3 && _emAcoes && c == '{') _inicio = _tudo.Length - 1;
                    break;
                case '}' or ']':
                    if (_nivel == 3 && _inicio >= 0) { var o = _tudo.ToString(_inicio, _tudo.Length - _inicio); _inicio = -1; _acoes++; aoAcao(o); }
                    else if (_nivel == 2 && _inicio >= 0) { Ponto(_tudo.ToString(_inicio, _tudo.Length - _inicio)); _inicio = -1; }
                    _nivel--;
                    if (_nivel == 1) _emAcoes = false;
                    break;
            }
        }
        if (_emTexto && _nivel == 1 && _valor && _chave == "falar") Falar();
    }

    void Falar()
    {
        if (aoFalar == null || _acoes > 0 || _situacao != "feito" || _texto.Length == _dito) return;
        _dito = _texto.Length; if (Ler(_texto.ToString())?.TrimStart() is { Length: > 0 } t) aoFalar(new(t, _onde.X, _onde.Y));
    }
    /// <summary>Nulo se parou no meio de um caractere escrito em código: o próximo pedaço completa.</summary>
    static string? Ler(string cru) { try { return JsonSerializer.Deserialize<string>($"\"{cru}\""); } catch (JsonException) { return null; } }
    void Ponto(string s) { try { if (JsonSerializer.Deserialize<double[]>(s) is [var x, var y]) _onde = (x, y); } catch (JsonException) { } }
}
