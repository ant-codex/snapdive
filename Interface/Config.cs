using System.IO;
using System.Text.Json;
namespace Snapdive.Interface;

public sealed class Config
{
    public string Atalho { get; set; } = "Ctrl+Alt+Enter";
    /// <summary>Onde você deixou a pílula: o meio dela e o topo. Vazio: no alto, centrada.</summary>
    public double? PilulaX { get; set; }
    public double? PilulaY { get; set; }
    /// <summary>Sobe quando um padrão novo precisa valer também para quem já tinha o arquivo.</summary>
    public int Versao { get; set; }
    public bool VisivelEmCapturas { get; set; }

    /// <summary>Língua do app: en, pt, es, fr, de, it, ru, ja, ko ou zh. Vazio: a do Windows.</summary>
    public string Idioma { get; set; } = "";

    /// <summary>De onde vem o cérebro: openrouter, chatgpt, claude, claude-conta ou antigravity.</summary>
    public string Conexao { get; set; } = "openrouter";
    /// <summary>Modelo escolhido no OpenRouter.</summary>
    public string Cerebro { get; set; } = "luna";
    /// <summary>Modelo escolhido em cada uma das outras conexões.</summary>
    public Dictionary<string, string> Modelos { get; set; } = [];
    /// <summary>O aviso de que o ChatGPT usa o seu plano já foi mostrado.</summary>
    public bool SabeDoPlano { get; set; }
    /// <summary>O seu ajuste no jeito de falar. Vazio: o jeito de fábrica.</summary>
    public string Personalidade { get; set; } = "";
    public const int MaxPersonalidade = 600;

    public string Voz { get; set; } = "escuta";
    /// <summary>Abrir já ouvindo.</summary>
    public bool AbrirOuvindo { get; set; } = true;
    /// <summary>A voz é cobrada por minuto mesmo em silêncio, então desliga sozinha depois deste tempo sem uso.</summary>
    public double MinutosSemFala { get; set; } = 3;

    public const double LimiteMinimo = 0.10, LimiteMaximo = 1000;
    /// <summary>Limites de gasto em dólares.</summary>
    public double LimiteDia { get; set; } = 2;
    public double LimiteMes { get; set; } = 20;
    /// <summary>Mexe em arquivos sem perguntar a cada um. Apagar de vez, pagar e enviar perguntam sempre.</summary>
    public bool AcessoTotal { get; set; }
    /// <summary>O único programa que o Snapdive vê e usa, e o nome dele para a pessoa. Vazio: todos.</summary>
    public string SoApp { get; set; } = "";
    public string SoAppNome { get; set; } = "";
    /// <summary>Também pergunta quando o botão não tem nome legível.</summary>
    public bool Rigorosa { get; set; }
    /// <summary>Aceita "sim" falado. Compra e pagamento sempre exigem o botão.</summary>
    public bool SimPorVoz { get; set; } = true;
    /// <summary>Com a voz que só ouve, lê as respostas em voz alta com a voz do Windows.</summary>
    public bool FalaRespostas { get; set; }

    string _arquivo = "";
    internal string Arquivo => _arquivo;
    public static string Padrao => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".snapdive", "config.json");

    public string ModeloDe(string conexao) => conexao == "openrouter" ? Cerebro : Modelos.GetValueOrDefault(conexao, "");
    public void Escolher(string conexao, string modelo) { if (conexao == "openrouter") Cerebro = modelo; else Modelos[conexao] = modelo; }

    public static Config Abrir(string arquivo)
    {
        Config c;
        try { c = JsonSerializer.Deserialize<Config>(File.ReadAllText(arquivo)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { c = new(); }
        c._arquivo = arquivo;
        if (c.Versao < 2) c.FalaRespostas = false;      // 26/12/2026: respostas faladas desligadas de fábrica
        c.Modelos ??= []; if (c.Versao < 4) { c.Modelos.Remove("chatgpt"); c.Modelos.Remove("claude-conta"); }      // 1.4: as contas passam para o modelo que responde sem parar para pensar
        if (Snapdive.Modelos.Servico.Todos.All(s => s.Id != c.Conexao)) c.Conexao = "openrouter";                  // a NVIDIA saiu na 1.4
        c.Versao = 4; c.Personalidade ??= ""; c.Idioma ??= ""; c.SoApp ??= ""; c.SoAppNome ??= ""; if (c.Personalidade.Length > MaxPersonalidade) c.Personalidade = c.Personalidade[..MaxPersonalidade];
        static double Limite(double v, double padrao) => double.IsFinite(v) ? Math.Clamp(v, LimiteMinimo, LimiteMaximo) : padrao;
        c.LimiteDia = Limite(c.LimiteDia, 2); c.LimiteMes = Limite(c.LimiteMes, 20); c.MinutosSemFala = Math.Clamp(c.MinutosSemFala, 1, 30);
        return c;
    }

    public bool Salvar()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
            File.WriteAllText(_arquivo, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
