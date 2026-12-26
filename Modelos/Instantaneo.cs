using System.Diagnostics;
using System.Text.RegularExpressions;
using Snapdive.Idiomas;
using Snapdive.Motor;
using static Snapdive.Motor.Win32;
namespace Snapdive.Modelos;

/// <summary>Um pedido que o app faz sozinho, na hora.</summary>
/// <param name="Repete">"Mais um pouco" e "de novo" valem para ele.</param>
public sealed record Imediato(string Nome, IReadOnlyList<Acao> Acoes, bool Repete = false);

/// <summary>Pedidos curtos e sem dúvida, feitos sem modelo nenhum. Só vale a frase inteira e conhecida: qualquer palavra a mais vai para o cérebro.</summary>
public static class Instantaneo
{
    const string Navega = "navega", Fora = "foraoffice", Sempre = "";
    /// <param name="Onde">Navega: só com navegador ou pasta na frente. Fora: menos no Office, que troca os atalhos conforme a língua, e no navegador.</param>
    sealed record Comando(string Nome, string Teclas, string Onde, bool Repete, string Frases);

    static readonly Comando[] Comandos =
    [
        new("Nova aba", "ctrl+t", Navega, false, "nova aba|abre uma nova aba|abrir nova aba|abre uma aba nova|abre outra aba|new tab|open a new tab|open new tab|nueva pestaña|abre una nueva pestaña|abre una pestaña nueva|nouvel onglet|ouvre un nouvel onglet|neuer tab|öffne einen neuen tab|nuova scheda|apri una nuova scheda|новая вкладка|открой новую вкладку|新しいタブ|新しいタブを開いて|새 탭|새 탭 열어줘|新标签页|打开新标签页|新建标签页"),
        new("Fechar a aba", "ctrl+w", Navega, false, "fecha a aba|fecha essa aba|fecha esta aba|fechar aba|fechar a aba|close tab|close the tab|close this tab|cierra la pestaña|cierra esta pestaña|ferme l'onglet|ferme cet onglet|tab schließen|schließ den tab|schließe den tab|chiudi la scheda|chiudi questa scheda|закрой вкладку|закрой эту вкладку|タブを閉じて|このタブを閉じて|탭 닫아줘|이 탭 닫아줘|关闭标签页|关闭这个标签页"),
        new("Reabrir a aba", "ctrl+shift+t", Navega, true, "reabre a aba|reabrir aba|abre de novo a aba que fechei|reopen tab|reopen the tab|reopen closed tab|reabre la pestaña|rouvre l'onglet|tab wieder öffnen|riapri la scheda|верни вкладку|открой закрытую вкладку|閉じたタブを開いて|닫은 탭 다시 열어줘|重新打开标签页"),
        new("Próxima aba", "ctrl+tab", Navega, true, "próxima aba|vai para a próxima aba|aba seguinte|troca de aba|muda de aba|trocar de aba|passa para a próxima aba|vai para a outra aba|switch tabs|cambia de pestaña|change d'onglet|tab wechseln|cambia scheda|next tab|go to the next tab|siguiente pestaña|pestaña siguiente|onglet suivant|nächster tab|prossima scheda|scheda successiva|следующая вкладка|次のタブ|다음 탭|下一个标签页"),
        new("Aba anterior", "ctrl+shift+tab", Navega, true, "aba anterior|volta para a aba anterior|vai para a aba anterior|volta de aba|volta uma aba|previous tab|go to the previous tab|pestaña anterior|onglet précédent|vorheriger tab|scheda precedente|предыдущая вкладка|前のタブ|이전 탭|上一个标签页"),
        new("Voltar", "alt+esquerda", Navega, true, "volta a página|voltar página|volta uma página|página anterior|go back|go back a page|previous page|página anterior|vuelve atrás|retrocede una página|page précédente|reviens en arrière|seite zurück|geh zurück|pagina precedente|torna indietro|вернись назад|предыдущая страница|前のページ|前のページに戻って|이전 페이지|뒤로 가줘|上一页|返回上一页"),
        new("Avançar", "alt+direita", Navega, true, "avança a página|avança uma página|go forward|go forward a page|avanza una página|page suivante|seite vor|vai avanti di una pagina|вперёд на страницу|次のページに進んで|다음 페이지로 가줘|前进一页"),
        new("Atualizar", "f5", Navega, true, "atualiza a página|atualizar página|recarrega a página|recarregar página|refresh|refresh the page|reload|reload the page|actualiza la página|recarga la página|actualise la page|recharge la page|seite neu laden|aktualisiere die seite|aggiorna la pagina|ricarica la pagina|обнови страницу|ページを更新して|ページを再読み込みして|페이지 새로고침|새로고침해줘|刷新页面|刷新"),
        new("Aumentar o zoom", "ctrl++", Sempre, true, "aumenta o zoom|mais zoom|dá zoom|zoom in|increase the zoom|aumenta el zoom|zoom avant|agrandis le zoom|vergrößern|zoom erhöhen|aumenta lo zoom|увеличь масштаб|ズームイン|拡大して|확대해줘|放大"),
        new("Diminuir o zoom", "ctrl+-", Sempre, true, "diminui o zoom|menos zoom|tira o zoom|zoom out|decrease the zoom|reduce el zoom|zoom arrière|réduis le zoom|verkleinern|zoom verringern|riduci lo zoom|уменьши масштаб|ズームアウト|縮小して|축소해줘|缩小"),
        new("Copiar", "ctrl+c", Sempre, false, "copia isso|copia|copiar|copy|copy this|copy that|copia esto|copie ça|kopier das|kopieren|copia questo|скопируй|скопируй это|コピーして|복사해줘|复制"),
        new("Colar", "ctrl+v", Sempre, true, "cola|colar|cola aqui|paste|paste here|paste it|pega aquí|pegar|colle ici|coller|füg das ein|einfügen|incolla|incolla qui|вставь|вставь сюда|貼り付けて|붙여넣어줘|粘贴"),
        new("Desfazer", "ctrl+z", Sempre, true, "desfaz|desfazer|desfaz isso|undo|undo that|undo it|deshacer|deshaz eso|annule la dernière action|défaire|rückgängig|mach das rückgängig|annulla l'ultima azione|отмени последнее действие|元に戻して|실행 취소|撤销"),
        new("Refazer", "ctrl+y", Sempre, true, "refazer|refaz isso|redo|redo that|rehacer|rétablir|wiederholen|wiederherstellen|ripeti l'azione annullata|верни отменённое|やり直して|다시 실행|重做"),
        new("Salvar", "ctrl+s", Fora, false, "salva|salvar|salva o arquivo|salva isso|save|save it|save the file|guarda el archivo|guardar|enregistre|enregistrer|enregistre le fichier|speichern|speicher die datei|salva il file|сохрани|сохрани файл|保存して|저장해줘|保存"),
        new("Selecionar tudo", "ctrl+a", Fora, false, "seleciona tudo|selecionar tudo|select all|select everything|selecciona todo|sélectionne tout|alles auswählen|seleziona tutto|выдели всё|すべて選択|全部選択して|전체 선택|全选"),
        new("Mostrar a área de trabalho", "win+d", Sempre, false, "mostra a área de trabalho|minimiza tudo|show desktop|show the desktop|minimize everything|muestra el escritorio|minimiza todo|affiche le bureau|zeig den desktop|desktop anzeigen|mostra il desktop|riduci tutto a icona|покажи рабочий стол|сверни всё|デスクトップを表示して|바탕 화면 보여줘|显示桌面"),
        new("Minimizar", "win+baixo", Sempre, false, "minimiza a janela|minimiza essa janela|minimiza isso|minimize|minimize the window|minimize this window|minimiza la ventana|réduis la fenêtre|fenster minimieren|riduci a icona la finestra|сверни окно|ウィンドウを最小化して|창 최소화해줘|最小化窗口"),
        new("Maximizar", "win+cima", Sempre, false, "maximiza a janela|maximiza essa janela|maximiza isso|maximize|maximize the window|maximize this window|maximiza la ventana|agrandis la fenêtre|fenster maximieren|ingrandisci la finestra|разверни окно|ウィンドウを最大化して|창 최대화해줘|最大化窗口"),
        new("Trocar de janela", "alt+tab", Sempre, true, "troca de janela|muda de janela|volta para a outra janela|switch window|switch windows|cambia de ventana|change de fenêtre|fenster wechseln|cambia finestra|переключи окно|ウィンドウを切り替えて|창 전환해줘|切换窗口"),
        new("Tela cheia", "f11", Navega, false, "tela cheia|coloca em tela cheia|sai da tela cheia|full screen|go full screen|exit full screen|pantalla completa|plein écran|vollbild|schermo intero|полный экран|全画面にして|전체 화면|全屏"),
        new("Pausar", "pause", "tocando", false, "pausa|pausa a música|pausa o vídeo|pausar|pause|pause the music|pause the video|pause it|pausa la música|pausa el video|mets en pause|mets la musique en pause|musik pausieren|pausiere die musik|metti in pausa|metti in pausa la musica|поставь на паузу|пауза|一時停止して|音楽を止めて|일시정지|음악 멈춰줘|暂停音乐|暂停视频"),
        new("Tocar", "play", "calado", false, "continua a música|dá play|dá o play|solta o play|despausa|play|resume|resume the music|press play|reanuda la música|dale al play|reprends la musique|remets la musique|musik fortsetzen|riprendi la musica|продолжи музыку|再生して|再生|재생|재생해줘|继续播放"),
        new("Próxima música", "proxima", Sempre, true, "próxima música|pula a música|pula essa música|passa a música|next song|next track|skip this song|skip song|siguiente canción|pasa la canción|chanson suivante|nächstes lied|nächster song|prossima canzone|следующая песня|следующий трек|次の曲|다음 곡|다음 노래|下一首|下一首歌"),
        new("Música anterior", "anterior", Sempre, true, "música anterior|volta a música|previous song|previous track|canción anterior|chanson précédente|vorheriges lied|canzone precedente|предыдущая песня|前の曲|이전 곡|이전 노래|上一首|上一首歌"),
        new("Aumentar o volume", "5*volume+", Sempre, true, "aumenta o volume|aumenta o som|aumentar volume|mais alto|volume up|turn it up|turn up the volume|louder|sube el volumen|más alto|monte le son|augmente le volume|plus fort|lauter|mach lauter|volume su|alza il volume|più forte|сделай громче|громче|音量を上げて|볼륨 올려줘|소리 키워줘|调高音量|大声一点"),
        new("Diminuir o volume", "5*volume-", Sempre, true, "abaixa o volume|abaixa o som|diminui o volume|diminui o som|baixa o volume|mais baixo|volume down|turn it down|turn down the volume|quieter|baja el volumen|más bajo|baisse le son|baisse le volume|moins fort|leiser|mach leiser|volume giù|abbassa il volume|più piano|сделай тише|тише|音量を下げて|볼륨 내려줘|소리 줄여줘|调低音量|小声一点"),
        new("Mudo", "mudo", Sempre, false, "tira o som|muta|muta o som|mudo|liga o som|desmuta|mute|unmute|mute the sound|silencia el sonido|quita el sonido|coupe le son|stummschalten|ton aus|togli l'audio|выключи звук|включи звук|ミュートして|음소거|静音"),
        new("Ir para o começo", "ctrl+home", Sempre, false, "vai para o começo da página|vai para o topo|volta para o topo|sobe até o topo|scroll to the top|go to the top|ve al principio|ve arriba del todo|va en haut de la page|ganz nach oben|vai all'inizio della pagina|в начало страницы|一番上に移動して|맨 위로 가줘|回到顶部"),
        new("Ir para o fim", "ctrl+end", Sempre, false, "vai para o fim da página|vai para o final da página|desce até o fim|desce até o final|scroll to the bottom|go to the bottom|ve al final|ve al final de la página|va en bas de la page|ganz nach unten|vai alla fine della pagina|в конец страницы|一番下に移動して|맨 아래로 가줘|滚动到底部"),
    ];
    /// <summary>Rolagem: passos da rodinha e as frases.</summary>
    static readonly (string Nome, int Passos, string Frases)[] Rolagens =
    [
        ("Descer", 7, "desce|desce a página|desce a tela|desce mais|rola para baixo|rola pra baixo|scroll down|scroll|page down|baja|baja la página|desplázate hacia abajo|descends|fais défiler vers le bas|runterscrollen|scroll runter|nach unten scrollen|scorri|scorri in basso|scorri giù|прокрути вниз|листай вниз|下にスクロールして|下にスクロール|아래로 스크롤|아래로 내려줘|向下滚动|往下滚"),
        ("Descer um pouco", 3, "desce um pouco|desce um pouquinho|rola um pouco para baixo|scroll down a little|scroll down a bit|baja un poco|descends un peu|ein bisschen runterscrollen|scorri un po'|прокрути немного вниз|少し下にスクロールして|조금 아래로 내려줘|向下滚动一点"),
        ("Descer bastante", 20, "desce bastante|desce muito|scroll down a lot|baja mucho|descends beaucoup|weit runterscrollen|scorri molto|прокрути сильно вниз|たくさん下にスクロールして|많이 아래로 내려줘|向下滚动很多"),
        ("Subir", -7, "sobe|sobe a página|sobe a tela|sobe mais|rola para cima|rola pra cima|scroll up|page up|sube|sube la página|desplázate hacia arriba|remonte|fais défiler vers le haut|hochscrollen|scroll hoch|nach oben scrollen|scorri in alto|scorri su|прокрути вверх|листай вверх|上にスクロールして|上にスクロール|위로 스크롤|위로 올려줘|向上滚动|往上滚"),
        ("Subir um pouco", -3, "sobe um pouco|sobe um pouquinho|rola um pouco para cima|scroll up a little|scroll up a bit|sube un poco|remonte un peu|ein bisschen hochscrollen|scorri un po' in alto|прокрути немного вверх|少し上にスクロールして|조금 위로 올려줘|向上滚动一点"),
        ("Subir bastante", -20, "sobe bastante|sobe muito|scroll up a lot|sube mucho|remonte beaucoup|weit hochscrollen|прокрути сильно вверх|たくさん上にスクロールして|많이 위로 올려줘|向上滚动很多"),
    ];
    const string DeNovo = "de novo|mais uma vez|outra vez|mais um pouco|mais|mais um pouquinho|again|once more|one more time|a little more|a bit more|more|otra vez|de nuevo|un poco más|más|encore|encore une fois|encore un peu|noch mal|nochmal|noch ein bisschen|mehr|ancora|di nuovo|ancora un po'|ещё|ещё раз|ещё немного|もう一回|もう一度|もう少し|もっと|다시|한 번 더|조금 더|더|再来一次|再来一点|再一次";

