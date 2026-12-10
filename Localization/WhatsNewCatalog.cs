using System.Text;

namespace Cueway.Localization;

internal enum WhatsNewCategory
{
    General = 0,
    Added = 1,
    Improved = 2,
    Fixed = 3
}

internal sealed record WhatsNewItem(WhatsNewCategory Category, string Text);

internal sealed record WhatsNewRelease(
    string Version,
    WhatsNewItem[] Items,
    string? ReleaseUrl = null,
    bool IsFromGitHub = false);

internal static class WhatsNewCatalog
{
    public const string CatalogVersion = "1.7.1";
    private const int MaxDisplayItems = 8;

    public static WhatsNewRelease? ParseFromGitHubMarkdown(string version, string markdownBody, string? htmlUrl = null)
    {
        if (string.IsNullOrWhiteSpace(markdownBody))
            return null;

        var items = new List<WhatsNewItem>(MaxDisplayItems);
        WhatsNewCategory currentCategory = WhatsNewCategory.General;

        using var reader = new StringReader(markdownBody);
        string? rawLine;
        while ((rawLine = reader.ReadLine()) != null)
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            if (line.StartsWith('#'))
            {
                string heading = line.TrimStart('#', ' ', '\t').ToLowerInvariant();
                currentCategory = ClassifyHeading(heading);
                continue;
            }

            if (line.StartsWith("- ", StringComparison.Ordinal) ||
                line.StartsWith("* ", StringComparison.Ordinal) ||
                line.StartsWith("• ", StringComparison.Ordinal))
            {
                string cleaned = CleanInlineMarkdown(line[2..]);
                if (cleaned.Length == 0)
                    continue;

                items.Add(new WhatsNewItem(currentCategory, cleaned));
                if (items.Count >= MaxDisplayItems)
                    break;
            }
        }

        if (items.Count == 0)
            return null;

