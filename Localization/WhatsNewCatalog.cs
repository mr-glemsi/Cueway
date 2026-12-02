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
    public const string CatalogVersion = "1.6.3";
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
                        "Yenilikler penceresi daha sade ve okunaklı bir tasarımla yenilendi; uzun satırlar kesilmeden tam gösteriliyor.",
                        "Redesigned the What's New window with a cleaner, simpler layout and full multi-line text support.",
                        "重新设计了更新说明窗口，采用更简洁清晰的布局，并完整支持多行文本显示。",
                        "Se rediseñó la ventana de Novedades con un diseño más limpio y soporte completo para varias líneas.",
                        "Окно «Что нового» получило более лаконичный дизайн и полную поддержку многострочного текста без обрезания.",
                        "Das Fenster „Was ist neu“ wurde schlichter gestaltet und unterstützt jetzt vollständigen mehrzeiligen Text.",
                        "La fenêtre Nouveautés adopte une mise en page plus sobre avec un affichage complet sur plusieurs lignes.",
                        "新機能ウィンドウをよりシンプルで見やすいレイアウトに刷新し、複数行テキストが途切れず表示されるようになりました。",
                        "새로운 기능 창을 더 깔끔하고 단순한 레이아웃으로 개편하고 여러 줄 텍스트를 잘림 없이 표시합니다.",
                        "A janela Novidades foi redesenhada com um visual mais limpo e suporte completo a várias linhas.",
                        "La finestra Novità è stata ridisegnata con un layout più pulito e supporto completo al testo su più righe.",
                        "Okno Co nowego zyskało prostszy, czytelniejszy układ i pełną obsługę tekstu wielowierszowego.",
                        "Uutta-ikkuna uudistettiin selkeämmäksi ja pidemmät rivit näkyvät nyt kokonaan ilman katkeamista.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Yenilikler içeriği 13 dilde aktif sürümle birebir eşleşecek şekilde güncellendi; yeni sürümlerde GitHub desteği eklendi.",
                        "Updated What's New notes to match the current version in all 13 languages, with automatic GitHub fallback.",
                        "更新说明现已在全部 13 种语言中与当前版本精准对应，并支持自动从 GitHub 获取最新说明。",
                        "Las notas de Novedades ahora coinciden con la versión actual en los 13 idiomas, con respaldo automático de GitHub.",
                        "Список изменений теперь точно соответствует текущей версии на всех 13 языках с автоматической загрузкой с GitHub.",
                        "Die Hinweise entsprechen jetzt in allen 13 Sprachen genau der aktuellen Version, mit automatischem GitHub-Fallback.",
                        "Les notes correspondent désormais exactement à la version actuelle dans les 13 langues, avec repli automatique sur GitHub.",
                        "変更内容が全13言語で現在のバージョンに正確に一致するようになり、未登録バージョンではGitHubから自動取得します。",
                        "새로운 기능 안내가 13개 언어 모두에서 현재 버전과 정확히 일치하며 자동 GitHub 백업을 지원합니다.",
                        "As notas de Novidades agora correspondem à versão atual em todos os 13 idiomas, com suporte automático do GitHub.",
                        "Le note di Novità ora corrispondono esattamente alla versione corrente in tutte le 13 lingue, con recupero automatico da GitHub.",
                        "Opisy zmian odpowiadają teraz dokładnie bieżącej wersji we wszystkich 13 językach z automatycznym pobieraniem z GitHuba.",
                        "Julkaisutiedot vastaavat nyt tarkasti nykyistä versiota kaikilla 13 kielellä automaattisella GitHub-tuella.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Çoklu süreçli uygulamalarda ses çıkışı geçiş hızı ve tepki süresi iyileştirildi.",
                        "Improved audio output switching speed and responsiveness across multi-process apps.",
                        "提升了多进程应用的音频输出切换速度与响应表现。",
                        "Se mejoró la velocidad y respuesta al cambiar de salida de audio en aplicaciones multiproceso.",
                        "Ускорен отклик и переключение устройства вывода звука для многопроцессных приложений.",
                        "Die Geschwindigkeit und Reaktionsfähigkeit beim Wechsel der Audioausgabe für Mehrprozess-Apps wurde verbessert.",
                        "Amélioration de la vitesse et de la réactivité du changement de sortie audio pour les applications multiprocessus.",
                        "マルチプロセスアプリでの音声出力切り替え速度と応答性を改善しました。",
                        "다중 프로세스 앱에서 오디오 출력 전환 속도와 반응성을 개선했습니다.",
                        "Melhorada a velocidade e a resposta ao alternar a saída de áudio em aplicativos multiprocesso.",
                        "Migliorata la velocità e la reattività del cambio di uscita audio nelle app multiprocesso.",
                        "Poprawiono szybkość i responsywność przełączania wyjścia audio w aplikacjach wieloprocesowych.",
                        "Parannettiin äänilähdön vaihdon nopeutta ja vasteaikaa moniprosessisovelluksissa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Sistem tepsisindeki genel ses cihazı geçişinin daha önce başka cihaza atanmış uygulamaları taşımaması sorunu giderildi.",
                        "Fixed tray global audio device switching not moving apps that were previously assigned to another device.",
                        "修复了从托盘切换全局音频设备时，之前单独指定过设备的应用程序不会跟随切换的问题。",
                        "Se corrigió el fallo por el que el cambio global de audio en la bandeja no movía apps asignadas antes a otro dispositivo.",
                        "Исправлена ошибка, из-за которой глобальное переключение звука из трея не переносило ранее закреплённые приложения.",
                        "Behoben: Der globale Audiowechsel im Tray verschob zuvor einzeln zugewiesene Apps nicht auf das neue Gerät.",
                        "Correction du changement global de périphérique audio dans la barre des tâches qui ne déplaçait pas les apps déjà assignées.",
                        "トレイから全体の音声出力を切り替えた際、以前に別デバイスへ割り当てたアプリが移動しない不具合を修正しました。",
                        "트레이에서 전역 오디오 장치를 전환할 때 이전에 다른 장치에 지정된 앱이 이동하지 않던 문제를 수정했습니다.",
                        "Corrigido o problema em que a troca global de áudio na bandeja não movia aplicativos atribuídos antes a outro dispositivo.",
                        "Risolto il problema per cui il cambio audio globale dalla barra di sistema non spostava le app assegnate in precedenza.",
                        "Naprawiono błąd, przez który globalna zmiana urządzenia audio w zasobniku nie przenosiła wcześniej przypisanych aplikacji.",
                        "Korjattiin ongelma, jossa ilmaisinalueen yleinen äänilaitteen vaihto ei siirtänyt aiemmin toiselle laitteelle kiinnitettyjä sovelluksia.")),
                new WhatsNewItem(
                    WhatsNewCategory.Fixed,
                    Strings.Tr(
                        "Uygulama bazlı ses menüsünde aktif varsayılan cihaz seçildiğinde eski sabitlemenin temizlenmemesi düzeltildi.",
                        "Fixed app-level audio routing so selecting the active default device clears any stale override cleanly.",
                        "修复了在应用级音频菜单中选择当前默认设备时未清除旧固定设置的问题。",
                        "Se corrigió el enrutamiento por aplicación para que elegir el dispositivo predeterminado limpie cualquier anulación previa.",
                        "Исправлена маршрутизация приложений: выбор текущего устройства по умолчанию теперь корректно снимает старую привязку.",
                        "App-spezifisches Audio-Routing korrigiert: Die Wahl des aktiven Standardgeräts entfernt alte Zuweisungen sauber.",
                        "Correction du routage audio par application : sélectionner le périphérique par défaut actif efface proprement l'ancienne règle.",
                        "アプリ別の音声出力で現在の既定デバイスを選んだ際、古い固定割り当てがきれいに解除されるよう修正しました。",
                        "앱별 오디오 라우팅에서 현재 기본 장치를 선택할 때 이전 고정 설정이 깔끔하게 해제되도록 수정했습니다.",
                        "Corrigido o roteamento de áudio por aplicativo para limpar substituições antigas ao escolher o dispositivo padrão ativo.",
                        "Corretto il routing audio per singola app in modo che la scelta del dispositivo predefinito pulisca le vecchie assegnazioni.",
                        "Poprawiono kierowanie dźwięku dla aplikacji, aby wybór aktywnego urządzenia domyślnego czyścił stare przypisanie.",
                        "Korjattiin sovelluskohtainen äänireititys niin, että nykyisen oletuslaitteen valinta tyhjentää vanhan kiinnityksen."))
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
