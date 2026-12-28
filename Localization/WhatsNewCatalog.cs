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
    public const string CatalogVersion = "1.7.7";
    private const int MaxDisplayItems = 8;
    private static (AppLanguage Lang, string Version, WhatsNewRelease Release)? _exactCache;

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

        var lang = Strings.Current;
        if (_exactCache is { } cached && cached.Lang == lang &&
            string.Equals(cached.Version, ver, StringComparison.Ordinal))
            return cached.Release;

        var release = new WhatsNewRelease(
            ver,
            [
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Uygulama ve tarayıcı eklentisinde arka plan işlemci, bellek ve disk kullanımı azaltıldı.",
                        "Reduced background CPU, memory, and disk usage across the app and browser companion extension.",
                        "降低了应用和浏览器扩展在后台的 CPU、内存和磁盘占用。",
                        "Se redujo el uso de CPU, memoria y disco en segundo plano en la aplicación y la extensión del navegador.",
                        "Снижено фоновое потребление процессора, памяти и диска в приложении и расширении браузера.",
                        "CPU-, Speicher- und Festplattennutzung im Hintergrund wurden in der App und der Browser-Erweiterung reduziert.",
                        "Réduction de l’utilisation du processeur, de la mémoire et du disque en arrière-plan dans l’application et l’extension de navigateur.",
                        "アプリとブラウザ拡張機能のバックグラウンドにおける CPU・メモリ・ディスク使用量を削減しました。",
                        "앱과 브라우저 확장 프로그램의 백그라운드 CPU, 메모리 및 디스크 사용량을 줄였습니다.",
                        "Redução do uso de CPU, memória e disco em segundo plano no aplicativo e na extensão do navegador.",
                        "Ridotto l’utilizzo di CPU, memoria e disco in background nell’app e nell’estensione del browser.",
                        "Zmniejszono zużycie procesora, pamięci i dysku w tle w aplikacji oraz rozszerzeniu przeglądarki.",
                        "Vähennettiin sovelluksen ja selainlaajennuksen taustan suoritin-, muisti- ja levykäyttöä.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Medya tuşları, ses ayarları ve pencere animasyonları daha hızlı ve akıcı tepki verecek şekilde iyileştirildi.",
                        "Made media key handling, volume adjustments, and window animations more responsive.",
                        "提升了媒体键响应、音量调节和窗口动画的流畅度。",
                        "Se mejoró la respuesta de las teclas multimedia, los ajustes de volumen y las animaciones de ventana.",
                        "Повышена отзывчивость медиа-клавиш, регулировки громкости и анимаций окон.",
                        "Medientasten, Lautstärkeanpassungen und Fensteranimationen reagieren jetzt noch schneller.",
                        "Amélioration de la réactivité des touches multimédias, des réglages de volume et des animations de fenêtre.",
                        "メディアキー操作、音量調整、ウィンドウアニメーションの応答性を向上させました。",
                        "미디어 키 처리, 볼륨 조절 및 창 애니메이션의 반응성을 개선했습니다.",
                        "Melhoria na resposta das teclas de mídia, ajustes de volume e animações de janela.",
                        "Migliorata la reattività dei tasti multimediali, della regolazione del volume e delle animazioni delle finestre.",
                        "Poprawiono responsywność klawiszy multimedialnych, regulacji głośności i animacji okien.",
                        "Parannettiin medianäppäinten, äänenvoimakkuuden säädön ja ikkuna-animaatioiden vasteaikaa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Başlangıç video turunda bellek kullanımı düşürüldü ve oynatma tepkiselliği iyileştirildi.",
                        "Lowered memory usage and improved playback responsiveness in the getting started video tour.",
                        "降低了新手引导视频播放时的内存占用并提升了播放流畅度。",
                        "Se redujo el uso de memoria y se mejoró la fluidez de reproducción en el recorrido en vídeo.",
                        "Снижено потребление памяти и улучшена плавность воспроизведения в ознакомительном видеотуре.",
                        "Speicherverbrauch reduziert und Wiedergabereaktion in der Einführungstour verbessert.",
                        "Réduction de l’utilisation de la mémoire et amélioration de la réactivité de lecture dans la visite vidéo.",
                        "はじめに動画ツアーのメモリ使用量を削減し、再生の応答性を改善しました。",
                        "시작하기 영상 투어의 메모리 사용량을 줄이고 재생 반응성을 개선했습니다.",
                        "Menor uso de memória e melhor resposta de reprodução no tour em vídeo de introdução.",
                        "Ridotto l’utilizzo di memoria e migliorata la reattività di riproduzione nel tour video introduttivo.",
                        "Zmniejszono zużycie pamięci i poprawiono płynność odtwarzania w przewodniku wideo.",
                        "Pienennettiin muistin käyttöä ja parannettiin toiston vasteaikaa esittelyvideokierroksessa."))
            ],
            $"https://github.com/mr-glemsi/Cueway/releases/tag/v{ver}",
            IsFromGitHub: false);
        _exactCache = (lang, ver, release);
        return release;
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
