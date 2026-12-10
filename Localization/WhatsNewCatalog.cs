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
    public const string CatalogVersion = "1.7.3";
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
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Masaüstü medya uygulamalarında tam ekran oynatma sırasında sonraki ve önceki kısayollarının çalışmaması düzeltildi.",
                        "Fixed next and previous shortcuts not working during fullscreen playback in desktop media apps.",
                        "修复了桌面媒体应用在全屏播放时下一项和上一项快捷键无法生效的问题。",
                        "Se corrigió un problema por el que los atajos de siguiente y anterior no funcionaban durante la reproducción en pantalla completa en aplicaciones multimedia de escritorio.",
                        "Исправлена ошибка, из-за которой горячие клавиши перехода к следующему и предыдущему не работали в полноэкранном режиме настольных медиаприложений.",
                        "Behoben: Weiter- und Zurück-Kürzel funktionierten bei der Vollbildwiedergabe in Desktop-Medien-Apps nicht.",
                        "Correction d'un problème empêchant les raccourcis suivant et précédent de fonctionner en plein écran dans les applications multimédias de bureau.",
                        "デスクトップメディアアプリの全画面再生中に、次へ・前へショートカットが機能しない問題を修正しました。",
                        "데스크톱 미디어 앱의 전체 화면 재생 중 다음 및 이전 단축키가 작동하지 않던 문제를 수정했습니다.",
                        "Corrigido um problema em que os atalhos de próximo e anterior não funcionavam durante a reprodução em tela cheia em aplicativos de mídia para desktop.",
                        "Risolto un problema per cui le scorciatoie successivo e precedente non funzionavano durante la riproduzione a schermo intero nelle app multimediali desktop.",
                        "Naprawiono błąd, przez który skróty następny i poprzedni nie działały podczas odtwarzania pełnoekranowego w aplikacjach multimedialnych na komputerze.",
                        "Korjattiin ongelma, jossa seuraava- ja edellinen-pikanäppäimet eivät toimineet työpöydän mediasovellusten koko näytön toistossa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Masaüstü medya oynatıcılarındaki yalnızca simgeli sonraki ve önceki düğmelerinin algılanması iyileştirildi ve ilgisiz sayfa kontrollerinden kaçınıldı.",
                        "Improved recognition of icon-only next and previous buttons in desktop media players while avoiding unrelated page controls.",
                        "优化了桌面媒体播放器中纯图标下一项和上一项按钮的识别，同时避免误触无关页面控件。",
                        "Se mejoró el reconocimiento de los botones de siguiente y anterior que solo muestran iconos en reproductores multimedia de escritorio, evitando controles de página no relacionados.",
                        "Улучшено распознавание кнопок перехода только со значками в настольных медиаплеерах с защитой от нажатия посторонних элементов страницы.",
                        "Die Erkennung reiner Symbol-Schaltflächen für Weiter und Zurück in Desktop-Mediaplayern wurde verbessert, ohne fremde Seitensteuerelemente auszulösen.",
                        "Reconnaissance améliorée des boutons suivant et précédent à icône seule dans les lecteurs multimédias de bureau, tout en évitant les commandes de page sans rapport.",
                        "デスクトップメディアプレーヤーのアイコンのみの次へ・前へボタンの認識を改善し、関係のないページ操作への誤作動を防ぎました。",
                        "데스크톱 미디어 플레이어의 아이콘 전용 다음 및 이전 버튼 인식을 개선하고 관련 없는 페이지 컨트롤이 눌리지 않도록 했습니다.",
                        "Melhorado o reconhecimento de botões de próximo e anterior apenas com ícones em reprodutores de mídia para desktop, evitando controles de página não relacionados.",
                        "Migliorato il riconoscimento dei pulsanti successivo e precedente con sola icona nei lettori multimediali desktop, evitando controlli di pagina non correlati.",
                        "Ulepszono rozpoznawanie przycisków następny i poprzedni z samymi ikonami w odtwarzaczach multimedialnych, unikając niezwiązanych kontrolek strony.",
                        "Parannettiin pelkällä kuvakkeella varustettujen seuraava- ja edellinen-painikkeiden tunnistusta työpöydän mediasoittimissa välttäen asiaankuulumattomia sivun ohjaimia."))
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
