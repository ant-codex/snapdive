using System.Text.RegularExpressions;
using Snapdive.Motor;
namespace Snapdive.Idiomas;

/// <summary>O que cada língua diz para aceitar, recusar e mandar parar, e como ela pergunta. Tudo é comparado sem acento, em minúsculas e sem pontuação.</summary>
/// <param name="Nega">Como começa uma frase que recusa e já diz outra coisa: "não, faz assim".</param>
/// <param name="Aberta">Pergunta que não se responde com sim ou não.</param>
sealed record Fala(string[] Sim, string[] Nao, string[] Pare, string Nega, string Aberta);

static class Falas
{
    static readonly Dictionary<string, Fala> Todas = new()
    {
        ["pt"] = new(["sim", "ok", "pode", "pode sim", "sim pode", "claro", "confirmo", "confirmado", "sim confirmo", "sim por favor", "pode fazer", "pode enviar", "pode mandar", "pode apagar", "pode publicar", "pode instalar", "autorizo", "tudo bem pode"],
            ["não", "não pode", "não faz", "não faça", "não envia", "não manda", "não apaga", "melhor não", "agora não", "deixa", "deixa pra lá", "não quero", "não obrigado", "não obrigada"],
            ["para", "pare", "parar", "para aí", "para tudo", "pode parar", "para agora", "cancela", "cancelar", "chega"],
            "não ", @"^(?:que|de que|em que|por que|com que)\b|\b(?:qual|quais|quem|onde|quando|como|quanto|quantos|quantas|o que)\b| ou "),
        ["en"] = new(["yes", "ok", "okay", "yeah", "yep", "sure", "yes please", "go ahead", "yes go ahead", "do it", "yes do it", "confirm", "i confirm", "yes confirm", "sure go ahead"],
            ["no", "nope", "no thanks", "don't", "don't do it", "do not", "not now", "better not", "never mind", "no don't"],
            ["stop", "stop it", "stop now", "stop everything", "cancel", "halt", "abort", "that's enough", "enough"],
            "no |don't |do not ", @"\b(?:which|what|who|whom|where|when|how|why)\b| or "),
        ["es"] = new(["sí", "ok", "vale", "claro", "claro que sí", "de acuerdo", "adelante", "sí adelante", "confirmo", "sí confirmo", "sí por favor", "hazlo", "sí hazlo", "puedes", "sí puedes", "dale"],
            ["no", "no gracias", "no lo hagas", "mejor no", "ahora no", "déjalo", "no quiero", "no lo envíes", "no lo borres"],
            ["para", "para ya", "para todo", "detente", "detener", "basta", "alto", "cancela", "cancelar", "ya basta"],
            "no ", @"^(?:que|de que|en que|por que|con que)\b|\b(?:cual|cuales|quien|quienes|donde|cuando|como|cuanto|cuanta|cuantos|cuantas)\b| o "),
        ["fr"] = new(["oui", "ok", "ouais", "d'accord", "vas-y", "oui vas-y", "allez-y", "oui allez-y", "bien sûr", "je confirme", "oui je confirme", "oui s'il te plaît", "oui s'il vous plaît", "fais-le"],
            ["non", "non merci", "pas maintenant", "ne le fais pas", "surtout pas", "laisse tomber", "je ne veux pas", "non pas ça"],
            ["arrête", "arrêtez", "arrête tout", "arrête-toi", "stop", "annule", "annuler", "ça suffit"],
            "non |ne ", @"^(?:que|qu|qui|quoi|ou|a quoi|de quoi)\b|\b(?:quel|quels|quelle|quelles|lequel|laquelle|lesquels|quand|comment|combien|pourquoi)\b| ou "),
        ["de"] = new(["ja", "ok", "okay", "ja bitte", "ja gerne", "klar", "ja klar", "mach das", "ja mach das", "mach es", "in ordnung", "einverstanden", "ich bestätige", "ja ich bestätige", "jawohl"],
            ["nein", "nein danke", "nicht", "lieber nicht", "jetzt nicht", "mach das nicht", "lass es", "auf keinen fall"],
            ["stopp", "stop", "halt", "anhalten", "hör auf", "aufhören", "abbrechen", "brich ab", "genug"],
            "nein |nicht ", @"\b(?:was|wer|wen|wem|wo|wohin|woher|wann|wie|wieviel|welche|welcher|welches|welchen|welchem|warum|wieso|womit|wofur)\b| oder "),
        ["it"] = new(["sì", "ok", "va bene", "certo", "sì certo", "procedi", "sì procedi", "confermo", "sì confermo", "sì grazie", "fallo", "sì fallo", "d'accordo", "vai", "sì vai"],
            ["no", "no grazie", "non farlo", "meglio di no", "non ora", "lascia stare", "non voglio", "lascia perdere"],
            ["ferma", "fermati", "fermo", "stop", "basta", "annulla", "smettila", "basta così"],
            "no |non ", @"^(?:che|di che|in che|con che|a che)\b|\b(?:quale|quali|chi|dove|quando|come|quanto|quanta|quanti|quante|cosa|perche)\b| o "),
        ["ru"] = new(["да", "ок", "окей", "ага", "давай", "да давай", "конечно", "да конечно", "хорошо", "подтверждаю", "да подтверждаю", "можно", "да можно", "да пожалуйста", "согласен", "согласна", "разрешаю"],
            ["нет", "нет спасибо", "не надо", "не нужно", "не сейчас", "лучше не надо", "не делай", "не хочу"],
            ["стоп", "стой", "остановись", "остановить", "хватит", "отмена", "отмени", "прекрати", "перестань", "довольно"],
            "нет |не ", @"\b(?:что|кто|кого|кому|где|куда|откуда|когда|как|какой|какая|какое|какие|какую|какого|сколько|почему|зачем)\b| или "),
        ["ja"] = new(["はい", "ok", "オーケー", "オッケー", "うん", "ええ", "いいよ", "お願い", "お願いします", "はいお願いします", "どうぞ", "はいどうぞ", "承認します", "許可します", "はい承認します"],
            ["いいえ", "いや", "だめ", "ダメ", "だめです", "結構です", "いいえ結構です", "やらないで", "しないで", "今はいい"],
            ["止まって", "止まれ", "止めて", "とめて", "やめて", "やめろ", "ストップ", "停止", "中止", "キャンセル", "キャンセルして"],
            "いいえ|いや|だめ|ダメ|違う", "何|なに|誰|だれ|どこ|いつ|どう|どれ|どの|どちら|どっち|どんな|いくつ|いくら|なぜ|それとも"),
        ["ko"] = new(["네", "예", "응", "ok", "오케이", "그래", "좋아", "좋아요", "네 좋아요", "해줘", "네 해줘", "네 해주세요", "그렇게 해", "허락해", "승인", "네 부탁해요"],
            ["아니", "아니요", "아니오", "아뇨", "안 돼", "안돼", "하지 마", "하지마", "지금은 안 돼", "괜찮아요 됐어요", "됐어"],
            ["멈춰", "멈춰줘", "그만", "그만해", "중지", "정지", "스톱", "취소", "취소해", "취소해줘"],
            "아니 |아니요 |아니오 |아뇨 |안 ", "무엇|무슨|뭐|뭘|누구|누가|어디|언제|어떻게|어떤|어느|몇|얼마|왜|아니면"),
        ["zh"] = new(["是", "是的", "对", "好", "好的", "可以", "可以的", "行", "确认", "確認", "同意", "没问题", "沒問題", "ok", "好啊", "是的可以"],
            ["不", "不要", "不行", "不可以", "不用", "不用了", "别", "別", "算了", "现在不要", "不是"],
            ["停", "停下", "停下来", "停止", "停一下", "住手", "取消", "暂停", "暫停", "够了", "夠了"],
            "不|别|別", "什么|什麼|谁|誰|哪|何时|怎么|怎麼|怎样|怎樣|多少|几个|幾個|为什么|為什麼|还是|還是"),
    };