    static string Junto(string s) { var n = Programas.Normal(s); return Idioma.Oriental(n) ? n.Replace(" ", "") : n; }
    static readonly Dictionary<string, object> Tabela = Montar(); static readonly HashSet<string> Repetir = [.. DeNovo.Split('|').Select(Junto)];
    static Dictionary<string, object> Montar()
    {
        var d = new Dictionary<string, object>(); foreach (var c in Comandos) foreach (var f in c.Frases.Split('|')) { d.TryAdd(Junto(f), c); if (Regex.IsMatch(f, @"\baba\b")) d.TryAdd(Junto(Regex.Replace(f, @"\baba\b", "guia")), c); } foreach (var r in Rolagens) foreach (var f in r.Frases.Split('|')) d.TryAdd(Junto(f), r); return d;
    }
    /// <summary>Frases que apontam para dois comandos diferentes, ou que já querem dizer parar, sim, não ou fechar. Tem de vir vazia.</summary>
    internal static List<string> Confusas()
    {
        var todas = Comandos.Select(c => (c.Nome, c.Frases)).Concat(Rolagens.Select(r => (r.Nome, r.Frases))).Append(("De novo", DeNovo)).SelectMany(c => c.Item2.Split('|').Select(f => (c.Item1, F: Junto(f)))).ToList();
        return [.. todas.GroupBy(x => x.F).Where(g => g.Select(x => x.Item1).Distinct().Count() > 1).Select(g => g.Key), .. todas.Where(x => Falas.Parada(x.F) || Falas.SimOuNao(x.F) != null || Falas.Despedida(x.F, false)).Select(x => x.F)];
    }

