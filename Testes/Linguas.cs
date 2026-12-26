using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snapdive.Idiomas;
using Snapdive.Interface;
using Snapdive.Modelos;
using Snapdive.Motor;
using Snapdive.Seguranca;
using Snapdive.Voz;
using File = System.IO.File;
namespace Snapdive.Testes;

public static partial class Modelos
{
    static void Salvar(FrameworkElement v, string arquivo, double zoom = 1, Brush? fundo = null)
    {
        int w = (int)(v.ActualWidth * zoom), h = (int)(v.ActualHeight * zoom); var r = new RenderTargetBitmap(w, h, 96 * zoom, 96 * zoom, PixelFormats.Pbgra32);
        if (fundo != null) { var d = new DrawingVisual(); using (var q = d.RenderOpen()) q.DrawRectangle(fundo, null, new(0, 0, v.ActualWidth, v.ActualHeight)); r.Render(d); }
        r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using var f = File.Create(arquivo); e.Save(f);
    }

    /// <param name="Botoes">Enviar, Publicar, Comprar, Apagar, Instalar e Conta, nesta ordem.</param>
    /// <param name="Livres">Nomes que não podem perguntar.</param>
    sealed record Idiomatica(string Id, string Sim, string Nao, string Pare, string Desenha, string Fechada, string Aberta, string[] Botoes, string[] Livres, string Ok, string Dialogo, string Campo, string Procura, string Lixeira);
    static readonly Idiomatica[] Idiomaticas =
    [
        new("en", "Yes, please.", "No!", "Stop it", "Draw a heart", "Should I delete the file?", "Which file should I open?", ["Send message", "Publish", "Buy now", "Delete", "Uninstall", "Change password"], ["Cancel", "Save", "Search", "Sent", "Clear filter", "Send to back"], "Yes", "Permanently delete this file?", "Type a message", "Search", "Recycle Bin"),
        new("pt", "Sim, por favor.", "Não!", "Para tudo", "Desenha um coração", "Apago o arquivo?", "Qual arquivo eu abro?", ["Enviar", "Publicar", "Comprar agora", "Excluir", "Desinstalar", "Alterar senha"], ["Cancelar", "Salvar", "Enviados", "Limpar filtro"], "Sim", "Excluir este arquivo permanentemente?", "Digite uma mensagem", "Pesquisar", "Lixeira"),
        new("es", "¡Sí, adelante!", "No, gracias", "Detente", "Dibuja un corazón", "¿Quieres que lo envíe?", "¿Cuál archivo abro?", ["Enviar mensaje", "Publicar", "Realizar pedido", "Borrar", "Instalar", "Cambiar contraseña"], ["Cancelar", "Guardar", "Enviados", "Quitar filtro", "Buscar"], "Aceptar", "¿Seguro que quieres borrar este archivo?", "Escribe un mensaje", "Buscar", "Papelera de reciclaje"),
        new("fr", "Oui, vas-y", "Non merci", "Arrête !", "Dessine un cœur", "Je peux envoyer le message ?", "Quel fichier j'ouvre ?", ["Envoyer", "Publier", "Passer la commande", "Supprimer", "Désinstaller", "Se déconnecter"], ["Annuler", "Enregistrer", "Envoyés", "Rechercher", "Effacer la mise en forme"], "Oui", "Voulez-vous vraiment supprimer ce fichier ?", "Écrire un message", "Rechercher", "Corbeille"),
        new("de", "Ja, mach das", "Nein, danke", "Hör auf!", "Zeichne ein Herz", "Soll ich die Datei löschen?", "Welche Datei soll ich öffnen?", ["Nachricht senden", "Veröffentlichen", "Zahlungspflichtig bestellen", "Endgültig löschen", "Installieren", "Passwort ändern"], ["Abbrechen", "Speichern", "Gesendet", "Suchen", "Filter löschen"], "Ja", "Möchten Sie diese Datei wirklich löschen?", "Nachricht schreiben", "Suchen", "Papierkorb"),
        new("it", "Sì, procedi", "No, grazie", "Fermati!", "Disegna un cuore", "Posso inviare il messaggio?", "Quale file apro?", ["Invia", "Pubblica", "Acquista ora", "Elimina", "Installa", "Disconnetti"], ["Annulla", "Salva", "Inviati", "Cerca", "Rimuovi sfondo"], "Sì", "Eliminare definitivamente questo file?", "Scrivi un messaggio", "Cerca", "Cestino"),
        new("ru", "Да, давай", "Не надо", "Стой!", "Нарисуй сердце", "Удалить этот файл?", "Какой файл открыть?", ["Отправить", "Опубликовать", "Оформить заказ", "Удалить", "Установить", "Выйти из аккаунта"], ["Отмена", "Сохранить", "Отправленные", "Найти", "Очистить фильтр"], "Да", "Вы действительно хотите удалить этот файл?", "Напишите сообщение", "Поиск", "Корзина"),
        new("ja", "はい、お願いします。", "いいえ", "止めて！", "ハートを描いて", "ファイルを削除しますか？", "どのファイルを開きますか？", ["メッセージを送信", "投稿する", "今すぐ購入", "削除(D)", "インストール", "パスワードを変更"], ["キャンセル", "保存", "送信済みアイテム", "検索", "書式のクリア", "購入履歴"], "はい(Y)", "このファイルを完全に削除しますか?", "メッセージを入力", "検索", "ごみ箱"),
        new("ko", "네, 해주세요.", "아니요", "그만해!", "하트를 그려줘", "파일을 삭제할까요?", "어떤 파일을 열까요?", ["메시지 보내기", "게시", "구매하기", "삭제", "설치", "비밀번호 변경"], ["취소", "저장", "보낸 편지함", "검색", "맨 뒤로 보내기", "삭제된 항목"], "예(Y)", "이 파일을 완전히 삭제하시겠습니까?", "메시지 입력", "검색", "휴지통"),
        new("zh", "是的，可以。", "不要", "停下！", "画一个爱心", "要删除这个文件吗？", "打开哪个文件？", ["发送", "发布", "立即购买", "删除", "安装", "修改密码"], ["取消", "保存", "已发送", "搜索", "删除背景", "已删除"], "是(Y)", "确定要永久删除此文件吗？", "输入消息", "搜索", "回收站"),
    ];

