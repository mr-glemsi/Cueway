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
    public const string CatalogVersion = "1.7.0";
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
                        "Canlı Medya Oturumları ve sistem tepsisi penceresinde animasyonlu sürükle-bırak öncelik sıralaması eklendi.",
                        "Added animated drag-and-drop priority reordering for Live Media Sessions in both the main window and tray flyout.",
                        "在主窗口和托盘弹出面板中为实时媒体会话新增了带动画的拖拽优先级排序功能。",
                        "Se añadió reordenación de prioridad mediante arrastrar y soltar con animación para las sesiones en vivo en la ventana principal y el panel de la bandeja.",
                        "Добавлена анимированная перестановка приоритета перетаскиванием карточек активных медиасессий в главном окне и панели в трее.",
                        "Animierte Drag-and-Drop-Prioritätssortierung für aktive Mediensitzungen im Hauptfenster und im Tray-Flyout hinzugefügt.",
                        "Ajout du réordonnancement par glisser-déposer animé des sessions média actives dans la fenêtre principale et le panneau de la barre d'état.",
                        "メインウィンドウとトレイフライアウトの両方で、ライブメディアセッションのアニメーション付きドラッグ＆ドロップ優先順位並び替えを追加しました。",
                        "메인 창과 트레이 플라이아웃 모두에서 실시간 미디어 세션 카드를 애니메이션 드래그 앤 드롭으로 우선순위 정렬하는 기능을 추가했습니다.",
                        "Adicionada reordenação animada por arrastar e soltar para sessões de mídia ao vivo na janela principal e no painel da bandeja.",
                        "Aggiunto il riordinamento animato tramite trascinamento per le sessioni multimediali attive nella finestra principale e nel pannello nella barra di sistema.",
                        "Dodano animowane przestawianie priorytetu metodą przeciągnij i upuść dla aktywnych sesji multimedialnych w oknie głównym i wysuwanym panelu zasobnika.",
                        "Lisättiin animoitu vedä ja pudota -prioriteettijärjestely aktiivisille mediaistunnoille pääikkunaan ja tehtäväpalkin paneeliin.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Kısayollar sekmesine sonraki ve önceki şarkı/video geçişi için global kısayollar (varsayılan boş) eklendi.",
                        "Added global Next Track/Video and Previous Track/Video hotkeys (unassigned by default) in the Hotkeys tab.",
                        "在快捷键标签页中新增了全局下一首/下一个视频与上一首/上一个视频快捷键（默认未绑定）。",
                        "Se añadieron atajos globales de Siguiente y Anterior pista/video (sin asignar por defecto) en la pestaña Atajos.",
                        "На вкладку «Горячие клавиши» добавлены глобальные сочетания для следующего и предыдущего трека/видео (по умолчанию не назначены).",
                        "Globale Kürzel für Nächster und Vorheriger Titel/Video (standardmäßig leer) im Tab „Tastenkürzel“ hinzugefügt.",
                        "Ajout de raccourcis globaux Piste/vidéo suivante et précédente (non assignés par défaut) dans l'onglet Raccourcis.",
                        "ショートカットタブに、次の曲/動画・前の曲/動画のグローバルショートカット（初期状態は未割り当て）を追加しました。",
                        "단축키 탭에 다음 곡/동영상 및 이전 곡/동영상 전역 단축키(기본값 비어 있음)를 추가했습니다.",
                        "Adicionados atalhos globais para Próxima e Anterior faixa/vídeo (vazios por padrão) na aba Atalhos.",
                        "Aggiunte scorciatoie globali per Traccia/video successivo e precedente (non assegnate per impostazione predefinita) nella scheda Scorciatoie.",
                        "Dodano globalne skróty Następny i Poprzedni utwór/wideo (domyślnie puste) w zakładce Skróty.",
                        "Lisättiin yleiset Seuraava ja Edellinen kappale/video -pikanäppäimet (oletuksena tyhjät) Pikanäppäimet-välilehdelle.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Aynı siteden birden fazla sekme açıkken aktif sekme ve son oynatılana göre akıllı öncelik seçimi eklendi.",
                        "Improved multi-tab routing on the same site with a smart tie-breaker using active tab, recency, and manual preference.",
                        "优化了同一网站多个媒体标签页的智能路由，结合当前活动标签页、最近播放和手动偏好选择目标。",
                        "Se mejoró el enrutamiento con varias pestañas del mismo sitio mediante un desempate inteligente según pestaña activa, uso reciente y preferencia manual.",
                        "Улучшен выбор цели при нескольких вкладках одного сайта с учётом активной вкладки, недавнего воспроизведения и ручного выбора.",
                        "Intelligente Zielwahl bei mehreren Tabs derselben Website anhand von aktivem Tab, letzter Wiedergabe und manueller Auswahl verbessert.",
                        "Amélioration du routage multi-onglets sur un même site grâce à un départage intelligent (onglet actif, lecture récente et préférence manuelle).",
                        "同じサイトで複数タブが開いている際、アクティブタブ・直近再生・手動優先度で最適な対象を選ぶスマート判定を改善しました。",
                        "같은 사이트에 여러 탭이 열려 있을 때 활성 탭, 최근 재생, 수동 우선순위로 대상을 고르는 스마트 라우팅을 개선했습니다.",
                        "Melhorado o roteamento com várias abas do mesmo site usando desempate inteligente por aba ativa, histórico recente e preferência manual.",
                        "Migliorato il routing con più schede dello stesso sito con selezione intelligente basata su scheda attiva, riproduzione recente e preferenza manuale.",
                        "Ulepszono wybór celu przy wielu kartach tej samej witryny na podstawie aktywnej karty, ostatniego odtwarzania i ręcznego wyboru.",
                        "Parannettiin saman sivuston useiden välilehtien reititystä älykkäällä valinnalla aktiivisen välilehden, viimeisimmän toiston ja manuaalisen valinnan perusteella.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "CPU, RAM ve tepkisellik optimize edildi: lazy pencere taraması, CoreAudio önbelleği ve tepside otomatik bellek temizliği eklendi.",
                        "Major CPU, RAM, and responsiveness optimizations with lazy window scanning, CoreAudio caching, faster debounce, and ~2 MB idle tray trimming.",
                        "大幅优化了 CPU、内存占用与响应速度：引入按需窗口扫描、CoreAudio 缓存、更快防抖以及托盘闲置自动内存回收。",
                        "Grandes optimizaciones de CPU, RAM y respuesta: escaneo diferido de ventanas, caché de CoreAudio, respuesta más rápida y recorte automático en bandeja.",
                        "Значительно снижены нагрузка на CPU и расход RAM: ленивое сканирование окон, кэш CoreAudio, ускоренный отклик и очистка памяти в трее.",
                        "Deutliche CPU-, RAM- und Reaktionszeit-Optimierungen: Lazy-Fensterscan, CoreAudio-Cache, schnelleres Debouncing und automatische Speicherfreigabe im Tray.",
                        "Optimisations majeures CPU, RAM et réactivité : analyse différée des fenêtres, cache CoreAudio, réactivité accrue et réduction mémoire en veille.",
                        "遅延ウィンドウスキャン、CoreAudio キャッシュ、高速デバウンス、トレイ待機時の自動メモリ解放により CPU・RAM・応答性を大幅に最適化しました。",
                        "지연 창 스캔, CoreAudio 캐싱, 빠른 디바운스 및 트레이 유휴 자동 메모리 정리로 CPU, RAM, 반응 속도를 크게 최적화했습니다.",
                        "Grandes otimizações de CPU, RAM e responsividade com varredura sob demanda, cache do CoreAudio, debounce mais rápido e limpeza de memória na bandeja.",
                        "Importanti ottimizzazioni di CPU, RAM e reattività con scansione pigra delle finestre, cache CoreAudio, debounce più rapido e riduzione della memoria nella barra.",
                        "Znaczące optymalizacje CPU, RAM i responsywności: leniwe skanowanie okien, pamięć podręczna CoreAudio, szybsza reakcja i automatyczne zwalnianie pamięci w zasobniku.",
                        "Merkittäviä CPU-, RAM- ja vasteaikaoptimointeja: viivästetty ikkunaskannaus, CoreAudio-välimuisti, nopeampi reagointi ja automaattinen muistin vapautus tehtäväpalkissa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Tüm arayüz pencereleri ve eklenti penceresinde tam kart tıklama alanı, kontrast, dinamik buton genişliği ve tema cilası yapıldı.",
                        "Polished all UI surfaces and the extension popup with full-card hit areas, smooth hover contrast, dynamic button sizing, and Obsidian Aura palette alignment.",
                        "全面打磨了应用各界面与浏览器扩展弹窗：完整卡片点击区域、平滑悬停对比度、自适应按钮宽度及统一深色主题配色。",
                        "Se pulieron todas las interfaces y la ventana de la extensión con áreas clicables completas, mejor contraste al pasar el cursor y botones adaptables.",
                        "Отполированы все окна интерфейса и всплывающее окно расширения: кликабельность всей карточки, плавный контраст наведения и адаптивные кнопки.",
                        "Alle Oberflächen und das Erweiterungs-Popup wurden mit vollflächigen Klickbereichen, sanftem Hover-Kontrast und dynamischen Button-Breiten verfeinert.",
                        "Finition de toutes les fenêtres et du popup d'extension : zones cliquables plein format, contraste au survol fluide et boutons à largeur dynamique.",
                        "全 UI 画面と拡張機能ポップアップをブラッシュアップし、カード全体のクリック領域・滑らかなホバーコントラスト・動的ボタン幅に対応しました。",
                        "전체 UI 창과 확장 팝업에 전체 카드 클릭 영역, 부드러운 호버 대비, 동적 버튼 너비 및 테마 일관성 다듬기를 적용했습니다.",
                        "Polimento geral da interface e do popup da extensão com área clicável total nos cartões, contraste suave ao passar o mouse e botões dinâmicos.",
                        "Rifinite tutte le schermate e il popup dell'estensione con aree cliccabili sull'intera scheda, contrasto hover fluido e pulsanti a larghezza dinamica.",
                        "Dopracowano wszystkie okna i popup rozszerzenia: pełne pole kliknięcia kart, płynny kontrast po najechaniu i dynamiczne szerokości przycisków.",
                        "Viimeisteltiin kaikki käyttöliittymäikkunat ja laajennuksen ponnahdusikkuna koko kortin klikkausalueella, pehmeällä hover-kontrastilla ja dynaamisilla painikkeilla."))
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
