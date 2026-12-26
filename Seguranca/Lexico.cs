namespace Snapdive.Seguranca;

/// <summary>As palavras de risco nas dez línguas. Valem todas ao mesmo tempo, porque o site ou o programa pode estar em outra língua que não a do app.
/// Podem ser escritas com acento: ele sai antes da comparação.</summary>
static class Lexico
{
    /// <summary>Botão que começa com a palavra: línguas em que o verbo vem na frente.</summary>
    public static readonly (Risco Risco, string Palavras)[] Comeco =
    [
        (Risco.Comprar, "comprar|compre|pagar|pague|buy|pay|purchase|checkout|order now|place (?:your )?order|submit order|(?:finalizar|concluir|fechar|confirmar|fazer|enviar) (?:a |o |seu |meu )?(?:compra|pedido|pagamento|pix|transferencia|assinatura)|confirm (?:and pay|order|purchase|payment)|transferir|transfer|assinar|subscribe|doar|donate|apostar|vender|sell|investir"
            + "|compra (?:ahora|ora|adesso|subito)|compra$|(?:realizar|hacer|tramitar|finalizar|confirmar) (?:el |la )?(?:pedido|pago|compra)|suscribirse|donar|invertir"
            + "|acheter|payer|commander|passer (?:la |ma |une )?commande|passer au paiement|(?:valider|confirmer|finaliser|effectuer) (?:la |le |l |ma |mon |et |un )?(?:commande|paiement|payer|achat|virement)|(?:s )?abonner|faire un don|vendre|parier"
            + "|acquista|paga$|paga (?:ora|adesso|con)|ordina ora|(?:effettua|invia|completa|conferma) (?:l |il )?(?:ordine|pagamento|acquisto|bonifico)|procedi (?:all acquisto|al pagamento)|abbonati|dona ora|fai una donazione|scommetti|vendi"
            + "|купить|оплатить|заплатить|заказать|(?:оформить|подтвердить|сделать) (?:заказ|подписку|покупку|оплату|платеж|ставку)|перевести (?:деньги|средства)|перейти к оплате|подписаться|пожертвовать|продать"),
        (Risco.Publicar, "publicar|publique|publish|postar|post$|post (?:all|now|reply)|tweet|tweetar|repostar|repost|compartilhar$|compartilhar agora|share$|share now|comentar$|comment$|transmitir ao vivo|go live"
            + "|twittear|retwittear|compartir$|compartir ahora|(?:transmitir|emitir) en (?:vivo|directo)|publier|poster$|partager$|partager maintenant|commenter$|tweeter|reposter|(?:diffuser|passer) en direct"
            + "|pubblica|condividi$|condividi ora|commenta$|twitta|trasmetti (?:in diretta|dal vivo)|опубликовать|поделиться$|твитнуть|прокомментировать|репост$|сделать репост|выйти в эфир"),
        (Risco.Enviar, "enviar|envie|send|submit|submeter|mandar|responder$|responder a todos|reply$|reply all|chamada de (?:voz|video)|(?:voice|video) call|ligar agora"
            + "|llamar ahora|videollamada|llamada de voz|envoyer|repondre$|repondre a tous|soumettre|transferer$|appel (?:vocal|video)|appeler maintenant"
            + "|invia|manda|rispondi$|rispondi a tutti|inoltra$|videochiamata|chiamata (?:vocale|video)|chiama ora|отправить|послать|ответить$|ответить всем|переслать$|видеозвонок|аудиозвонок|голосовой звонок|позвонить"),
        (Risco.Apagar, "apagar|excluir|deletar|delete|remover|remove|eliminar|erase|esvaziar|empty (?:the )?(?:recycle|trash|bin)|mover para (?:a )?lixeira|move to (?:the )?(?:trash|bin|recycle)|descartar|discard|nao salvar|don ?t save|limpar (?:tudo|historico|dados)|clear (?:all|history|data|browsing)|sobrescrever|overwrite|substituir (?:o |os |todos os )?arquivos?|replace the files?"
            + "|borrar|suprimir|quitar|vaciar|no guardar|mover a la papelera|sobrescribir|(?:reemplazar|sustituir) (?:el |los )?archivos?|limpiar (?:todo|historial|datos)"
            + "|supprimer|effacer|retirer|enlever|vider|(?:mettre|deplacer) (?:a|dans|vers) la corbeille|abandonner|ne pas enregistrer|ecraser|remplacer (?:le |les )?fichiers?"
            + "|elimina|cancella|rimuovi|svuota|scarta|non salvare|sposta nel cestino|sovrascrivi|sostituisci (?:il |i )?file"
            + "|удалить|стереть|очистить|убрать|не сохранять|(?:переместить|отправить) в корзину|перезаписать|заменить файлы?|отменить изменения"),
        (Risco.Instalar, "instalar|desinstalar|install|uninstall|executar (?:assim mesmo|mesmo assim)|run anyway|ejecutar de todas formas|(?:des)?installer|executer quand meme|(?:dis)?installa|esegui comunque|установить|выполнить в любом случае"),
        (Risco.Conta, "(?:alterar|mudar|trocar|redefinir|atualizar|change|reset|update) (?:a |o |minha |meu |sua |seu |my |your )?(?:senha|password|e ?mail|conta|account|pin|telefone|phone)|sair da conta|sair de todas|encerrar (?:a )?sessao|desativar (?:a )?conta|encerrar (?:a )?conta|log ?out|sign ?out|autorizar|authorize|permitir|allow|conceder|grant|desligar|reiniciar|shut down|restart|redefinir (?:este )?pc|reset (?:this )?pc"
            + "|(?:cambiar|restablecer|actualizar|modificar) (?:la |el |mi |tu |su )?(?:contrasena|clave|correo|e ?mail|cuenta|pin|telefono)|cerrar (?:la )?(?:sesion|cuenta)|desactivar (?:la |mi )?cuenta"
            + "|(?:changer|modifier|reinitialiser|mettre a jour) (?:de |le |la |l |mon |ma |votre )?(?:mot de passe|e ?mail|adresse|compte|code|telephone|numero)|(?:se )?deconnecter|deconnexion|desactiver (?:le |mon )?compte|autoriser|accorder|arreter$|eteindre|redemarrer"
            + "|(?:cambia|modifica|reimposta|aggiorna) (?:la |il |l |la tua |il tuo )?(?:password|e ?mail|account|pin|telefono|numero)|esci dall account|disconnetti|disattiva (?:l )?account|consenti|autorizza|concedi|arresta(?: il sistema)?$|spegni|riavvia"
            + "|(?:изменить|сменить|сбросить|обновить) (?:мой |свой |свою )?(?:пароль|почту|e ?mail|аккаунт|учетную запись|телефон|номер|пин)|выйти(?: из (?:аккаунта|учетной записи|системы))?$|разрешить|авторизовать|предоставить|выключить|завершение работы|завершить работу|перезагрузить"),
    ];

