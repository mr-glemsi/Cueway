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
    public const string CatalogVersion = "1.7.4";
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
                        "Microsoft Store uygulama içi güncellemelerinin bazen eski sürümü yeniden açıp ikinci kez kurulum istemesi düzeltildi.",
                        "Fixed Microsoft Store in-app updates occasionally reopening the previous version and requiring a second install attempt.",
                        "修复了 Microsoft Store 应用内更新偶尔重新打开旧版本并需要再次安装的问题。",
                        "Se corrigió un problema por el que las actualizaciones integradas de Microsoft Store a veces volvían a abrir la versión anterior y requerían un segundo intento de instalación.",
                        "Исправлена ошибка, из-за которой встроенные обновления Microsoft Store иногда снова открывали предыдущую версию и требовали повторной установки.",
                        "Behoben: In-App-Updates aus dem Microsoft Store öffneten gelegentlich wieder die vorherige Version und erforderten einen zweiten Installationsversuch.",
                        "Correction d'un problème où les mises à jour intégrées du Microsoft Store rouvraient parfois la version précédente et nécessitaient une seconde installation.",
                        "Microsoft Store 版のアプリ内アップデートで、まれに以前のバージョンが再び開き再インストールが必要になる問題を修正しました。",
                        "Microsoft Store 인앱 업데이트 시 간헐적으로 이전 버전이 다시 열려 재설치가 필요하던 문제를 수정했습니다.",
                        "Corrigido um problema em que as atualizações no aplicativo pela Microsoft Store às vezes reabriam a versão anterior e exigiam uma segunda tentativa de instalação.",
                        "Risolto un problema per cui gli aggiornamenti in-app di Microsoft Store a volte riaprivano la versione precedente richiedendo un secondo tentativo di installazione.",
                        "Naprawiono błąd, przez który aktualizacje w aplikacji z Microsoft Store czasami ponownie otwierały poprzednią wersję i wymagały drugiej próby instalacji.",
                        "Korjattiin ongelma, jossa Microsoft Storen sovelluksen sisäiset päivitykset avasivat joskus edellisen version uudelleen ja vaativat toisen asennusyrityksen.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Güncellemeler hazırlanırken ve kurulurken yumuşak yükleme animasyonuyla uygulama içi güncelleme geri bildirimi iyileştirildi.",
                        "Improved in-app update progress feedback with a smooth loading animation while updates prepare and install.",
                        "优化了应用内更新进度提示，在准备和安装更新时显示流畅的加载动画。",
                        "Se mejoró el indicador de progreso de actualizaciones en la aplicación con una animación fluida mientras se preparan e instalan.",
                        "Улучшено отображение хода обновления в приложении с плавной анимацией загрузки во время подготовки и установки.",
                        "Die Fortschrittsanzeige für In-App-Updates wurde mit einer flüssigen Ladeanimation während der Vorbereitung und Installation verbessert.",
                        "Amélioration du retour de progression des mises à jour intégrées avec une animation fluide pendant la préparation et l'installation.",
                        "アップデートの準備中およびインストール中に滑らかな読み込みアニメーションを表示するようアプリ内の進捗表示を改善しました。",
                        "업데이트 준비 및 설치 중 부드러운 로딩 애니메이션을 표시하도록 인앱 업데이트 진행 표시를 개선했습니다.",
                        "Melhorado o indicador de progresso das atualizações no aplicativo com uma animação suave durante a preparação e a instalação.",
                        "Migliorato il feedback di avanzamento degli aggiornamenti in-app con un'animazione fluida durante la preparazione e l'installazione.",
                        "Ulepszono wyświetlanie postępu aktualizacji w aplikacji dzięki płynnej animacji ładowania podczas przygotowywania i instalacji.",
                        "Parannettiin sovelluksen sisäisen päivityksen edistymisen näyttöä sulavalla latausanimaatiolla valmistelun ja asennuksen aikana."))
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