        return new WhatsNewRelease(version, [.. items], htmlUrl, IsFromGitHub: true);
    }

    public static WhatsNewRelease? TryGetExactVersion(string version)
    {
        string ver = version.Trim().TrimStart('v', 'V');
        if (!string.Equals(ver, CatalogVersion, StringComparison.OrdinalIgnoreCase))
            return null;

        return new WhatsNewRelease(
            ver,
            [
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Masaüstü medya uygulamalarında odak çalmadan sonraki ve önceki bölüm veya içerik geçişi desteği eklendi.",
                        "Added background next and previous episode or track switching for desktop media apps without stealing focus.",
                        "为桌面媒体应用新增了不抢占焦点的下一集/上一集或曲目切换支持。",
                        "Se añadió el cambio al siguiente y anterior episodio o contenido en aplicaciones de escritorio sin robar el foco.",
                        "Добавлено переключение на следующий и предыдущий эпизод или трек в настольных медиаприложениях без перехвата фокуса.",
                        "Unterstützung für den Wechsel zur nächsten und vorherigen Folge oder Spur in Desktop-Medien-Apps ohne Fokusverlust hinzugefügt.",
                        "Ajout du passage à l'épisode ou au contenu suivant et précédent dans les applications de bureau sans voler le focus.",
                        "デスクトップメディアアプリでフォーカスを奪わずに次・前のエピソードやコンテンツへ切り替える機能を追加しました。",
                        "데스크톱 미디어 앱에서 포커스를 뺏지 않고 다음 및 이전 에피소드나 콘텐츠로 전환하는 기능을 추가했습니다。",
                        "Adicionado suporte para alternar para o próximo e anterior episódio ou conteúdo em aplicativos de desktop sem roubar o foco.",
                        "Aggiunto il passaggio all'episodio o contenuto successivo e precedente nelle app desktop senza rubare il focus.",
                        "Dodano przełączanie na następny i poprzedni odcinek lub materiał w aplikacjach desktopowych bez przejmowania fokusu.",
                        "Lisättiin tuki seuraavaan ja edelliseen jaksoon tai sisältöön siirtymiselle työpöytäsovelluksissa viemättä kohdistusta.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Tarayıcı eklentisi v1.3.0 ile daha fazla video ve dizi oynatıcısında sonraki ve önceki içerik geçişi desteği eklendi.",
                        "Expanded next and previous playback switching across more web video and series players with Cueway Companion v1.3.0.",
                        "通过 Cueway Companion v1.3.0 扩展了更多网页视频与剧集播放器的下一个/上一个切换支持。",
                        "Se amplió el cambio a siguiente y anterior en más reproductores web de vídeo y series con Cueway Companion v1.3.0.",
                        "Расширена поддержка переключения на следующий и предыдущий контент в веб-плеерах с Cueway Companion v1.3.0.",
                        "Nächster/Vorheriger-Wechsel in weiteren Web-Video- und Serienplayern mit Cueway Companion v1.3.0 erweitert.",
                        "Extension du passage au contenu suivant et précédent sur davantage de lecteurs vidéo web avec Cueway Companion v1.3.0.",
                        "Cueway Companion v1.3.0 により、より多くのウェブ動画・シリーズプレイヤーで次・前切り替えに対応しました。",
                        "Cueway Companion v1.3.0으로 더 많은 웹 동영상 및 시리즈 플레이어에서 다음/이전 전환을 지원합니다.",
                        "Expandida a alternância de próximo e anterior em mais players de vídeo e séries da web com o Cueway Companion v1.3.0.",
                        "Esteso il passaggio a successivo e precedente su più player video e serie web con Cueway Companion v1.3.0.",
                        "Rozszerzono przełączanie na następny i poprzedni materiał w większej liczbie odtwarzaczy wideo dzięki Cueway Companion v1.3.0.",
                        "Laajennettiin seuraava/edellinen-vaihtoa useampiin verkkovideo- ja sarjasoittimiin Cueway Companion v1.3.0:ssa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Öncelikli uygulama duraklatılmışken sonraki ve önceki geçiş kısayolları o an aktif oynatılan medyaya yönlendirilecek şekilde güncellendi.",
                        "Updated next and previous shortcuts to target the currently playing media when the top-priority app is paused.",
                        "当最高优先级应用处于暂停状态时，下一首/上一首快捷键现会自动作用于当前正在播放的媒体。",
                        "Los atajos de siguiente y anterior ahora se dirigen al contenido en reproducción activa cuando la aplicación prioritaria está en pausa.",
                        "Когда приоритетное приложение на паузе, сочетания следующего и предыдущего трека теперь направляются к текущему активному воспроизведению.",
                        "Kürzel für Nächster und Vorheriger werden nun an das aktiv laufende Medium gesendet, wenn die priorisierte App pausiert ist.",
                        "Les raccourcis suivant et précédent ciblent désormais le média en cours de lecture lorsque l'application prioritaire est en pause.",
                        "最優先アプリが一時停止中の場合、次へ・前へショートカットが現在再生中のメディアへ送られるよう改善しました。",
                        "최우선 앱이 일시 정지된 상태에서는 다음 및 이전 단축키가 현재 재생 중인 미디어로 전달되도록 개선했습니다.",
                        "Atalhos de próximo e anterior agora são direcionados à mídia em reprodução ativa quando o aplicativo prioritário está pausado.",
                        "Le scorciatoie successivo e precedente ora controllano il contenuto in riproduzione attiva quando l'app prioritaria è in pausa.",
                        "Skróty następny i poprzedni kierują teraz do aktualnie odtwarzanego materiału, gdy aplikacja priorytetowa jest wstrzymana.",
                        "Seuraava- ja edellinen-pikanäppäimet ohjataan nyt aktiivisesti toistettavaan mediaan, kun ensisijainen sovellus on keskeytetty.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Bazı masaüstü uygulamalarında sonraki geçiş kısayolunun yanlış öğeyi tetikleyerek sayfadan çıkmasına yol açan sorun giderildi.",
                        "Fixed an issue where the next shortcut could trigger an unrelated navigation item in certain desktop apps.",
                        "修复了部分桌面应用中切换下一项快捷键可能误触无关导航元素的问题。",
                        "Se corrigió un problema por el que el atajo siguiente podía activar un elemento incorrecto en ciertas aplicaciones de escritorio.",
                        "Исправлена ошибка, из-за которой команда перехода вперёд могла нажимать посторонний элемент навигации в некоторых настольных приложениях.",
                        "Behoben: In manchen Desktop-Apps konnte das Weiter-Kürzel versehentlich ein falsches Navigationselement auslösen.",
                        "Correction d'un problème où le raccourci suivant pouvait déclencher un élément de navigation inapproprié dans certaines applications de bureau.",
                        "一部のデスクトップアプリで「次へ」ショートカットが誤った要素を押して画面が戻る問題を修正しました。",
                        "일부 데스크톱 앱에서 다음 전환 단축키가 잘못된 요소를 눌러 화면에서 나가던 문제를 수정했습니다.",
                        "Corrigido um problema em que o atalho de avançar podia acionar um elemento incorreto em alguns aplicativos de desktop.",
                        "Risolto un problema per cui la scorciatoia successivo poteva attivare un elemento errato in alcune app desktop.",
                        "Naprawiono błąd, przez który skrót następny mógł uruchamiać niewłaściwy element w niektórych aplikacjach desktopowych.",
                        "Korjattiin ongelma, jossa seuraava-pikanäppäin saattoi käynnistää väärän kohteen tietyissä työpöytäsovelluksissa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Otomatik gizlenen tarayıcı oynatıcı çubuklarında sonraki ve önceki geçiş butonlarının yanıt vermemesi düzeltildi.",
                        "Fixed next and previous controls failing to respond when web player control bars are auto-hidden.",
                        "修复了网页播放器控制栏自动隐藏时下一项和上一项按钮无响应的问题。",
                        "Se corrigió la falta de respuesta de los controles siguiente y anterior cuando la barra del reproductor web se oculta automáticamente.",
                        "Исправлена проблема, при которой кнопки переключения не срабатывали при автоскрытии панели веб-плеера.",
                        "Behoben: Weiter- und Zurück-Steuerung reagierte nicht, wenn die Steuerleiste eines Web-Players automatisch ausgeblendet war.",
                        "Correction de l'absence de réponse des commandes suivant et précédent lorsque la barre du lecteur web est masquée automatiquement.",
                        "ウェブプレイヤーのコントロールバーが自動非表示の状態で次へ・前へ操作が反応しない問題を修正しました。",
                        "웹 플레이어 컨트롤 바가 자동 숨김 상태일 때 다음 및 이전 버튼이 반응하지 않던 문제를 수정했습니다.",
                        "Corrigido o problema em que os controles de próximo e anterior não respondiam com a barra do player web oculta automaticamente.",
                        "Risolto il problema per cui i controlli successivo e precedente non rispondevano con la barra del player web nascosta automaticamente.",
                        "Naprawiono brak reakcji przycisków następny i poprzedni, gdy pasek odtwarzacza w przeglądarce jest automatycznie ukryty.",
                        "Korjattiin ongelma, jossa seuraava- ja edellinen-painikkeet eivät vastanneet verkkosoittimen ohjauspalkin ollessa piilotettuna."))
            ],
            $"https://github.com/mr-glemsi/Cueway/releases/tag/v{ver}",
            IsFromGitHub: false);
    }

    public static WhatsNewRelease GetFallbackForVersion(string version)
    {
        var exact = TryGetExactVersion(version);
        if (exact != null)
            return exact;

        string ver = version.Trim().TrimStart('v', 'V');
        return new WhatsNewRelease(
            ver,
            [
                new WhatsNewItem(
                    WhatsNewCategory.General,
                    Strings.Tr(
                        "Bu sürümün detayları için aşağıdaki bağlantıdan GitHub sürüm notlarını inceleyebilirsiniz.",
                        "Open the GitHub release page below to view the full notes for this version.",
                        "请点击下方链接前往 GitHub 发布页查看此版本的完整更新说明。",
                        "Abre la página de lanzamiento de GitHub abajo para ver las notas completas de esta versión.",
                        "Откройте страницу релиза на GitHub ниже, чтобы посмотреть полный список изменений этой версии.",
                        "Öffnen Sie unten die GitHub-Release-Seite, um die vollständigen Hinweise zu dieser Version anzuzeigen.",
                        "Ouvrez la page de publication GitHub ci-dessous pour consulter les notes complètes de cette version.",
                        "このバージョンの詳細な変更内容は下の GitHub リリースページでご確認ください。",
                        "이 버전의 자세한 변경 사항은 아래 GitHub 릴리스 페이지에서 확인하세요.",
                        "Abra a página de lançamento no GitHub abaixo para ver as notas completas desta versão.",
                        "Apri la pagina della release su GitHub qui sotto per leggere le note complete di questa versione.",
                        "Otwórz stronę wydania w serwisie GitHub poniżej, aby zobaczyć pełne informacje o tej wersji.",
                        "Avaa alla oleva GitHub-julkaisusivu nähdäksesi tämän version tarkat julkaisutiedot."))
            ],
            $"https://github.com/mr-glemsi/Cueway/releases/tag/v{ver}",
            IsFromGitHub: false);
    }

    private static WhatsNewCategory ClassifyHeading(string headingLower)
    {
        if (headingLower.Contains("add", StringComparison.Ordinal) ||
            headingLower.Contains("new", StringComparison.Ordinal) ||
            headingLower.Contains("feature", StringComparison.Ordinal) ||
            headingLower.Contains("yeni", StringComparison.Ordinal))
            return WhatsNewCategory.Added;

        if (headingLower.Contains("fix", StringComparison.Ordinal) ||
            headingLower.Contains("bug", StringComparison.Ordinal) ||
            headingLower.Contains("düzelt", StringComparison.Ordinal))
            return WhatsNewCategory.Fixed;

        if (headingLower.Contains("improv", StringComparison.Ordinal) ||
            headingLower.Contains("chang", StringComparison.Ordinal) ||
            headingLower.Contains("updat", StringComparison.Ordinal) ||
            headingLower.Contains("iyile", StringComparison.Ordinal))
            return WhatsNewCategory.Improved;

        return WhatsNewCategory.General;
    }

    private static string CleanInlineMarkdown(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        bool prevSpace = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '`' || c == '*')
                continue;
            if (c == '_' && i + 1 < text.Length && text[i + 1] == '_')
            {
                i++;
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                if (!prevSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
                continue;
            }
            prevSpace = false;
            sb.Append(c);
        }

        return sb.ToString().Trim();
    }
}
