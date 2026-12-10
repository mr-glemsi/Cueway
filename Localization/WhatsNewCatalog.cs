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
    public const string CatalogVersion = "1.7.2";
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
                        "Öncelikli uygulama duraklatılmışken ses ve susturma kısayolları o an aktif oynatılan medyayı kontrol edecek şekilde güncellendi.",
                        "Updated volume and mute shortcuts to control the currently playing media when the top-priority app is paused.",
                        "当最高优先级应用处于暂停状态时，音量和静音快捷键现会自动控制当前正在播放的媒体。",
                        "Los atajos de volumen y silencio ahora controlan el contenido en reproducción activa cuando la aplicación prioritaria está en pausa.",
                        "Когда приоритетное приложение на паузе, горячие клавиши громкости и отключения звука теперь управляют текущим активным воспроизведением.",
                        "Lautstärke- und Stummschalt-Kürzel steuern nun das aktiv laufende Medium, wenn die priorisierte App pausiert ist.",
                        "Les raccourcis de volume et de coupure du son contrôlent désormais le média en cours de lecture lorsque l'application prioritaire est en pause.",
                        "最優先アプリが一時停止中の場合、音量およびミュートショートカットが現在再生中のメディアを操作するよう更新しました。",
                        "최우선 앱이 일시 정지된 상태에서는 볼륨 및 음소거 단축키가 현재 재생 중인 미디어를 제어하도록 업데이트했습니다.",
                        "Os atalhos de volume e mudo agora controlam a mídia em reprodução ativa quando o aplicativo prioritário está pausado.",
                        "Le scorciatoie di volume e muto ora controllano il contenuto in riproduzione attiva quando l'app prioritaria è in pausa.",
                        "Skróty głośności i wyciszenia sterują teraz aktualnie odtwarzanym materiałem, gdy aplikacja priorytetowa jest wstrzymana.",
                        "Äänenvoimakkuuden ja mykistyksen pikanäppäimet ohjaavat nyt aktiivisesti toistettavaa mediaa, kun ensisijainen sovellus on keskeytetty.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Öncelikli sekme veya uygulama ekranda açıkken duraklatma ya da yükleme sırasında medya kısayollarının odağı koruması iyileştirildi.",
                        "Improved shortcut targeting so media controls stay on the priority tab or app currently in view while paused or loading.",
                        "优化了快捷键目标判定，当优先标签页或应用正在前端显示且处于暂停或加载状态时保持对其控制。",
                        "Se mejoró la selección de destino para que los controles permanezcan en la pestaña o aplicación prioritaria visible mientras está en pausa o cargando.",
                        "Улучшено удержание цели: при паузе или загрузке открытой на экране приоритетной вкладки или программы управление остаётся на ней.",
                        "Die Zielerkennung wurde verbessert, sodass Medienkürzel bei pausierten oder ladenden Tabs und Apps im Vordergrund bleiben.",
                        "Ciblage amélioré afin que les raccourcis restent sur l'onglet ou l'application prioritaire affichée à l'écran même en pause ou en chargement.",
                        "前面に表示されている優先タブやアプリが一時停止中や読み込み中でも、メディアショートカットの対象が切り替わらないよう改善しました。",
                        "화면에 표시된 우선순위 탭이나 앱이 일시 정지 또는 로딩 중일 때도 미디어 단축키 대상이 유지되도록 개선했습니다.",
                        "Melhorada a seleção de destino para que os atalhos permaneçam na aba ou aplicativo prioritário em foco durante pausas ou carregamentos.",
                        "Migliorato il targeting delle scorciatoie affinché i controlli restino sulla scheda o app prioritaria in primo piano durante pausa o caricamento.",
                        "Ulepszono kierowanie skrótów, aby kontrola pozostawała na aktywnej na ekranie karcie lub aplikacji nawet podczas pauzy lub ładowania.",
                        "Parannettiin pikanäppäinten kohdistusta niin, että ohjaus pysyy näytöllä olevassa ensisijaisessa välilehdessä tai sovelluksessa tauon ja latauksen aikana.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Bölüm veya içerik geçişi sırasında sonraki ve önceki kısayolların arka plandaki medyayı etkilemesi düzeltildi.",
                        "Fixed next and previous shortcuts occasionally affecting background media while switching between episodes or items.",
                        "修复了在切换剧集或内容时下一项和上一项快捷键偶尔误触后台媒体的问题。",
                        "Se corrigió un problema por el que los atajos de siguiente y anterior podían afectar al contenido en segundo plano al cambiar de episodio.",
                        "Исправлена ошибка, из-за которой клавиши перехода к следующему и предыдущему иногда затрагивали фоновое воспроизведение при переключении эпизодов.",
                        "Behoben: Beim Wechseln zwischen Folgen oder Titeln konnten Weiter- und Zurück-Kürzel gelegentlich Hintergrundmedien beeinflussen.",
                        "Correction d'un problème où les raccourcis suivant et précédent pouvaient parfois affecter un média en arrière-plan lors du changement d'épisode.",
                        "エピソードやコンテンツの切り替え時に、次へ・前へショートカットがバックグラウンドのメディアに影響することがある問題を修正しました。",
                        "에피소드나 콘텐츠 전환 중에 다음 및 이전 단축키가 백그라운드 미디어에 간헐적으로 영향을 주던 문제를 수정했습니다.",
                        "Corrigido um problema em que os atalhos de próximo e anterior podiam afetar mídias em segundo plano ao alternar entre episódios.",
                        "Risolto un problema per cui le scorciatoie successivo e precedente potevano influire sui contenuti in background durante il cambio di episodio.",
                        "Naprawiono błąd, przez który skróty następny i poprzedni mogły wpływać na odtwarzanie w tle podczas przełączania odcinków.",
                        "Korjattiin ongelma, jossa seuraava- ja edellinen-pikanäppäimet saattoivat toisinaan vaikuttaa taustalla toistuvaan mediaan jaksojen vaihdon aikana."))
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
