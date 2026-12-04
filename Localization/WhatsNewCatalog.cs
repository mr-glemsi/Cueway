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
    public const string CatalogVersion = "1.6.7";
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
                        "Microsoft Store kurulumlarında Windows ile Başlat ayarının Cueway'i otomatik açmaması sorunu giderildi.",
                        "Fixed Start with Windows not launching Cueway automatically on Microsoft Store installations.",
                        "修复了在 Microsoft Store 安装版本中“随 Windows 启动”无法自动启动 Cueway 的问题。",
                        "Se corrigió el fallo por el que Iniciar con Windows no abría Cueway automáticamente en Microsoft Store.",
                        "Исправлена ошибка, из-за которой автозапуск с Windows не открывал Cueway в версии из Microsoft Store.",
                        "Behoben: „Mit Windows starten“ startete Cueway bei Microsoft Store-Installationen nicht automatisch.",
                        "Correction du démarrage automatique avec Windows qui ne lançait pas Cueway sur l'édition Microsoft Store.",
                        "Microsoft Store 版で Windows と同時に起動する設定が Cueway を自動起動しない不具合を修正しました。",
                        "Microsoft Store 버전에서 Windows 시작 시 자동 실행이 Cueway를 열지 못하던 문제를 수정했습니다.",
                        "Corrigido o problema em que Iniciar com o Windows não abria o Cueway automaticamente na Microsoft Store.",
                        "Risolto il problema per cui l'avvio con Windows non apriva automaticamente Cueway nell'edizione Microsoft Store.",
                        "Naprawiono błąd, przez który autostart z systemem Windows nie uruchamiał Cueway w wersji z Microsoft Store.",
                        "Korjattiin ongelma, jossa Käynnistä Windowsin mukana ei avannut Cuewayta Microsoft Store -versiossa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Windows Başlangıç Uygulamaları tarafından engellenmiş veya taşınmış kurulum yollarında otomatik başlatmanın çalışmaması düzeltildi.",
                        "Fixed Start with Windows failing when previously disabled in Windows Startup Apps or pointing to a moved path.",
                        "修复了当启动项曾被 Windows 启动管理禁用或指向已移动路径时自动启动失效的问题。",
                        "Se corrigió el fallo del inicio con Windows cuando estaba desactivado en el sistema o apuntaba a una ruta movida.",
                        "Исправлена ошибка автозапуска, возникавшая при предыдущем отключении в параметрах Windows или смене пути.",
                        "Behoben: Der Windows-Autostart funktionierte nicht, wenn er zuvor in den System-Einstellungen deaktiviert oder der Pfad verschoben wurde.",
                        "Correction de l'échec du démarrage avec Windows s'il avait été désactivé par Windows ou si le chemin avait changé.",
                        "Windows のスタートアップ設定で無効化されていた場合や実行ファイル移動後に自動起動できない不具合を修正しました。",
                        "Windows 시작 앱에서 비활성화되었거나 이동된 경로를 가리킬 때 자동 시작이 실패하던 문제를 수정했습니다.",
                        "Corrigida a falha ao iniciar com o Windows quando desativado nos Aplicativos de Inicialização ou com caminho alterado.",
                        "Risolto il mancato avvio con Windows quando disattivato nelle app di avvio di sistema o con percorso spostato.",
                        "Naprawiono błąd autostartu, gdy aplikacja była wcześniej wyłączona w systemie Windows lub wskazuje nieaktualną ścieżkę.",
                        "Korjattiin automaattisen käynnistyksen virhe tilanteissa, joissa Windows oli estänyt sen tai tiedostopolku oli siirtynyt.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Microsoft Store sürümünde görev çubuğu simgesinin arkasında beliren mavi kare arka plan hatası giderildi.",
                        "Fixed the blue square background plate appearing behind the taskbar icon in the Microsoft Store edition.",
                        "修复了 Microsoft Store 版本中任务栏图标背后出现蓝色方块背景的问题。",
                        "Se corrigió el recuadro azul de fondo que aparecía detrás del icono en la barra de tareas en Microsoft Store.",
                        "Исправлена ошибка с появлением синего квадратного фона за значком в панели задач в версии из Microsoft Store.",
                        "Behoben: In der Microsoft Store-Version erschien ein blaues Hintergrundquadrat hinter dem Taskleistensymbol.",
                        "Correction du carré bleu apparaissant derrière l'icône de la barre des tâches dans l'édition Microsoft Store.",
                        "Microsoft Store 版でタスクバーアイコンの背後に青い四角い背景が表示される不具合を修正しました。",
                        "Microsoft Store 버전에서 작업 표시줄 아이콘 뒤에 파란색 사각형 배경이 표시되던 문제를 수정했습니다.",
                        "Corrigido o quadrado azul de fundo que aparecia atrás do ícone na barra de tarefas na versão da Microsoft Store.",
                        "Risolto il problema dello sfondo quadrato blu dietro l'icona nella barra delle applicazioni nell'edizione Microsoft Store.",
                        "Naprawiono błąd powodujący pojawianie się niebieskiego kwadratowego tła za ikoną na pasku zadań w wydaniu Microsoft Store.",
                        "Korjattiin vika, jossa Microsoft Store -version tehtäväpalkin kuvakkeen taakse ilmestyi sininen neliö."))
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
