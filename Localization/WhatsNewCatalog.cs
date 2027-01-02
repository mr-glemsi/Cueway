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
    public const string CatalogVersion = "1.8.0";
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
                        "Uygulama öncelik listesine anlık arama, kategori filtreleri ve sürükle-bırak sıralama eklendi.",
                        "Added instant search, category filters, and drag-and-drop reordering to the application priority list.",
                        "为应用优先级列表新增即时搜索、分类筛选和拖放排序功能。",
                        "Se añadieron búsqueda instantánea, filtros de categoría y ordenamiento por arrastrar y soltar en la lista de aplicaciones.",
                        "В список приоритетов приложений добавлены мгновенный поиск, фильтры категорий и перетаскивание.",
                        "Die App-Prioritätsliste bietet nun Sofortsuche, Kategoriefilter und Sortieren per Drag-and-Drop.",
                        "Ajout de la recherche instantanée, des filtres par catégorie et du glisser-déposer dans la liste des applications.",
                        "アプリの優先順位リストに即時検索、カテゴリフィルター、ドラッグ＆ドロップ並べ替えを追加しました。",
                        "앱 우선순위 목록에 실시간 검색, 카테고리 필터 및 드래그 앤 드롭 정렬을 추가했습니다.",
                        "Adicionados pesquisa instantânea, filtros de categoria e reordenação por arrastar e soltar na lista de aplicativos.",
                        "Aggiunti ricerca istantanea, filtri per categoria e riordino con trascinamento nella lista delle app.",
                        "Dodano szybkie wyszukiwanie, filtry kategorii i zmianę kolejności przeciąganiem na liście aplikacji.",
                        "Sovellusten prioriteettilistaan lisättiin pikahaku, luokkasuodattimet ja vedä ja pudota -järjestely.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Temalara kategori filtreleri ile isteğe bağlı sistem vurgu rengi modu, Kısayollara çakışma uyarısı ve tek tıkla sıfırlama, Ses Kurallarına doğrudan kısma kaydırıcısı eklendi.",
                        "Added theme category filters with an optional system accent color mode, shortcut conflict alerts with quick reset, and a direct ducking level slider.",
                        "新增主题分类筛选与系统强调色模式、快捷键冲突提醒与一键重置，以及直接调节的降音滑块。",
                        "Se añadieron filtros de temas con color de énfasis del sistema, alertas de conflicto y reinicio de atajos, y un control deslizante de atenuación.",
                        "Добавлены фильтры тем и акцентный цвет системы, предупреждения о конфликтах клавиш со сбросом и ползунок уровня приглушения.",
                        "Designfilter und System-Akzentfarbe, Kürzel-Konfliktwarnungen mit Schnell-Reset sowie ein direkter Ducking-Schieberegler wurden hinzugefügt.",
                        "Ajout des filtres de thèmes et de la couleur d’accent système, des alertes de conflit de raccourcis avec réinitialisation et d’un curseur d’atténuation.",
                        "テーマのカテゴリフィルターとシステムアクセント色、ショートカット競合警告とリセット、ダッキング音量スライダーを追加しました。",
                        "테마 카테고리 필터와 시스템 강조 색 모드, 단축키 충돌 경고 및 초기화, 덕킹 볼륨 슬라이더를 추가했습니다.",
                        "Adicionados filtros de tema com cor de destaque do sistema, alertas de conflito de atalhos com redefinição e controle deslizante de atenuação.",
                        "Aggiunti filtri temi con colore principale di sistema, avvisi di conflitto scorciatoie con ripristino e cursore diretto di attenuazione.",
                        "Dodano filtry motywów i kolor akcentu systemu, ostrzeżenia o konfliktach skrótów z resetem oraz suwak poziomu wyciszenia.",
                        "Lisättiin teemasuodattimet ja järjestelmän korostusväri, pikanäppäinten ristiriitavaroitukset nollauksella sekä suora vaimennusliukusäädin.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Kontrol, Uygulamalar, Ses Kuralları, Kısayollar ve Ayarlar sekmeleri daha temiz hiyerarşi, ayrı tuş kapsülleri, vektör ikonlar ve tam genişlikli tek oturum görünümüyle yenilendi.",
                        "Refined the Control, Apps, Audio & Rules, Shortcuts, and Settings tabs with clearer hierarchy, keycap badges, custom icons, and full-width single-session layout.",
                        "优化了控制、应用、音频规则、快捷键和设置页面，提供更清晰的层级、独立按键样式、定制图标及单会话全宽布局。",
                        "Se renovaron las pestañas Control, Aplicaciones, Audio y reglas, Atajos y Ajustes con mejor jerarquía, teclas individuales, iconos y diseño de ancho completo.",
                        "Обновлены вкладки управления, приложений, правил звука, клавиш и настроек: улучшена иерархия, добавлены клавиши, иконки и полноширинный вид.",
                        "Steuerung, Apps, Audio & Regeln, Kürzel und Einstellungen wurden mit klarerer Hierarchie, Tasten-Badges, Symbolen und Vollbreite-Layout verfeinert.",
                        "Refonte des onglets Contrôle, Applications, Audio, Raccourcis et Paramètres avec une hiérarchie plus claire, des touches visuelles, des icônes et une mise en page pleine largeur.",
                        "コントロール、アプリ、オーディオ設定、ショートカット、設定タブを整理し、見やすい階層、キーキャップ表示、アイコン、単一セッション全幅レイアウトを採用しました。",
                        "제어, 앱, 오디오 규칙, 단축키 및 설정 탭을 더 명확한 계층, 키캡 배지, 아이콘 및 단일 세션 전체 너비 레이아웃으로 개선했습니다.",
                        "As abas Controle, Aplicativos, Áudio e Regras, Atalhos e Configurações foram refinadas com hierarquia mais clara, teclas visuais, ícones e layout em largura total.",
                        "Rinnovate le schede Controllo, App, Audio e regole, Scorciatoie e Impostazioni con gerarchia più chiara, tasti dedicati, icone e layout a larghezza piena.",
                        "Udoskonalono zakładki Sterowanie, Aplikacje, Audio, Skróty i Ustawienia o czytelniejszą hierarchię, klawisze, ikony i pełną szerokość pojedynczej sesji.",
                        "Hallinta-, Sovellukset-, Äänisäännöt-, Pikanäppäimet- ja Asetukset-välilehdet uudistettiin selkeämmällä rakenteella, näppäinkuvakkeilla, ikoneilla ja koko leveyden näkymällä.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Alt durum çubuğunun kaydırılan sayfa içeriğinin üzerine binmesi sabit alt çubuk yapısıyla düzeltildi.",
                        "Fixed the bottom status bar overlapping scrollable page content by giving it a dedicated fixed bar.",
                        "通过改为独立固定底栏，修复了底部状态栏遮挡滚动内容的问题。",
                        "Se corrigió la superposición de la barra de estado inferior sobre el contenido desplazable mediante una barra fija dedicada.",
                        "Исправлено наложение нижней строки состояния на прокручиваемое содержимое с помощью фиксированной панели.",
                        "Überlappungen der unteren Statusleiste mit scrollbarem Inhalt wurden durch eine feste Statusleiste behoben.",
                        "Correction du chevauchement de la barre d’état inférieure sur le contenu défilant grâce à une barre fixe dédiée.",
                        "下部ステータスバーがスクロール可能なコンテンツに重なる問題を固定バー化で修正しました。",
                        "하단 상태 표시줄이 스크롤 콘텐츠와 겹치던 문제를 고정 상태 표시줄로 수정했습니다.",
                        "Corrigida a sobreposição da barra de status inferior sobre o conteúdo rolável com uma barra fixa dedicada.",
                        "Risolta la sovrapposizione della barra di stato inferiore sui contenuti scorrevoli tramite una barra fissa dedicata.",
                        "Naprawiono nakładanie się dolnego paska stanu na przewijaną zawartość, zastępując go stałym paskiem.",
                        "Korjattiin alatilan palkin osuminen vieritettävän sisällön päälle kiinteällä alapalkilla."))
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
