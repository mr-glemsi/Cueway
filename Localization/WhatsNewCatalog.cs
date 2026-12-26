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
    public const string CatalogVersion = "1.7.5";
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
                        "Sistem tepsisi açılır penceresindeki oynayan kartlara canlı hareketli ses dalgası göstergesi eklendi.",
                        "Added animated live audio wave indicators to playing cards in the system tray flyout.",
                        "在系统托盘弹出窗口中正在播放的卡片上新增了动态音频波形指示器。",
                        "Se agregaron indicadores animados de onda de audio en vivo a las tarjetas en reproducción del panel de la bandeja del sistema.",
                        "На карточки воспроизводимых медиа в окне системного трея добавлены анимированные индикаторы звуковой волны.",
                        "Animierte Live-Audiowellen-Indikatoren wurden zu aktiven Karten im System-Tray-Flyout hinzugefügt.",
                        "Ajout d'indicateurs d'onde audio animés en direct sur les cartes en cours de lecture dans le menu de la barre d'état système.",
                        "システムトレイのフライアウト内で再生中のカードに、アニメーションする音声波形インジケーターを追加しました。",
                        "시스템 트레이 플라이아웃에서 재생 중인 카드에 움직이는 실시간 오디오 파형 표시기를 추가했습니다.",
                        "Adicionados indicadores animados de onda de áudio ao vivo aos cartões em reprodução no painel da bandeja do sistema.",
                        "Aggiunti indicatori animati dell'onda audio in tempo reale alle schede in riproduzione nel pannello della barra delle applicazioni.",
                        "Dodano animowane wskaźniki fali dźwiękowej na żywo do odtwarzanych kart w wysuwanym panelu zasobnika systemowego.",
                        "Lisättiin animoidut live-ääniaaltoindikaattorit toistossa oleviin kortteihin ilmoitusalueen ponnahdusikkunassa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Ana oynatıcı kartlarındaki canlı ses dalgası göstergesi medya oynarken hareket edecek ve pencere gizlendiğinde ya da boşta güç tasarrufu için otomatik duracak şekilde güncellendi.",
                        "Animated the live audio wave indicators on the main player cards while media is playing, pausing automatically when hidden or idle to save power.",
                        "优化了主播放器卡片上的音频波形指示器，在播放媒体时动态显示，并在窗口隐藏或空闲时自动停止以节省资源。",
                        "Se animaron los indicadores de onda de audio en las tarjetas principales del reproductor durante la reproducción, deteniéndose automáticamente al ocultarse o quedar inactivos para ahorrar energía.",
                        "Индикаторы звуковой волны на главных карточках плеера теперь анимируются во время воспроизведения и автоматически останавливаются при скрытии или простое для экономии ресурсов.",
                        "Die Live-Audiowellen-Indikatoren auf den Haupt-Player-Karten sind nun während der Wiedergabe animiert und pausieren im ausgeblendeten oder inaktiven Zustand automatisch zum Stromsparen.",
                        "Animation des indicateurs d'onde audio sur les cartes principales pendant la lecture, avec mise en pause automatique lorsque la fenêtre est masquée ou inactive pour économiser l'énergie.",
                        "メインプレーヤーカードの音声波形インジケーターを再生中にアニメーション表示するよう更新し、非表示時や待機時は省電力のため自動停止するようにしました。",
                        "미디어 재생 중 메인 플레이어 카드의 오디오 파형 표시기가 부드럽게 움직이도록 개선했으며, 창이 숨겨지거나 유휴 상태일 때는 절전을 위해 자동으로 멈춥니다.",
                        "Os indicadores de onda de áudio nos cartões principais agora são animados durante a reprodução, pausando automaticamente quando ocultos ou ociosos para economizar energia.",
                        "Gli indicatori dell'onda audio sulle schede principali del lettore sono ora animati durante la riproduzione e si interrompono automaticamente quando la finestra è nascosta o inattiva per risparmiare energia.",
                        "Wskaźniki fali dźwiękowej na głównych kartach odtwarzacza są teraz animowane podczas odtwarzania i automatycznie zatrzymują się po ukryciu okna lub w bezczynności, aby oszczędzać energię.",
                        "Pääsoitinkorttien ääniaaltoindikaattorit animoituvat nyt median toistuessa ja pysähtyvät automaattisesti piilotettuna tai joutokäynnillä virran säästämiseksi."))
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
