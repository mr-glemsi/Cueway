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
    public const string CatalogVersion = "1.7.6";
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
                        "Cueway’i beş kısa videoyla keşfet. İlk açılışta turu başlatabilir veya daha sonra Ayarlar’dan izleyebilirsin.",
                        "Explore Cueway in five short videos. Start the tour when you first open the app or watch it later in Settings.",
                        "通过五个短视频了解 Cueway。首次打开应用时即可开始，也可以稍后在设置中观看。",
                        "Descubre Cueway en cinco vídeos cortos. Inicia el recorrido al abrir la aplicación por primera vez o míralo más tarde en Ajustes.",
                        "Познакомьтесь с Cueway в пяти коротких видео. Начните при первом запуске или посмотрите позже в настройках.",
                        "Entdecke Cueway in fünf kurzen Videos. Starte die Tour beim ersten Öffnen oder sieh sie dir später in den Einstellungen an.",
                        "Découvrez Cueway en cinq courtes vidéos. Lancez la visite à la première ouverture ou retrouvez-la plus tard dans les paramètres.",
                        "5 本の短い動画で Cueway の使い方を紹介します。初回起動時にツアーを開始するか、後で設定から視聴できます。",
                        "짧은 영상 다섯 개로 Cueway를 알아보세요. 처음 실행할 때 시작하거나 나중에 설정에서 볼 수 있습니다.",
                        "Conheça o Cueway em cinco vídeos curtos. Inicie o tour ao abrir o aplicativo pela primeira vez ou assista depois nas configurações.",
                        "Scopri Cueway in cinque brevi video. Avvia il tour al primo avvio o guardalo più tardi nelle impostazioni.",
                        "Poznaj Cueway w pięciu krótkich filmach. Rozpocznij przy pierwszym uruchomieniu lub obejrzyj je później w ustawieniach.",
                        "Tutustu Cuewayhin viidellä lyhyellä videolla. Aloita esittely ensimmäisellä käynnistyskerralla tai katso se myöhemmin asetuksista."))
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