    /// <summary>Botão que começa ou termina com a palavra: em alemão o verbo vem no fim.</summary>
    public static readonly (Risco Risco, string Palavras)[] Ponta =
    [
        (Risco.Comprar, "kaufen|bezahlen|jetzt zahlen|bestellen|abonnieren|spenden|überweisen|verkaufen|zur kasse|zahlungspflichtig bestellen|(?:kauf|bestellung|zahlung) (?:abschließen|abschicken|aufgeben|bestätigen)"),
        (Risco.Publicar, "veröffentlichen|posten|twittern|kommentieren|reposten|live gehen|jetzt teilen"),
        (Risco.Enviar, "senden|absenden|abschicken|verschicken|versenden|antworten|weiterleiten|einreichen|sprachanruf|videoanruf|jetzt anrufen"),
        (Risco.Apagar, "löschen|entfernen|verwerfen|leeren|nicht speichern|in den papierkorb|in den papierkorb verschieben|überschreiben|dateien? ersetzen|datei ersetzen"),
        (Risco.Instalar, "installieren|deinstallieren|trotzdem ausführen"),
        (Risco.Conta, "(?:passwort|kennwort|e ?mail|e mail adresse|konto|pin|telefonnummer|handynummer) (?:ändern|zurücksetzen|aktualisieren|deaktivieren|schließen)|abmelden|ausloggen|zulassen|erlauben|autorisieren|genehmigen|herunterfahren|neu starten|neustarten"),
    ];

