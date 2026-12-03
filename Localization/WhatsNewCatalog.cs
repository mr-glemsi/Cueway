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
    public const string CatalogVersion = "1.6.4";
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
                        "Microsoft Store kullanıcıları için uygulama içi güncelleme bildirimleri, canlı indirme ilerlemesi ve tek tıkla kurulum eklendi.",
                        "Added native in-app update notifications, live download progress, and one-click installation for Microsoft Store users.",
                        "为 Microsoft Store 用户新增了应用内更新通知、实时下载进度条与一键安装功能。",
                        "Se añadieron notificaciones de actualización en la app, progreso de descarga en vivo e instalación en un clic para Microsoft Store.",
                        "Для пользователей Microsoft Store добавлены встроенные уведомления об обновлениях, прогресс загрузки и установка в один клик.",
                        "Für Microsoft Store-Nutzer wurden In-App-Update-Benachrichtigungen, Live-Fortschritt und Ein-Klick-Installation hinzugefügt.",
                        "Ajout des notifications de mise à jour intégrées, de la progression en direct et de l'installation en un clic pour Microsoft Store.",
                        "Microsoft Store ユーザー向けにアプリ内の更新通知、リアルタイムのダウンロード進捗表示、ワンクリックインストールを追加しました。",
                        "Microsoft Store 사용자를 위해 앱 내 업데이트 알림, 실시간 다운로드 진행률 표시 및 원클릭 설치 기능을 추가했습니다.",
                        "Adicionadas notificações de atualização no app, progresso de download em tempo real e instalação em um clique para a Microsoft Store.",
                        "Aggiunte notifiche di aggiornamento in-app, avanzamento del download in tempo reale e installazione in un clic per Microsoft Store.",
                        "Dodano powiadomienia o aktualizacjach w aplikacji, podgląd postępu pobierania i instalację jednym kliknięciem dla Microsoft Store.",
                        "Lisättiin sovelluksen sisäiset päivitysilmoitukset, reaaliaikainen latauksen edistyminen ja yhden klikkauksen asennus Microsoft Store -käyttäjille.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Microsoft Store kurulumları için Ayarlar bölümüne otomatik ve manuel güncelleme kontrolü eklendi.",
                        "Added automatic and manual update checks in Settings for Microsoft Store installations.",
                        "在设置中为 Microsoft Store 安装版本新增了自动与手动更新检查。",
                        "Se añadió la comprobación automática y manual de actualizaciones en Ajustes para instalaciones de Microsoft Store.",
                        "В настройки добавлена автоматическая и ручная проверка обновлений для версий из Microsoft Store.",
                        "Automatische und manuelle Update-Prüfungen in den Einstellungen für Microsoft Store-Installationen hinzugefügt.",
                        "Ajout de la vérification automatique et manuelle des mises à jour dans les Paramètres pour les installations Microsoft Store.",
                        "Microsoft Store 版向けに、設定画面へ自動および手動のアップデート確認を追加しました。",
                        "Microsoft Store 설치 버전을 위해 설정에 자동 및 수동 업데이트 확인 기능을 추가했습니다.",
                        "Adicionada verificação automática e manual de atualizações nas Configurações para instalações da Microsoft Store.",
                        "Aggiunto il controllo automatico e manuale degli aggiornamenti nelle Impostazioni per le installazioni da Microsoft Store.",
                        "Dodano automatyczne i ręczne sprawdzanie aktualizacji w Ustawieniach dla instalacji z Microsoft Store.",
                        "Lisättiin automaattinen ja manuaalinen päivitysten tarkistus Asetuksiin Microsoft Store -asennuksille.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Güncelleme bildirim çubukları, tepsi uyarıları ve ilerleme göstergeleri hem GitHub hem de Microsoft Store sürümlerinde sorunsuz çalışacak şekilde güncellendi.",
                        "Updated update banners, tray alerts, and progress indicators to work seamlessly across both GitHub and Microsoft Store editions.",
                        "优化了更新横幅、托盘提示与进度条，使其在 GitHub 与 Microsoft Store 版本中保持一致的流畅体验。",
                        "Se actualizaron los avisos, alertas en la bandeja e indicadores de progreso para funcionar igual en GitHub y Microsoft Store.",
                        "Баннеры обновлений, уведомления в трее и индикаторы прогресса адаптированы для единой работы в версиях из GitHub и Microsoft Store.",
                        "Update-Banner, Tray-Hinweise und Fortschrittsanzeigen funktionieren nun nahtlos sowohl in der GitHub- als auch in der Microsoft Store-Version.",
                        "Les bannières, alertes de zone de notification et barres de progression fonctionnent désormais de manière fluide sur les éditions GitHub et Microsoft Store.",
                        "アップデートバナー、トレイ通知、進捗バーが GitHub 版と Microsoft Store 版の両方でシームレスに動作するよう改善しました。",
                        "업데이트 배너, 트레이 알림 및 진행 표시줄이 GitHub 및 Microsoft Store 버전 모두에서 매끄럽게 작동하도록 개선했습니다.",
                        "Banners de atualização, alertas na bandeja e barras de progresso agora funcionam perfeitamente nas edições GitHub e Microsoft Store.",
                        "Banner di aggiornamento, avvisi nella barra e indicatori di avanzamento ora funzionano in modo fluido sia su GitHub che su Microsoft Store.",
                        "Banery aktualizacji, powiadomienia w zasobniku i paski postępu działają teraz płynnie zarówno w wydaniu GitHub, jak i Microsoft Store.",
                        "Päivityspalkit, ilmoitusalueen hälytykset ja edistymispalkit päivitettiin toimimaan saumattomasti sekä GitHub- että Microsoft Store -versioissa."))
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
