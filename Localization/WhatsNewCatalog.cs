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
    public const string CatalogVersion = "1.6.8";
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
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Sayfa yenileme ve medya geçişleri sırasında ardışık oturum olayları birleştirilerek anlık işlemci sıçramaları azaltıldı.",
                        "Reduced CPU spikes during page reloads and media transitions by coalescing rapid session events.",
                        "通过合并连续会话事件，降低了页面刷新和媒体切换时的瞬时 CPU 峰值。",
                        "Se redujeron los picos de CPU durante la recarga de páginas y cambios de medios al combinar eventos rápidos de sesión.",
                        "Снижены скачки нагрузки на процессор при обновлении страниц и смене медиа за счёт объединения частых событий сеансов.",
                        "CPU-Spitzen beim Neuladen von Seiten und Medienwechseln durch Zusammenführen schneller Sitzungsereignisse reduziert.",
                        "Réduction des pics CPU lors du rechargement de pages et des changements de média en regroupant les événements rapides.",
                        "ページ再読み込みやメディア切り替え時の連続セッションイベントを統合し、瞬間的な CPU 負荷を抑えました。",
                        "페이지 새로고침 및 미디어 전환 시 연속 세션 이벤트를 통합해 순간적인 CPU 사용량 급증을 줄였습니다.",
                        "Redução de picos de CPU ao recarregar páginas e alternar mídias ao agrupar eventos rápidos de sessão.",
                        "Ridotti i picchi della CPU durante il ricaricamento delle pagine e i cambi multimediali raggruppando gli eventi rapidi.",
                        "Zmniejszono skoki użycia procesora podczas odświeżania stron i zmian multimediów dzięki łączeniu szybkich zdarzeń sesji.",
                        "Vähennettiin suorittimen kuormituspiikkejä sivun päivitysten ja median vaihdon aikana yhdistämällä nopeat istuntotapahtumat.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Ana pencere ve sistem tepsisi penceresi gizliyken gereksiz arayüz yenilemeleri atlanırken tepsi durumu anlık tutulmaya devam edildi.",
                        "Skipped unnecessary UI redraws while the main window and tray flyout are hidden while keeping tray status up to date.",
                        "在主窗口和托盘弹出窗口隐藏时跳过不必要的界面重绘，同时保持托盘状态实时更新。",
                        "Se omitieron redibujos innecesarios de la interfaz cuando la ventana principal y el menú de bandeja están ocultos, manteniendo el estado al día.",
                        "Пропускается лишняя перерисовка интерфейса при скрытом главном окне и окне в трее при сохранении актуального статуса в трее.",
                        "Unnötiges Neuzeichnen der Oberfläche bei ausgeblendetem Hauptfenster und Tray-Flyout übersprungen, während der Tray-Status aktuell bleibt.",
                        "Les redessins inutiles sont ignorés lorsque la fenêtre principale et le menu de zone de notification sont masqués tout en gardant l'état à jour.",
                        "メインウィンドウとトレイポップアップが非表示の間の不要な再描画を省略し、トレイの状態は最新に保つようにしました。",
                        "기본 창과 트레이 플라이아웃이 숨겨져 있을 때 불필요한 UI 다시 그리기를 건너뛰면서 트레이 상태는 최신으로 유지합니다.",
                        "Redesenho desnecessário da interface ignorado quando a janela principal e o painel da bandeja estão ocultos, mantendo o status atualizado.",
                        "Saltati i ridisegni superflui dell'interfaccia quando la finestra principale e il riquadro nell'area di notifica sono nascosti, mantenendo lo stato aggiornato.",
                        "Pominięto zbędne odświeżanie interfejsu przy ukrytym oknie głównym i wysuwanym menu zasobnika, zachowując aktualny stan zasobnika.",
                        "Ohitettiin tarpeeton käyttöliittymän uudelleenpiirto pääikkunan ja ilmaisinalueen ponnahdusikkunan ollessa piilotettuna pitäen tilan silti ajan tasalla.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Uygulama simge önbelleği güvenli sınırla optimize edildi ve daha düşük bellek ve dosya boyutu için Native AOT iyileştirmeleri uygulandı.",
                        "Added bounded application icon caching and Native AOT optimizations for lower memory usage and a smaller executable.",
                        "为应用图标缓存添加了安全上限，并应用 Native AOT 优化以降低内存占用并减小文件体积。",
                        "Se añadió un límite seguro en la caché de iconos de aplicaciones y optimizaciones Native AOT para reducir la memoria y el tamaño del archivo.",
                        "Добавлено ограниченное кэширование значков приложений и оптимизации Native AOT для снижения расхода памяти и размера файла.",
                        "Begrenztes App-Symbol-Caching und Native-AOT-Optimierungen für geringeren Speicherverbrauch und kleinere Dateigröße hinzugefügt.",
                        "Ajout d'une mise en cache bornée des icônes d'application et d'optimisations Native AOT pour réduire la mémoire et la taille de l'exécutable.",
                        "アプリ アイコン キャッシュに安全な上限を設け、Native AOT の最適化によりメモリ使用量とファイルサイズを削減しました。",
                        "앱 아이콘 캐시에 안전한 상한을 적용하고 Native AOT 최적화를 통해 메모리 사용량과 실행 파일 크기를 줄였습니다.",
                        "Adicionado cache limitado para ícones de aplicativos e otimizações Native AOT para menor uso de memória e arquivo menor.",
                        "Aggiunta cache limitata per le icone delle app e ottimizzazioni Native AOT per ridurre l'uso di memoria e la dimensione del file.",
                        "Dodano ograniczoną pamięć podręczną ikon aplikacji oraz optymalizacje Native AOT zmniejszające zużycie pamięci i rozmiar pliku.",
                        "Lisättiin rajoitettu sovelluskuvakkeiden välimuisti sekä Native AOT -optimointeja muistinkäytön ja tiedostokoon pienentämiseksi.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Uzun süreli kullanımda gereksiz bellek ve kaynak kullanımına yol açabilen arka plan ayırmaları ve nesne temizliği düzeltildi.",
                        "Fixed background allocations and resource cleanup issues to keep long-running idle memory usage low.",
                        "修复了可能导致长时间运行后产生额外内存与资源占用的后台分配及对象清理问题。",
                        "Se corrigieron asignaciones en segundo plano y problemas de limpieza de recursos para mantener bajo el consumo de memoria en reposo.",
                        "Исправлены фоновые выделения памяти и очистка ресурсов для поддержания низкого потребления памяти при длительной работе.",
                        "Hintergrundallokationen und Ressourcenbereinigung korrigiert, um den Speicherverbrauch im Dauerbetrieb niedrig zu halten.",
                        "Correction d'allocations en arrière-plan et du nettoyage des ressources afin de maintenir une faible consommation mémoire au repos.",
                        "長時間使用時に不要なメモリやリソース消費を引き起こし得るバックグラウンドの割り当てと解放処理を修正しました。",
                        "장시간 실행 시 불필요한 메모리와 리소스 점유를 유발할 수 있는 백그라운드 할당 및 정리 문제를 수정했습니다.",
                        "Corrigidas alocações em segundo plano e limpeza de recursos para manter baixo o uso de memória em execução contínua.",
                        "Risolti problemi di allocazione in background e pulizia delle risorse per mantenere basso il consumo di memoria a lungo termine.",
                        "Naprawiono alokacje w tle oraz zwalnianie zasobów, aby utrzymać niskie zużycie pamięci podczas długiej pracy w spoczynku.",
                        "Korjattiin taustavarauksia ja resurssien vapauttamista, jotta muistinkäyttö pysyy pienenä pitkässä käytössä."))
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