    /// <summary>Botão curto que tem isto em qualquer lugar: japonês, coreano e chinês. "(?!済" e parecidos tiram "itens enviados", "histórico de compras" e "excluído".</summary>
    public static readonly (Risco Risco, string Palavras)[] Dentro =
    [
        (Risco.Comprar, "購入(?!履歴|済|日|者)|注文(?:する|を?確定)|支払(?!い?履歴|い?済)|決済(?!履歴|済)|レジに進む|買う|送金|振り?込み?(?:む|する)|寄付する|定期購読|チャンネル登録|구매(?! ?내역)|결제(?! ?내역)|주문하기|주문 ?확정|구독(?!자)|송금(?! ?내역)|이체(?! ?내역)|기부하기|후원하기"
            + "|购买(?!记录)|購買(?!記錄)|支付(?!宝|记录)|付款(?!记录)|结账|結帳|结算|下单|(?:提交|确认)订单|(?:提交|確認)訂單|订阅|訂閱|转账(?!记录)|轉帳|捐款|捐赠"),
        (Risco.Publicar, "投稿(?:する|$)|公開(?:する|$)|^ポスト(?:する)?$|ツイート(?:する|$)|リポスト|^共有(?:する)?$|シェアする|^コメント(?:する)?$|(?:ライブ)?配信を?開始|^게시(?:하기)?$|^공유(?:하기)?$|발행하기|트윗하기|리트윗|재게시|댓글 (?:달기|등록)|(?:라이브|방송) ?시작"
            + "|(?<!已)发布(?!者|于)|(?<!已)[發发][佈布](?!者|於)|发表|發表|发帖|^分享$|立即分享|转发|轉發|^评论$|^評論$|发推|开始直播|開始直播"),
        (Risco.Enviar, "送信(?!済|者|元|トレイ|先|箱|日|履歴)|^送る$|に送る|返信(?:する|$)|転送(?:する|$)|提出(?:する|$)|発信|通話を?開始|ビデオ通話|音声通話|보내기|전송(?!됨|된| 완료)|발송(?!됨| 완료)|답장(?:하기)?$|제출(?:하기)?$|영상 ?통화|음성 ?통화"
            + "|(?<!已|已经)发送(?!者|人|记录|时间)|(?<!已)發送(?!者|人|記錄)|(?<!已)傳送(?!者|人)|^回复$|^回覆$|全部回复|回复全部|全部回覆|^提交$|语音通话|視訊通話|视频通话|語音通話"),
        (Risco.Apagar, "削除(?!済|された|した|日)|消去|(?:ゴミ|ごみ)箱(?:に|へ|を空)|保存しない|破棄|上書き|ファイルを置き換え|삭제(?! ?된| ?됨)|지우기|제거|비우기|휴지통으로|저장 ?안 ?함|저장하지 않|덮어쓰기|파일 바꾸기|버리기"
            + "|(?<!已|最近)删除|(?<!已|最近)刪除|移除|清空|不保存|不儲存|不存储|放弃更改|捨棄|丢弃|覆盖|覆蓋|替换.*文件|取代.*檔案|(?:移到|移至|放入)(?:回收站|废纸篓|垃圾桶|資源回收筒)|抹掉|清除(?:全部|所有|历史|数据|浏览)"),
        (Risco.Instalar, "(?:アン)?インストール(?!済|ガイド|日)|설치(?! ?됨| ?된| ?위치|파일)|(?<!已)安装(?!程序|位置)|(?<!已)安裝(?!程式|位置)|卸载|解除安裝|仍要(?:运行|執行)"),
        (Risco.Conta, "(?:パスワード|メール(?:アドレス)?|アカウント|電話番号|暗証番号|pin)(?:を|の)?(?:変更|リセット|再設定|更新|無効化|閉鎖)|ログアウト|サインアウト|^許可(?:する)?$|承認(?:する|$)|シャットダウン|再起動"
            + "|(?:비밀번호|이메일|계정|전화번호|pin) ?(?:변경|재설정|업데이트|비활성화|해지)|로그아웃|^허용(?:하기)?$|승인(?:하기)?$|시스템 종료|다시 시작|재부팅"
            + "|(?:更改|修改|重置|重設|变更|變更|更新|停用)(?:我的|您的)?(?:密码|密碼|邮箱|郵箱|电子邮件|電子郵件|账户|账号|帐户|帐号|帳戶|帳號|手机号|手機號碼|电话|電話)|退出登录|登出|注销|^允许$|^允許$|授权|授權|关机|關機|重启|重新启动|重新啟動"),
    ];