    static HashSet<string> Junta(IEnumerable<string> l) => [.. l.Select(Junto)];
    /// <summary>Em japonês, coreano e chinês o espaço e a vírgula no meio não mudam a frase.</summary>
    static string Junto(string s) { var n = Programas.Normal(s); return Oriental(n) ? n.Replace(" ", "") : n; }
    static Regex Lida(Func<Fala, string> f) => _regras.GetOrAdd(Atual.Id + f(Todas["en"]), _ => new(f(Todas[Atual.Id]) + "|" + f(Todas["en"]), RegexOptions.CultureInvariant));
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> _regras = new();

    // Parar e recusar valem em qualquer língua. Aceitar não: "já" sem acento é o "sim" alemão, então só contam a sua língua, inglês, português e o "sim" que não se confunde.
    static readonly HashSet<string> Recusas = Junta(Todas.Values.SelectMany(f => f.Nao)), Paradas = Junta(Todas.Values.SelectMany(f => f.Pare)),
        Sempre = Junta([.. Todas["pt"].Sim, .. Todas["en"].Sim, "sí", "oui", "да", "はい", "네", "예", "是", "是的"]);
    static readonly Dictionary<string, HashSet<string>> Aceites = Todas.ToDictionary(p => p.Key, p => Junta(p.Value.Sim));

