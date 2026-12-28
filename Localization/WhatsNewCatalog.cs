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
    public const string CatalogVersion = "1.7.8";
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
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Tema, vurgu rengi, yazı tipi, metin boyutu ve dil eşitlemesi destekli RustyFiles topluluk eklentisi sürümü eklendi.",
                        "Added a RustyFiles community add-on edition with live appearance, accent color, font, text size, and language synchronization.",
                        "新增 RustyFiles 社区插件版本，支持主题、强调色、字体、文字大小与语言的实时同步。",
                        "Se añadió la edición de complemento comunitario para RustyFiles con sincronización en vivo de tema, acento, fuente, tamaño de texto e idioma.",
                        "Добавлена версия дополнения сообщества для RustyFiles с живой синхронизацией темы, акцента, шрифта, размера текста и языка.",
                        "Eine RustyFiles-Community-Add-on-Edition mit Live-Synchronisierung von Design, Akzentfarbe, Schriftart, Textgröße und Sprache wurde hinzugefügt.",
                        "Ajout d’une édition extension communautaire pour RustyFiles avec synchronisation en direct du thème, de la couleur d’accent, de la police, de la taille du texte et de la langue.",
                        "テーマ、アクセント色、フォント、文字サイズ、言語をリアルタイム同期する RustyFiles コミュニティアドオン版を追加しました。",
                        "테마, 강조 색, 글꼴, 텍스트 크기 및 언어를 실시간 동기화하는 RustyFiles 커뮤니티 애드온 에디션을 추가했습니다.",
                        "Adicionada a edição de complemento da comunidade para RustyFiles com sincronização ao vivo de tema, cor de destaque, fonte, tamanho do texto e idioma.",
                        "Aggiunta l’edizione componente aggiuntivo della community per RustyFiles con sincronizzazione dal vivo di tema, colore principale, carattere, dimensione del testo e lingua.",
                        "Dodano edycję dodatku społecznościowego RustyFiles z synchronizacją na żywo motywu, akcentu, czcionki, rozmiaru tekstu i języka.",
                        "Lisättiin RustyFiles-yhteisölisäosaversio, joka synkronoi teeman, korostusvärin, fontin, tekstikoon ja kielen reaaliajassa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "RustyFiles sürümüne Mica, Mica Alt, Acrylic, Solid ve HyperGlass pencere materyali desteği ile Temalar ekranında materyal seçici eklendi.",
                        "Added Mica, Mica Alt, Acrylic, Solid, and HyperGlass window materials plus a Window Material selector in the RustyFiles edition.",
                        "在 RustyFiles 版本中新增 Mica、Mica Alt、Acrylic、Solid 和 HyperGlass 窗口材质以及窗口材质选择器。",
                        "Se añadieron los materiales de ventana Mica, Mica Alt, Acrylic, Solid y HyperGlass junto con un selector de material en la edición RustyFiles.",
                        "В версии RustyFiles добавлена поддержка материалов окна Mica, Mica Alt, Acrylic, Solid и HyperGlass, а также переключатель материала.",
                        "In der RustyFiles-Edition wurden die Fenstermaterialien Mica, Mica Alt, Acrylic, Solid und HyperGlass sowie eine Materialauswahl hinzugefügt.",
                        "Ajout des matériaux de fenêtre Mica, Mica Alt, Acrylic, Solid et HyperGlass ainsi qu’un sélecteur de matériau dans l’édition RustyFiles.",
                        "RustyFiles 版に Mica、Mica Alt、Acrylic、Solid、HyperGlass のウィンドウ素材と素材セレクターを追加しました。",
                        "RustyFiles 에디션에 Mica, Mica Alt, Acrylic, Solid, HyperGlass 창 재질과 창 재질 선택기를 추가했습니다.",
                        "Adicionado suporte aos materiais de janela Mica, Mica Alt, Acrylic, Solid e HyperGlass e um seletor de material na edição RustyFiles.",
                        "Aggiunti i materiali finestra Mica, Mica Alt, Acrylic, Solid e HyperGlass con un selettore di materiale nell’edizione RustyFiles.",
                        "Dodano obsługę materiałów okien Mica, Mica Alt, Acrylic, Solid i HyperGlass oraz przełącznik materiału w edycji RustyFiles.",
                        "Lisättiin Mica-, Mica Alt-, Acrylic-, Solid- ja HyperGlass-ikkunamateriaalit sekä materiaalivalitsin RustyFiles-versioon.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "RustyFiles sürümü için izole ayar depolama, isteğe bağlı başlangıç, temiz kaldırma ve RustyFiles yönetimli güncelleme akışı eklendi.",
                        "Added isolated settings storage, opt-in startup handling, clean uninstall support, and RustyFiles-managed updates for the RustyFiles edition.",
                        "为 RustyFiles 版本新增独立设置存储、可选开机启动、干净卸载以及由 RustyFiles 管理的更新机制。",
                        "Se añadió almacenamiento de ajustes aislado, inicio opcional, desinstalación limpia y actualizaciones gestionadas por RustyFiles para la edición RustyFiles.",
                        "Для версии RustyFiles добавлены изолированное хранение настроек, опциональный автозапуск, чистое удаление и обновления через RustyFiles.",
                        "Für die RustyFiles-Edition wurden isolierte Einstellungen, optionaler Autostart, saubere Deinstallation und Updates über RustyFiles hinzugefügt.",
                        "Ajout d’un stockage de paramètres isolé, d’un démarrage optionnel, d’une désinstallation propre et de mises à jour gérées par RustyFiles.",
                        "RustyFiles 版向けに独立した設定保存、任意起動設定、クリーンアンインストール、RustyFiles 管理の更新を追加しました。",
                        "RustyFiles 에디션을 위한 분리된 설정 저장소, 선택적 시작 프로그램 등록, 깔끔한 제거 및 RustyFiles 관리 업데이트를 추가했습니다.",
                        "Adicionados armazenamento isolado de configurações, inicialização opcional, desinstalação limpa e atualizações gerenciadas pelo RustyFiles.",
                        "Aggiunti archiviazione isolata delle impostazioni, avvio opzionale, disinstallazione pulita e aggiornamenti gestiti da RustyFiles.",
                        "Dodano odizolowane przechowywanie ustawień, opcjonalny autostart, czyste odinstalowanie i aktualizacje zarządzane przez RustyFiles.",
                        "Lisättiin eristetty asetusten tallennus, valinnainen käynnistys, siisti poisto ja RustyFilesin hallitsemat päivitykset RustyFiles-versioon.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Bağımsız, Microsoft Store ve RustyFiles sürümlerinin aynı bilgisayarda çakışmadan birlikte çalışması iyileştirildi.",
                        "Improved multi-edition coexistence so Standalone, Microsoft Store, and RustyFiles editions do not interfere with each other.",
                        "改进了多版本共存机制，使独立版、Microsoft Store 版和 RustyFiles 版在同一台电脑上互不干扰。",
                        "Se mejoró la convivencia entre ediciones para que las versiones independiente, Microsoft Store y RustyFiles no interfieran entre sí.",
                        "Улучшена совместимость редакций, чтобы автономная версия, Microsoft Store и RustyFiles не мешали друг другу.",
                        "Das Zusammenspiel mehrerer Editionen wurde verbessert, sodass Standalone-, Microsoft-Store- und RustyFiles-Edition sich nicht gegenseitig stören.",
                        "Amélioration de la cohabitation entre les éditions autonome, Microsoft Store et RustyFiles afin qu’elles n’interfèrent pas entre elles.",
                        "スタンドアロン版、Microsoft Store 版、RustyFiles 版が同じ PC 上で競合しないよう共存動作を改善しました。",
                        "독립 실행형, Microsoft Store 및 RustyFiles 에디션이 같은 PC에서 충돌하지 않도록 공존 동작을 개선했습니다.",
                        "Melhorada a convivência entre edições para que as versões autônoma, Microsoft Store e RustyFiles não interfiram entre si.",
                        "Migliorata la convivenza tra le edizioni affinché le versioni standalone, Microsoft Store e RustyFiles non interferiscano tra loro.",
                        "Usprawniono współistnienie edycji, aby wersje samodzielna, Microsoft Store i RustyFiles nie kolidowały ze sobą.",
                        "Parannettiin rinnakkaiskäyttöä niin, etteivät itsenäinen, Microsoft Store- ja RustyFiles-versio häiritse toisiaan."))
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
