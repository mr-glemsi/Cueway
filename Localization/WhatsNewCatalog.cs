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
    public const string CatalogVersion = "1.6.9";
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
                        "Microsoft Store sürümünde uygulama içi güncellemeye tıklandığında arayüzün birkaç saniye donması giderildi.",
                        "Fixed a brief interface freeze when starting an in-app update in the Microsoft Store edition.",
                        "修复了在 Microsoft Store 版本中点击应用内更新时界面短暂卡顿几秒的问题。",
                        "Se corrigió una breve congelación de la interfaz al iniciar una actualización dentro de la aplicación en la edición de Microsoft Store.",
                        "Исправлено кратковременное зависание интерфейса при запуске обновления внутри приложения в версии для Microsoft Store.",
                        "Kurzes Einfrieren der Oberfläche beim Starten eines In-App-Updates in der Microsoft Store-Version behoben.",
                        "Correction d'un bref blocage de l'interface lors du lancement d'une mise à jour intégrée dans l'édition Microsoft Store.",
                        "Microsoft Store 版でアプリ内更新を開始した際に画面が数秒固まる不具合を修正しました。",
                        "Microsoft Store 버전에서 앱 내 업데이트를 시작할 때 화면이 몇 초간 멈추던 문제를 수정했습니다.",
                        "Corrigido um breve congelamento da interface ao iniciar uma atualização no aplicativo na edição da Microsoft Store.",
                        "Risolto un breve blocco dell'interfaccia all'avvio di un aggiornamento in-app nell'edizione Microsoft Store.",
                        "Naprawiono krótkie zawieszenie interfejsu podczas uruchamiania aktualizacji w aplikacji w wydaniu Microsoft Store.",
                        "Korjattiin käyttöliittymän hetkellinen jumiutuminen sovelluksen sisäistä päivitystä aloitettaessa Microsoft Store -versiossa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Microsoft Store güncellemesi tamamlandıktan sonra Cueway'in otomatik olarak yeniden açılması eklendi.",
                        "Added automatic relaunch after installing updates in the Microsoft Store edition.",
                        "新增了在 Microsoft Store 版本完成更新安装后自动重新打开 Cueway 的功能。",
                        "Se añadió el reinicio automático después de instalar actualizaciones en la edición de Microsoft Store.",
                        "Добавлен автоматический перезапуск после установки обновлений в версии для Microsoft Store.",
                        "Automatischer Neustart nach der Installation von Updates in der Microsoft Store-Version hinzugefügt.",
                        "Ajout du relancement automatique après l'installation des mises à jour dans l'édition Microsoft Store.",
                        "Microsoft Store 版でアップデートのインストール完了後に Cueway を自動で再起動する機能を追加しました。",
                        "Microsoft Store 버전에서 업데이트 설치가 끝난 후 Cueway가 자동으로 다시 열리도록 추가했습니다.",
                        "Adicionado reinício automático após instalar atualizações na edição da Microsoft Store.",
                        "Aggiunto il riavvio automatico dopo l'installazione degli aggiornamenti nell'edizione Microsoft Store.",
                        "Dodano automatyczne ponowne uruchomienie po zainstalowaniu aktualizacji w wydaniu Microsoft Store.",
                        "Lisättiin automaattinen uudelleenkäynnistys päivitysten asentamisen jälkeen Microsoft Store -versiossa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Microsoft Store kurulumunda ilk açılışta tek seferlik masaüstü kısayolu oluşturulması eklendi.",
                        "Added automatic one-time desktop shortcut creation on first launch for Microsoft Store installations.",
                        "新增了 Microsoft Store 安装版本首次启动时自动创建一次桌面快捷方式的功能。",
                        "Se añadió la creación automática de un acceso directo en el escritorio la primera vez que se abre en Microsoft Store.",
                        "Добавлено однократное автоматическое создание ярлыка на рабочем столе при первом запуске версии из Microsoft Store.",
                        "Einmalige automatische Erstellung einer Desktopverknüpfung beim ersten Start für Microsoft Store-Installationen hinzugefügt.",
                        "Ajout de la création automatique et unique d'un raccourci sur le bureau au premier lancement pour les installations Microsoft Store.",
                        "Microsoft Store 版の初回起動時にデスクトップショートカットを一度だけ自動作成する機能を追加しました。",
                        "Microsoft Store 설치 환경에서 처음 실행할 때 바탕 화면 바로가기를 한 번 자동으로 만드는 기능을 추가했습니다.",
                        "Adicionada a criação automática e única de um atalho na área de trabalho na primeira execução para instalações da Microsoft Store.",
                        "Aggiunta la creazione automatica singola di un collegamento sul desktop al primo avvio per le installazioni da Microsoft Store.",
                        "Dodano automatyczne jednorazowe tworzenie skrótu na pulpicie przy pierwszym uruchomieniu wersji z Microsoft Store.",
                        "Lisättiin automaattinen kertaluonteinen työpöytäpikakuvakkeen luonti ensimmäisellä käynnistyskerralla Microsoft Store -asennuksissa."))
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