    /// <summary>Só frases inteiras e conhecidas contam. "Sim, mas troca o nome" não é um sim.</summary>
    internal static bool? SimOuNao(string texto) { var n = Junto(texto); return Recusas.Contains(n) ? false : Sempre.Contains(n) || Aceites[Atual.Id].Contains(n) ? true : null; }

    internal static bool Parada(string texto)
    {
        var n = Programas.Normal(texto); const string eu = "snapdive";
        if (n.StartsWith(eu)) n = n[eu.Length..].Trim(); else if (n.EndsWith(eu)) n = n[..^eu.Length].Trim();
        return Paradas.Contains(Junto(n));
    }

    /// <summary>Começa recusando e diz outra coisa.</summary>
    internal static bool Nega(string texto) { var n = Programas.Normal(texto); return new[] { Atual.Id, "en" }.Any(l => Todas[l].Nega.Split('|').Any(p => n.StartsWith(Programas.Normal(p) + (p.EndsWith(' ') ? " " : ""), StringComparison.Ordinal))); }

    internal static bool PedeSimOuNao(string t)
    {
        t = t.TrimEnd(); bool pergunta = t.EndsWith('?') || t.EndsWith('？') || t.TrimEnd('。').EndsWith("ますか") || t.TrimEnd('。').EndsWith("ですか");
        return pergunta && !Lida(f => f.Aberta).IsMatch(Programas.Normal(t));
    }

    /// <summary>Dispensar o Snapdive. As que servem para qualquer um, como "tchau", só contam com o nome dele ou digitadas: o microfone ouve você se despedir dos outros.</summary>
    static readonly HashSet<string> Dispensas = Junta([
        "pode descansar", "pode ir descansar", "vai descansar", "vá descansar", "descansa", "descansar", "já pode descansar", "pode descansar agora", "pode dormir", "pode ir dormir", "vai dormir", "por hoje é só pode descansar",
        "you can rest", "you can rest now", "go rest", "get some rest", "take a rest", "go to sleep", "you can go to sleep", "you can sleep now", "you're dismissed",
        "puedes descansar", "ya puedes descansar", "descansa ya", "ve a descansar", "vete a dormir", "puedes dormir", "a dormir",
        "tu peux te reposer", "va te reposer", "repose-toi", "vous pouvez vous reposer", "va dormir", "tu peux dormir",
        "du kannst dich ausruhen", "ruh dich aus", "geh schlafen", "du kannst schlafen", "du kannst schlafen gehen", "du kannst feierabend machen",
        "puoi riposare", "puoi riposarti", "vai a riposare", "riposati", "vai a dormire", "puoi dormire",
        "можешь отдыхать", "можешь отдохнуть", "отдыхай", "иди отдыхай", "иди спать", "можешь спать",
        "休んでいいよ", "もう休んでいいよ", "休んで", "ゆっくり休んで", "おやすみ", "もう寝ていいよ",
        "쉬어도 돼", "이제 쉬어도 돼", "이제 쉬어", "쉬어", "푹 쉬어", "자러 가",
        "你可以休息了", "可以休息了", "去休息吧", "休息吧", "你休息吧", "去睡吧"]),
        ComNome = Junta(["tchau", "até mais", "até logo", "até amanhã", "fecha", "feche", "fechar", "pode fechar", "se fecha", "encerra", "encerrar", "sai", "sair", "desliga", "desligar",
        "bye", "bye bye", "goodbye", "good night", "see you", "see you later", "close", "exit", "quit", "shut down", "turn off", "adiós", "hasta luego", "hasta mañana", "cierra", "ciérrate", "apágate",
        "au revoir", "à plus", "bonne nuit", "ferme", "ferme-toi", "quitte", "tschüss", "auf wiedersehen", "bis später", "gute nacht", "schließen", "beenden", "schließ dich", "ciao", "arrivederci", "a dopo", "buonanotte", "chiudi", "chiuditi", "esci",
        "пока", "до свидания", "спокойной ночи", "закройся", "закрой", "выйди", "выключись", "バイバイ", "さようなら", "またね", "閉じて", "終了", "終了して", "잘 가", "안녕히 가세요", "종료", "종료해", "종료해줘", "닫아", "닫아줘", "再见", "再見", "拜拜", "晚安", "关闭", "關閉", "退出"]);
    static readonly Regex Cortesia = new(@"^(?:ta bom|beleza|valeu|muito obrigad[oa]|obrigad[oa]|ok|okay|certo|e isso|por hoje e so|thanks|thank you|that s all|gracias|muchas gracias|vale|merci|c est bon|danke|vielen dank|grazie|va bene|спасибо|все|ありがとう|고마워|谢谢|謝謝) ?(?:e |and |y |et |und |и )?|(?: (?:o|a|the|el|la|le|den|das|il|lo) ?$)|(?:[ ,]*(?:valeu|muito obrigad[oa]|obrigad[oa]|por favor|agora|thanks|thank you|please|now|gracias|por favor|merci|s il te plait|danke|bitte|grazie|спасибо|пожалуйста|ありがとう|고마워|谢谢|謝謝))$", RegexOptions.CultureInvariant);