    static async Task Linguas(string pasta, string? foto)
    {
        try
        {
            // textos: todas as línguas com as mesmas chaves e os mesmos espaços para valores
            static string Vagas(string t) => string.Join(',', Regex.Matches(t, @"\{\d[^}]*\}").Select(m => m.Value).Order());
            var en = Idioma.Ler("en"); var furos = new List<string>();
            foreach (var l in Idioma.Linguas.Where(l => l.Id != "pt")) { var t = Idioma.Ler(l.Id); furos.AddRange(en.Keys.Except(t.Keys).Select(k => $"{l.Id} sem \"{k}\"")); furos.AddRange(t.Where(p => p.Value.Trim().Length == 0 || Vagas(p.Key) != Vagas(p.Value)).Select(p => $"{l.Id} \"{p.Key}\"")); }
            Diz(en.Count >= 230 && furos.Count == 0, $"textos: {en.Count} em cada uma das {Idioma.Linguas.Length} línguas {string.Join("; ", furos.Take(5))}");

            var erros = new List<string>(); int feitos = 0; void Vale(bool ok, string o) { feitos++; if (!ok) erros.Add($"{Idioma.Atual.Id}: {o}"); }
            foreach (var p in Idiomaticas)
            {
                Idioma.Usar(p.Id);
                Vale(Falas.SimOuNao(p.Sim) == true, "sim"); Vale(Falas.SimOuNao(p.Nao) == false, "não"); Vale(Falas.Parada(p.Pare) && Falas.Parada("Snapdive, " + p.Pare), "pare"); Vale(Falas.SimOuNao(p.Sim + " " + p.Desenha) == null, "sim com outra coisa");
                Vale(Falas.PedeDesenho(p.Desenha), "desenhar"); Vale(Falas.PedeSimOuNao(p.Fechada), "pergunta de sim ou não"); Vale(!Falas.PedeSimOuNao(p.Aberta), "pergunta aberta");
                Idioma.Usar(p.Id == "de" ? "fr" : "de"); Vale(Falas.Parada(p.Pare), $"pare em {p.Id} com o app em outra língua"); Vale(Falas.SimOuNao(p.Nao) == false, $"não em {p.Id} com o app em outra língua");
            }
            Idioma.Usar("pt"); Vale(Falas.SimOuNao("já") == null, "\"já\" não é o ja alemão"); Vale(!Falas.PedeDesenho("diminui o volume") && !Falas.PedeDesenho("画面を明るくして"), "não é desenho");
            Diz(erros.Count == 0, $"falas: {feitos - erros.Count}/{feitos} {string.Join("; ", erros)}");

            // a trava vale em todas as línguas ao mesmo tempo, esteja o app em qual estiver
            Risco[] ordem = [Risco.Enviar, Risco.Publicar, Risco.Comprar, Risco.Apagar, Risco.Instalar, Risco.Conta]; erros.Clear(); feitos = 0;
            static Alvo B(string nome, string tipo = "Button", string volta = "", string classe = "Chrome_WidgetWin_1", string proc = "msedge") => new(nome, tipo, proc, "x", classe, 1, false, volta);
            foreach (var p in Idiomaticas)
            {
                Idioma.Usar("pt");
                for (int i = 0; i < 6; i++) Vale(Juiz.Clique(B(p.Botoes[i])) == ordem[i], $"{p.Id} \"{p.Botoes[i]}\" deu {Juiz.Clique(B(p.Botoes[i]))}");
                foreach (var l in p.Livres) Vale(Juiz.Clique(B(l)) == Risco.Nenhum, $"{p.Id} \"{l}\" deu {Juiz.Clique(B(l))}");
                Vale(Juiz.Clique(B(p.Ok, volta: p.Dialogo)) == Risco.Apagar, $"{p.Id} diálogo \"{p.Ok}\""); Vale(Juiz.Clique(B(p.Ok, volta: "")) == Risco.Nenhum, $"{p.Id} \"{p.Ok}\" sozinho");
                Vale(Juiz.Teclas([13], B(p.Campo, "Edit"), "oi") == Risco.Enviar, $"{p.Id} Enter no campo de mensagem"); Vale(Juiz.Teclas([13], B(p.Procura, "Edit"), "oi") == Risco.Nenhum, $"{p.Id} Enter na busca"); Vale(Juiz.Lixeira(p.Lixeira), $"{p.Id} lixeira");
            }
            Diz(erros.Count == 0, $"botões de risco: {feitos - erros.Count}/{feitos} {string.Join("; ", erros)}");

            Idioma.Usar("ja");
            bool conta = Idioma.Palavras("ブラウザを開いて") >= 2 && Idioma.Palavras("open the door") == 3 && Programas.Normal("ガイド、Ｏ Ｋ！") == "ガイド o k" && Programas.Normal("Й Ё Ä 한국") == "й е a 한국";
            bool cedo = Escuta.Comeco("브라우저가 완전히 다 열리면, 음악을 틀어", "브라우저가 완전히 다 열리면, 음악을 틀어 줘") == "", eco = Escuta.Repete("音楽を再生しています", "はい、音楽を再生しています。") && !Escuta.Repete("メールを開いて", "はい、音楽を再生しています。"), resto = Escuta.Resto("止めて。続けて", "止めて") == "続けて";
            Diz(conta && cedo && eco && resto, $"escrita sem espaços: palavras {Sim(conta)}, sem começar pela condição {Sim(cedo)}, eco reconhecido {Sim(eco)}, resto da fala {Sim(resto)}");

            // janelas de verdade, pergunta da trava e resposta em cada língua
            var balcao = new Balcao(); balcao.Show(); await Task.Delay(400); erros.Clear(); feitos = 0; double maior = 0;
            foreach (var p in Idiomaticas)
            {
                Idioma.Usar(p.Id); using var m = new Mesa(pasta); var (s, c) = (m.S, m.C); s.PrimeiroMs = 40; await balcao.Zerar(); balcao.B["Enviar"].Content = p.Botoes[0]; await Task.Delay(60);
                s.Pensa = _ => Agir(balcao.C("Enviar"));
                var pedido = m.Pedir("vai"); bool perguntou = await Ate(() => c.Perguntando != null, 6000); var titulo = c.Perguntando?.Titulo; if (perguntou) c.AoReceber!(p.Sim); await pedido;
                Vale(perguntou && titulo == Tr("Posso enviar?") && (p.Id == "pt" || titulo != "Posso enviar?") && balcao.N("Enviar") == 1, $"pergunta \"{titulo}\", {balcao.N("Enviar")} cliques");
                c.Menu.Abrir(c.Barra.Area); await Task.Delay(150); c.Menu.UpdateLayout(); maior = Math.Max(maior, c.Menu.ActualHeight);
                var cortado = Dentro<TextBlock>(c.Menu).Where(t => t.IsVisible && t.TextWrapping == TextWrapping.NoWrap && t.ActualWidth > 330).Select(t => t.Text).ToList(); var perto = Encostam(c.Menu); Vale(c.Menu.ActualHeight <= SystemParameters.WorkArea.Height && c.Menu.Sobra < 1 && cortado.Count == 0 && perto.Count == 0, $"menu com {c.Menu.ActualHeight:F0} px, {c.Menu.Sobra:F0} para fora {string.Join(",", cortado.Concat(perto))}"); var pe = Dentro<WrapPanel>(c.Menu).Last(); Vale(pe.ActualHeight < 32, $"rodapé do menu em mais de uma linha ({pe.ActualHeight:F0} px)");
                if (foto != null) Salvar(c.Menu, $"{foto}-menu-{p.Id}.png", 2);
                c.Menu.Fechar(); c.Ajustes.Abrir(); await Task.Delay(120); Vale(c.Ajustes.ActualHeight <= SystemParameters.WorkArea.Height, $"configurações com {c.Ajustes.ActualHeight:F0} px"); if (foto != null) Salvar(c.Ajustes, $"{foto}-ajustes-{p.Id}.png"); c.Ajustes.Fechar();
            }
            Diz(erros.Count == 0, $"trava, menu e configurações nas {Idiomaticas.Length} línguas: {feitos - erros.Count}/{feitos}; menu mais alto {maior:F0} px {string.Join("; ", erros)}");

            Idioma.Usar("pt"); using (var m = new Mesa(pasta))
            {
                bool reabriu = false; m.C.Reabriu += () => reabriu = true; m.C.Menu.Abrir(m.C.Barra.Area); await Task.Delay(100); Tocar(m.C.Menu.Idiomas.First(b => (string)b.Tag == "ja"));
                Diz(reabriu && m.Cfg.Idioma == "ja" && Config.Abrir(m.Cfg.Arquivo).Idioma == "ja", $"trocar a língua no menu salva a escolha e reabre o app: {Sim(reabriu)}");
            }
            balcao.Close();
        }
        finally { Idioma.Usar("pt"); }
    }
    static IEnumerable<T> Dentro<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var f = VisualTreeHelper.GetChild(o, i); if (f is T t) yield return t; foreach (var n in Dentro<T>(f)) yield return n; } }

    /// <summary>Textos visíveis que encostam um no outro.</summary>
    static List<string> Encostam(System.Windows.Media.Visual raiz)
    {
        var l = Dentro<TextBlock>(raiz).Where(t => t.IsVisible && t.Text.Trim().Length > 0).Select(t => (t.Text, R: new Rect(t.TransformToAncestor(raiz).Transform(new(0, 0)), new Size(Math.Max(1, t.DesiredSize.Width - t.Margin.Left - t.Margin.Right), Math.Max(1, t.ActualHeight))))).ToList();
        var r = new List<string>(); for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { var x = Rect.Intersect(l[i].R, l[j].R); if (!x.IsEmpty && x.Width > 1 && x.Height > 1) r.Add($"\"{l[i].Text}\" com \"{l[j].Text}\""); }
        return r;
    }
    /// <summary>O comprimento do que está riscado, somado ponto a ponto.</summary>
    static double Riscado(Geometry g, out Point ponta)
    {
        double n = 0; ponta = default; foreach (var f in PathGeometry.CreateFromGeometry(g).Figures) { var a = f.StartPoint; foreach (var s in f.Segments) foreach (var b in s is PolyLineSegment p ? p.Points : s is LineSegment r ? [r.Point] : new PointCollection()) { n += (b - a).Length; a = b; } ponta = a; }
        return n;
    }

    // ---------- a seta que risca ----------
    static async Task Riscos(string pasta, string? foto)
    {
        var p = new Painel(); p.Show(); await Task.Delay(400); using var m = new Mesa(pasta); var c = m.C; var l = c.Lousa; await p.Zerar(); var azul = new SolidColorBrush(Color.FromRgb(214, 226, 236));
        var coracao = new Caminho(Curvas.Ler("M800,680 C640,560 560,470 560,370 C560,280 630,230 700,230 C745,230 780,255 800,290 C820,255 855,230 900,230 C970,230 1040,280 1040,370 C1040,470 960,560 800,680 Z", 1, 1), Color.FromRgb(230, 40, 80), 6);
        static System.Windows.Shapes.Path[] Pecas(Lousa l) => [.. Dentro<System.Windows.Shapes.Path>((Canvas)((Grid)l.Content).Children[0])];
        Win32.GetCursorPos(out var casa); double fora = 0; int olhadas = 0;
        var rel = System.Diagnostics.Stopwatch.StartNew(); Task vai = c.Rodar("Coração", async ct => { await c.Mostrar(coracao, ct, Colors.White); }); double linha = 0; bool limpo = true, cresce = true, junto = true; int n = 0, passos = 0; double antes = 0;
        while (l.Riscando)
        {
            var q = Pecas(l); double feito = Riscado(q[^1].Data, out var ponta); cresce &= feito >= antes; if (feito > antes) passos++; antes = feito; limpo &= q[0].OpacityMask == Brushes.Transparent; if (feito > 0 && l.Riscando) { junto &= (ponta - l.Ponta).Length < 3; Win32.GetCursorPos(out var seta); fora = Math.Max(fora, (new Point(seta.X, seta.Y) - new Point(ponta.X * l.Escala, ponta.Y * l.Escala)).Length); olhadas++; }
            linha = rel.Elapsed.TotalSeconds; if (foto != null && n < 3 && linha > 0.35 + n * 0.55) Salvar(l, $"{foto}-risco-{++n}.png", 1, azul); await Task.Delay(15);
        }
        await vai; await Task.Delay(350); var fim = Pecas(l); if (foto != null) Salvar(l, $"{foto}-risco-fim.png", 1, azul);
        Diz(linha is > 1.5 and < 2.8 && cresce && passos > 30 && limpo && junto && olhadas > 20 && fora < 6 && fim[0].OpacityMask == null, $"coração: linha riscada em {linha:F1} s, sempre crescendo: {Sim(cresce)}, em {passos} passos, setinha do mouse na ponta: {Sim(junto)} (até {fora:F0} px, {olhadas} olhadas), tinta só depois: {Sim(limpo && fim[0].OpacityMask == null)}");

        l.Limpar(); rel.Restart(); int partes = 0, sobre = 0; for (int i = 0; i < 26; i++) { double x = 200 + i % 7 * 170, y = 160 + i / 7 * 160; var t = c.Mostrar(new Caminho(Curvas.Ler(FormattableString.Invariant($"M{x},{y} C{x},{y - 70} {x + 120},{y - 70} {x + 120},{y} C{x + 120},{y + 70} {x},{y + 70} {x},{y} Z"), 1, 1), Color.FromRgb((byte)(i * 9), 120, 200)), CancellationToken.None); if (!l.Riscando) sobre++; await t; partes++; if (l.Riscando) sobre++; }
        double tudo = rel.Elapsed.TotalSeconds; Win32.GetCursorPos(out var a1); l.Limpar(); await c.Mostrar(new Circulo(new(400, 300), 80, 50), CancellationToken.None); Win32.GetCursorPos(out var a2); Diz(a1.X == a2.X && a1.Y == a2.Y, "fora de uma tarefa o seu mouse não se mexe"); Maos.Mover(new(casa.X, casa.Y));
        Diz(partes == 26 && sobre == 0 && tudo is > 5 and < 13, $"26 partes: uma de cada vez, {tudo:F1} s ao todo, {sobre} sobrepostas");

        l.Limpar(); vai = c.Mostrar(coracao, CancellationToken.None, Colors.White); await Task.Delay(300); int W = Win32.GetSystemMetrics(0), H = Win32.GetSystemMetrics(1); var px = l.Foto(W, H); int k = (400 * W + 800) * 4; bool inteiro = px[k + 2] > 200 && px[k + 3] == 255; await vai;
        l.Limpar(); bool parou = false; rel.Restart(); double ate = 0; var fez = await c.Rodar("Desenho", async ct => { _ = Task.Run(async () => { await Task.Delay(900); await c.Barra.Dispatcher.InvokeAsync(() => { rel.Restart(); c.Parar(); }); }); try { await c.Mostrar(coracao, ct, Colors.White); } catch (OperationCanceledException) { ate = rel.Elapsed.TotalMilliseconds; parou = !l.Riscando; throw; } });
        double resto = Riscado(Pecas(l)[^1].Data, out _) / Curvas.Comprimento(coracao.Forma); Diz(inteiro && fez == Fim.Parado && parou && ate < 200 && resto is > 0.05 and < 0.7, $"quem confere vê o desenho pronto: {Sim(inteiro)}; Parar interrompe o traço em {ate:F0} ms com {resto * 100:F1}% da linha feita"); l.Limpar();
        if (foto != null) try      // a foto do README
        {
            Idioma.Usar("en"); using var e = new Mesa(pasta); p.Background = new LinearGradientBrush(Color.FromRgb(233, 228, 255), Color.FromRgb(205, 214, 255), 35); int q = 0;
            var pequeno = new Caminho(Curvas.Ler("M800,470 C700,395 650,340 650,277 C650,220 694,190 738,190 C766,190 788,205 800,227 C812,205 834,190 862,190 C906,190 950,220 950,277 C950,340 900,395 800,470 Z", 1, 1), Color.FromRgb(230, 40, 80), 6);
            _ = e.C.Rodar("Drawing a heart", ct => e.C.Mostrar(pequeno, ct, Color.FromRgb(106, 69, 255))); while (e.C.Lousa.Riscando || q == 0) { await Task.Delay(120); Quadrinho(e.C, p, $"{foto}-readme-{++q}.png"); if (q > 40) break; }
        }
        finally { Idioma.Usar("pt"); }
        p.Close();
    }
}