    static readonly Regex Antes = new(@"^(?:snapdive|ei|oi|ai|entao|agora|por favor|por gentileza|voce pode|pode|consegue|hey|hi|please|can you|could you|now|oye|por favor|puedes|podrias|ahora|s il te plait|s il vous plait|tu peux|peux tu|maintenant|bitte|kannst du|jetzt|per favore|puoi|adesso|пожалуйста|можешь|а теперь|теперь|ねえ|今度は|저기|이제|请|請|麻烦|现在) ?", RegexOptions.CultureInvariant),
        Depois = new(@" ?(?:snapdive|por favor|por gentileza|pra mim|para mim|ai|agora|obrigado|obrigada|please|for me|now|thanks|thank you|para mi|ahora|gracias|s il te plait|s il vous plait|maintenant|merci|bitte|jetzt|danke|per favore|adesso|grazie|пожалуйста|сейчас|спасибо|お願い|お願いします|ください|부탁해|주세요|吧|谢谢)$", RegexOptions.CultureInvariant),
        Abrir = new(@"^(?:abre|abra|abrir|open|launch|start|abre|ouvre|ouvrir|lance|offne|starte|apri|avvia|открой|запусти|打开|打開|启动) ?(?:o |a |os |as |el |la |le |les |l |il |lo |the |up |den |die |das |app |programa )*(.+)$", RegexOptions.CultureInvariant),
        AbrirNoFim = new(@"^(.+?)(?:を)?(?:開いて|起動して|열어줘|열어|실행해줘)$", RegexOptions.CultureInvariant),
        Tecla = new(@"^\s*(?:aperta|aperte|pressiona|pressione|press|hit|presiona|pulsa|appuie sur|appuyez sur|drück|drücke|premi|нажми|按)\s*(?:a tecla |o |the |la tecla |la touche |die taste |il tasto |клавишу |下)?(.+?)[.!。]*\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase),
        Navegador = new("^(?:chrome|msedge|firefox|brave|opera|vivaldi|arc|librewolf|waterfox|chromium|browser|explorer)$"), Office = new("^(?:winword|excel|powerpnt|outlook|onenote|msaccess|mspub|visio)$");

    /// <summary>O que o app faz na hora, ou nada se for melhor o cérebro decidir.</summary>
    /// <param name="porVoz">O microfone ouve conversa: uma palavra solta não basta.</param>
    /// <param name="ultimo">O que foi feito há pouco, para "mais um pouco".</param>
    /// <param name="janela">A janela que vai receber isso.</param>
    public static Imediato? Ler(string texto, bool porVoz, Imediato? ultimo, nint janela, Func<string, Action<CancellationToken>> abrir)
    {
        if (texto.Length > 80) return null; var n = Programas.Normal(texto); bool chamado = n.StartsWith("snapdive ") || n.EndsWith(" snapdive");
        for (int i = 0; i < 5; i++) { if (Conhecida(n)) break; var m = Depois.Replace(Antes.Replace(n, "", 1), "", 1).Trim(); if (m == n || m.Length == 0) break; n = m; }
        var j = Idioma.Oriental(n) ? n.Replace(" ", "") : n; if (porVoz && !chamado && (Idioma.Oriental(n) ? j.Length < 4 : !n.Contains(' '))) return null;
        if (Repetir.Contains(j)) return ultimo is { Repete: true } ? ultimo : null;
        if (Tabela.TryGetValue(j, out var o)) return o is Comando c ? Fazer(c, janela) : Rolagem(((string, int, string))o, janela);
        if (Tecla.Match(texto) is { Success: true } t && Teclado(t.Groups[1].Value) is { } k) return new(Tr("Apertar {0}", t.Groups[1].Value.Trim()), [new Teclas(k)]);
        var a = Abrir.Match(n); if (!a.Success) a = AbrirNoFim.Match(j); if (!a.Success) return null;
        return Programas.Exato(a.Groups[1].Value) is { } nome ? new(Tr("Abrir {0}", nome), [new Local(abrir(nome))]) : null;
        static bool Conhecida(string n) { var j = Idioma.Oriental(n) ? n.Replace(" ", "") : n; return Tabela.ContainsKey(j) || Repetir.Contains(j); }
    }

    static readonly Regex Clica = new(@"^(?:clica|clique|clicar|click|klick|klicke|clicca|haz clic|cliquez|aperta|aperte) (?:(?:em|no|na|nos|nas|on|en|sur|su|sul|sulla|auf) )?(?:(?:o|a|the|el|la|le|den|die|das|il) )?(?:(botao|link|icone|menu|button|icon|boton|enlace|bouton|lien|knopf|pulsante) (?:(?:do|da|de|of) )?)?(.+?)(?: (?:button|link|icon))?$", RegexOptions.CultureInvariant),
        Guia = new(@"^(?:vai|va|ir|volta|muda|troca|passa|abre|clica|mostra|go|switch|jump) (?:(?:para|pra|pro|na|a|to) )?(?:(?:a|the) )?(?:(?:aba|guia) (?:(?:do|da|de|dos|das|com|que tem) (?:(?:o|a) )?)?(.+)|(.+) tab)$", RegexOptions.CultureInvariant);
    /// <summary>"Clica em Entrar" e "vai para a guia do YouTube": o nome do que clicar, se for só isso. Quem chama confere se existe um único na tela.</summary>
    internal static (string Nome, bool Guia)? Clicar(string texto)
    {
        if (texto.Length > 80) return null; var n = Programas.Normal(texto); if (n.StartsWith("voz ")) n = n[4..];
        for (int i = 0; i < 4; i++) { var m = Depois.Replace(Antes.Replace(n, "", 1), "", 1).Trim(); if (m == n || m.Length == 0) break; n = m; }
        if (Guia.Match(n) is { Success: true } g) return (g.Groups[1].Success ? g.Groups[1].Value : g.Groups[2].Value, true);
        return Clica.Match(n) is { Success: true } c && c.Groups[2].Value is { Length: > 1 } nome && nome.Count(x => x == ' ') < 6 ? (nome, false) : null;
    }

    static Imediato? Fazer(Comando c, nint janela)
    {
        var frente = Processo(janela);
        if (c.Onde == Navega && !Navegador.IsMatch(frente) || c.Onde == Fora && (Office.IsMatch(frente) || Navegador.IsMatch(frente))) return null;
        // a tecla é a mesma para tocar e pausar: apertada na hora errada, faria o contrário
        if (c.Onde is "tocando" or "calado" && Voz.Captura.PcTocando() != (c.Onde == "tocando")) return null;
        var (vezes, teclas) = c.Teclas.StartsWith("5*") ? (5, c.Teclas[2..]) : (1, c.Teclas); var k = Acoes.LerTeclas(teclas); return new(Tr(c.Nome), [.. Enumerable.Repeat<Acao>(new Teclas(k), vezes)], c.Repete);
    }
    static Imediato? Rolagem((string Nome, int Passos, string Frases) r, nint janela)
    {
        if (janela == 0 || !GetWindowRect(janela, out var q) || q.D - q.E < 80 || q.B - q.T < 80) return null;
        return new(Tr(r.Nome), [new Rolar(new((q.E + q.D) / 2, (q.T + q.B) / 2), r.Passos)], true);
    }
    /// <summary>"ctrl shift s", "control + s", "alt mais f4": só se tudo ali for tecla, e letra sozinha não conta.</summary>
    static ushort[]? Teclado(string s)
    {
        var t = Regex.Replace(Regex.Replace(s.Trim().ToLowerInvariant(), @"\s+(?:mais|plus|más|più|e|and|плюс)\s+|\s*\+\s*", "+"), @"\s+", "+"); if (t.Length is < 2 or > 24) return null;
        try { return Acoes.LerTeclas(t); } catch (ArgumentException) { return null; }
    }

    static string Processo(nint h) { try { GetWindowThreadProcessId(h, out uint id); using var p = Process.GetProcessById((int)id); return p.ProcessName.ToLowerInvariant(); } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; } }
}
