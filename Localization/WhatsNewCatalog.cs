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
    public const string CatalogVersion = "1.7.9";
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
                        "Ayarlar ekranına yerel tarayıcı oturumu taramasını istediğiniz zaman açıp kapatabileceğiniz gizlilik seçeneği eklendi.",
                        "Added a privacy setting to turn local browser session scanning on or off at any time without affecting the companion extension.",
                        "在设置中新增隐私开关，可随时开启或关闭本地浏览器会话扫描，且不影响伴侣扩展正常使用。",
                        "Se añadió una opción de privacidad en Ajustes para activar o desactivar en cualquier momento el escaneo local de sesiones del navegador.",
                        "В настройках добавлен переключатель конфиденциальности, позволяющий в любой момент включать или отключать сканирование локальных сессий браузера.",
                        "In den Einstellungen wurde eine Datenschutzoption hinzugefügt, mit der das lokale Scannen von Browsersitzungen jederzeit ein- oder ausgeschaltet werden kann.",
                        "Ajout d’une option de confidentialité dans les paramètres pour activer ou désactiver à tout moment l’analyse locale des sessions du navigateur.",
                        "設定にプライバシー項目を追加し、ローカルのブラウザセッションスキャンをいつでもオン・オフできるようになりました。",
                        "설정에서 로컬 브라우저 세션 스캔을 언제든지 켜고 끌 수 있는 개인정보 보호 옵션을 추가했습니다.",
                        "Adicionada uma opção de privacidade nas Configurações para ativar ou desativar a verificação local de sessões do navegador a qualquer momento.",
                        "Aggiunta nelle Impostazioni un’opzione di privacy per attivare o disattivare in qualsiasi momento la scansione locale delle sessioni del browser.",
                        "Dodano w Ustawieniach opcję prywatności pozwalającą w każdej chwili włączyć lub wyłączyć skanowanie lokalnych sesji przeglądarki.",
                        "Asetuksiin lisättiin tietosuoja-asetus, jolla paikallisten selainistuntojen skannauksen voi ottaa käyttöön tai pois käytöstä milloin tahansa.")),
                new WhatsNewItem(
                    WhatsNewCategory.Added,
                    Strings.Tr(
                        "Her iki tarayıcı eklentisine tarayıcı dilini otomatik takip eden tam 13 dil desteği eklendi.",
                        "Added full 13-language support to both browser companion extensions, automatically following your browser language.",
                        "为两款浏览器伴侣扩展新增完整的 13 种语言支持，并自动跟随浏览器界面语言。",
                        "Se añadió compatibilidad completa con 13 idiomas en ambas extensiones del navegador siguiendo automáticamente el idioma del navegador.",
                        "В оба расширения браузера добавлена полная поддержка 13 языков с автоматическим выбором языка интерфейса браузера.",
                        "Beide Browser-Erweiterungen unterstützen nun alle 13 Sprachen und folgen automatisch der Browsersprache.",
                        "Ajout de la prise en charge complète des 13 langues dans les deux extensions navigateur, suivant automatiquement la langue du navigateur.",
                        "両方のブラウザ拡張機能で全 13 言語に対応し、ブラウザの表示言語に自動で切り替わるようになりました。",
                        "두 브라우저 확장 프로그램 모두에 13개 언어 지원을 추가했으며 브라우저 언어를 자동으로 따릅니다.",
                        "Adicionado suporte completo a 13 idiomas em ambas as extensões do navegador, seguindo automaticamente o idioma do navegador.",
                        "Aggiunto il supporto completo a 13 lingue in entrambe le estensioni del browser, seguendo automaticamente la lingua del browser.",
                        "Dodano pełną obsługę 13 języków w obu rozszerzeniach przeglądarki z automatycznym dopasowaniem do języka przeglądarki.",
                        "Molempiin selainlaajennuksiin lisättiin täysi 13 kielen tuki, joka seuraa automaattisesti selaimen kieltä.")),
                new WhatsNewItem(
                    WhatsNewCategory.Improved,
                    Strings.Tr(
                        "Kalan pencere materyali adları ve saf siyah tema başlığı tüm 13 masaüstü diline yerelleştirildi.",
                        "Localized remaining window material labels and the pure black theme preset across all 13 desktop languages.",
                        "将剩余的窗口材质名称和纯黑主题名称完整本地化至全部 13 种桌面语言。",
                        "Se localizaron las etiquetas de materiales de ventana restantes y el tema negro puro en los 13 idiomas de escritorio.",
                        "Локализованы оставшиеся названия материалов окна и тема глубокого чёрного цвета на всех 13 языках интерфейса.",
                        "Verbleibende Namen von Fenstermaterialien und das tiefschwarze Design wurden in allen 13 Desktop-Sprachen lokalisiert.",
                        "Les noms restants des matériaux de fenêtre et du thème noir pur ont été traduits dans les 13 langues de l’application.",
                        "残っていたウィンドウ素材名とピュアブラックテーマ名を全 13 言語にローカライズしました。",
                        "남아 있던 창 재질 이름과 순수 검정 테마 이름을 13개 데스크톱 언어 전체에 현지화했습니다.",
                        "Os nomes restantes de materiais de janela e o tema preto puro foram traduzidos para todos os 13 idiomas do aplicativo.",
                        "Localizzate le etichette residue dei materiali finestra e il tema nero puro in tutte le 13 lingue dell’app.",
                        "Przetłumaczono pozostałe nazwy materiałów okien oraz czysto czarny motyw na wszystkie 13 języków aplikacji.",
                        "Loput ikkunamateriaalien nimet ja puhtaan mustan teeman nimi käännettiin kaikille 13 työpöytäkielelle."))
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
