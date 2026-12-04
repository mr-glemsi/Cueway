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
    public const string CatalogVersion = "1.6.6";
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
                        "Her uygulamanın altına istendiğinde tam dosya yolunu açıp gizleyen ufak Bilgi göster düğmesi eklendi.",
                        "Added a compact Show info button under each app to reveal or hide its full file path on demand.",
                        "在每个应用名称下方新增了紧凑的显示信息按钮，可按需展开或隐藏完整文件路径。",
                        "Se añadió un botón compacto Ver info debajo de cada aplicación para mostrar u ocultar la ruta del archivo.",
                        "Под каждым приложением добавлена компактная кнопка информации, позволяющая показать или скрыть путь к файлу.",
                        "Unter jeder App wurde eine kompakte Info-Schaltfläche hinzugefügt, um den Dateipfad bei Bedarf ein- oder auszublenden.",
                        "Ajout d'un bouton discret Afficher info sous chaque application pour afficher ou masquer le chemin du fichier.",
                        "各アプリの下にコンパクトな情報表示ボタンを追加し、必要に応じてファイルパスを表示または非表示にできるようにしました。",
                        "각 앱 아래에 파일 경로를 필요할 때만 펼치거나 숨길 수 있는 작은 정보 보기 버튼을 추가했습니다.",
                        "Adicionado um botão compacto Mostrar info abaixo de cada app para exibir ou ocultar o caminho completo do arquivo.",
                        "Aggiunto un pulsante compatto Mostra info sotto ogni app per mostrare o nascondere il percorso completo del file.",
                        "Dodano mały przycisk Pokaż info pod każdą aplikacją, aby w razie potrzeby pokazać lub ukryć ścieżkę pliku.",
                        "Kunkin sovelluksen alle lisättiin pieni Näytä tiedot -painike tiedostopolun näyttämiseen ja piilottamiseen.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Daha sade bir görünüm için Uygulamalar öncelik listesindeki dosya yolları varsayılan olarak gizlendi.",
                        "Hid executable file paths by default in the Apps priority list for a cleaner layout.",
                        "为了界面更加简洁，默认隐藏了应用优先级列表中的可执行文件路径。",
                        "Se ocultaron de forma predeterminada las rutas de los archivos en la lista de prioridad para un diseño más limpio.",
                        "Пути к исполняемым файлам в списке приоритета приложений теперь скрыты по умолчанию для более чистого вида.",
                        "Ausführbare Dateipfade werden in der App-Prioritätsliste für ein aufgeräumteres Layout standardmäßig ausgeblendet.",
                        "Masquage par défaut des chemins d'accès dans la liste de priorité des applications pour une interface plus épurée.",
                        "よりすっきりとした表示にするため、アプリ優先順位リストの実行ファイルパスをデフォルトで非表示にしました。",
                        "더 깔끔한 화면 구성을 위해 앱 우선순위 목록에서 실행 파일 경로를 기본적으로 숨겼습니다.",
                        "Os caminhos dos arquivos executáveis foram ocultados por padrão na lista de prioridade para um visual mais limpo.",
                        "Nascosti per impostazione predefinita i percorsi dei file eseguibili nell'elenco priorità per un aspetto più pulito.",
                        "Domyślnie ukryto ścieżki plików wykonywalnych na liście priorytetów aplikacji dla czystszego wyglądu.",
                        "Sovellusten tärkeysjärjestyslistan tiedostopolut piilotettiin oletuksena selkeämmän ilmeen saavuttamiseksi."))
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