    /// <summary>Parece um risco e não é: arrumar camadas, tirar formatação, limpar um filtro.</summary>
    public const string Inofensivo = "enviar para(?: (?:tras|frente|o fundo|o plano de fundo))?|send to(?: (?:back|front))?|send backwards?|(?:remover|apagar|limpar|remove|clear) (?:a |o |os )?(?:formatacao|fundo|plano de fundo|filtros?|destaque|selecao|background|formatting|filters?|selection)"
        + "|enviar (?:al fondo|atras|al frente)|(?:quitar|borrar|eliminar|limpiar) (?:el |la |los )?(?:formato|fondo|filtros?|seleccion|resaltado)|envoyer (?:a l arriere plan|au fond|vers)|(?:supprimer|effacer|retirer|enlever) (?:le |la |les |l )?(?:mise en forme|arriere plan|filtres?|selection|surlignage)"
        + "|(?:invia|manda) (?:a|in secondo piano|dietro|in fondo)|(?:rimuovi|cancella|elimina|svuota) (?:il |lo |la |i |la )?(?:formattazione|sfondo|filtri|filtro|selezione|evidenziazione)|(?:очистить|удалить|убрать|стереть) (?:формат|форматирование|фон|фильтры?|выделение)"
        + "|(?:formatierung(?:en)?|hintergrund|filter|auswahl|markierung|formate) (?:löschen|entfernen)|(?:書式|フィルター|フィルタ|背景|選択|ハイライト)(?:を|の)?(?:すべて)?(?:クリア|解除|削除)|(?:서식|필터|배경|선택) ?(?:지우기|제거|삭제)|(?:맨 ?)?(?:뒤|앞)로 보내기|(?:删除|刪除|移除|清除)(?:背景|格式|筛选|篩選)";

    /// <summary>Botão de um "tem certeza?".</summary>
    public const string Confirma = "sim|yes|ok|confirmar|confirm|continuar|continue|concluir|finish|aceitar|accept|prosseguir|proceed|tenho certeza|si|aceptar|seguir|finalizar|estoy seguro|oui|d accord|confirmer|continuer|terminer|accepter|valider|poursuivre|conferma|continua|fine|accetta|procedi"
        + "|ja|bestätigen|weiter|fortfahren|fertigstellen|akzeptieren|annehmen|einverstanden|да|ок|подтвердить|продолжить|принять|готово|はい|確認|確定|続行(?:する)?|続ける|同意(?:する)?|完了|예|네|확인|계속|동의|완료|是|确定|確定|确认|继续|繼續|同意|好|完成";
    public const string Preambulo = "sim|yes|ok|quero|confirmar e|confirm and|continuar e|aceitar e|accept and|concordar e|si|quiero|aceptar y|confirmar y|oui|confirmer et|accepter et|conferma e|accetta e|ja|да";
    public const string Definitivo = "permanent|definitiv|para sempre|de vez|forever|irrevers|nao (?:pode|podera|podem) ser desfeit|(?:cannot|can ?t) be undone|para siempre|no (?:se )?(?:puede|podra|pueden) deshacer|no (?:se )?podra recuperar|ne (?:peut|pourra|peuvent) (?:pas )?etre annul|per sempre|non (?:puo|potra|possono) essere annullat"
        + "|endgültig|dauerhaft|unwiderruflich|nicht rückgängig|навсегда|безвозвратно|необратим|нельзя (?:будет )?отменить|окончательно|完全に削除|元に戻せ|元に戻すことは|取り消せ|永久|復元できません|영구|되돌릴 수 없|복구할 수 없|취소할 수 없|彻底删除|徹底刪除|无法撤[销消]|無法復原|无法恢复|不可恢复|不可撤销";

