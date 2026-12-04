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
    public const string CatalogVersion = "1.6.5";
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
                        "Chrome, Brave, Opera ve Vivaldi için Ayarlar içinden tek tıkla Chrome Web Store kurulumu eklendi.",
                        "Added one-click Chrome Web Store installation for Chrome, Brave, Opera, and Vivaldi right inside Settings.",
                        "在设置中为 Chrome、Brave、Opera 和 Vivaldi 新增了一键跳转 Chrome 应用商店安装功能。",
                        "Se añadió la instalación en un clic desde Chrome Web Store para Chrome, Brave, Opera y Vivaldi en Ajustes.",
                        "В настройки добавлена установка в один клик из Chrome Web Store для Chrome, Brave, Opera и Vivaldi.",
                        "Ein-Klick-Installation aus dem Chrome Web Store für Chrome, Brave, Opera und Vivaldi direkt in den Einstellungen hinzugefügt.",
                        "Ajout de l'installation en un clic depuis le Chrome Web Store pour Chrome, Brave, Opera et Vivaldi dans les Paramètres.",
                        "設定画面から Chrome、Brave、Opera、Vivaldi 向けに Chrome ウェブストアのワンクリック導入を追加しました。",
                        "설정에서 Chrome, Brave, Opera 및 Vivaldi용 Chrome 웹 스토어 원클릭 설치 기능을 추가했습니다.",
                        "Adicionada instalação em um clique pela Chrome Web Store para Chrome, Brave, Opera e Vivaldi nas Configurações.",
                        "Aggiunta l'installazione in un clic dal Chrome Web Store per Chrome, Brave, Opera e Vivaldi nelle Impostazioni.",
                        "Dodano instalację jednym kliknięciem z Chrome Web Store dla Chrome, Brave, Opera i Vivaldi w Ustawieniach.",
                        "Lisättiin yhden klikkauksen Chrome Web Store -asennus Chrome-, Brave-, Opera- ja Vivaldi-selaimille Asetuksiin.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Ayarlar'daki Tarayıcı Eklentisi bölümü Chrome, Edge ve Firefox için üç doğrudan mağaza butonuna sadeleştirildi.",
                        "Simplified the Browser Extension section in Settings into three direct store buttons for Chrome, Edge, and Firefox.",
                        "将设置中的浏览器扩展区域简化为 Chrome、Edge 和 Firefox 三个直达商店按钮。",
                        "Se simplificó la sección de extensión del navegador en Ajustes a tres botones directos de tienda para Chrome, Edge y Firefox.",
                        "Раздел расширений браузера в настройках упрощён до трёх прямых кнопок магазинов для Chrome, Edge и Firefox.",
                        "Der Bereich für Browser-Erweiterungen in den Einstellungen wurde auf drei direkte Store-Buttons für Chrome, Edge und Firefox vereinfacht.",
                        "Simplification de la section Extension navigateur dans les Paramètres en trois boutons directs vers les boutiques Chrome, Edge et Firefox.",
                        "設定のブラウザ拡張セクションを Chrome・Edge・Firefox 向けの 3 つの直接ストアボタンへ整理しました。",
                        "설정의 브라우저 확장 프로그램 섹션을 Chrome, Edge, Firefox용 3개 스토어 바로가기 버튼으로 단순화했습니다.",
                        "Simplificada a seção de Extensão de Navegador nas Configurações para três botões diretos das lojas Chrome, Edge e Firefox.",
                        "Semplificata la sezione Estensione browser nelle Impostazioni in tre pulsanti diretti agli store di Chrome, Edge e Firefox.",
                        "Uproszczono sekcję rozszerzeń przeglądarki w Ustawieniach do trzech bezpośrednich przycisków sklepów dla Chrome, Edge i Firefox.",
                        "Selaimen laajennusosio Asetuksissa yksinkertaistettiin kolmeksi suoraksi kauppanapiksi Chrome-, Edge- ja Firefox-selaimille.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Daha temiz ve hafif kurulum için eski manuel eklenti yükleme rehberi ve yerel paket dosyaları kaldırıldı.",
                        "Removed the legacy manual extension sideloading guide and bundled extension files for a cleaner, smaller installation.",
                        "移除了旧版手动扩展加载指南及本地捆绑扩展文件，使安装包更加精简干净。",
                        "Se eliminó la guía manual heredada y los archivos locales de extensión para lograr una instalación más limpia y ligera.",
                        "Устаревшее руководство по ручной установке и локальные файлы расширений удалены для более чистой и компактной сборки.",
                        "Veraltete manuelle Installationsanleitung und lokal gebündelte Erweiterungsdateien für eine schlankere Installation entfernt.",
                        "Suppression de l'ancien guide d'installation manuelle et des fichiers locaux pour une installation plus légère et plus propre.",
                        "旧来の手動拡張導入ガイドとローカル同梱ファイルを削除し、より軽量でクリーンな構成にしました。",
                        "더 깔끔하고 가벼운 설치를 위해 기존 수동 확장 설치 가이드와 번들 파일을 제거했습니다.",
                        "Removido o guia manual legado de instalação e os arquivos locais para uma instalação mais limpa e menor.",
                        "Rimossa la vecchia guida manuale e i file locali dell'estensione per un'installazione più pulita e leggera.",
                        "Usunięto stary przewodnik ręcznej instalacji i lokalne pliki rozszerzeń, aby instalacja była lżejsza i czystsza.",
                        "Vanha manuaalinen asennusopas ja paikalliset laajennustiedostot poistettiin puhtaamman ja kevyemmän asennuksen vuoksi."))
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