    /// <param name="digitado">Escrito na pílula: ali só pode ser com ele.</param>
    internal static bool Despedida(string texto, bool digitado)
    {
        var n = Programas.Normal(texto); bool nome = n.Contains("snapdive"); n = string.Join(' ', n.Replace("snapdive", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        for (int i = 0; i < 4 && n.Length > 0; i++) { if (Dispensas.Contains(Junto(n)) || (nome || digitado && !Fechar.IsMatch(n)) && ComNome.Contains(Junto(n))) return true; var m = Cortesia.Replace(n, "", 1).Trim(); if (m == n) break; n = m; }
        return false;
    }
    /// <summary>"Fecha", sozinho, costuma ser a janela que está na tela.</summary>
    static readonly Regex Fechar = new("^(?:fech|pode fechar|se fecha|encerra|sai|desliga|close|exit|quit|shut|turn|cierra|ferme$|schlie|beenden|chiudi|esci|закрой|выйди|閉|終了|종료|닫|关|關|退)", RegexOptions.CultureInvariant);

    static readonly Regex Condicao = new(@"^(?:e |entao |por favor |and |then |please |y |et |und |и )*(?:se|quando|caso|assim que|depois que|antes de|enquanto|if|when|after|before|once|while|as soon as|si|cuando|en cuanto|despues de|antes de|mientras|quand|lorsque|des que|apres|avant|pendant que|wenn|falls|sobald|nachdem|bevor|wahrend|appena|dopo|prima|mentre|если|когда|как только|после|перед|пока)\b", RegexOptions.CultureInvariant);
    /// <summary>"Quando o navegador abrir, …": não dá para começar pela condição. Em japonês, coreano e chinês ela vem no fim, então ali nunca se começa cedo.</summary>
    internal static bool Condicional(string texto) { var n = Programas.Normal(texto); return Oriental(n) || Condicao.IsMatch(n); }

    static readonly Regex Desenho = new(@"desenh|rabisc|ilustr|\bpint[aeo]|\bdraw|\bsketch|\bdoodle|\bpaint|dibuj|dessin|\bpeins|zeichn|\bskizz|\bmale? (?:mir|ein|eine|einen)\b|disegn|\bdipin|рису|скетч|描い|描く|描け|お絵|絵を|그려|그림|画(?!面)|畫(?!面)|绘|繪", RegexOptions.CultureInvariant);
    internal static bool PedeDesenho(string texto) => Desenho.IsMatch(Programas.Normal(texto));
}