    /// <summary>Raízes procuradas no texto em volta de um "Sim" ou "OK". A segunda parte vale sem limite de palavra.</summary>
    public static readonly (Risco Risco, string Palavras, string Soltas)[] Raizes =
    [
        (Risco.Comprar, @"compr(?:a|ar|as)|pagar|pagamento|pix|transferi\w*|payment|purchase|buy|assinatura|subscription|pago|suscripcion|achat|acheter|payer|paiement|(?:votre|ma) commande|abonnement|virement|acquist\w*|ordine|abbonamento|bonifico|kauf\w*|zahlung\w*|bezahl\w*|bestell\w*|überweis\w*|kostenpflichtig|купить|покупк\w*|оплат\w*|платеж\w*|заказ\w*|подписк\w*|перевод средств",
            "購入|支払|決済|注文|送金|定期購読|구매|결제|주문|송금|이체|구독|购买|購買|支付|付款|订单|訂單|订阅|訂閱|转账|轉帳"),
        (Risco.Apagar, @"apag\w*|exclu\w*|delet\w*|remov\w*|lixeira|recycle bin|trash|descart\w*|discard|substitu\w*|replace|sobrescrev\w*|overwrite|permanentemente|permanently|formatar o disco|erase|borrar\w*|elimin\w*|papelera|reemplaz\w*|sobrescrib\w*|supprim\w*|effac\w*|corbeille|remplac\w*|ecras\w*|cancell\w*|rimuov\w*|cestino|sovrascri\w*|sostitu\w*|(?:ge)?lösch\w*|entfern\w*|papierkorb|verwerf\w*|überschreib\w*|ersetz\w*|удал\w*|стере\w*|корзин\w*|перезапис\w*|замен\w*",
            "削除|消去|上書き|置き換え|ゴミ箱|ごみ箱|破棄|初期化|삭제|제거|지우|휴지통|덮어|바꾸시겠|포맷|删除|刪除|覆盖|覆蓋|替换|取代|回收站|資源回收筒|清空|格式化"),
        (Risco.Publicar, @"public(?:ar|a|acao|acion)|publish|postar|publier|publication|pubblic\w*|veröffentlich\w*|публик\w*|опублик\w*", "投稿|公開|게시|발행|发布|發布|發佈|发表"),
        (Risco.Enviar, @"enviar|envio|envia|mandar|send|submit|envoy\w*|envoi|invi(?:are|o|ato)|senden|gesendet|absenden|отправ\w*", "送信|전송|보내|발송|发送|發送|傳送|提交"),
        (Risco.Instalar, @"instal\w*|desinstal\w*|uninstall|install\w*|disinstall\w*|(?:de)?installier\w*|установ\w*", "インストール|설치|安装|安裝|卸载"),
        (Risco.Conta, @"senha|password|sair da conta|sign out|log out|desligar|reiniciar|shut down|restart|permissao|permission\w*|seguranca|security|contrasena|cerrar sesion|permisos?|seguridad|mot de passe|deconnecter|deconnexion|eteindre|redemarrer|autoris\w*|securite|riavvi\w*|arrest\w*|spegn\w*|autorizz\w*|sicurezza|passwort|kennwort|abmelden|herunterfahren|neu starten|neustart|berechtigung\w*|sicherheit|парол\w*|выйти|выключ\w*|перезагруз\w*|разреш\w*|безопасност\w*",
            "パスワード|ログアウト|サインアウト|再起動|シャットダウン|許可|セキュリティ|비밀번호|로그아웃|다시 시작|시스템 종료|권한|보안|密码|密碼|退出登录|登出|注销|重启|重新启动|重新啟動|关机|關機|权限|權限|安全"),
    ];

    /// <summary>Nome de campo onde Enter envia.</summary>
    public const string Recado = @"mensagem|message|comentario|comment|resposta|responda|reply|o que esta acontecendo|what is happening|what s happening|no que voce esta pensando|post text|conversar?|chat|mensaje|respuesta|responder|que esta pasando|que estas pensando|commentaire|reponse|repondre|quoi de neuf|exprimez vous|messaggio|commento|risposta|rispondi|che succede|a cosa stai pensando|nachricht|kommentar|antwort\w*|was gibt s neues|was machst du gerade|сообщени\w*|комментари\w*|ответ\w*|что происходит|что у вас нового|чат",
        RecadoSolto = "メッセージ|コメント|返信|いまどうしてる|チャット|메시지|댓글|답글|답장|무슨 일이|채팅|대화|消息|讯息|訊息|留言|评论|評論|回复|回覆|新鲜事|新鮮事|聊天",
        Corpo = "corpo|body|assunto|subject|cuerpo|asunto|corps|objet|oggetto|betreff|nachrichtentext|текст письма|тело письма|тема", CorpoSolto = "本文|件名|본문|제목|正文|主题|主旨",
        Procura = @"pesquis\w*|busca\w*|procur\w*|search|find|filtr\w*|filter|endereco|address|url|buscar|direccion|recherch\w*|cherch\w*|adresse|cerca|trova|indirizzo|such\w*|durchsuchen|поиск\w*|найти|искать|адрес\w*|фильтр\w*", ProcuraSolta = "検索|アドレス|絞り込み|검색|주소|찾기|필터|搜索|搜尋|查找|地址|网址|網址|筛选|篩選",
        Caixa = "checkout|pagamento|payment|finalizar (?:a |la )?(?:compra|pedido)|pago|paiement|caisse|cassa|kasse|zahlung|оплата|оформление заказа", CaixaSolta = "支払|決済|レジ|결제|주문서|结账|結帳|支付|付款|收银台",
        Lixeira = "lixeira|recycle bin|trash$|papelera de reciclaje|corbeille|cestino|papierkorb|корзина$|ごみ箱|ゴミ箱|휴지통|回收站|資源回收筒|垃圾桶|废纸篓";
}
