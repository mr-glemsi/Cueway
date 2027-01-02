namespace Cueway.Localization;

internal enum AppLanguage
{
    Tr = 0,
    En = 1,
    Zh = 2,
    Es = 3,
    Ru = 4,
    De = 5,
    Fr = 6,
    Ja = 7,
    Ko = 8,
    Pt = 9,
    It = 10,
    Pl = 11,
    Fi = 12
}

internal readonly record struct LanguageOption(AppLanguage Language, string Code, string NativeName);

internal static class Strings
{
    private static readonly bool IsWindows11OrLater = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
    private static volatile int _current = (int)AppLanguage.Tr;
    private static volatile int _runtimeOverride = -1;
    private static volatile string? _runtimeFontFamily;

    public static AppLanguage Current
    {
        get
        {
            int ov = _runtimeOverride;
            return ov >= 0 ? (AppLanguage)ov : (AppLanguage)_current;
        }
    }

    public static string ResolveDirectWriteFontFamily()
    {
        string? rfFont = _runtimeFontFamily;
        if (!string.IsNullOrWhiteSpace(rfFont))
            return rfFont;

        return Current switch
        {
            AppLanguage.Zh => "Microsoft YaHei UI",
            AppLanguage.Ja => "Yu Gothic UI",
            AppLanguage.Ko => "Malgun Gothic",
            _ => IsWindows11OrLater ? "Segoe UI Variable Text" : "Segoe UI"
        };
    }

    public static string ResolveDirectWriteLocale() => Current switch
    {
        AppLanguage.Tr => "tr-TR",
        AppLanguage.En => "en-US",
        AppLanguage.Zh => "zh-CN",
        AppLanguage.Es => "es-ES",
        AppLanguage.Ru => "ru-RU",
        AppLanguage.De => "de-DE",
        AppLanguage.Fr => "fr-FR",
        AppLanguage.Ja => "ja-JP",
        AppLanguage.Ko => "ko-KR",
        AppLanguage.Pt => "pt-BR",
        AppLanguage.It => "it-IT",
        AppLanguage.Pl => "pl-PL",
        AppLanguage.Fi => "fi-FI",
        _ => "en-US"
    };

    public static (string FaceName, int Weight) ResolveFont(int requestedWeight)
    {
        string? rfFont = _runtimeFontFamily;
        if (!string.IsNullOrWhiteSpace(rfFont))
            return (rfFont, requestedWeight >= 700 ? 700 : requestedWeight >= 500 ? 600 : 400);

        return Current switch
        {
            AppLanguage.Zh => ("Microsoft YaHei UI", requestedWeight),
            AppLanguage.Ja => requestedWeight is >= 500 and < 700
                ? ("Yu Gothic UI Semibold", 600)
                : ("Yu Gothic UI", requestedWeight),
            AppLanguage.Ko => ("Malgun Gothic", requestedWeight),
            _ => IsWindows11OrLater
                ? ("Segoe UI Variable Text", requestedWeight >= 700 ? 700 : requestedWeight >= 500 ? 600 : 400)
                : requestedWeight >= 700
                    ? ("Segoe UI", 700)
                    : requestedWeight >= 500
                        ? ("Segoe UI Semibold", 600)
                        : ("Segoe UI", 400)
        };
    }

    public static void SetRuntimeFontOverride(string? fontFamily)
    {
        _runtimeFontFamily = string.IsNullOrWhiteSpace(fontFamily) ? null : fontFamily.Trim();
    }

    public static void SetRuntimeLanguageOverride(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            Interlocked.Exchange(ref _runtimeOverride, -1);
            return;
        }

        AppLanguage lang = NormalizeCode(code) switch
        {
            "en" => AppLanguage.En,
            "zh" => AppLanguage.Zh,
            "es" => AppLanguage.Es,
            "ru" => AppLanguage.Ru,
            "de" => AppLanguage.De,
            "fr" => AppLanguage.Fr,
            "ja" => AppLanguage.Ja,
            "ko" => AppLanguage.Ko,
            "pt" => AppLanguage.Pt,
            "it" => AppLanguage.It,
            "pl" => AppLanguage.Pl,
            "fi" => AppLanguage.Fi,
            _ => AppLanguage.Tr
        };
        Interlocked.Exchange(ref _runtimeOverride, (int)lang);
    }

    public static readonly LanguageOption[] Languages =
    [
        new(AppLanguage.Tr, "tr", "Türkçe"),
        new(AppLanguage.En, "en", "English"),
        new(AppLanguage.Zh, "zh", "中文"),
        new(AppLanguage.Es, "es", "Español"),
        new(AppLanguage.Pt, "pt", "Português (BR)"),
        new(AppLanguage.Fr, "fr", "Français"),
        new(AppLanguage.De, "de", "Deutsch"),
        new(AppLanguage.It, "it", "Italiano"),
        new(AppLanguage.Pl, "pl", "Polski"),
        new(AppLanguage.Ru, "ru", "Русский"),
        new(AppLanguage.Fi, "fi", "Suomi"),
        new(AppLanguage.Ja, "ja", "日本語"),
        new(AppLanguage.Ko, "ko", "한국어")
    ];

    public static string NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "tr";
        return code.Trim().ToLowerInvariant() switch
        {
            "en" or "en-us" or "en-gb" => "en",
            "zh" or "zh-cn" or "zh-hans" => "zh",
            "es" or "es-es" or "es-419" => "es",
            "ru" or "ru-ru" => "ru",
            "de" or "de-de" => "de",
            "fr" or "fr-fr" => "fr",
            "ja" or "ja-jp" or "jp" => "ja",
            "ko" or "ko-kr" or "ko_kr" or "kr" => "ko",
            "pt" or "pt-br" or "pt_br" or "pt-pt" => "pt",
            "it" or "it-it" => "it",
            "pl" or "pl-pl" => "pl",
            "fi" or "fi-fi" => "fi",
            _ => "tr"
        };
    }

    public static void SetLanguage(string? code)
    {
        AppLanguage lang = NormalizeCode(code) switch
        {
            "en" => AppLanguage.En,
            "zh" => AppLanguage.Zh,
            "es" => AppLanguage.Es,
            "ru" => AppLanguage.Ru,
            "de" => AppLanguage.De,
            "fr" => AppLanguage.Fr,
            "ja" => AppLanguage.Ja,
            "ko" => AppLanguage.Ko,
            "pt" => AppLanguage.Pt,
            "it" => AppLanguage.It,
            "pl" => AppLanguage.Pl,
            "fi" => AppLanguage.Fi,
            _ => AppLanguage.Tr
        };
        Interlocked.Exchange(ref _current, (int)lang);
    }

    internal static string Tr(
        string tr, string en, string zh, string es, string ru,
        string de, string fr, string ja, string ko,
        string pt, string it, string pl, string fi)
        => T(tr, en, zh, es, ru, de, fr, ja, ko, pt, it, pl, fi);

    public static string GuideTitle => T(
        "Cueway’i keşfetmek ister misin?", "Want a tour of Cueway?", "想了解 Cueway 吗？", "¿Quieres conocer Cueway?", "Познакомиться с Cueway?",
        "Möchtest du Cueway kennenlernen?", "Envie de découvrir Cueway ?", "Cueway の使い方を見てみますか？", "Cueway 사용법을 알아볼까요?",
        "Quer conhecer o Cueway?", "Vuoi scoprire Cueway?", "Chcesz poznać Cueway?", "Haluatko tutustua Cuewayhin?");
    public static string GuideBody => T(
        "Medya tuşlarını, tarayıcı sekmelerini ve sesi nasıl yöneteceğini 5 kısa videoda gör. CC menüsünden 13 altyazı dili arasından seçim yapabilirsin. Videoları daha sonra Ayarlar’dan da izleyebilirsin.",
        "Learn to control media keys, browser tabs and audio in 5 short videos. You can also watch them later in Settings.",
        "通过 5 个英语短视频了解如何控制媒体键、浏览器标签页和音频。你也可以稍后在设置中观看。",
        "Aprende a controlar las teclas multimedia, las pestañas y el audio en 5 vídeos cortos en inglés. También puedes verlos después en Ajustes.",
        "В 5 коротких видео на английском вы узнаете, как управлять медиаклавишами, вкладками и звуком. Видео также доступны в настройках.",
        "5 kurze Videos auf Englisch zeigen dir, wie du Medientasten, Tabs und Ton steuerst. Du findest sie auch in den Einstellungen.",
        "Découvrez comment gérer les touches multimédias, les onglets et le son en 5 courtes vidéos en anglais. Retrouvez-les aussi dans les paramètres.",
        "メディアキー、タブ、音声の操作方法を英語の短い動画 5 本で紹介します。設定から後で見ることもできます。",
        "짧은 영어 영상 5개로 미디어 키, 탭, 오디오 제어 방법을 알아보세요. 나중에 설정에서도 볼 수 있습니다.",
        "Veja como controlar as teclas de mídia, as abas e o áudio em 5 vídeos curtos em inglês. Você também pode assistir depois nas configurações.",
        "Scopri come gestire i tasti multimediali, le schede e l’audio in 5 brevi video in inglese. Puoi guardarli anche più tardi nelle impostazioni.",
        "Zobacz, jak sterować klawiszami multimedialnymi, kartami i dźwiękiem w 5 krótkich filmach po angielsku. Znajdziesz je też w ustawieniach.",
        "Viisi lyhyttä englanninkielistä videota esittelee medianäppäinten, välilehtien ja äänen hallinnan. Voit katsoa videot myöhemmin asetuksista.");
    public static string GuideStart => T("Turu başlat", "Start tour", "开始导览", "Iniciar recorrido", "Начать обзор", "Tour starten", "Voir la visite", "ツアーを開始", "시작하기", "Iniciar tour", "Inizia il tour", "Rozpocznij", "Aloita esittely");
    public static string GuideSkip => T("Cueway’e geç", "Go to Cueway", "进入 Cueway", "Ir a Cueway", "Перейти в Cueway", "Weiter zu Cueway", "Accéder à Cueway", "Cueway に進む", "Cueway로 이동", "Ir para o Cueway", "Vai a Cueway", "Przejdź do Cueway", "Siirry Cuewayhin");
    public static string GuideVideos => T("Tanıtım videoları", "Video tutorials", "视频教程", "Videotutoriales", "Видеоуроки", "Videoanleitungen", "Tutoriels vidéo", "解説動画", "동영상 가이드", "Tutoriais em vídeo", "Video tutorial", "Samouczki wideo", "Opasvideot");

    private static string T(
        string tr, string en, string zh, string es, string ru,
        string de, string fr, string ja, string ko,
        string pt, string it, string pl, string fi)
        => Current switch
        {
            AppLanguage.En => en,
            AppLanguage.Zh => zh,
            AppLanguage.Es => es,
            AppLanguage.Ru => ru,
            AppLanguage.De => de,
            AppLanguage.Fr => fr,
            AppLanguage.Ja => ja,
            AppLanguage.Ko => ko,
            AppLanguage.Pt => pt,
            AppLanguage.It => it,
            AppLanguage.Pl => pl,
            AppLanguage.Fi => fi,
            _ => tr
        };

    // Window & Tabs
    public static string WindowTitle => T(
        "Cueway — Medya Yönlendirici",
        "Cueway — Media Router",
        "Cueway — 媒体控制路由",
        "Cueway — Enrutador Multimedia",
        "Cueway — Управление медиа",
        "Cueway — Medien-Router",
        "Cueway — Routeur Média",
        "Cueway — メディアルーター",
        "Cueway — 미디어 라우터",
        "Cueway — Roteador de Mídia",
        "Cueway — Router Multimediale",
        "Cueway — Kontroler Mediów",
        "Cueway — Median reititin");

    public static string TabSettings => T("Ayarlar", "Settings", "设置", "Ajustes", "Настройки", "Einstellungen", "Paramètres", "設定", "설정", "Configurações", "Impostazioni", "Ustawienia", "Asetukset");
    public static string BtnExit => T("Çıkış", "Exit", "退出", "Salir", "Выход", "Beenden", "Quitter", "終了", "종료", "Sair", "Esci", "Zakończ", "Lopeta");

    // Header Badges
    public static string BadgeGameGuard => T("OYUN KORUMASI", "GAME GUARD", "游戏保护", "MODO JUEGO", "РЕЖИМ ИГРЫ", "SPIELSCHUTZ", "MODE JEU", "ゲーム保護", "게임 보호", "MODO JOGO", "MODO GIOCO", "OCHRONA GRY", "PELISUOJA");
    public static string BadgeMediaHookOff => T("MEDYA TUŞU KAPALI", "MEDIA KEYS OFF", "媒体键已关", "TECLAS OFF", "КЛАВИШИ ВЫКЛ", "TASTEN AUS", "TOUCHES OFF", "メディアキーOFF", "미디어 키 꺼짐", "TECLAS OFF", "TASTI OFF", "KLAWISZE WYŁ.", "NÄPPÄIMET POIS");

    // Status Pills & Metadata
    public static string StatusPlaying => T("Oynatılıyor", "Playing", "正在播放", "Reproduciendo", "Воспроизведение", "Wiedergabe", "Lecture", "再生中", "재생 중", "Reproduzindo", "In riproduzione", "Odtwarzanie", "Toistetaan");
    public static string StatusPaused => T("Duraklatıldı", "Paused", "已暂停", "Pausado", "На паузе", "Pausiert", "En pause", "一時停止", "일시정지", "Pausado", "In pausa", "Wstrzymano", "Tauolla");
    public static string StatusMuted => T("Sessiz", "Muted", "已静音", "Silenciado", "Без звука", "Stumm", "Muet", "ミュート", "음소거", "Mudo", "Muto", "Wyciszono", "Mykistetty");
    public static string StatusClosed => T("Kapatıldı", "Closed", "已关闭", "Cerrado", "Закрыто", "Geschlossen", "Fermé", "終了", "닫힘", "Fechado", "Chiuso", "Zamknięto", "Suljettu");
    public static string ModeManualLock => T("Manuel Kilit", "Manual Lock", "手动锁定", "Bloqueo Manual", "Ручная фиксация", "Manuelle Sperre", "Verrou Manuel", "手動ロック", "수동 잠금", "Trava Manual", "Blocco Manuale", "Blokada ręczna", "Manuaalinen lukitus");
    public static string MediaPlayingFallback => T("Medya oynatılıyor", "Playing media", "正在播放媒体", "Reproduciendo", "Воспроизведение", "Medienwiedergabe", "Lecture en cours", "メディアを再生中", "미디어 재생 중", "Reproduzindo mídia", "Riproduzione in corso", "Odtwarzanie mediów", "Toistetaan mediaa");

    // Dashboard Section Headings & Buttons
    public static string SecLivePlayer => T("CANLI OYNATICI", "LIVE PLAYER", "实时播放器", "REPRODUCTOR EN VIVO", "АКТИВНЫЙ ПЛЕЕР", "LIVE-PLAYER", "LECTEUR EN DIRECT", "ライブプレーヤー", "실시간 플레이어", "PLAYER ATIVO", "LETTORE ATTIVO", "AKTYWNY ODTWARZACZ", "AKTIIVINEN SOITIN");
    private static (AppLanguage Lang, int Count, string Text) _secLivePlayersCache;
    private static (AppLanguage Lang, int Browsers, int Tabs, string Text) _bridgeConnectedCache;
    private static readonly string[] PercentTr = BuildPercentTable(prefix: true);
    private static readonly string[] PercentOther = BuildPercentTable(prefix: false);
    private static string[] BuildPercentTable(bool prefix)
    {
        var arr = new string[101];
        for (int i = 0; i <= 100; i++)
            arr[i] = prefix ? $"%{i}" : $"{i}%";
        return arr;
    }

    public static string SecLivePlayersCount(int count)
    {
        var lang = Current;
        var cached = _secLivePlayersCache;
        if (cached.Text != null && cached.Lang == lang && cached.Count == count)
            return cached.Text;

        string text = lang switch
        {
            AppLanguage.En => $"LIVE PLAYERS ({count})",
            AppLanguage.Zh => $"实时播放器 ({count})",
            AppLanguage.Es => $"REPRODUCTORES EN VIVO ({count})",
            AppLanguage.Ru => $"АКТИВНЫЕ ПЛЕЕРЫ ({count})",
            AppLanguage.De => $"LIVE-PLAYER ({count})",
            AppLanguage.Fr => $"LECTEURS EN DIRECT ({count})",
            AppLanguage.Ja => $"ライブプレーヤー ({count})",
            AppLanguage.Ko => $"실시간 플레이어 ({count})",
            AppLanguage.Pt => $"PLAYERS ATIVOS ({count})",
            AppLanguage.It => $"LETTORI ATTIVI ({count})",
            AppLanguage.Pl => $"AKTYWNE ODTWARZACZE ({count})",
            AppLanguage.Fi => $"AKTIIVISET SOITTIMET ({count})",
            _ => $"CANLI OYNATICILAR ({count})"
        };
        _secLivePlayersCache = (lang, count, text);
        return text;
    }
    public static string SecNowPlaying => T("EN SON OYNATILAN", "LAST PLAYED", "最近播放", "ÚLTIMA REPRODUCCIÓN", "ПОСЛЕДНЕЕ ВОСПРОИЗВЕДЕНИЕ", "ZULETZT GESPIELT", "DERNIÈRE LECTURE", "最近の再生", "최근 재생", "ÚLTIMA REPRODUÇÃO", "ULTIMA RIPRODUZIONE", "OSTATNIO ODTWARZANE", "VIIMEKSI TOISTETTU");
    public static string NoNowPlayingTitle => T("Henüz Oynatılan Medya Yok", "No Recent Playback", "暂无播放记录", "Sin reproducción reciente", "Пока ничего не воспроизводилось", "Noch keine Wiedergabe", "Aucune lecture récente", "再生履歴はまだありません", "최근 재생 기록 없음", "Nenhuma reprodução recente", "Nessuna riproduzione recente", "Brak ostatnich odtworzeń", "Ei äskettäistä toistoa");
    public static string NoNowPlayingSub => T(
        "Bir uygulama veya sekmede medya oynatıldığında en son oynatılan burada görünür.",
        "When any app or browser tab plays media, the most recently played item appears here.",
        "当任意应用或标签页播放媒体时，最近播放的内容会显示在此处。",
        "Cuando alguna aplicación o pestaña reproduzca algo, lo último reproducido aparecerá aquí.",
        "Когда приложение или вкладка запустит медиа, последнее воспроизведение появится здесь.",
        "Sobald eine App oder ein Tab Medien abspielt, erscheint der letzte Eintrag hier.",
        "Dès qu'une application ou un onglet lit un média, le dernier élément lu apparaît ici.",
        "アプリやタブでメディアを再生すると、最後に再生した項目がここに表示されます。",
        "앱이나 탭에서 미디어를 재생하면 가장 최근에 재생한 항목이 여기에 표시됩니다.",
        "Quando qualquer app ou aba reproduzir mídia, o item mais recente aparecerá aqui.",
        "Quando un'app o una scheda riproduce un contenuto, l'elemento più recente appare qui.",
        "Gdy dowolna aplikacja lub karta odtworzy multimedia, pojawi się tutaj ostatnio odtwarzana pozycja.",
        "Kun sovellus tai selainvälilehti toistaa mediaa, viimeisin toistettu kohde näkyy tässä.");
    public static string BadgePriorityTarget => T("ÖNCELİKLİ", "PRIORITY", "优先", "PRIORIDAD", "ПРИОРИТЕТ", "PRIORITÄT", "PRIORITÉ", "優先", "우선", "PRIORIDADE", "PRIORITÀ", "PRIORYTET", "ENSISIJAINEN");

    public static string BtnLock => T("Kilitle", "Lock", "锁定", "Fijar", "Закрепить", "Fixieren", "Verrouiller", "ロック", "잠금", "Travar", "Blocca", "Zablokuj", "Lukitse");
    public static string BtnLocked => T("Kilitli", "Locked", "已锁定", "Fijado", "Закреплено", "Fixiert", "Verrouillé", "ロック中", "잠금됨", "Travado", "Bloccato", "Zablokowano", "Lukittu");
    public static string BtnUnlock => T("Kilidi Aç", "Unlock", "解锁", "Desbloquear", "Открепить", "Entsperren", "Déverrouiller", "ロック解除", "잠금 해제", "Destravar", "Sblocca", "Odblokuj", "Avaa lukitus");

    public static string MetaSourcePrefix => T("Kaynak", "Source", "来源", "Fuente", "Источник", "Quelle", "Source", "ソース", "소스", "Fonte", "Origine", "Źródło", "Lähde");
    public static string SourceBrowserBridge => T("Tarayıcı Eklentisi", "Browser Extension", "浏览器扩展", "Extensión", "Расширение", "Browser-Erweiterung", "Extension", "ブラウザ拡張", "브라우저 확장", "Extensão do Navegador", "Estensione Browser", "Rozszerzenie przeglądarki", "Selainlaajennus");
    public static string SourceAudioSession => T("Ses Oturumu", "Audio Session", "音频会话", "Sesión de audio", "Аудиосессия", "Audiositzung", "Session audio", "オーディオ", "오디오 세션", "Sessão de Áudio", "Sessione Audio", "Sesja audio", "Ääni-istunto");
    public static string MetaVolumePrefix => T("Ses", "Vol", "音量", "Vol", "Громк.", "Lautst.", "Vol", "音量", "음량", "Vol", "Vol", "Gł.", "Ääni");
    public static string MetaVideoScrubReady => T("Video Sarma Hazır", "Scrub Ready", "支持快进快退", "Avance listo", "Перемотка готова", "Spulen bereit", "Avance prête", "シーク対応", "탐색 준비됨", "Avanço Pronto", "Ricerca Pronta", "Przewijanie gotowe", "Kelaus valmis");
    public static string TagVideo => T("Video", "Video", "视频", "Video", "Видео", "Video", "Vidéo", "動画", "비디오", "Vídeo", "Video", "Wideo", "Video");

    public static string SecLiveSessions => T("CANLI MEDYA OTURUMLARI", "LIVE MEDIA SESSIONS", "实时媒体会话", "SESIONES EN VIVO", "АКТИВНЫЕ СЕССИИ", "AKTIVE MEDIENSITZUNGEN", "SESSIONS EN DIRECT", "ライブメディアセッション", "실시간 미디어 세션", "SESSÕES DE MÍDIA ATIVAS", "SESSIONI MULTIMEDIALI", "AKTYWNE SESJE MEDIÓW", "AKTIIVISET MEDIAISTUNNOT");
    public static string BtnRefresh => T("Yenile", "Refresh", "刷新", "Actualizar", "Обновить", "Aktualisieren", "Actualiser", "更新", "새로고침", "Atualizar", "Aggiorna", "Odśwież", "Päivitä");
    public static string EmptySessionsTitle => T(
        "Şu anda canlı bir medya oturumu algılanmadı.",
        "No live media sessions detected right now.",
        "当前未检测到活动的媒体会话。",
        "No se detectaron sesiones multimedia activas.",
        "Активные медиасессии сейчас не обнаружены.",
        "Derzeit keine aktiven Mediensitzungen erkannt.",
        "Aucune session média active détectée pour le moment.",
        "現在アクティブなメディアセッションはありません。",
        "현재 감지된 실시간 미디어 세션이 없습니다.",
        "Nenhuma sessão de mídia ativa detectada agora.",
        "Nessuna sessione multimediale attiva rilevata.",
        "Nie wykryto teraz aktywnych sesji multimedialnych.",
        "Aktiivisia mediaistuntoja ei havaittu juuri nyt.");
    public static string EmptySessionsSub => T(
        "Zen Browser, Spotify, Stremio, VLC, mpv veya başka bir oynatıcıda ses/video başlattığınızda otomatik olarak burada listelenir.",
        "Start audio or video in Zen Browser, Spotify, Stremio, VLC, mpv, or any player to see it here.",
        "在 Zen Browser、Spotify、Stremio、VLC、mpv 或任意播放器中播放音视频后将自动显示在此处。",
        "Inicia audio o video en Zen Browser, Spotify, Stremio, VLC, mpv o cualquier reproductor para verlo aquí.",
        "Запустите аудио или видео в Zen Browser, Spotify, Stremio, VLC, mpv или любом плеере, чтобы увидеть его здесь.",
        "Starten Sie Audio oder Video in Zen Browser, Spotify, Stremio, VLC, mpv oder einem Player.",
        "Lancez un média dans Zen Browser, Spotify, Stremio, VLC, mpv ou un autre lecteur pour l'afficher ici.",
        "Zen Browser、Spotify、Stremio、VLC、mpv などのプレーヤーで音声や動画を再生すると自動的に表示されます。",
        "Zen Browser, Spotify, Stremio, VLC, mpv 또는 기타 플레이어에서 미디어를 재생하면 자동으로 표시됩니다.",
        "Inicie áudio ou vídeo no Zen Browser, Spotify, Stremio, VLC, mpv ou qualquer player para vê-lo aqui.",
        "Avvia audio o video in Zen Browser, Spotify, Stremio, VLC, mpv o altri lettori per vederli qui.",
        "Uruchom audio lub wideo w Zen Browser, Spotify, Stremio, VLC, mpv lub innym odtwarzaczu, aby je tu zobaczyć.",
        "Aloita äänen tai videon toisto selaimessa tai soittimessa (esim. Spotify, VLC, mpv), niin se näkyy tässä.");

    public static string SecPriorityList => T("UYGULAMA ÖNCELİK SIRASI", "APPLICATION PRIORITY ORDER", "应用优先级顺序", "ORDEN DE PRIORIDAD", "ПОРЯДОК ПРИОРИТЕТА", "PRIORITÄTSREIHENFOLGE", "ORDRE DE PRIORITÉ", "アプリの優先順位", "앱 우선순위", "ORDEM DE PRIORIDADE", "ORDINE DI PRIORITÀ", "KOLEJNOŚĆ PRIORYTETÓW", "SOVELLUSTEN PRIORITEETTI");
    public static string BtnResetHistory => T("Geçmişi Sıfırla", "Reset History", "重置历史", "Reiniciar historial", "Сбросить список", "Verlauf zurücksetzen", "Réinitialiser", "履歴をリセット", "기록 초기화", "Limpar Histórico", "Azzera cronologia", "Wyczyść historię", "Tyhjennä historia");
    public static string BtnShowAppInfo => T("Bilgi göster", "Show info", "显示信息", "Ver info", "Инфо", "Info anzeigen", "Afficher info", "情報を表示", "정보 보기", "Mostrar info", "Mostra info", "Pokaż info", "Näytä tiedot");
    public static string BtnHideAppInfo => T("Gizle", "Hide", "隐藏", "Ocultar", "Скрыть", "Ausblenden", "Masquer", "隠す", "숨기기", "Ocultar", "Nascondi", "Ukryj", "Piilota");
    public static string EmptyPriorityTitle => T(
        "Henüz kayıtlı uygulama yok",
        "No applications recorded yet",
        "暂无已记录的应用",
        "Aún no hay aplicaciones registradas",
        "Приложения пока не добавлены",
        "Noch keine Anwendungen erfasst",
        "Aucune application enregistrée",
        "記録されたアプリはまだありません",
        "아직 기록된 앱이 없습니다",
        "Nenhum aplicativo registrado ainda",
        "Nessuna applicazione registrata",
        "Nie zapisano jeszcze żadnych aplikacji",
        "Sovelluksia ei ole vielä tallennettu");
    public static string EmptyPrioritySub => T(
        "Medya oynattığınız uygulamalar ve tarayıcı sekmeleri sıralama yapabilmeniz için burada otomatik görünür.",
        "Apps and browser tabs you play media in appear here automatically so you can reorder their priority.",
        "您播放过媒体的应用和浏览器标签页会自动记录在此，方便随时调整优先级。",
        "Las apps y pestañas donde reproduzcas contenido aparecerán aquí automáticamente para ordenar su prioridad.",
        "Приложения и вкладки, в которых вы включали медиа, автоматически появляются здесь для настройки приоритета.",
        "Apps und Tabs, in denen Sie Medien abspielen, erscheinen hier automatisch zur Priorisierung.",
        "Les applications et onglets utilisés apparaissent ici automatiquement pour ajuster leur priorité.",
        "メディアを再生したアプリやタブがここに自動登録され、優先順位を並べ替えられます。",
        "미디어를 재생한 앱과 브라우저 탭이 우선순위를 정할 수 있도록 여기에 자동으로 표시됩니다.",
        "Apps e abas onde você reproduz mídia aparecem aqui automaticamente para você definir a prioridade.",
        "Le app e le schede in cui riproduci contenuti compaiono qui automaticamente per regolarne l'ordine.",
        "Aplikacje i karty, w których odtwarzasz multimedia, pojawiają się tu automatycznie, aby ustalić ich kolejność.",
        "Sovellukset ja välilehdet, joissa toistat mediaa, ilmestyvät tähän automaattisesti järjestyksen muokkaamista varten.");

    // Settings Sections
    public static string LanguageTitle => T("Uygulama Dili", "Application Language", "界面语言", "Idioma de la aplicación", "Язык интерфейса", "Anwendungssprache", "Langue de l'application", "アプリの表示言語", "앱 언어", "Idioma do Aplicativo", "Lingua dell'app", "Język aplikacji", "Sovelluksen kieli");
    public static string LanguageSub => T(
        "Arayüz, sistem tepsisi ve bildirim dilini anında değiştirin",
        "Switch the interface, system tray, and notification language instantly",
        "即时切换界面、系统托盘菜单与屏幕提示语言",
        "Cambia al instante el idioma de la interfaz, la bandeja y las notificaciones",
        "Мгновенное переключение языка интерфейса, трея и уведомлений",
        "Sprache für Oberfläche, Infobereich und Benachrichtigungen sofort wechseln",
        "Changez instantanément la langue de l'interface, du menu et des notifications",
        "画面、システムトレイ、通知の言語を即座に切り替えます",
        "인터페이스, 시스템 트레이 및 알림 언어를 즉시 전환합니다",
        "Altere o idioma da interface, bandeja do sistema e notificações instantaneamente",
        "Cambia istantaneamente la lingua dell'interfaccia, della barra di sistema e delle notifiche",
        "Natychmiast zmień język interfejsu, zasobnika systemowego i powiadomień",
        "Vaihda käyttöliittymän, ilmoitusalueen ja ilmoitusten kieli välittömästi");

    // Appearance & Language
    public static string SecAppearance => T("GÖRÜNÜM VE DİL", "APPEARANCE & LANGUAGE", "外观与语言", "APARIENCIA E IDIOMA", "ОФОРМЛЕНИЕ И ЯЗЫК", "ERSCHEINUNGSBILD & SPRACHE", "APPARENCE ET LANGUE", "外観と言語", "모양 및 언어", "APARÊNCIA E IDIOMA", "ASPETTO E LINGUA", "WYGLĄD I JĘZYK", "ULKOASU JA KIELI");
    public static string ThemeTitle => T("Renk Teması", "Color Theme", "色彩主题", "Tema de color", "Цветовая тема", "Farbthema", "Thème de couleur", "カラーテーマ", "색상 테마", "Tema de Cores", "Tema colori", "Motyw kolorystyczny", "Väriteema");
    public static string ThemeSub => T(
        "Uygulama arayüzü, başlık çubuğu ve ekran bildirimleri için tercih ettiğiniz renk paletini seçin",
        "Choose your preferred palette for the app, titlebar, guide dialog, and OSD alerts",
        "为主窗口、标题栏、引导弹窗与屏幕提示选择喜欢的配色方案",
        "Elige tu paleta preferida para la aplicación, barra de título y notificaciones OSD",
        "Выберите палитру для окна, заголовка, окна обучения и экранных уведомлений",
        "Wählen Sie das Farbschema für Oberfläche, Titelleiste, Anleitung und OSD",
        "Choisissez la palette pour l'interface, la barre de titre, le guide et l'OSD",
        "アプリ本体、タイトルバー、ガイド画面、OSD 通知の配色を選択します",
        "앱, 제목 표시줄, 가이드 창 및 OSD 알림에 사용할 색상 팔레트를 선택하세요",
        "Escolha a paleta de cores para o app, barra de título, guia e alertas na tela",
        "Scegli la tavolozza di colori per l'app, la barra del titolo, la guida e gli avvisi OSD",
        "Wybierz paletę kolorów dla okna, paska tytułu, przewodnika i powiadomień OSD",
        "Valitse mieluisa väripaletti sovellukselle, otsikkopalkille ja OSD-ilmoituksille");
    public static string ThemeName(string themeId)
    {
        if (TryGetBuiltInThemeName(themeId, out string builtIn))
            return builtIn;

        var custom = UI.Theme.FindById(themeId);
        if (custom?.CustomName != null)
            return custom.CustomName;

        string lower = themeId.ToLowerInvariant();
        if (TryGetBuiltInThemeName(lower, out builtIn))
            return builtIn;

        return T("Koyu", "Dark", "深色", "Oscuro", "Тёмная", "Dunkel", "Sombre", "ダーク", "다크", "Escuro", "Scuro", "Ciemny", "Tumma");
    }

    private static bool TryGetBuiltInThemeName(string id, out string name)
    {
        name = id switch
        {
            "dark" => T("Koyu", "Dark", "深色", "Oscuro", "Тёмная", "Dunkel", "Sombre", "ダーク", "다크", "Escuro", "Scuro", "Ciemny", "Tumma"),
            "light" => T("Açık", "Light", "浅色", "Claro", "Светлая", "Hell", "Clair", "ライト", "라이트", "Claro", "Chiaro", "Jasny", "Vaalea"),
            "midnight" => T("Siyah AMOLED", "AMOLED Black", "AMOLED 黑色", "AMOLED Negro", "AMOLED Чёрный", "AMOLED Schwarz", "AMOLED Noir", "AMOLED ブラック", "AMOLED 검정", "AMOLED Preto", "AMOLED Nero", "AMOLED Czarny", "AMOLED Musta"),
            "amoled_crimson" => T("Kırmızı AMOLED", "AMOLED Crimson", "深红 AMOLED", "AMOLED Carmesí", "AMOLED Кармин", "AMOLED Karmin", "AMOLED Carmin", "AMOLED クリムゾン", "AMOLED 크림슨", "AMOLED Carmesim", "AMOLED Cremisi", "AMOLED Karmazyn", "AMOLED Karmiini"),
            "amoled_cyber" => T("Siber AMOLED", "AMOLED Cyber", "赛博 AMOLED", "AMOLED Cyber", "AMOLED Кибер", "AMOLED Cyber", "AMOLED Cyber", "AMOLED サイバー", "AMOLED 사이버", "AMOLED Cyber", "AMOLED Cyber", "AMOLED Cyber", "AMOLED Kyber"),
            "amoled_emerald" => T("Zümrüt AMOLED", "AMOLED Emerald", "翡翠 AMOLED", "AMOLED Esmeralda", "AMOLED Изумруд", "AMOLED Smaragd", "AMOLED Émeraude", "AMOLED エメラルド", "AMOLED 에메랄드", "AMOLED Esmeralda", "AMOLED Smeraldo", "AMOLED Szmaragd", "AMOLED Smaragdi"),
            "carbon_stealth" => T("Karbon Mat", "Carbon Stealth", "碳黑哑光", "Carbono Mate", "Карбон", "Carbon Matt", "Carbone Mat", "カーボンマット", "카본 스텔스", "Carbono Fosco", "Carbonio Opaco", "Karbonowy", "Hiilimusta"),
            "gruvbox_material" => "Gruvbox Material",
            "gruvbox_soft" => "Gruvbox Dark Soft",
            "dracula" => "Dracula",
            "nord" => "Nord",
            "catppuccin_mocha" => "Catppuccin Mocha",
            "tokyo_night" => "Tokyo Night",
            "ayu_dark" => "Ayu Dark",
            "ayu_mirage" => "Ayu Mirage",
            "one_dark" => "One Dark Pro",
            "kanagawa" => "Kanagawa Dragon",
            "everforest" => "Everforest",
            "rose_pine" => "Rosé Pine",
            "catppuccin_latte" => "Catppuccin Latte",
            "rose_pine_dawn" => "Rosé Pine Dawn",
            "everforest_light" => "Everforest Light",
            "ayu_light" => "Ayu Light",
            "gruvbox_light" => "Gruvbox Light Soft",
            _ => string.Empty
        };
        return name.Length > 0;
    }

    public static string BtnCustomTheme => T("+ Özel", "+ Custom", "+ 自定义", "+ Propio", "+ Своя", "+ Eigene", "+ Perso", "+ カスタム", "+ 커스텀", "+ Novo", "+ Nuovo", "+ Własny", "+ Oma");
    public static string ThemeStudioTitle => T("Özel Tema Stüdyosu", "Custom Theme Studio", "自定义主题工坊", "Estudio de Temas", "Студия тем", "Theme-Studio", "Studio de Thèmes", "テーマスタジオ", "테마 스튜디오", "Estúdio de Temas", "Studio Temi", "Studio motywów", "Teemastudio");
    public static string ThemeStudioSub => T("Renklerini seç, canlı önizle ve kaydet", "Pick your colors, preview live, and save", "挑选色彩、实时预览并保存", "Elige colores, previsualiza y guarda", "Выберите цвета, оцените и сохраните", "Farben wählen, live testen und speichern", "Choisissez vos couleurs et enregistrez", "色を選んでライブプレビュー＆保存", "색상을 고르고 실시간 미리보기 후 저장", "Escolha suas cores, visualize ao vivo e salve", "Scegli i colori, guarda l'anteprima e salva", "Wybierz kolory, zobacz podgląd na żywo i zapisz", "Valitse värit, esikatsele reaaliajassa ja tallenna");
    public static string ThemeFieldName => T("Tema Adı", "Theme Name", "主题名称", "Nombre", "Название", "Name", "Nom du thème", "テーマ名", "테마 이름", "Nome do Tema", "Nome tema", "Nazwa motywu", "Teeman nimi");
    public static string ThemeDefaultCustomName => T("Özel Tema", "Custom Theme", "自定义主题", "Tema propio", "Моя тема", "Eigenes Design", "Thème perso", "マイテーマ", "내 테마", "Meu Tema", "Tema personalizzato", "Własny motyw", "Oma teema");
    public static string ThemeFieldAccent => T("Ana Vurgu Rengi", "Accent Color", "强调色", "Color de acento", "Акцент", "Akzentfarbe", "Couleur d'accent", "アクセントカラー", "강조 색상", "Cor de Destaque", "Colore principale", "Kolor akcentu", "Korostusväri");
    public static string ThemeFieldBg => T("Arka Plan Rengi", "Background Color", "背景色", "Color de fondo", "Фон окна", "Hintergrund", "Arrière-plan", "背景色", "배경 색상", "Cor de Fundo", "Colore sfondo", "Kolor tła", "Taustaväri");
    public static string ThemeFieldCard => T("Kart Yüzey Rengi", "Card Surface Color", "卡片背景色", "Color de tarjeta", "Фон карточек", "Kartenfarbe", "Fond des cartes", "カード背景色", "카드 배경색", "Cor dos Cartões", "Colore schede", "Kolor kart", "Kortin väri");
    public static string BtnPickColor => T("Seç...", "Pick...", "选色...", "Elegir...", "Выбор...", "Wählen...", "Choisir...", "選択...", "선택...", "Escolher...", "Scegli...", "Wybierz...", "Valitse...");
    public static string BtnAutoCard => T("Otomatik", "Auto", "自动", "Auto", "Авто", "Auto", "Auto", "自動", "자동", "Auto", "Auto", "Auto", "Auto");
    public static string ThemePreviewHeading => T("CANLI ÖNİZLEME", "LIVE PREVIEW", "实时预览", "VISTA PREVIA", "ПРЕДПРОСМОТР", "LIVE-VORSCHAU", "APERÇU EN DIRECT", "プレビュー", "미리보기", "PRÉ-VISUALIZAÇÃO", "ANTEPRIMA", "PODGLĄD NA ŻYWO", "ESIKATSELU");
    public static string BtnSaveTheme => T("Temayı Kaydet", "Save Theme", "保存主题", "Guardar tema", "Сохранить", "Speichern", "Enregistrer", "保存", "테마 저장", "Salvar Tema", "Salva tema", "Zapisz motyw", "Tallenna teema");
    public static string BtnDeleteTheme => T("Sil", "Delete", "删除", "Eliminar", "Удалить", "Löschen", "Supprimer", "削除", "삭제", "Excluir", "Elimina", "Usuń", "Poista");
    public static string BtnCancel => T("İptal", "Cancel", "取消", "Cancelar", "Отмена", "Abbrechen", "Annuler", "キャンセル", "취소", "Cancelar", "Annulla", "Anuluj", "Peruuta");
    public static string BtnEditTheme => T("Düzenle", "Edit", "编辑", "Editar", "Изм.", "Bearbeiten", "Modifier", "編集", "편집", "Editar", "Modifica", "Edytuj", "Muokkaa");
    public static string ThemeAdvancedTitle => T(
        "Gelişmiş Ayarlar (Slider, Kenarlık & Yüzey)",
        "Advanced Settings (Slider, Border & Surface)",
        "高级设置（滑块、边框与表面）",
        "Ajustes avanzados (Deslizador, Borde y Superficie)",
        "Дополнительно (Слайдер, Рамка и Поверхность)",
        "Erweitert (Regler, Rahmen & Oberfläche)",
        "Paramètres avancés (Curseur, Bordure & Surface)",
        "詳細設定（スライダー・枠線・サーフェス）",
        "고급 설정 (슬라이더, 테두리 및 표면)",
        "Configurações Avançadas (Slider, Borda e Superfície)",
        "Impostazioni avanzate (Slider, Bordo e Superficie)",
        "Zaawansowane (Suwak, Obramowanie i Powierzchnia)",
        "Lisäasetukset (Liukusäädin, Reunus ja Pinta)");
    public static string ThemeFieldBorder => T("Kenarlık", "Border", "边框", "Borde", "Рамка", "Rahmen", "Bordure", "枠線", "테두리", "Borda", "Bordo", "Obramowanie", "Reunus");
    public static string ThemeFieldCardElevated => T("Üst Kart", "Elevated Card", "悬浮卡片", "Tarjeta elevada", "Верхняя карта", "Erhöhte Karte", "Carte élevée", "浮上カード", "상단 카드", "Cartão Elevado", "Scheda elevata", "Karta nadrzędna", "Korotettu kortti");
    public static string ThemeFieldSliderFill => T("Bar Dolgu", "Bar Fill", "滑块填充", "Relleno barra", "Заливка", "Füllung", "Remplissage", "バー塗り", "바 채우기", "Preenchimento", "Riempimento", "Wypełnienie", "Palkin täyttö");
    public static string ThemeFieldSliderTrack => T("Bar Zemin", "Bar Track", "滑块轨道", "Fondo barra", "Фон шкалы", "Leiste", "Piste", "バー背景", "바 배경", "Trilha", "Traccia", "Tło paska", "Palkin tausta");
    public static string ThemeFieldSliderThumb => T("Bar İmleci", "Bar Thumb", "滑块指示器", "Indicador", "Бегунок", "Reglergriff", "Curseur", "つまみ", "슬라이더 핸들", "Controle", "Cursore", "Uchwyt", "Liuku");
    public static string SecThemes => T("RENK TEMALARI", "COLOR THEMES", "色彩主题", "TEMAS DE COLOR", "ЦВЕТОВЫЕ ТЕМЫ", "FARBSCHEMATA", "THÈMES DE COULEUR", "カラーテーマ", "색상 테마", "TEMAS DE CORES", "TEMI COLORE", "MOTYWY KOLORYSTYCZNE", "VÄRITEEMAT");
    public static string SecVolumeBarStyle => T("SES ÇUBUĞU ÖZELLEŞTİRME", "VOLUME BAR CUSTOMIZATION", "音量条自定义", "PERSONALIZACIÓN DE BARRA DE VOLUMEN", "НАСТРОЙКА ПОЛЗУНКА ГРОМКОСТИ", "LAUTSTÄRKEREGLER-STIL", "STYLE DE LA BARRE DE VOLUME", "音量バーのカスタマイズ", "볼륨 바 사용자 지정", "PERSONALIZAÇÃO DA BARRA DE VOLUME", "STILE BARRA VOLUME", "DOSTOSOWANIE PASKA GŁOŚNOŚCI", "ÄÄNENVOIMAKKUUSPALKKI");
    public static string VolBarCardTitle => T("Ses Ayarlama Barı Stili & Renkleri", "Volume Bar Style & Colors", "音量条样式与颜色", "Estilo y colores de la barra", "Стиль и цвета шкалы громкости", "Stil & Farben des Reglers", "Style et couleurs de la barre", "音量バーのスタイルと色", "볼륨 바 스타일 및 색상", "Estilo e Cores da Barra", "Stile e colori della barra", "Styl i kolory paska głośności", "Äänipalkin tyyli ja värit");
    public static string VolBarCardSub => T(
        "Hazır veya özel tüm temalarda ses barının görünümünü ve renklerini özelleştir",
        "Customize the volume slider appearance and colors on top of any preset or custom theme",
        "在任意预设或自定义主题上自由调整音量滑块外观与颜色",
        "Personaliza el estilo y los colores de la barra de volumen sobre cualquier tema",
        "Настройте внешний вид и цвета ползунка поверх любой готовой или своей темы",
        "Passe Aussehen und Farben des Reglers auf jedem Standard- oder eigenen Theme an",
        "Personnalisez l'apparence et les couleurs du curseur sur n'importe quel thème",
        "プリセットやカスタムテーマの上から音量バーの見た目と色を調整できます",
        "기본 또는 사용자 테마 위에서 볼륨 바 스타일과 색상을 자유롭게 변경합니다",
        "Personalize a aparência e cores da barra em qualquer tema predefinido ou próprio",
        "Personalizza aspetto e colori della barra su qualsiasi tema predefinito o custom",
        "Dostosuj wygląd i kolory paska głośności w dowolnym motywie",
        "Mukauta äänenvoimakkuuspalkin tyyliä ja värejä missä tahansa teemassa");
    public static string VolBarStyleDevice => T("Cihaz Rengi", "Device", "设备色", "Dispositivo", "Устройство", "Gerätefarbe", "Appareil", "デバイス色", "장치 색상", "Dispositivo", "Dispositivo", "Urządzenie", "Laiteväri");
    public static string VolBarStyleAccent => T("Tema Vurgusu", "Accent", "主题强调", "Acento", "Акцент", "Akzent", "Accent", "アクセント", "강조색", "Destaque", "Accento", "Akcent", "Korostus");
    public static string VolBarStyleSolid => T("Düz Dolgu", "Solid", "纯色", "Sólido", "Сплошной", "Voll", "Uni", "ソリッド", "단색", "Sólido", "Solido", "Jednolity", "Tasainen");
    public static string VolBarStyleMinimal => T("Minimal Ray", "Minimal", "极简", "Minimal", "Минимал", "Minimal", "Minimal", "ミニマル", "미니멀", "Minimal", "Minimal", "Minimalny", "Minimal");
    public static string VolBarStyleCustom => T("Özel Renk", "Custom", "自定义", "Propio", "Свои", "Eigene", "Perso", "カスタム", "사용자", "Próprio", "Pers.", "Własny", "Oma");
    public static string BtnResetStyle => T("Sıfırla", "Reset", "重置", "Restablecer", "Сброс", "Zurücksetzen", "Réinit.", "リセット", "초기화", "Redefinir", "Ripristina", "Resetuj", "Nollaa");
    public static string MsgCustomThemeSaved(string name) => Current switch
    {
        AppLanguage.En => $"Theme \"{name}\" saved and applied.",
        AppLanguage.Zh => $"主题“{name}”已保存并应用。",
        AppLanguage.Es => $"Tema \"{name}\" guardado y aplicado.",
        AppLanguage.Ru => $"Тема «{name}» сохранена и применена.",
        AppLanguage.De => $"Design \"{name}\" gespeichert und aktiviert.",
        AppLanguage.Fr => $"Thème « {name} » enregistré et appliqué.",
        AppLanguage.Ja => $"テーマ「{name}」を保存して適用しました。",
        AppLanguage.Ko => $"테마 \"{name}\" 저장 및 적용 완료.",
        AppLanguage.Pt => $"Tema \"{name}\" salvo e aplicado.",
        AppLanguage.It => $"Tema \"{name}\" salvato e applicato.",
        AppLanguage.Pl => $"Motyw \"{name}\" został zapisany i zastosowany.",
        AppLanguage.Fi => $"Teema \"{name}\" tallennettu ja otettu käyttöön.",
        _ => $"\"{name}\" teması kaydedildi ve uygulandı."
    };
    public static string MsgCustomThemeDeleted(string name) => Current switch
    {
        AppLanguage.En => $"Custom theme \"{name}\" deleted.",
        AppLanguage.Zh => $"自定义主题“{name}”已删除。",
        AppLanguage.Es => $"Tema personalizado \"{name}\" eliminado.",
        AppLanguage.Ru => $"Тема «{name}» удалена.",
        AppLanguage.De => $"Design \"{name}\" gelöscht.",
        AppLanguage.Fr => $"Thème « {name} » supprimé.",
        AppLanguage.Ja => $"テーマ「{name}」を削除しました。",
        AppLanguage.Ko => $"사용자 테마 \"{name}\" 삭제됨.",
        AppLanguage.Pt => $"Tema personalizado \"{name}\" excluído.",
        AppLanguage.It => $"Tema personalizzato \"{name}\" eliminato.",
        AppLanguage.Pl => $"Usunięto własny motyw \"{name}\".",
        AppLanguage.Fi => $"Oma teema \"{name}\" poistettu.",
        _ => $"\"{name}\" özel teması silindi."
    };

    public static string SecSystemStartup => T("SİSTEM VE BAŞLANGIÇ", "SYSTEM & STARTUP", "系统与启动", "SISTEMA E INICIO", "СИСТЕМА И ЗАПУСК", "SYSTEM & AUTOSTART", "SYSTÈME & DÉMARRAGE", "システムと起動", "시스템 및 시작", "SISTEMA E INICIALIZAÇÃO", "SISTEMA E AVVIO", "SYSTEM I URUCHAMIANIE", "JÄRJESTELMÄ JA KÄYNNISTYS");
    public static string SetStartupTitle => T("Windows ile Başlat", "Start with Windows", "开机自动启动", "Iniciar con Windows", "Запускать с Windows", "Mit Windows starten", "Démarrer avec Windows", "Windows 起動時に自動起動", "Windows 시작 시 자동 실행", "Iniciar com o Windows", "Avvia con Windows", "Uruchamiaj z systemem Windows", "Käynnistä Windowsin mukana");
    public static string SetStartupSub => T(
        "Bilgisayar açıldığında Cueway'i otomatik olarak başlat",
        "Launch Cueway automatically when you sign in to Windows",
        "登录 Windows 时自动启动 Cueway",
        "Iniciar Cueway automáticamente al encender el equipo",
        "Автоматически запускать Cueway при входе в Windows",
        "Cueway beim Anmelden automatisch starten",
        "Lancer Cueway automatiquement à l'ouverture de session",
        "Windows にサインインしたとき Cueway を自動起動します",
        "Windows 로그인 시 Cueway를 자동으로 실행합니다",
        "Abrir o Cueway automaticamente ao entrar no Windows",
        "Avvia automaticamente Cueway all'accesso a Windows",
        "Uruchamiaj Cueway automatycznie po zalogowaniu do systemu Windows",
        "Käynnistä Cueway automaattisesti kirjautuessasi Windowsiin");

    public static string SetStartMinTitle => T("Sistem Tepsisinde Küçültülmüş Başlat", "Start Minimized to System Tray", "启动时最小化到托盘", "Iniciar minimizado en bandeja", "Запускать свёрнутым в трей", "Minimiert im Infobereich starten", "Démarrer réduit dans la zone de notification", "最小化してトレイに起動", "시스템 트레이로 최소화하여 시작", "Iniciar Minimizado na Bandeja", "Avvia ridotto a icona", "Uruchamiaj zminimalizowany w zasobniku", "Käynnistä pienennettynä ilmoitusalueelle");
    public static string SetStartMinSub => T(
        "Uygulama açıldığında pencereyi açmadan doğrudan sistem tepsisinde başlat (--minimized)",
        "Start silently in the system tray without opening the main window (--minimized)",
        "启动时不打开主窗口，直接静默运行在系统托盘中 (--minimized)",
        "Iniciar directamente en la bandeja del sistema sin abrir la ventana (--minimized)",
        "Запускать сразу в системном трее без показа главного окна (--minimized)",
        "Direkt im Infobereich starten, ohne das Hauptfenster anzuzeigen (--minimized)",
        "Démarrer directement dans la zone de notification sans ouvrir la fenêtre (--minimized)",
        "起動時にメイン画面を開かずシステムトレイに常駐させます (--minimized)",
        "시작할 때 기본 창을 열지 않고 시스템 트레이에서 바로 실행합니다 (--minimized)",
        "Iniciar silenciosamente na bandeja sem abrir a janela principal (--minimized)",
        "Avvia nella barra di sistema senza aprire la finestra principale (--minimized)",
        "Uruchamiaj w tle w zasobniku bez otwierania głównego okna (--minimized)",
        "Käynnistä taustalla ilmoitusalueelle avaamatta pääikkunaa (--minimized)");

    public static string SetMinCloseTitle => T("Kapat (×) Tuşunda Tepsiye Küçült", "Minimize to Tray on Close (×)", "点击关闭按钮时最小化到托盘", "Minimizar a bandeja al cerrar (×)", "Сворачивать в трей при закрытии (×)", "Beim Schließen (×) in Infobereich minimieren", "Réduire dans la barre à la fermeture (×)", "閉じる (×) でトレイに最小化", "닫기 (×) 시 트레이로 최소화", "Minimizar para a Bandeja ao Fechar (×)", "Riduci a icona alla chiusura (×)", "Minimalizuj do zasobnika przy zamykaniu (×)", "Pienennä ilmoitusalueelle suljettaessa (×)");
    public static string SetMinCloseSub => T(
        "Kapat düğmesine basıldığında uygulamayı kapatmak yerine sistem tepsisinde çalışmaya devam et",
        "Keep running in the system tray instead of exiting when closing the window",
        "点击窗口关闭按钮时隐藏到系统托盘继续运行，而不是退出程序",
        "Seguir ejecutándose en la bandeja en lugar de cerrar la aplicación",
        "Продолжать работу в трее вместо закрытия программы при нажатии ×",
        "Beim Schließen im Infobereich weiterlaufen statt zu beenden",
        "Continuer en arrière-plan au lieu de quitter lors de la fermeture",
        "ウィンドウを閉じても終了せずシステムトレイで常駐を続けます",
        "창을 닫을 때 종료하지 않고 시스템 트레이에서 계속 실행합니다",
        "Continuar rodando na bandeja do sistema em vez de encerrar ao fechar a janela",
        "Continua a rimanere attivo nella barra di sistema invece di chiudersi",
        "Pozostań w zasobniku systemowym zamiast kończyć działanie przy zamykaniu okna",
        "Jatka ajoa taustalla ilmoitusalueella ohjelman sulkemisen sijaan");

    public static string SetTopmostTitle => T("Pencereyi Her Zaman Üstte Tut", "Always Keep Window on Top", "窗口始终置顶", "Mantener ventana siempre visible", "Поверх всех окон", "Fenster immer im Vordergrund", "Toujours garder au premier plan", "ウィンドウを常に最前面に表示", "창을 항상 위에 고정", "Manter Janela Sempre no Topo", "Tieni finestra sempre in primo piano", "Zawsze na wierzchu", "Pidä ikkuna aina päällimmäisenä");
    public static string SetTopmostSub => T(
        "Kontrol paneli penceresini diğer pencerelerin üzerinde sabit tut",
        "Pin the control panel window above other desktop windows",
        "将控制面板窗口固定显示在其他窗口之上",
        "Mantener la ventana del panel por encima de otras ventanas",
        "Закрепить окно панели управления поверх других окон",
        "Das Bedienfeld über anderen Desktop-Fenstern fixieren",
        "Épingler la fenêtre au-dessus des autres fenêtres",
        "コントロールパネルを常に他のウィンドウより前面に固定します",
        "제어판 창을 다른 창들 위에 항상 고정합니다",
        "Fixar a janela do painel acima das outras janelas da área de trabalho",
        "Fissa la finestra del pannello sopra le altre finestre",
        "Przypnij okno panelu nad innymi oknami pulpitu",
        "Kiinnitä ohjauspaneeli muiden työpöytäikkunoiden yläpuolelle");

    // Elevation & Task Scheduler Card
    public static string ElevCardTitle => T("Yönetici Yetkisi ve Görev Zamanlayıcı (UIPI)", "Administrator Elevation & Task Scheduler (UIPI)", "管理员权限与计划任务 (UIPI)", "Permisos y Programador de Tareas (UIPI)", "Права администратора и Планировщик (UIPI)", "Administratorrechte & Aufgabenplanung (UIPI)", "Élévation & Planificateur de tâches (UIPI)", "管理者権限とタスクスケジューラ (UIPI)", "관리자 권한 및 작업 스케줄러 (UIPI)", "Privilégios e Agendador de Tarefas (UIPI)", "Privilegi e Utilità di pianificazione (UIPI)", "Uprawnienia administratora i Harmonogram (UIPI)", "Järjestelmänvalvojan oikeudet ja ajoitus (UIPI)");
    public static string ElevCardSub => T(
        "Başlangıç görevini Yönetici İzinli (oyunlar için önerilen) veya Normal yetkili kurun",
        "Register startup task with Elevated (recommended for games) or Normal privileges",
        "可选择管理员权限（推荐）或普通用户权限注册开机登录任务",
        "Crea una tarea de inicio con privilegios elevados o normales",
        "Создаёт задачу автозапуска с правами администратора или обычными правами",
        "Erstellt Anmeldeaufgabe mit erhöhten oder normalen Rechten",
        "Enregistre une tâche d'ouverture avec droits élevés ou normaux",
        "管理者権限（推奨）または通常権限でログオン起動タスクを登録します",
        "관리자 권한(권장) 또는 일반 사용자 권한으로 로그온 시작 작업을 등록합니다",
        "Registre a tarefa de inicialização com privilégios elevados (recomendado para jogos) ou normais",
        "Registra l'avvio automatico con privilegi elevati (consigliato per i giochi) o normali",
        "Utwórz zadanie autostartu z uprawnieniami administratora (zalecane w grach) lub standardowymi",
        "Määritä käynnistystehtävä korotetuilla oikeuksilla (suositus peleille) tai normaaleilla oikeuksilla");
    public static string BadgeAdmin => T("Yönetici", "Elevated", "管理员", "Admin", "Админ", "Admin", "Admin", "管理者", "관리자", "Elevado", "Admin", "Admin", "Korotettu");
    public static string BadgeStandard => T("Standart", "Standard", "标准权限", "Estándar", "Обычный", "Standard", "Standard", "標準", "표준", "Padrão", "Standard", "Standard", "Normaali");
    public static string BadgeTaskInstalledElevated => T("Görev: Yönetici", "Task: Elevated", "任务：管理员", "Tarea: Admin", "Задача: Админ", "Aufgabe: Admin", "Tâche : Admin", "タスク: 管理者", "작업: 관리자", "Tarefa: Elevada", "Attività: Admin", "Zadanie: Admin", "Tehtävä: Korotettu");
    public static string BadgeTaskInstalledNormal => T("Görev: Normal", "Task: Normal", "任务：普通", "Tarea: Normal", "Задача: Обычная", "Aufgabe: Normal", "Tâche : Normal", "タスク: 通常", "작업: 일반", "Tarefa: Normal", "Attività: Normale", "Zadanie: Zwykłe", "Tehtävä: Normaali");
    public static string BadgeTaskMissing => T("Kayıtlı Değil", "Not Installed", "未注册", "Sin tarea", "Нет задачи", "Nicht erstellt", "Non installée", "未登録", "미등록", "Não instalada", "Non creata", "Brak zadania", "Ei asennettu");
    public static string BtnTaskInstall => T("Görev Kur", "Install Task", "安装任务", "Crear tarea", "Создать задачу", "Aufgabe erstellen", "Créer tâche", "タスク登録", "작업 설치", "Criar Tarefa", "Crea attività", "Utwórz zadanie", "Asenna tehtävä");
    public static string BtnTaskRemove => T("Görevi Kaldır", "Remove Task", "移除任务", "Eliminar tarea", "Удалить задачу", "Aufgabe entfernen", "Supprimer", "タスク削除", "작업 제거", "Remover Tarefa", "Rimuovi", "Usuń zadanie", "Poista tehtävä");
    public static string BtnTaskBusy => T("İşleniyor...", "Working...", "处理中...", "Procesando...", "Выполнение...", "Läuft...", "En cours...", "処理中...", "처리 중...", "Processando...", "In corso...", "Przetwarzanie...", "Käsitellään...");
    public static string BtnRestartAdmin => T("Yönetici Başlat", "Run as Admin", "管理员重启", "Abrir como Admin", "От имени админа", "Als Admin starten", "Relancer Admin", "管理者で再起動", "관리자 실행", "Executar como Admin", "Riavvia come Admin", "Uruchom jako admin", "Suorita järjestelmänvalvojana");
    public static string TaskOptElevatedTitle => T("Yönetici İzinli (Önerilen)", "Elevated (Recommended)", "管理员权限（推荐）", "Con permisos elevados (Rec.)", "С правами администратора", "Erhöhte Rechte (Empfohlen)", "Privilèges élevés (Recommandé)", "管理者権限（推奨）", "관리자 권한 (권장)", "Elevado (Recomendado)", "Privilegi elevati (Consigliato)", "Podwyższone uprawnienia (Zalecane)", "Korotetut oikeudet (Suositus)");
    public static string TaskOptElevatedSub => T(
        "Oyun ve yönetici pencerelerinde tuşlar düşmez (tek sefer UAC)",
        "Keeps hotkeys active over games & elevated apps (1x UAC)",
        "在游戏与管理员窗口中热键不失效（创建时需一次 UAC）",
        "Mantiene los atajos activos sobre juegos y apps elevadas",
        "Хуки работают поверх игр и окон от имени администратора",
        "Tasten bleiben in Spielen & Admin-Fenstern aktiv",
        "Garde les raccourcis actifs sur jeux et fenêtres élevées",
        "ゲームや管理者権限アプリ上でも動作します（初回のみ UAC）",
        "게임 및 관리자 창에서도 단축키가 유지됩니다 (최초 1회 UAC)",
        "Mantém atalhos ativos sobre jogos e apps elevados (1x UAC)",
        "Mantiene i tasti attivi su giochi e app con diritti elevati",
        "Utrzymuje skróty aktywne w grach i oknach administratora (1x UAC)",
        "Pitää pikanäppäimet toiminnassa peleissä ja korotetuissa sovelluksissa");
    public static string TaskOptNormalTitle => T("Normal Yetkili", "Normal Privilege", "普通用户权限", "Privilegios normales", "Обычные права", "Normale Rechte", "Privilèges normaux", "通常権限", "일반 권한", "Privilégio Normal", "Privilegi normali", "Standardowe uprawnienia", "Normaalit oikeudet");
    public static string TaskOptNormalSub => T(
        "Standart kullanıcı yetkisiyle başlar (UAC istemez)",
        "Runs with standard user rights (no UAC prompt)",
        "以标准用户权限自动启动（无需 UAC 确认）",
        "Inicia con permisos estándar sin avisos de UAC",
        "Запускается с обычными правами без запросов UAC",
        "Startet mit Standardrechten ohne UAC-Abfrage",
        "Démarre avec les droits standard sans invite UAC",
        "標準ユーザー権限で自動起動します（UAC 不要）",
        "표준 사용자 권한으로 자동 시작합니다 (UAC 없음)",
        "Executa com permissões padrão de usuário (sem UAC)",
        "Si avvia con diritti standard senza richiesta UAC",
        "Uruchamia się ze standardowymi prawami użytkownika (bez UAC)",
        "Käynnistyy tavallisilla käyttäjäoikeuksilla (ei UAC-kyselyä)");

    // Media & Audio Section
    public static string SecMediaAudio => T("MEDYA VE SES KONTROLÜ", "MEDIA & AUDIO CONTROL", "媒体与音频控制", "CONTROL MULTIMEDIA Y AUDIO", "УПРАВЛЕНИЕ МЕДИА И ЗВУКОМ", "MEDIEN- & AUDIOSTEUERUNG", "CONTRÔLE MÉDIA & AUDIO", "メディアとオーディオ制御", "미디어 및 오디오 제어", "CONTROLE DE MÍDIA E ÁUDIO", "CONTROLLO MEDIA E AUDIO", "STEROWANIE MEDIAMI I DŹWIĘKIEM", "MEDIAN JA ÄÄNEN HALLINTA");
    public static string SetHookEnabledTitle => T("Medya Tuşlarını Yakala", "Capture Media Keys", "接管媒体按键", "Capturar teclas multimedia", "Перехват медиа-клавиш", "Medientasten abfangen", "Capturer les touches média", "メディアキーを捕捉", "미디어 키 캡처", "Capturar Teclas de Mídia", "Intercetta tasti multimediali", "Przechwytuj klawisze multimedialne", "Kaappaa medianäppäimet");
    public static string SetHookEnabledSub => T(
        "Klavye ve kulaklık medya tuşlarını (Oynat/Duraklat, Sonraki, Önceki) öncelik motoruna yönlendir",
        "Route keyboard and headset media buttons through the priority routing engine",
        "拦截键盘与耳机媒体按键（播放/暂停、上一曲、下一曲）并路由到优先级引擎",
        "Dirigir teclas multimedia del teclado y auriculares al motor de prioridades",
        "Перенаправлять клавиши клавиатуры и гарнитуры через движок приоритетов",
        "Tastatur- und Headset-Medientasten über die Prioritäts-Engine leiten",
        "Router les touches média du clavier et du casque via le moteur de priorité",
        "キーボードやヘッドセットのメディアキーを優先度ルーティングエンジンへ送ります",
        "키보드 및 헤드셋 미디어 버튼을 우선순위 라우팅 엔진으로 전달합니다",
        "Direcionar botões de mídia do teclado e fone pelo motor de prioridade",
        "Indirizza i tasti multimediali di tastiera e cuffie tramite il motore di priorità",
        "Kieruj przyciski multimedialne z klawiatury i słuchawek przez silnik priorytetów",
        "Reititä näppäimistön ja kuulokkeiden medianäppäimet prioriteettimoottorin kautta");

    public static string SetTrayWheelTitle => T("Tepsi Tekerleği ile Uygulama Sesi", "Tray Wheel Volume Control", "托盘滚轮调节应用音量", "Volumen con rueda en bandeja", "Громкость цели колёсиком в трее", "App-Lautstärke per Mausrad im Tray", "Volume par molette sur l'icône", "トレイホイールでアプリ音量調整", "트레이 휠로 앱 음량 조절", "Volume pela Roda na Bandeja", "Volume con rotella sulla barra", "Głośność kółkiem w zasobniku", "Sovelluksen ääni tehtäväpalkin rullalla");
    public static string SetTrayWheelSub => T(
        "İmleç tepsi simgesi üzerindeyken fare tekerleğiyle yalnızca aktif hedefin sesini ayarla",
        "Scroll over the tray icon to adjust only the active target application's volume",
        "鼠标悬停在托盘图标上滚动滚轮时，仅调整当前目标应用的音量",
        "Gira la rueda sobre el icono de la bandeja para ajustar solo el volumen del destino activo",
        "Прокрутка над значком в трее меняет громкость только активного целевого приложения",
        "Über dem Tray-Symbol scrollen, um nur die Lautstärke der aktiven Ziel-App zu regeln",
        "Faites défiler sur l'icône de la zone de notification pour régler uniquement la cible active",
        "トレイアイコン上でマウスホイールを回すとアクティブな対象の音量のみを調整します",
        "트레이 아이콘 위에서 마우스 휠을 굴리면 활성 대상 앱의 음량만 조절합니다",
        "Role o mouse sobre o ícone da bandeja para ajustar apenas o volume do alvo ativo",
        "Scorri sull'icona nella barra di sistema per regolare solo il volume della destinazione attiva",
        "Przewijaj kółkiem nad ikoną w zasobniku, aby regulować głośność tylko aktywnego celu",
        "Vieritä hiiren rullaa kuvakkeen päällä säätääksesi vain aktiivisen kohteen äänenvoimakkuutta");

    public static string SetVolStepTitle => T("Ses Değişim Adımı", "Volume Step", "音量调节步进", "Paso de volumen", "Шаг громкости", "Lautstärkeschritt", "Pas de volume", "音量の変更幅", "음량 조절 간격", "Passo de Volume", "Passo volume", "Krok głośności", "Äänenvoimakkuuden porras");
    public static string SetVolStepSub => T(
        "Tepsi tekerleği ve ses kısayollarında her adımda uygulanacak ses değişim yüzdesi",
        "Volume percentage change per step for the tray wheel and volume shortcuts",
        "托盘滚轮或音量快捷键每次调整增减的音量百分比",
        "Porcentaje de cambio de volumen por cada paso con la rueda o atajos de teclado",
        "Процент изменения громкости за один шаг для колёсика в трее и горячих клавиш",
        "Prozentuale Lautstärkeänderung pro Schritt für Tray-Mausrad und Kürzel",
        "Pourcentage de variation du volume par palier (molette et raccourcis)",
        "トレイホイールや音量ショートカット 1 回あたりの音量変化率",
        "트레이 휠 및 음량 단축키 한 단계당 변경되는 음량 비율",
        "Porcentagem de alteração do volume por etapa na roda da bandeja e nos atalhos",
        "Variazione percentuale del volume per ogni scatto della rotella o scorciatoia",
        "Procentowa zmiana głośności na jeden krok dla kółka w zasobniku i skrótów",
        "Äänenvoimakkuuden muutosprosentti askelta kohden rullalla ja pikanäppäimillä");

    public static string SetOsdTitle => T("Ekran Bildirimleri (OSD)", "On-Screen Display (OSD)", "屏幕提示 (OSD)", "Notificaciones en pantalla (OSD)", "Экранные уведомления (OSD)", "Bildschirmanzeige (OSD)", "Notifications à l'écran (OSD)", "オンスクリーン表示 (OSD)", "화면 알림 (OSD)", "Notificações na Tela (OSD)", "Notifiche su schermo (OSD)", "Powiadomienia ekranowe (OSD)", "Näyttöilmoitukset (OSD)");
    public static string SetOsdSub => T(
        "Parça/video değişiminde veya ses ayarında sağ alt köşede bildirim penceresi göster",
        "Show a compact notification pill in the bottom-right corner on media or volume actions",
        "切歌、调节音量或切换状态时在屏幕右下角显示提示浮窗",
        "Mostrar una notificación compacta en la esquina inferior derecha",
        "Показывать компактное уведомление в правом нижнем углу экрана",
        "Kompakte Benachrichtigung unten rechts bei Medien- oder Lautstärkeaktionen anzeigen",
        "Afficher une notification compacte en bas à droite lors des actions",
        "再生操作や音量変更時に画面右下へコンパクトな通知を表示します",
        "미디어 또는 음량 조작 시 화면 오른쪽 아래에 간단한 알림을 표시합니다",
        "Exibir uma notificação discreta no canto inferior direito ao controlar mídia ou volume",
        "Mostra un avviso compatto in basso a destra durante i controlli multimediali o di volume",
        "Pokazuj kompaktowe powiadomienie w prawym dolnym rogu przy akcjach mediów lub głośności",
        "Näytä kompakti ilmoitus näytön oikeassa alakulmassa media- ja äänenvoimakkuustoiminnoista");

    public static string SetAutoPauseTitle => T("Otomatik Duraklat ve Devam Ettir", "Auto-Pause & Resume", "后台媒体自动暂停/恢复", "Pausa automática en segundo plano", "Автопауза и возобновление фона", "Hintergrund-Auto-Pause", "Pause automatique en arrière-plan", "バックグラウンド自動一時停止", "백그라운드 자동 일시정지", "Pausa e Retomada Automática", "Pausa e ripresa automatica", "Auto-pauza i wznawianie w tle", "Automaattinen tauko ja jatko");
    public static string SetAutoPauseSub => T(
        "Yüksek öncelikli medya çalmaya başladığında arka plandakini duraklat, bitince devam ettir",
        "Pause lower-priority playback when higher-priority media starts, and resume when it stops",
        "高优先级媒体开始播放时自动暂停后台媒体，停止后自动恢复播放",
        "Pausar medios secundarios al iniciar uno prioritario y reanudar al finalizar",
        "Ставить на паузу фоновые медиа при запуске более приоритетных и возобновлять после",
        "Niedrigere Priorität beim Start höherer Medien pausieren und danach fortsetzen",
        "Mettre en pause l'arrière-plan lorsqu'un média prioritaire démarre, puis reprendre",
        "高優先度の再生が始まると低優先度の再生を一時停止し、終了後に再開します",
        "높은 우선순위 미디어가 재생되면 배경 미디어를 일시정지하고 종료 시 다시 재생합니다",
        "Pausar reproduções de menor prioridade quando outra prioritária iniciar e retomar ao terminar",
        "Metti in pausa la riproduzione secondaria all'avvio di una prioritaria e riprendila al termine",
        "Wstrzymuj multimedia o niższym priorytecie po starcie wyższego i wznawiaj po zakończeniu",
        "Keskeytä matalamman prioriteetin toisto, kun ensisijainen media alkaa, ja jatka sen päätyttyä");

    public static string SetAutoDuckTitle => T(
        "Akıllı Ses Kısma",
        "Smart Audio Ducking",
        "智能自动降音",
        "Atenuación inteligente",
        "Умное приглушение",
        "Intelligente Absenkung",
        "Atténuation intelligente",
        "スマート自動音量低下",
        "스마트 오디오 덕킹",
        "Redução Inteligente de Volume",
        "Attenuazione Intelligente",
        "Inteligentne ściszanie",
        "Älykäs äänen vaimennus");
    public static string SetAutoDuckSub => T(
        "Yeni bir medya başladığında diğer oynatıcıları durdurmak yerine sesini geçici olarak kıs",
        "Softly lower other playing apps instead of pausing them when new media starts",
        "新媒体开始播放时自动降低其他应用的音量而非直接暂停，结束后恢复",
        "Baja suavemente el volumen de otras apps al reproducir algo nuevo y lo restaura después",
        "Плавно приглушать другие плееры вместо паузы при запуске нового медиа и возвращать громкость",
        "Senkt andere Player sanft ab statt sie zu pausieren, wenn neue Medien starten",
        "Baisse doucement le volume des autres lecteurs au lieu de les mettre en pause",
        "新しい再生が始まったときに他のアプリを一時停止せず音量を一時的に下げます",
        "새 미디어가 재생될 때 다른 앱을 멈추지 않고 소리를 부드럽게 줄였다가 복원합니다",
        "Abaixa suavemente outros apps em vez de pausá-los quando uma nova mídia começar",
        "Abbassa dolcemente il volume degli altri lettori invece di metterli in pausa all'avvio di un nuovo media",
        "Płynnie ścisza inne odtwarzacze zamiast ich wstrzymywania, gdy uruchamia się nowe źródło",
        "Laskee muiden soittimien ääntä pehmeästi tauon sijaan, kun uusi media käynnistyy");
    public static string SetDuckVolTitle => T(
        "Kısma Hedef Seviyesi",
        "Ducking Target Level",
        "音量降低目标比例",
        "Nivel de atenuación",
        "Уровень приглушения",
        "Absenkungsziel",
        "Niveau d'atténuation",
        "音量低下時のレベル",
        "덕킹 목표 음량",
        "Nível de Redução",
        "Livello di attenuazione",
        "Poziom ściszenia",
        "Vaimennuksen tavoitetaso");
    public static string SetDuckVolSub => T(
        "Akıllı ses kısma devredeyken arka plandaki oynatıcıların düşürüleceği ses yüzdesi",
        "Volume level that background players are lowered to while another source plays",
        "智能降音生效时其他后台播放器降至的音量百分比",
        "Porcentaje de volumen al que bajan las apps en segundo plano al atenuar",
        "Уровень громкости, до которого приглушаются фоновые плееры",
        "Lautstärke, auf die andere Player während des Duckings abgesenkt werden",
        "Pourcentage de volume appliqué aux autres lecteurs lors de l'atténuation",
        "自動音量低下中にバックグラウンド再生が下げられる音量パーセント",
        "다른 미디어 재생 중 백그라운드 플레이어가 낮아질 음량 비율",
        "Nível de volume para o qual os players em segundo plano são reduzidos",
        "Percentuale di volume a cui vengono abbassati i lettori in background",
        "Docelowy poziom głośności wyciszanych odtwarzaczy w tle",
        "Äänenvoimakkuustaso, johon taustalla olevat soittimet lasketaan");

    public static string SetHeadphoneTitle => T("Kulaklık Kopma Koruması", "Headphone Disconnect Guard", "耳机断开紧急暂停", "Protección al desconectar auriculares", "Защита при отключении наушников", "Kopfhörer-Trennschutz", "Protection déconnexion casque", "ヘッドホン切断ガード", "헤드폰 연결 해제 보호", "Proteção ao Desconectar Fones", "Protezione disconnessione cuffie", "Ochrona odłączenia słuchawek", "Kuulokesuoja irrotettaessa");
    public static string SetHeadphoneSub => T(
        "Varsayılan ses çıkış cihazı değiştiğinde veya bağlantısı koptuğunda tüm medyayı duraklat",
        "Immediately pause all playing sessions when the default audio output device disconnects or changes",
        "默认音频输出设备断开或切换时，立即暂停所有正在播放的媒体",
        "Pausar toda reproducción al desconectar o cambiar la salida de audio",
        "Экстренно ставить всё на паузу при отключении или смене устройства вывода",
        "Alle aktiven Medien pausieren, sobald sich das Standard-Audiogerät ändert",
        "Mettre en pause tous les médias si le périphérique audio par défaut change",
        "既定のオーディオ出力デバイスが切断・変更された際、再生中メディアを即座に一時停止します",
        "기본 오디오 출력 장치가 끊기거나 변경되면 재생 중인 모든 세션을 즉시 일시정지합니다",
        "Pausar imediatamente todas as mídias quando o dispositivo de saída padrão mudar ou desconectar",
        "Metti subito in pausa tutte le sessioni quando il dispositivo audio predefinito cambia o si scollega",
        "Natychmiast wstrzymaj wszystkie sesje po odłączeniu lub zmianie domyślnego wyjścia audio",
        "Keskeytä kaikki toisto heti, kun oletusäänilaite vaihtuu tai irrotetaan");

    public static string SetGameGuardTitle => T("Tam Ekran Oyun Koruması", "Fullscreen Game Guard", "全屏游戏保护", "Protección de juegos en pantalla completa", "Защита в полноэкранных играх", "Vollbild-Spielschutz", "Protection jeux plein écran", "フルスクリーンゲーム保護", "전체 화면 게임 보호", "Proteção para Jogos em Tela Cheia", "Protezione giochi a schermo intero", "Ochrona gier pełnoekranowych", "Koko näytön pelisuoja");
    public static string SetGameGuardSub => T(
        "Ön planda tam ekran bir oyun açıkken tarayıcıları atlayıp doğrudan müzik çalara odaklan",
        "Skip browsers and prefer dedicated music players while a fullscreen game is active",
        "检测到全屏游戏处于前台时自动跳过浏览器，优先控制音乐播放器",
        "Omitir navegadores y priorizar reproductores de música en juegos a pantalla completa",
        "Игнорировать браузеры и фокусироваться на музыкальном плеере во время полноэкранных игр",
        "Browser überspringen und Musikplayer bevorzugen, wenn ein Vollbildspiel läuft",
        "Ignorer les navigateurs et privilégier les lecteurs audio pendant un jeu plein écran",
        "フルスクリーンゲーム中はブラウザをスキップし音楽プレーヤーを優先します",
        "전체 화면 게임 실행 중에는 브라우저를 건너뛰고 음악 플레이어를 우선합니다",
        "Ignorar navegadores e priorizar players de música enquanto um jogo estiver em tela cheia",
        "Ignora i browser e privilegia i lettori musicali dedicati durante i giochi a schermo intero",
        "Pomijaj przeglądarki i wybieraj odtwarzacze muzyki podczas gry na pełnym ekranie",
        "Ohita selaimet ja suosi erillisiä musiikkisoittimia koko näytön pelien aikana");

    // Timeline Scrubbing Section
    public static string SecScrubbing => T("VİDEO İLERİ / GERİ SARMA", "TIMELINE SCRUBBING", "时间轴快进/快退", "AVANCE DE LÍNEA DE TIEMPO", "ПЕРЕМОТКА ВИДЕО", "ZEITLEISTEN-SPULEN", "AVANCE / RETOUR RAPIDE", "タイムラインシーク", "타임라인 탐색", "AVANÇO DE VÍDEO", "RICERCA RAPIDA VIDEO", "PRZEWIJANIE WIDEO", "VIDEON KELAUS");
    public static string SetScrubEnabledTitle => T("Video İleri / Geri Sarma", "Video Seek / Scrubbing", "视频快进/快退控制", "Avance/retroceso en video", "Перемотка видео вперёд/назад", "Video Vor-/Zurückspulen", "Avance/retour vidéo", "動画シーク操作", "비디오 앞/뒤 탐색", "Avanço e Retrocesso em Vídeos", "Avanzamento rapido nei video", "Przewijanie wideo do przodu/tyłu", "Videon pikakelaus");
    public static string SetScrubEnabledSub => T(
        "Video hedeflerde Sonraki/Önceki tuşuna basılı tutunca veya çift basınca parça atlamak yerine sar",
        "Long-press or double-tap Next/Prev on video targets to seek instead of skipping tracks",
        "在视频目标上长按或双击上一曲/下一曲时进行快进/快退，而非切换视频",
        "Mantén pulsado o pulsa dos veces Siguiente/Anterior en videos para avanzar o retroceder",
        "Удержание или двойное нажатие Next/Prev в видео перематывает вместо переключения",
        "Langes Drücken oder Doppeltippen auf Weiter/Zurück spult in Videos statt zu springen",
        "Appui long ou double appui sur Suivant/Précédent pour avancer/reculer dans les vidéos",
        "動画対象で「次/前」を長押し・2回押しするとスキップせず早送り/巻き戻しします",
        "비디오 대상에서 다음/이전 키를 길게 누르거나 두 번 누르면 건너뛰기 대신 탐색합니다",
        "Segure ou toque duas vezes em Avançar/Voltar em vídeos para avançar no tempo em vez de pular",
        "Tieni premuto o fai doppio clic su Avanti/Indietro nei video per cercare invece di cambiare traccia",
        "Przytrzymaj lub naciśnij dwukrotnie Następny/Poprzedni na wideo, aby przewijać zamiast przełączać",
        "Pidä pohjassa tai kaksoisnapauta Seuraava/Edellinen-näppäintä kelataksesi videoita");

    public static string SetSeekSecondsTitle => T("İleri / Geri Sarma Süresi", "Seek Step Duration", "每次快进/快退秒数", "Duración de salto", "Шаг перемотки", "Spuldauer", "Durée de saut", "シーク秒数", "탐색 간격 시간", "Duração do Salto", "Durata salto", "Czas przewijania", "Kelauksen kesto");
    public static string SetSeekSecondsSub => T(
        "Video oynatıcılarda Sonraki/Önceki tuşuna basılı tutulduğunda veya çift basıldığında sarılacak süre",
        "Number of seconds to seek forward or backward per scrub action",
        "每次长按或双击快进/快退跳跃的秒数",
        "Segundos a avanzar o retroceder en cada salto",
        "Количество секунд для перемотки вперёд или назад",
        "Sekunden pro Spulschritt vorwärts oder rückwärts",
        "Secondes d'avance ou de retour rapide",
        "シーク操作 1 回あたりの早送り・巻き戻し秒数",
        "탐색 동작 1회당 앞/뒤로 이동할 시간(초)",
        "Quantidade de segundos para avançar ou retroceder a cada ação",
        "Secondi da avanzare o riavvolgere per ogni azione di ricerca",
        "Liczba sekund przewijania do przodu lub do tyłu w jednym kroku",
        "Kuinka monta sekuntia eteen- tai taaksepäin kelataan kerralla");

    public static string SetLongPressTitle => T("Uzun Basış Eşiği", "Long-Press Threshold", "长按触发阈值", "Umbral de pulsación larga", "Порог долгого нажатия", "Schwellenwert für langes Drücken", "Seuil d'appui long", "長押し判定時間", "길게 누르기 기준 시간", "Limite de Pressão Longa", "Soglia pressione prolungata", "Próg długiego przytrzymania", "Pitkän painalluksen kynnys");
    public static string SetLongPressSub => T(
        "Parça atlamak yerine sarma moduna geçmek için gereken basılı tutma süresi",
        "Hold duration required to enter seek mode instead of skipping tracks",
        "从切换曲目转为触发时间轴快进/快退所需的按住毫秒数",
        "Tiempo necesario para activar el modo de avance al mantener pulsado",
        "Длительность удержания клавиши для перехода в режим перемотки",
        "Haltedauer, um in den Spulmodus statt Titelwechsel zu wechseln",
        "Durée de maintien requise pour activer la recherche rapide",
        "トラック切替ではなくシークモードに入るまでの長押しミリ秒数",
        "트랙 건너뛰기 대신 탐색 모드로 전환되는 데 필요한 누름 유지 시간",
        "Tempo de pressão necessário para ativar o modo de avanço em vez de pular faixa",
        "Durata della pressione richiesta per attivare la ricerca anziché cambiare brano",
        "Czas przytrzymania wymagany do włączenia przewijania zamiast zmiany utworu",
        "Kuinka kauan näppäintä pidetään pohjassa kelaustilaan siirtymiseksi");

    public static string UnitSeconds => T("sn", "s", "秒", "s", "с", "s", "s", "秒", "초", "s", "s", "s", "s");

    // Shortcuts Section & Hotkey Capture
    public static string SecGlobalHotkeys => T("KISAYOLLAR", "KEYBOARD SHORTCUTS", "快捷键设置", "ATAJOS DE TECLADO", "ГОРЯЧИЕ КЛАВИШИ", "TASTENKÜRZEL", "RACCOURCIS CLAVIER", "ショートカット", "단축키 설정", "ATALHOS DE TECLADO", "SCORCIATOIE DA TASTIERA", "SKRÓTY KLAWISZOWE", "PIKANÄPPÄIMET");
    public static string SetHkToggleTitle => T("Cueway Penceresini Aç / Gizle", "Show / Hide Cueway Window", "打开 / 隐藏主窗口", "Mostrar u ocultar Cueway", "Показать / скрыть окно", "Fenster anzeigen / ausblenden", "Afficher / masquer la fenêtre", "ウィンドウを表示 / 非表示", "Cueway 창 열기 / 숨기기", "Mostrar / Ocultar Janela do Cueway", "Mostra / Nascondi Cueway", "Pokaż / Ukryj okno Cueway", "Näytä / Piilota Cueway-ikkuna");
    public static string SetHkToggleSub => T(
        "Herhangi bir pencereden Cueway kontrol panelini hızlıca açar veya küçültür",
        "Quickly bring up or hide the Cueway window from anywhere",
        "从任意应用全局呼出或隐藏 Cueway 控制面板",
        "Abre o minimiza la ventana de Cueway desde cualquier lugar",
        "Быстрый вызов или скрытие окна Cueway из любого приложения",
        "Öffnet oder versteckt Cueway schnell aus jeder Anwendung",
        "Affiche ou masque rapidement Cueway depuis n'importe où",
        "どこからでも Cueway ウィンドウを素早く開閉します",
        "어디서나 Cueway 창을 빠르게 열거나 숨깁니다",
        "Exibe ou oculta rapidamente a janela do Cueway de qualquer lugar",
        "Apre o nasconde rapidamente la finestra di Cueway da qualsiasi app",
        "Szybko otwiera lub ukrywa okno Cueway z dowolnego miejsca",
        "Tuo Cueway-ikkunan nopeasti esiin tai piilottaa sen mistä tahansa");
    public static string SetHkLockTitle => T("Manuel Kilit Aç / Kapat", "Toggle Manual Lock", "切换手动锁定", "Alternar bloqueo manual", "Фиксация цели", "Manuelle Sperre umschalten", "Basculer le verrou manuel", "手動ロック切替", "수동 잠금 전환", "Alternar Trava Manual", "Attiva/Disattiva blocco manuale", "Przełącz blokadę ręczną", "Vaihda manuaalinen lukitus");
    public static string SetHkLockSub => T(
        "Medya tuşlarını seçili hedefe kilitlemek veya serbest bırakmak için kısayol",
        "Lock or unlock media routing to the current active target",
        "将媒体控制锁定到当前目标或恢复自动优先级",
        "Fija o libera el destino multimedia activo",
        "Закрепляет или открепляет текущую медиацель",
        "Sperrt oder entsperrt das aktuelle aktive Medienziel",
        "Verrouille ou déverrouille la cible média active",
        "現在の対象への手動ロックを切り替えます",
        "현재 활성 미디어 대상에 대한 수동 잠금을 전환합니다",
        "Trava ou libera o roteamento de mídia no alvo ativo atual",
        "Blocca o sblocca il routing multimediale sulla destinazione attiva",
        "Blokuje lub odblokowuje kierowanie mediów na bieżący aktywny cel",
        "Lukitsee tai vapauttaa median reitityksen nykyiseen kohteeseen");
    public static string SetHkPlayPauseTitle => T("Oynat / Duraklat Kısayolu", "Play / Pause Shortcut", "播放 / 暂停快捷键", "Atajo Reproducir / Pausar", "Воспр. / Пауза", "Wiedergabe / Pause-Kürzel", "Raccourci Lecture / Pause", "再生 / 一時停止ショートカット", "재생 / 일시정지 단축키", "Atalho Reproduzir / Pausar", "Scorciatoia Riproduci / Pausa", "Skrót Odtwórz / Wstrzymaj", "Toisto / Tauko -pikanäppäin");
    public static string SetHkPlayPauseSub => T(
        "Medya tuşu olmayan klavyeler için tek tuş (ör. End, F8, P) veya kombinasyon atayın",
        "Assign any single key (e.g. End, F8, P) or combo for keyboards without media keys",
        "为没有媒体键的键盘分配单个按键（如 End、F8、P）或组合键",
        "Asigna cualquier tecla (ej. End, F8, P) o combinación sin teclas multimedia",
        "Назначьте любую клавишу (напр. End, F8, P) или сочетание для клавиатур без медиа-кнопок",
        "Beliebige Einzeltaste (z. B. Ende, F8, P) oder Kombination zuweisen",
        "Attribuez une touche unique (ex. Fin, F8, P) ou une combinaison",
        "メディアキーがないキーボード向けに単一キー（End、F8、Pなど）または組み合わせを設定",
        "미디어 키가 없는 키보드용 단일 키(예: End, F8, P) 또는 조합 지정",
        "Atribua uma tecla única (ex.: End, F8, P) ou combinação para teclados sem teclas de mídia",
        "Assegna un tasto singolo (es. Fine, F8, P) o una combinazione per tastiere senza tasti media",
        "Przypisz pojedynczy klawisz (np. End, F8, P) lub kombinację dla klawiatur bez przycisków mediów",
        "Määritä yksittäinen näppäin (esim. End, F8, P) tai yhdistelmä näppäimistöille ilman medianäppäimiä");
    public static string SetHkNextTrackTitle => T(
        "Sonraki Şarkı / Video Kısayolu",
        "Next Track / Video Shortcut",
        "下一首 / 下一个视频快捷键",
        "Atajo Siguiente pista / video",
        "Следующий трек / видео",
        "Nächster Titel / Video-Kürzel",
        "Raccourci Piste / vidéo suivante",
        "次の曲 / 動画ショートカット",
        "다음 곡 / 동영상 단축키",
        "Atalho Próxima faixa / vídeo",
        "Scorciatoia Traccia / video successivo",
        "Skrót Następny utwór / wideo",
        "Seuraava kappale / video -pikanäppäin");
    public static string SetHkNextTrackSub => T(
        "Aktif hedefte bir sonraki şarkıya veya videoya geçer (tek tuş veya kombinasyon)",
        "Skips to the next track or video on the active target (single key or combo)",
        "在当前目标中跳至下一首歌曲或下一个视频（支持单键或组合键）",
        "Salta a la siguiente pista o video en el destino activo (tecla única o combinación)",
        "Переключает на следующий трек или видео в активной цели (одна клавиша или сочетание)",
        "Springt beim aktiven Ziel zum nächsten Titel oder Video (Einzeltaste oder Kombination)",
        "Passe à la piste ou vidéo suivante sur la cible active (touche unique ou combinaison)",
        "現在の対象で次の曲または動画へスキップします（単一キーまたは組み合わせ）",
        "현재 활성 대상에서 다음 곡이나 동영상으로 건너뜁니다 (단일 키 또는 조합)",
        "Avança para a próxima faixa ou vídeo no alvo ativo (tecla única ou combinação)",
        "Passa alla traccia o al video successivo sulla destinazione attiva (tasto singolo o combinazione)",
        "Przechodzi do następnego utworu lub wideo w aktywnym celu (pojedynczy klawisz lub kombinacja)",
        "Siirtyy seuraavaan kappaleeseen tai videoon aktiivisessa kohteessa (yksittäinen näppäin tai yhdistelmä)");
    public static string SetHkPrevTrackTitle => T(
        "Önceki Şarkı / Video Kısayolu",
        "Previous Track / Video Shortcut",
        "上一首 / 上一个视频快捷键",
        "Atajo Pista / video anterior",
        "Предыдущий трек / видео",
        "Vorheriger Titel / Video-Kürzel",
        "Raccourci Piste / vidéo précédente",
        "前の曲 / 動画ショートカット",
        "이전 곡 / 동영상 단축키",
        "Atalho Faixa / vídeo anterior",
        "Scorciatoia Traccia / video precedente",
        "Skrót Poprzedni utwór / wideo",
        "Edellinen kappale / video -pikanäppäin");
    public static string SetHkPrevTrackSub => T(
        "Aktif hedefte bir önceki şarkıya veya videoya döner (tek tuş veya kombinasyon)",
        "Returns to the previous track or video on the active target (single key or combo)",
        "在当前目标中返回上一首歌曲或上一个视频（支持单键或组合键）",
        "Vuelve a la pista o video anterior en el destino activo (tecla única o combinación)",
        "Возвращает к предыдущему треку или видео в активной цели (одна клавиша или сочетание)",
        "Kehrt beim aktiven Ziel zum vorherigen Titel oder Video zurück (Einzeltaste oder Kombination)",
        "Revient à la piste ou vidéo précédente sur la cible active (touche unique ou combinaison)",
        "現在の対象で前の曲または動画へ戻ります（単一キーまたは組み合わせ）",
        "현재 활성 대상에서 이전 곡이나 동영상으로 돌아갑니다 (단일 키 또는 조합)",
        "Volta para a faixa ou vídeo anterior no alvo ativo (tecla única ou combinação)",
        "Torna alla traccia o al video precedente sulla destinazione attiva (tasto singolo o combinazione)",
        "Wraca do poprzedniego utworu lub wideo w aktywnym celu (pojedynczy klawisz lub kombinacja)",
        "Palaa edelliseen kappaleeseen tai videoon aktiivisessa kohteessa (yksittäinen näppäin tai yhdistelmä)");
    public static string SetHkPromotePlayingTitle => T(
        "Oynayan Uygulamayı Önceliklendir",
        "Prioritize Playing App",
        "优先当前播放应用",
        "Priorizar app en reproducción",
        "Приоритет для играющего приложения",
        "Spielende App priorisieren",
        "Prioriser l'application en lecture",
        "再生中のアプリを最優先にする",
        "재생 중인 앱 우선순위 지정",
        "Priorizar App em Reprodução",
        "Dai priorità all'app in riproduzione",
        "Nadaj priorytet odtwarzającej aplikacji",
        "Nosta toistava sovellus etusijalle");
    public static string SetHkPromotePlayingSub => T(
        "O anda çalan uygulamayı veya sekmeyi öncelik sırasının en üstüne alır",
        "Moves the currently playing app or tab to top priority",
        "将当前正在播放的应用或标签页移至最高优先级",
        "Mueve la app o pestaña en reproducción a la máxima prioridad",
        "Перемещает играющее приложение или вкладку в начало списка приоритетов",
        "Setzt die aktuell spielende App oder den Tab auf höchste Priorität",
        "Place l'application ou l'onglet en cours de lecture en tête des priorités",
        "現在再生中のアプリやタブを最優先にします",
        "현재 재생 중인 앱이나 탭을 최우선 순위로 올립니다",
        "Move o app ou aba em reprodução no momento para o topo da fila de prioridade",
        "Sposta l'app o la scheda attualmente in riproduzione in cima alle priorità",
        "Przenosi aktualnie odtwarzającą aplikację lub kartę na szczyt priorytetów",
        "Siirtää parhaillaan toistavan sovelluksen tai välilehden prioriteettilistan kärkeen");
    public static string SetHkSeekForwardTitle => T(
        "İleri Sar Kısayolu",
        "Seek Forward Shortcut",
        "快进快捷键",
        "Atajo Avanzar",
        "Перемотка вперёд",
        "Vorspulen-Kürzel",
        "Raccourci Avance rapide",
        "早送りショートカット",
        "앞으로 감기 단축키",
        "Atalho Avançar",
        "Scorciatoia Avanti veloce",
        "Skrót Przewiń do przodu",
        "Pikakelaus eteenpäin -pikanäppäin");
    public static string SetHkSeekForwardSub => T(
        "Aktif oynayan (veya son oynatılan) medyayı duraklatma durumunu bozmadan ileri sarar",
        "Seeks forward in the currently playing (or last played) media without changing pause state",
        "在不改变暂停状态的情况下快进当前正在播放（或最近播放）的媒体",
        "Avanza el medio en reproducción (o el último reproducido) sin cambiar su estado de pausa",
        "Перематывает вперёд текущее (или последнее) медиа без изменения состояния паузы",
        "Spult das aktuell spielende (oder zuletzt gespielte) Medium vor, ohne den Pausenstatus zu ändern",
        "Avance dans le média en cours (ou le dernier lu) sans modifier son état de pause",
        "再生中（または直近）のメディアを一時停止状態を変えずに早送りします",
        "일시정지 상태를 바꾸지 않고 현재(또는 최근) 재생 중인 미디어를 앞으로 감습니다",
        "Avança a mídia em reprodução (ou a última reproduzida) sem alterar o estado de pausa",
        "Manda avanti il media in riproduzione (o l'ultimo riprodotto) senza cambiare lo stato di pausa",
        "Przewija do przodu odtwarzane (lub ostatnie) multimedia bez zmiany stanu wstrzymania",
        "Kelaa parhaillaan toistettavaa (tai viimeisintä) mediaa eteenpäin muuttamatta taukotilaa");
    public static string SetHkSeekBackwardTitle => T(
        "Geri Sar Kısayolu",
        "Seek Backward Shortcut",
        "快退快捷键",
        "Atajo Retroceder",
        "Перемотка назад",
        "Zurückspulen-Kürzel",
        "Raccourci Retour rapide",
        "巻き戻しショートカット",
        "뒤로 감기 단축키",
        "Atalho Retroceder",
        "Scorciatoia Riavvolgi",
        "Skrót Przewiń do tyłu",
        "Pikakelaus taaksepäin -pikanäppäin");
    public static string SetHkSeekBackwardSub => T(
        "Aktif oynayan (veya son oynatılan) medyayı duraklatma durumunu bozmadan geri sarar",
        "Seeks backward in the currently playing (or last played) media without changing pause state",
        "在不改变暂停状态的情况下快退当前正在播放（或最近播放）的媒体",
        "Retrocede el medio en reproducción (o el último reproducido) sin cambiar su estado de pausa",
        "Перематывает назад текущее (или последнее) медиа без изменения состояния паузы",
        "Spult das aktuell spielende (oder zuletzt gespielte) Medium zurück, ohne den Pausenstatus zu ändern",
        "Recule dans le média en cours (ou le dernier lu) sans modifier son état de pause",
        "再生中（または直近）のメディアを一時停止状態を変えずに巻き戻します",
        "일시정지 상태를 바꾸지 않고 현재(또는 최근) 재생 중인 미디어를 뒤로 감습니다",
        "Retrocede a mídia em reprodução (ou a última reproduzida) sem alterar o estado de pausa",
        "Riavvolge il media in riproduzione (o l'ultimo riprodotto) senza cambiare lo stato di pausa",
        "Przewija do tyłu odtwarzane (lub ostatnie) multimedia bez zmiany stanu wstrzymania",
        "Kelaa parhaillaan toistettavaa (tai viimeisintä) mediaa taaksepäin muuttamatta taukotilaa");
    public static string SetHkVolUpTitle => T("Hedef Sesi Artır", "Increase Target Volume", "调高目标音量", "Subir volumen objetivo", "Увеличить громкость цели", "Ziel-Lautstärke erhöhen", "Monter le volume cible", "対象の音量を上げる", "대상 음량 높이기", "Aumentar Volume do Alvo", "Aumenta volume destinazione", "Zwiększ głośność celu", "Lisää kohteen äänenvoimakkuutta");
    public static string SetHkVolUpSub => T(
        "Oyundan veya tam ekrandan çıkmadan yalnızca aktif hedefin sesini yükseltir",
        "Raise only the active target's volume without leaving your game or app",
        "无需切出游戏或全屏，仅提高当前目标应用/标签页的音量",
        "Sube solo el volumen del destino activo sin salir del juego o pantalla completa",
        "Повышает громкость только активной цели, не выходя из игры",
        "Erhöht nur die Lautstärke der aktiven Ziel-App, ohne das Spiel zu verlassen",
        "Augmente uniquement le volume de la cible active sans quitter votre jeu",
        "ゲームや全画面を離れずにアクティブな対象の音量だけを上げます",
        "게임이나 전체 화면에서 나가지 않고 활성 대상의 음량만 높입니다",
        "Aumenta apenas o volume do alvo ativo sem sair do seu jogo ou tela cheia",
        "Alza solo il volume della destinazione attiva senza uscire dal gioco",
        "Zwiększa głośność wyłącznie aktywnego celu bez wychodzenia z gry",
        "Nostaa vain aktiivisen kohteen äänenvoimakkuutta poistumatta pelistä");
    public static string SetHkVolDownTitle => T("Hedef Sesi Azalt", "Decrease Target Volume", "降低目标音量", "Bajar volumen objetivo", "Уменьшить громкость цели", "Ziel-Lautstärke verringern", "Baisser le volume cible", "対象の音量を下げる", "대상 음량 낮추기", "Diminuir Volume do Alvo", "Riduci volume destinazione", "Zmniejsz głośność celu", "Laske kohteen äänenvoimakkuutta");
    public static string SetHkVolDownSub => T(
        "Oyundan veya tam ekrandan çıkmadan yalnızca aktif hedefin sesini kısar",
        "Lower only the active target's volume without leaving your game or app",
        "无需切出游戏或全屏，仅降低当前目标应用/标签页的音量",
        "Baja solo el volumen del destino activo sin salir del juego o pantalla completa",
        "Снижает громкость только активной цели, не выходя из игры",
        "Verringert nur die Lautstärke der aktiven Ziel-App, ohne das Spiel zu verlassen",
        "Diminue uniquement le volume de la cible active sans quitter votre jeu",
        "ゲームや全画面を離れずにアクティブな対象の音量だけを下げます",
        "게임이나 전체 화면에서 나가지 않고 활성 대상의 음량만 낮춥니다",
        "Abaixa apenas o volume do alvo ativo sem sair do seu jogo ou tela cheia",
        "Abbassa solo il volume della destinazione attiva senza uscire dal gioco",
        "Zmniejsza głośność wyłącznie aktywnego celu bez wychodzenia z gry",
        "Laskee vain aktiivisen kohteen äänenvoimakkuutta poistumatta pelistä");
    public static string SetHkVolMuteTitle => T("Hedef Sesi Kapat / Aç", "Mute / Unmute Target", "静音 / 恢复目标声音", "Silenciar / Reactivar objetivo", "Заглушить / Вкл. звук цели", "Ziel stummschalten", "Couper / Rétablir le son cible", "対象のミュート切替", "대상 음소거 전환", "Silenciar / Reativar Alvo", "Disattiva / Riattiva audio destinazione", "Wycisz / Odcisz cel", "Mykistä / Poista mykistys");
    public static string SetHkVolMuteSub => T(
        "Yalnızca aktif hedef uygulama veya sekmenin sesini susturur ya da geri açar",
        "Toggle mute strictly for the active target app or browser tab",
        "一键静音或恢复当前活动目标应用或标签页的声音",
        "Silencia o reactiva el audio solo del destino activo",
        "Отключает или возвращает звук только для активной цели",
        "Schaltet nur die aktive Ziel-App oder den Tab stumm bzw. wieder ein",
        "Coupe ou rétablit le son uniquement pour la cible active",
        "アクティブな対象アプリまたはタブのみをミュート / 解除します",
        "활성 대상 앱 또는 탭의 소리만 음소거하거나 해제합니다",
        "Alterna o mudo apenas para o aplicativo ou aba de destino ativa",
        "Attiva o disattiva l'audio esclusivamente per l'app o la scheda attiva",
        "Włącza lub wyłącza wyciszenie wyłącznie dla aktywnej aplikacji lub karty",
        "Mykistää tai palauttaa äänen vain aktiiviselta sovellukselta tai välilehdeltä");

    // Ignored Apps & Tray Flyout
    public static string SecIgnoredApps => T("YOKSAYILAN UYGULAMA VE SİTELER", "IGNORED APPS & SITES", "已忽略的应用与网站", "APLICACIONES Y SITIOS IGNORADOS", "ИГНОРИРУЕМЫЕ ПРИЛОЖЕНИЯ И САЙТЫ", "IGNORIERTE APPS & WEBSITES", "APPLICATIONS ET SITES IGNORÉS", "無視されたアプリとサイト", "무시된 앱 및 사이트", "APPS E SITES IGNORADOS", "APP E SITI IGNORATI", "IGNOROWANE APLIKACJE I STRONY", "OHITETUT SOVELLUKSET JA SIVUT");
    public static string IgnoredAppsEmpty => T(
        "Yoksayılan uygulama yok. Canlı oturumlardaki veya öncelik listesindeki gizle simgesine tıklayarak ekleyebilirsiniz.",
        "No ignored apps or sites. Click the hide button on any live session or priority row to ignore it.",
        "暂无已忽略的项目。点击实时会话或优先级行上的隐藏图标即可屏蔽。",
        "No hay elementos ignorados. Haz clic en el icono de ocultar en cualquier sesión o fila de prioridad.",
        "Список пуст. Нажмите значок скрытия в строке сессии или приоритета, чтобы игнорировать её.",
        "Keine ignorierten Einträge. Klicken Sie in einer Sitzung oder Prioritätszeile auf das Ausblenden-Symbol.",
        "Aucun élément ignoré. Cliquez sur l'icône masquer d'une session ou ligne de priorité.",
        "無視された項目はありません。ライブセッションや優先度行の非表示ボタンから追加できます。",
        "무시된 항목이 없습니다. 실시간 세션이나 우선순위 행의 숨기기 아이콘을 눌러 추가할 수 있습니다.",
        "Nenhum app ou site ignorado. Clique no ícone de ocultar em qualquer sessão ou linha de prioridade.",
        "Nessun elemento ignorato. Fai clic sull'icona nascondi in una sessione attiva o riga di priorità.",
        "Brak ignorowanych elementów. Kliknij ikonę ukrywania przy dowolnej sesji lub wierszu priorytetu.",
        "Ei ohitettuja sovelluksia. Napsauta piilotuskuvaketta istunnossa tai prioriteettirivillä lisätäksesi sen.");
    public static string BtnRestoreIgnored => T("Geri Al", "Restore", "恢复", "Restaurar", "Восстановить", "Wiederherstellen", "Rétablir", "元に戻す", "복원", "Restaurar", "Ripristina", "Przywróć", "Palauta");
    public static string MsgAppIgnored(string name) => Current switch
    {
        AppLanguage.En => $"\"{name}\" ignored and hidden from live controls.",
        AppLanguage.Zh => $"已忽略并隐藏 “{name}”。",
        AppLanguage.Es => $"\"{name}\" ignorado y ocultado.",
        AppLanguage.Ru => $"«{name}» добавлено в список игнорируемых.",
        AppLanguage.De => $"„{name}“ wird nun ignoriert und ausgeblendet.",
        AppLanguage.Fr => $"« {name} » ignoré et masqué.",
        AppLanguage.Ja => $"「{name}」を無視リストに追加しました。",
        AppLanguage.Ko => $"\"{name}\" 항목이 무시 목록에 추가되었습니다.",
        AppLanguage.Pt => $"\"{name}\" ignorado e ocultado.",
        AppLanguage.It => $"\"{name}\" ignorato e nascosto.",
        AppLanguage.Pl => $"Ukryto i zignorowano \"{name}\".",
        AppLanguage.Fi => $"\"{name}\" ohitettu ja piilotettu.",
        _ => $"\"{name}\" yoksayıldı ve listeden gizlendi."
    };
    public static string MsgAppRestored(string name) => Current switch
    {
        AppLanguage.En => $"\"{name}\" restored — it will appear normally again.",
        AppLanguage.Zh => $"已恢复 “{name}”。",
        AppLanguage.Es => $"\"{name}\" restaurado.",
        AppLanguage.Ru => $"«{name}» восстановлено.",
        AppLanguage.De => $"„{name}“ wiederhergestellt.",
        AppLanguage.Fr => $"« {name} » rétabli.",
        AppLanguage.Ja => $"「{name}」を復元しました。",
        AppLanguage.Ko => $"\"{name}\" 항목이 복원되었습니다.",
        AppLanguage.Pt => $"\"{name}\" restaurado.",
        AppLanguage.It => $"\"{name}\" ripristinato.",
        AppLanguage.Pl => $"Przywrócono \"{name}\".",
        AppLanguage.Fi => $"\"{name}\" palautettu.",
        _ => $"\"{name}\" geri alındı — tekrar normal şekilde algılanacak."
    };
    public static string FlyoutBtnDashboard => T("Tam Panel", "Full Panel", "主面板", "Panel", "Полное окно", "Hauptfenster", "Panneau", "パネルを開く", "전체 창", "Painel", "Pannello", "Pełny panel", "Koko paneeli");
    public static string FlyoutBtnSettings => T("Ayarlar", "Settings", "设置", "Ajustes", "Настройки", "Optionen", "Paramètres", "設定", "설정", "Config.", "Opzioni", "Opcje", "Asetukset");
    public static string FlyoutEmptyTitle => T("Aktif medya oturumu yok", "No active media sessions", "当前无活动媒体会话", "Sin sesiones activas", "Нет активных сессий", "Keine aktiven Sitzungen", "Aucune session active", "アクティブなセッションなし", "활성 미디어 세션 없음", "Nenhuma sessão ativa", "Nessuna sessione attiva", "Brak aktywnych sesji", "Ei aktiivisia istuntoja");
    public static string FlyoutEmptySub => T("Bir oynatıcı veya tarayıcı sekmesinde ses başlatın.", "Start playback in any player or browser tab.", "请在任意播放器或浏览器标签页中开始播放。", "Inicia la reproducción en cualquier reproductor o pestaña.", "Запустите медиа в любом плеере или вкладке.", "Starten Sie die Wiedergabe in einem Player oder Tab.", "Lancez la lecture dans un lecteur ou onglet.", "プレーヤーやブラウザタブで再生を開始してください。", "플레이어나 브라우저 탭에서 재생을 시작하세요.", "Inicie a reprodução em qualquer player ou aba.", "Avvia la riproduzione in un lettore o scheda.", "Rozpocznij odtwarzanie w odtwarzaczu lub karcie.", "Aloita toisto jossakin soittimessa tai välilehdessä.");
    public static string HotkeyAssignShort => T("+ Kısayol", "+ Hotkey", "+ 快捷键", "+ Atajo", "+ Клавиша", "+ Kürzel", "+ Raccourci", "+ キー設定", "+ 단축키", "+ Atalho", "+ Tasto", "+ Skrót", "+ Pikanäpp.");
    public static string HotkeyUnassigned => T("Atanmadı", "Not set", "未设置", "Sin asignar", "Не задано", "Nicht belegt", "Non défini", "未設定", "미지정", "Não definido", "Non impostato", "Nie przypisano", "Ei asetettu");
    public static string HotkeyListening => T("Tuşa basın...", "Press keys...", "请按键...", "Pulsa teclas...", "Нажмите...", "Taste drücken...", "Appuyez...", "キー入力待ち...", "키를 누르세요...", "Pressione...", "Premi i tasti...", "Naciśnij...", "Paina näppäintä...");
    public static string HotkeyHint => T(
        "Kısayola tıklayıp tuş kombinasyonuna basın (ör. Ctrl+Alt+Y)  •  Esc: İptal  •  Backspace / ×: Temizle",
        "Click a shortcut pill and press any combo (e.g. Ctrl+Alt+Y)  •  Esc: Cancel  •  Backspace / ×: Clear",
        "点击快捷键按钮并按下组合键（例如 Ctrl+Alt+Y） •  Esc：取消  •  Backspace / ×：清除",
        "Haz clic y pulsa una combinación (ej. Ctrl+Alt+Y)  •  Esc: Cancelar  •  Backspace / ×: Borrar",
        "Нажмите на кнопку и введите сочетание (напр. Ctrl+Alt+Y)  •  Esc: Отмена  •  Backspace / ×: Сброс",
        "Feld anklicken und Kombination drücken (z. B. Strg+Alt+Y)  •  Esc: Abbruch  •  Backspace / ×: Leeren",
        "Cliquez puis appuyez sur une combinaison (ex. Ctrl+Alt+Y)  •  Échap : Annuler  •  Retour / × : Effacer",
        "ボタンをクリックしてキーを押してください（例: Ctrl+Alt+Y） •  Esc: 取消  •  Backspace / ×: 解除",
        "단축키를 클릭하고 키 조합을 누르세요 (예: Ctrl+Alt+Y)  •  Esc: 취소  •  Backspace / ×: 지우기",
        "Clique no botão e pressione um atalho (ex.: Ctrl+Alt+Y)  •  Esc: Cancelar  •  Backspace / ×: Limpar",
        "Fai clic e premi una combinazione (es. Ctrl+Alt+Y)  •  Esc: Annulla  •  Backspace / ×: Cancella",
        "Kliknij przycisk i naciśnij skrót (np. Ctrl+Alt+Y)  •  Esc: Anuluj  •  Backspace / ×: Wyczyść",
        "Napsauta kenttää ja paina näppäinyhdistelmää (esim. Ctrl+Alt+Y)  •  Esc: Peruuta  •  Backspace / ×: Tyhjennä");
    public static string MsgHotkeyNeedsModifier => T(
        "Harf/sayı tuşları için Ctrl, Alt, Shift veya Win ile birlikte basın (F1-F12 ve Numpad tek basılabilir).",
        "Combine letters or numbers with Ctrl, Alt, Shift, or Win (F1-F12 and Numpad work alone).",
        "字母和数字键需搭配 Ctrl、Alt、Shift 或 Win 使用（F1-F12 与小键盘可单独使用）。",
        "Combina letras o números con Ctrl, Alt, Shift o Win (F1-F12 y Numpad funcionan solos).",
        "Буквы и цифры используйте с Ctrl, Alt, Shift или Win (F1-F12 и Numpad работают отдельно).",
        "Buchstaben/Zahlen mit Strg, Alt, Umschalt oder Win kombinieren (F1–F12 & Ziffernblock gehen einzeln).",
        "Associez lettres/chiffres à Ctrl, Alt, Maj ou Win (F1-F12 et pavé numérique seuls).",
        "文字・数字キーは Ctrl/Alt/Shift/Win と組み合わせてください（F1〜F12 とテンキーは単体可）。",
        "문자/숫자 키는 Ctrl, Alt, Shift 또는 Win과 함께 누르세요 (F1-F12 및 숫자 패드 단독 가능).",
        "Combine letras ou números com Ctrl, Alt, Shift ou Win (F1-F12 e teclado numérico funcionam sozinhos).",
        "Combina lettere o numeri con Ctrl, Alt, Shift o Win (F1-F12 e tastierino funzionano da soli).",
        "Łącz litery i cyfry z Ctrl, Alt, Shift lub Win (F1-F12 i klawiatura numeryczna działają same).",
        "Yhdistä kirjaimet ja numerot Ctrl-, Alt-, Shift- tai Win-näppäimeen (F1-F12 ja numeronäppäimet toimivat yksin).");

    // Tools & Shortcuts
    public static string SecToolsShortcuts => T("ARAÇLAR, KISAYOLLAR VE DURUM DOSYASI", "TOOLS, SHORTCUTS & STATE FILE", "工具、快捷键与状态文件", "HERRAMIENTAS, ATAJOS Y ESTADO", "ИНСТРУМЕНТЫ, КЛАВИШИ И ФАЙЛ СОСТОЯНИЯ", "WERKZEUGE, KÜRZEL & STATUSDATEI", "OUTILS, RACCOURCIS & ÉTAT", "ツール・ショートカット・設定ファイル", "도구, 단축키 및 상태 파일", "FERRAMENTAS, ATALHOS E ESTADO", "STRUMENTI, SCORCIATOIE E STATO", "NARZĘDZIA, SKRÓTY I PLIK STANU", "TYÖKALUT, PIKANÄPPÄIMET JA TILATIEDOSTO");
    public static string BtnRehook => T("Tuş Yakalamayı Yenile", "Refresh Hooks", "刷新按键钩子", "Refrescar ganchos", "Обновить перехват", "Hooks erneuern", "Actualiser les hooks", "フックを更新", "키 감지 새로고침", "Atualizar Ganchos", "Aggiorna hook", "Odśwież przechwytywanie", "Päivitä koukut");
    public static string BtnOpenConfigFolder => T("Ayar Klasörünü Aç", "Open Config Folder", "打开配置目录", "Abrir carpeta", "Папка настроек", "Konfig-Ordner öffnen", "Ouvrir le dossier", "設定フォルダを開く", "설정 폴더 열기", "Abrir Pasta de Config.", "Apri cartella config.", "Otwórz folder ustawień", "Avaa asetuskansio");
    public static string BtnResetDefaults => T("Varsayılanlara Sıfırla", "Reset to Defaults", "恢复默认设置", "Restablecer ajustes", "Сбросить настройки", "Standardwerte", "Réinitialiser", "初期設定に戻す", "기본값 재설정", "Restaurar Padrões", "Ripristina predefiniti", "Przywróć domyślne", "Palauta oletukset");

    public static string ShortcutSecondary => T(
        "Ctrl / Shift + Medya Tuşu  →  Önceliği bozmadan 2. sıradaki oturuma tek seferlik komut gönderir",
        "Ctrl / Shift + Media Key  →  Sends a one-shot command to the 2nd target without changing priority",
        "Ctrl / Shift + 媒体键  →  不改变当前优先级，直接向第 2 顺位会话发送单次控制指令",
        "Ctrl / Shift + Tecla  →  Envía un comando directo a la 2.ª sesión sin cambiar la prioridad",
        "Ctrl / Shift + Медиа  →  Разовая команда 2-й сессии без смены порядка приоритета",
        "Strg / Umschalt + Medientaste  →  Einmaliger Befehl an das 2. Ziel ohne Prioritätswechsel",
        "Ctrl / Maj + Touche média  →  Commande directe à la 2e cible sans changer la priorité",
        "Ctrl / Shift + メディアキー  →  優先順を変えずに 2 番目の対象へ単発コマンド送信",
        "Ctrl / Shift + 미디어 키  →  우선순위 변경 없이 2순위 세션에 일회성 명령 전송",
        "Ctrl / Shift + Tecla de Mídia  →  Envia comando único ao 2º alvo sem alterar a prioridade",
        "Ctrl / Shift + Tasto Media  →  Invia un comando diretto alla 2ª destinazione senza cambiare priorità",
        "Ctrl / Shift + Klawisz mediów  →  Wysyła jednorazowe polecenie do 2. celu bez zmiany priorytetu",
        "Ctrl / Shift + Medianäppäin  →  Lähettää yksittäisen komennon 2. kohteelle muuttamatta järjestystä");

    public static string FormatShortcutToggles(string toggleHk, string lockHk)
    {
        string none = HotkeyUnassigned;
        string t = string.IsNullOrEmpty(toggleHk) ? none : toggleHk;
        string l = string.IsNullOrEmpty(lockHk) ? none : lockHk;
        return Current switch
        {
            AppLanguage.En => $"{t} → Window   •   {l} → Manual Lock",
            AppLanguage.Zh => $"{t} → 窗口   •   {l} → 手动锁定",
            AppLanguage.Es => $"{t} → Ventana   •   {l} → Bloqueo",
            AppLanguage.Ru => $"{t} → Окно   •   {l} → Фиксация",
            AppLanguage.De => $"{t} → Fenster   •   {l} → Sperre",
            AppLanguage.Fr => $"{t} → Fenêtre   •   {l} → Verrou",
            AppLanguage.Ja => $"{t} → 画面   •   {l} → ロック",
            AppLanguage.Ko => $"{t} → 창 전환   •   {l} → 수동 잠금",
            AppLanguage.Pt => $"{t} → Janela   •   {l} → Trava Manual",
            AppLanguage.It => $"{t} → Finestra   •   {l} → Blocco",
            AppLanguage.Pl => $"{t} → Okno   •   {l} → Blokada",
            AppLanguage.Fi => $"{t} → Ikkuna   •   {l} → Lukitus",
            _ => $"{t} → Pencere   •   {l} → Manuel Kilit"
        };
    }

    public static string ShortcutTrayWheel => T(
        "Tepsi Simgesi Üzerinde Fare Tekerleği  →  Yalnızca aktif hedef uygulamanın ses seviyesini değiştirir",
        "Scroll Over Tray Icon  →  Adjusts volume of the active target application only",
        "托盘图标上滚动滚轮  →  仅调节当前活动目标应用的音量",
        "Rueda sobre el icono de bandeja  →  Ajusta solo el volumen de la aplicación objetivo activa",
        "Колесо над значком в трее  →  Меняет громкость только активного целевого приложения",
        "Mausrad über Tray-Symbol  →  Regelt nur die Lautstärke der aktiven Ziel-App",
        "Molette sur l'icône système  →  Règle uniquement le volume de la cible active",
        "トレイアイコン上でホイール  →  アクティブな対象アプリの音量のみを変更",
        "트레이 아이콘 위 스크롤  →  활성 대상 애플리케이션의 음량만 조절",
        "Rolar sobre o Ícone da Bandeja  →  Ajusta apenas o volume do aplicativo alvo ativo",
        "Rotella sull'Icona nella Barra  →  Regola solo il volume dell'app di destinazione attiva",
        "Kółko nad Ikoną w Zasobniku  →  Zmienia głośność wyłącznie aktywnej aplikacji docelowej",
        "Rulla ilmoitusalueen kuvakkeen päällä  →  Säätää vain aktiivisen kohdesovelluksen äänenvoimakkuutta");

    public static string StateFileLabel => T("Durum Dosyası", "State File", "状态文件", "Archivo de estado", "Файл состояния", "Statusdatei", "Fichier d'état", "状態ファイル", "상태 파일", "Arquivo de Estado", "File di stato", "Plik stanu", "Tilatiedosto");

    // Tray Menu & Tooltips
    public static string TrayMenuOpen => T("Kontrol Panelini Aç", "Open Control Panel", "打开控制面板", "Abrir panel de control", "Открыть панель управления", "Bedienfeld öffnen", "Ouvrir le panneau", "コントロールパネルを開く", "제어판 열기", "Abrir Painel de Controle", "Apri Pannello di controllo", "Otwórz panel sterowania", "Avaa ohjauspaneeli");
    public static string TrayMenuLockBase => T("Manuel Kilit", "Manual Lock", "手动锁定", "Bloqueo manual", "Фиксация цели", "Manuelle Sperre", "Verrou manuel", "手動ロック", "수동 잠금", "Trava Manual", "Blocco manuale", "Blokada ręczna", "Manuaalinen lukitus");
    public static string TrayMenuSettings => T("Ayarlar", "Settings", "设置", "Ajustes", "Настройки", "Einstellungen", "Paramètres", "設定", "설정", "Configurações", "Impostazioni", "Ustawienia", "Asetukset");
    public static string TrayMenuExit => T("Çıkış", "Exit", "退出", "Salir", "Выход", "Beenden", "Quitter", "終了", "종료", "Sair", "Esci", "Zakończ", "Lopeta");
    public static string TrayTipEmpty => T("Cueway — Aktif medya yok", "Cueway — No active media", "Cueway — 无活动媒体", "Cueway — Sin medios activos", "Cueway — Нет активных медиа", "Cueway — Keine aktiven Medien", "Cueway — Aucun média actif", "Cueway — アクティブなメディアなし", "Cueway — 활성 미디어 없음", "Cueway — Nenhuma mídia ativa", "Cueway — Nessun media attivo", "Cueway — Brak aktywnych mediów", "Cueway — Ei aktiivista mediaa");

    // Feedback & OSD Messages
    public static string MsgHooksRefreshed => T("Klavye ve tepsi fare bağlantıları yenilendi.", "Keyboard and tray mouse hooks refreshed.", "键盘与托盘鼠标钩子已刷新。", "Ganchos de teclado y ratón actualizados.", "Перехват клавиш и мыши обновлён.", "Tastatur- und Maus-Hooks erneuert.", "Hooks clavier et souris actualisés.", "キーボードおよびトレイマウスフックを更新しました。", "키보드 및 트레이 마우스 감지가 새로고침되었습니다.", "Ganchos de teclado e mouse atualizados.", "Hook di tastiera e mouse aggiornati.", "Odświeżono przechwytywanie klawiszy i myszy.", "Näppäimistö- ja hiirikoukut päivitetty.");
    public static string MsgSettingsReset => T("Ayarlar varsayılan değerlere sıfırlandı (öncelik listesi korundu).", "Settings reset to defaults (priority list preserved).", "设置已恢复默认值（优先级列表已保留）。", "Ajustes restablecidos (lista de prioridad conservada).", "Настройки сброшены (список приоритетов сохранён).", "Einstellungen zurückgesetzt (Prioritätsliste behalten).", "Paramètres réinitialisés (liste de priorité conservée).", "設定を初期値に戻しました（優先順位リストは保持）。", "설정이 기본값으로 초기화되었습니다 (우선순위 목록 유지).", "Configurações redefinidas para o padrão (lista mantida).", "Impostazioni ripristinate (elenco priorità mantenuto).", "Przywrócono ustawienia domyślne (lista priorytetów zachowana).", "Asetukset palautettu oletuksiin (prioriteettilista säilytetty).");
    public static string MsgStartupOn => T("Otomatik başlatma etkinleştirildi.", "Startup enabled.", "已启用开机自启。", "Inicio automático activado.", "Автозапуск включён.", "Autostart aktiviert.", "Démarrage automatique activé.", "自動起動を有効にしました。", "자동 시작이 활성화되었습니다.", "Inicialização automática ativada.", "Avvio automatico attivato.", "Autostart włączony.", "Automaattinen käynnistys käytössä.");
    public static string MsgStartupOff => T("Otomatik başlatma devre dışı bırakıldı.", "Startup disabled.", "已禁用开机自启。", "Inicio automático desactivado.", "Автозапуск отключён.", "Autostart deaktiviert.", "Démarrage automatique désactivé.", "自動起動を無効にしました。", "자동 시작이 비활성화되었습니다.", "Inicialização automática desativada.", "Avvio automatico disattivato.", "Autostart wyłączony.", "Automaattinen käynnistys pois käytöstä.");
    public static string MsgStartupFail => T("Başlangıç ayarı güncellenemedi.", "Failed to update startup setting.", "无法更新开机启动设置。", "No se pudo actualizar el inicio.", "Не удалось обновить автозапуск.", "Autostart konnte nicht geändert werden.", "Impossible de modifier le démarrage.", "自動起動の設定を更新できませんでした。", "시작 설정을 업데이트하지 못했습니다.", "Falha ao atualizar a inicialização automática.", "Impossibile aggiornare l'avvio automatico.", "Nie udało się zaktualizować ustawienia autostartu.", "Käynnistysasetuksen päivitys epäonnistui.");
    public static string MsgStartupDisabledByWindows => T(
        "Windows Başlangıç Uygulamaları tarafından engellenmiş — Ayarlar > Uygulamalar > Başlangıç'tan etkinleştirin.",
        "Blocked by Windows Startup Apps — enable Cueway in Settings > Apps > Startup.",
        "已被 Windows 启动应用阻止 — 请在 设置 > 应用 > 启动 中启用 Cueway。",
        "Bloqueado por Aplicaciones de inicio — activa Cueway en Configuración > Aplicaciones > Inicio.",
        "Отключено в автозагрузке Windows — включите Cueway в Параметры > Приложения > Автозагрузка.",
        "Von Windows-Autostart blockiert — Cueway unter Einstellungen > Apps > Autostart aktivieren.",
        "Bloqué par Windows — activez Cueway dans Paramètres > Applications > Démarrage.",
        "Windows のスタートアップ設定で無効です — 設定 > アプリ > スタートアップ で有効にしてください。",
        "Windows 시작 앱에서 차단됨 — 설정 > 앱 > 시작 프로그램에서 Cueway를 켜세요.",
        "Bloqueado pelo Windows — ative o Cueway em Configurações > Aplicativos > Inicialização.",
        "Bloccato da App di avvio di Windows — abilita Cueway in Impostazioni > App > Avvio.",
        "Zablokowane przez Aplikacje autostartu — włącz Cueway w Ustawienia > Aplikacje > Autostart.",
        "Windowsin käynnistyssovellukset estävät tämän — ota Cueway käyttöön Asetukset > Sovellukset > Käynnistys.");
    public static string MsgRestartAdminCancelled => T("Yönetici olarak yeniden başlatma iptal edildi.", "Restart as Administrator cancelled.", "已取消管理员权限重启。", "Reinicio como administrador cancelado.", "Перезапуск с правами администратора отменён.", "Neustart als Administrator abgebrochen.", "Redémarrage administrateur annulé.", "管理者としての再起動をキャンセルしました。", "관리자 권한 재시작이 취소되었습니다.", "Reinício como Administrador cancelado.", "Riavvio come amministratore annullato.", "Anulowano ponowne uruchomienie jako administrator.", "Käynnistys järjestelmänvalvojana peruutettu.");

    public static string MsgTaskExeMissing => T("Uygulama yolu bulunamadı.", "Executable path not found.", "未找到程序路径。", "No se encontró el ejecutable.", "Путь к файлу не найден.", "Programmpfad nicht gefunden.", "Chemin de l'exécutable introuvable.", "実行ファイルパスが見つかりません。", "실행 파일 경로를 찾을 수 없습니다.", "Caminho do executável não encontrado.", "Percorso dell'eseguibile non trovato.", "Nie znaleziono ścieżki pliku wykonywalnego.", "Suoritettavan tiedoston polkua ei löytynyt.");
    public static string MsgTaskInstalledElevated => T("Yönetici izinli başlangıç görevi kaydedildi.", "Elevated logon task installed.", "管理员权限开机任务已创建。", "Tarea elevada registrada.", "Задача с правами администратора создана.", "Aufgabe mit erhöhten Rechten installiert.", "Tâche élevée créée.", "管理者権限のログオンタスクを登録しました。", "관리자 권한 로그온 작업이 등록되었습니다.", "Tarefa de inicialização elevada registrada.", "Attività di avvio elevata registrata.", "Utworzono zadanie autostartu z uprawnieniami admina.", "Korotettu kirjautumistehtävä asennettu.");
    public static string MsgTaskInstalledNormal => T("Normal yetkili başlangıç görevi kaydedildi.", "Normal-privilege logon task installed.", "普通权限开机任务已创建。", "Tarea estándar registrada.", "Задача с обычными правами создана.", "Aufgabe mit normalen Rechten installiert.", "Tâche normale créée.", "通常権限のログオンタスクを登録しました。", "일반 권한 로그온 작업이 등록되었습니다.", "Tarefa de inicialização padrão registrada.", "Attività di avvio standard registrata.", "Utworzono standardowe zadanie autostartu.", "Normaali kirjautumistehtävä asennettu.");
    public static string MsgTaskInstallFail => T("Görev kaydedilemedi veya UAC iptal edildi.", "Task installation failed or UAC cancelled.", "创建任务失败或已取消 UAC 授权。", "Error al crear la tarea o UAC cancelado.", "Не удалось создать задачу или UAC отменён.", "Aufgabenerstellung fehlgeschlagen oder abgebrochen.", "Échec de création ou UAC annulé.", "タスクの登録に失敗または UAC がキャンセルされました。", "작업을 설치하지 못했거나 UAC가 취소되었습니다.", "Falha ao registrar tarefa ou UAC cancelado.", "Creazione attività non riuscita o UAC annullato.", "Nie udało się utworzyć zadania lub anulowano UAC.", "Tehtävän asennus epäonnistui tai UAC peruutettiin.");
    public static string MsgTaskInstallFailNormal => T("Normal başlangıç görevi kaydedilemedi.", "Failed to install normal logon task.", "无法创建普通权限开机任务。", "No se pudo crear la tarea estándar.", "Не удалось создать обычную задачу.", "Normale Aufgabe konnte nicht erstellt werden.", "Impossible de créer la tâche normale.", "通常タスクの登録に失敗しました。", "일반 작업을 등록하지 못했습니다.", "Falha ao criar a tarefa de inicialização padrão.", "Impossibile creare l'attività di avvio standard.", "Nie udało się utworzyć standardowego zadania.", "Normaalin kirjautumistehtävän asennus epäonnistui.");
    public static string MsgTaskRemoved => T("Görev Zamanlayıcısı kaydı kaldırıldı.", "Scheduled task removed.", "计划任务已移除。", "Tarea programada eliminada.", "Задача планировщика удалена.", "Geplante Aufgabe entfernt.", "Tâche planifiée supprimée.", "スケジュールタスクを削除しました。", "예약된 작업이 제거되었습니다.", "Tarefa agendada removida.", "Attività pianificata rimossa.", "Usunięto zaplanowane zadanie.", "Ajoitettu tehtävä poistettu.");
    public static string MsgTaskRemoveFail => T("Görev kaldırılamadı.", "Failed to remove scheduled task.", "无法移除计划任务。", "No se pudo eliminar la tarea.", "Не удалось удалить задачу.", "Aufgabe konnte nicht entfernt werden.", "Impossible de supprimer la tâche.", "タスクを削除できませんでした。", "작업을 제거하지 못했습니다.", "Falha ao remover a tarefa agendada.", "Impossibile rimuovere l'attività pianificata.", "Nie udało się usunąć zadania.", "Ajoitetun tehtävän poisto epäonnistui.");
    public static string MsgTaskCancelled => T("Görev kaldırma işlemi iptal edildi.", "Task removal cancelled.", "已取消移除任务。", "Eliminación cancelada.", "Удаление задачи отменено.", "Entfernen abgebrochen.", "Suppression annulée.", "タスク削除をキャンセルしました。", "작업 제거가 취소되었습니다.", "Remoção da tarefa cancelada.", "Rimozione attività annullata.", "Anulowano usuwanie zadania.", "Tehtävän poisto peruutettu.");

    // Companion Browser Extension Bridge
    public static string SecBrowserBridge => T(
        "TARAYICI EKLENTİ KÖPRÜSÜ (SEKMELERİ AYRI YÖNET)",
        "BROWSER EXTENSION BRIDGE (INDEPENDENT TABS)",
        "浏览器扩展桥接（独立控制标签页）",
        "PUENTE DE EXTENSIÓN (PESTAÑAS INDEPENDIENTES)",
        "МОСТ РАСШИРЕНИЯ БРАУЗЕРА (НЕЗАВИСИМЫЕ ВКЛАДКИ)",
        "BROWSER-ERWEITERUNGSBRÜCKE (EIGENE TABS)",
        "PONT D'EXTENSION NAVIGATEUR (ONGLETS INDÉPENDANTS)",
        "ブラウザ拡張ブリッジ（タブ個別制御）",
        "브라우저 확장 브리지 (개별 탭 제어)",
        "PONTE DE EXTENSÃO (ABAS INDEPENDENTES)",
        "PONTE ESTENSIONE BROWSER (SCHEDE INDIPENDENTI)",
        "MOST ROZSZERZENIA (NIEZALEŻNE KARTY)",
        "SELAINLAAJENNUSTEN SILTA (ERILLISET VÄLILEHDET)");
    public static string BridgeCardTitle => T(
        "Cueway Companion Eklentisi",
        "Cueway Companion Extension",
        "Cueway Companion 扩展",
        "Extensión Cueway Companion",
        "Расширение Cueway Companion",
        "Cueway Companion-Erweiterung",
        "Extension Cueway Companion",
        "Cueway Companion 拡張機能",
        "Cueway Companion 확장 프로그램",
        "Extensão Cueway Companion",
        "Estensione Cueway Companion",
        "Rozszerzenie Cueway Companion",
        "Cueway Companion -laajennus");
    public static string BridgeCardSub => T(
        "Aynı tarayıcıdaki normal sekmeleri (YouTube, YouTube Music, X vb.) odak çalmadan bağımsız kontrol eder",
        "Controls normal tabs in the same browser independently without stealing focus",
        "在同一浏览器中独立控制各媒体标签页（YouTube、YouTube Music、X 等），不抢占窗口焦点",
        "Controla pestañas normales del mismo navegador de forma independiente sin robar el foco",
        "Управляет обычными вкладками одного браузера по отдельности без перехвата фокуса",
        "Steuert normale Tabs im selben Browser unabhängig und ohne Fokusverlust",
        "Contrôle chaque onglet média d'un même navigateur indépendamment sans voler le focus",
        "同一ブラウザ内の通常タブ（YouTube・YouTube Music・X 等）をフォーカスを奪わず個別に制御します",
        "같은 브라우저의 일반 탭(YouTube, YouTube Music, X 등)을 포커스를 뺏지 않고 독립적으로 제어합니다",
        "Controla abas normais no mesmo navegador de forma independente sem roubar o foco",
        "Controlla le normali schede dello stesso browser in modo indipendente senza rubare il focus",
        "Steruje zwykłymi kartami w tej samej przeglądarce niezależnie, bez odbierania fokusu",
        "Hallitsee saman selaimen välilehtiä itsenäisesti viemättä ikkunan kohdistusta");
    public static string BadgeBridgeConnected(int browsers, int tabs)
    {
        var lang = Current;
        var cached = _bridgeConnectedCache;
        if (cached.Text != null && cached.Lang == lang && cached.Browsers == browsers && cached.Tabs == tabs)
            return cached.Text;

        string text = lang switch
        {
            AppLanguage.En => $"Connected ({browsers} • {tabs} {(tabs == 1 ? "tab" : "tabs")})",
            AppLanguage.Zh => $"已连接 ({browsers} 浏览器 • {tabs} 标签页)",
            AppLanguage.Es => $"Conectado ({browsers} • {tabs} {(tabs == 1 ? "pestaña" : "pestañas")})",
            AppLanguage.Ru => $"Подкл. ({browsers} • {tabs} вкл.)",
            AppLanguage.De => $"Verbunden ({browsers} • {tabs} {(tabs == 1 ? "Tab" : "Tabs")})",
            AppLanguage.Fr => $"Connecté ({browsers} • {tabs} {(tabs == 1 ? "onglet" : "onglets")})",
            AppLanguage.Ja => $"接続済み ({browsers} • {tabs} タブ)",
            AppLanguage.Ko => $"연결됨 ({browsers} • {tabs}개 탭)",
            AppLanguage.Pt => $"Conectado ({browsers} • {tabs} {(tabs == 1 ? "aba" : "abas")})",
            AppLanguage.It => $"Connesso ({browsers} • {tabs} {(tabs == 1 ? "scheda" : "schede")})",
            AppLanguage.Pl => $"Połączono ({browsers} • {tabs} {(tabs == 1 ? "karta" : (tabs % 10 is >= 2 and <= 4 && tabs % 100 is not (>= 12 and <= 14) ? "karty" : "kart"))})",
            AppLanguage.Fi => $"Yhdistetty ({browsers} • {tabs} {(tabs == 1 ? "välilehti" : "välilehteä")})",
            _ => $"Bağlı ({browsers} tarayıcı • {tabs} sekme)"
        };
        _bridgeConnectedCache = (lang, browsers, tabs, text);
        return text;
    }
    public static string BadgeBridgeDisconnected => T("Bağlı Değil", "Not Connected", "未连接", "Desconectado", "Не подключено", "Nicht verbunden", "Non connecté", "未接続", "연결 안 됨", "Desconectado", "Non connesso", "Niepołączono", "Ei yhteyttä");
    public static string BtnInstallEdge => T("Edge (Mağaza)", "Edge Add-ons", "Edge 商店", "Edge Add-ons", "Edge Add-ons", "Edge Add-ons", "Edge Add-ons", "Edge アドオン", "Edge 추가 기능", "Edge Add-ons", "Edge Add-ons", "Dodatki Edge", "Edge-lisäosat");
    public static string BtnInstallChromium => T("Chrome (Mağaza)", "Chrome Web Store", "Chrome 商店", "Chrome Web Store", "Chrome Web Store", "Chrome Web Store", "Chrome Web Store", "Chrome ウェブストア", "Chrome 웹 스토어", "Chrome Web Store", "Chrome Web Store", "Chrome Web Store", "Chrome Web Store");
    public static string BtnInstallFirefox => T("Firefox (Mağaza)", "Firefox Add-ons", "Firefox 商店", "Firefox Add-ons", "Firefox Add-ons", "Firefox Add-ons", "Firefox Add-ons", "Firefox アドオン", "Firefox 부가 기능", "Firefox Add-ons", "Firefox Add-ons", "Dodatki Firefox", "Firefox-lisäosat");
    public static string MsgBridgeChromeStoreOpened => T(
        "Chrome Web Store sayfası açıldı — \"Chrome'a Ekle\" butonuna tıklayıp eklentiyi kurun.",
        "Chrome Web Store page opened — click \"Add to Chrome\" to install the extension.",
        "已打开 Chrome 应用商店页面 — 点击“添加至 Chrome”即可安装扩展。",
        "Se abrió Chrome Web Store — haz clic en \"Añadir a Chrome\" para instalar.",
        "Открыта страница Chrome Web Store — нажмите «Установить» для установки.",
        "Chrome Web Store geöffnet — klicken Sie auf „Hinzufügen“ zum Installieren.",
        "Page Chrome Web Store ouverte — cliquez sur « Ajouter à Chrome » pour installer.",
        "Chrome ウェブストアを開きました —「Chrome に追加」をクリックしてインストールしてください。",
        "Chrome 웹 스토어 페이지가 열렸습니다 — 'Chrome에 추가'를 클릭해 설치하세요.",
        "Página da Chrome Web Store aberta — clique em \"Usar no Chrome\" para instalar.",
        "Pagina del Chrome Web Store aperta — fai clic su \"Aggiungi\" per installare.",
        "Otwarto stronę Chrome Web Store — kliknij „Dodaj do Chrome”, aby zainstalować.",
        "Chrome Web Store -sivu avattu — napsauta \"Lisää Chromeen\" asentaaksesi laajennuksen.");
    public static string MsgBridgeChromeStoreFailed => T(
        "Chrome Web Store sayfası açılamadı.",
        "Failed to open the Chrome Web Store page.",
        "无法打开 Chrome 应用商店页面。",
        "No se pudo abrir la página de Chrome Web Store.",
        "Не удалось открыть страницу Chrome Web Store.",
        "Chrome Web Store-Seite konnte nicht geöffnet werden.",
        "Impossible d'ouvrir la page Chrome Web Store.",
        "Chrome ウェブストアページを開けませんでした。",
        "Chrome 웹 스토어 페이지를 열지 못했습니다.",
        "Não foi possível abrir a página da Chrome Web Store.",
        "Impossibile aprire la pagina del Chrome Web Store.",
        "Nie udało się otworzyć strony Chrome Web Store.",
        "Chrome Web Store -sivun avaaminen epäonnistui.");
    public static string MsgBridgeEdgeStoreOpened => T(
        "Microsoft Edge Add-ons sayfası açıldı — \"Al\" butonuna tıklayıp eklentiyi kurun.",
        "Microsoft Edge Add-ons page opened — click \"Get\" to install the extension.",
        "已打开 Microsoft Edge 加载项页面 — 点击“获取”即可安装扩展。",
        "Se abrió Microsoft Edge Add-ons — haz clic en \"Obtener\" para instalar.",
        "Открыта страница Microsoft Edge Add-ons — нажмите «Получить» для установки.",
        "Microsoft Edge Add-ons geöffnet — klicken Sie auf „Abrufen“ zum Installieren.",
        "Page Microsoft Edge Add-ons ouverte — cliquez sur « Obtenir » pour installer.",
        "Microsoft Edge アドオンページを開きました —「入手」をクリックしてインストールしてください。",
        "Microsoft Edge 추가 기능 페이지가 열렸습니다 — '받기'를 클릭해 설치하세요.",
        "Página do Microsoft Edge Add-ons aberta — clique em \"Obter\" para instalar a extensão.",
        "Pagina di Microsoft Edge Add-ons aperta — fai clic su \"Ottieni\" per installare.",
        "Otwarto stronę dodatków Microsoft Edge — kliknij „Pobierz”, aby zainstalować.",
        "Microsoft Edge -lisäosasivu avattu — napsauta \"Hanki\" asentaaksesi laajennuksen.");
    public static string MsgBridgeEdgeStoreFailed => T(
        "Edge mağaza sayfası açılamadı.",
        "Failed to open the Edge Add-ons page.",
        "无法打开 Edge 商店页面。",
        "No se pudo abrir la página de Edge Add-ons.",
        "Не удалось открыть страницу Edge Add-ons.",
        "Edge Add-ons-Seite konnte nicht geöffnet werden.",
        "Impossible d'ouvrir la page Edge Add-ons.",
        "Edge アドオンページを開けませんでした。",
        "Edge 추가 기능 페이지를 열지 못했습니다.",
        "Não foi possível abrir a página do Edge Add-ons.",
        "Impossibile aprire la pagina di Edge Add-ons.",
        "Nie udało się otworzyć strony dodatków Edge.",
        "Edge-lisäosasivun avaaminen epäonnistui.");
    public static string MsgBridgeFirefoxStoreOpened => T(
        "Firefox Add-ons sayfası açıldı — \"Firefox'a Ekle\" butonuna tıklayıp eklentiyi kurun.",
        "Firefox Add-ons page opened — click \"Add to Firefox\" to install the extension.",
        "已打开 Firefox 附加组件页面 — 点击“添加到 Firefox”即可安装扩展。",
        "Se abrió Firefox Add-ons — haz clic en \"Agregar a Firefox\" para instalar.",
        "Открыта страница Firefox Add-ons — нажмите «Добавить в Firefox» для установки.",
        "Firefox Add-ons geöffnet — klicken Sie auf „Zu Firefox hinzufügen“ zum Installieren.",
        "Page Firefox Add-ons ouverte — cliquez sur « Ajouter à Firefox » pour installer.",
        "Firefox アドオンページを開きました —「Firefox へ追加」をクリックしてインストールしてください。",
        "Firefox 부가 기능 페이지가 열렸습니다 — 'Firefox에 추가'를 클릭해 설치하세요.",
        "Página do Firefox Add-ons aberta — clique em \"Adicionar ao Firefox\" para instalar a extensão.",
        "Pagina di Firefox Add-ons aperta — fai clic su \"Aggiungi a Firefox\" per installare.",
        "Otwarto stronę dodatków Firefox — kliknij „Dodaj do Firefoksa”, aby zainstalować.",
        "Firefox-lisäosasivu avattu — napsauta \"Lisää Firefoxiin\" asentaaksesi laajennuksen.");
    public static string MsgBridgeFirefoxStoreFailed => T(
        "Firefox mağaza sayfası açılamadı.",
        "Failed to open the Firefox Add-ons page.",
        "无法打开 Firefox 商店页面。",
        "No se pudo abrir la página de Firefox Add-ons.",
        "Не удалось открыть страницу Firefox Add-ons.",
        "Firefox Add-ons-Seite konnte nicht geöffnet werden.",
        "Impossible d'ouvrir la page Firefox Add-ons.",
        "Firefox アドオンページを開けませんでした。",
        "Firefox 부가 기능 페이지를 열지 못했습니다.",
        "Não foi possível abrir a página do Firefox Add-ons.",
        "Impossibile aprire la pagina di Firefox Add-ons.",
        "Nie udało się otworzyć strony dodatków Firefox.",
        "Firefox-lisäosasivun avaaminen epäonnistui.");

    // Engine & OSD Messages
    public static string OsdHeadphoneTitle => T("Kulaklık Koruması", "Headphone Guard", "耳机断开保护", "Protección de auriculares", "Защита наушников", "Kopfhörer-Schutz", "Protection casque", "ヘッドホン保護", "헤드폰 보호", "Proteção de Fone", "Protezione cuffie", "Ochrona słuchawek", "Kuulokesuoja");
    public static string OsdHeadphoneBody => T("Ses çıkışı değişti — tüm medya duraklatıldı", "Audio output changed — all media paused", "音频输出已改变 — 已暂停所有媒体", "Salida de audio cambiada — medios en pausa", "Устройство вывода изменилось — всё на паузе", "Audioausgabe geändert — Medien pausiert", "Sortie audio changée — médias en pause", "音声出力が変更されました — 全て一時停止", "오디오 출력 변경됨 — 모든 미디어 일시정지", "Saída de áudio alterada — mídia pausada", "Uscita audio cambiata — media in pausa", "Zmieniono wyjście audio — wstrzymano media", "Äänilähtö vaihtui — kaikki toisto tauotettu");
    public static string OsdManualLockActive => T("Manuel kilit aktif", "Manual lock active", "手动锁定已开启", "Bloqueo manual activo", "Ручная фиксация активна", "Manuelle Sperre aktiv", "Verrou manuel actif", "手動ロック有効", "수동 잠금 활성화", "Trava manual ativa", "Blocco manuale attivo", "Blokada ręczna aktywna", "Manuaalinen lukitus käytössä");
    public static string OsdAutoMode => T("Otomatik öncelik moduna geçildi", "Switched to auto priority mode", "已切换回自动优先级模式", "Modo automático activado", "Включён режим автоприоритета", "Auto-Prioritätsmodus aktiv", "Mode priorité auto activé", "自動優先モードに切替", "자동 우선순위 모드로 전환", "Modo de prioridade automática ativado", "Modalità priorità automatica attiva", "Przełączono na tryb automatyczny", "Vaihdettu automaattiseen prioriteettitilaan");
    public static string OsdPromotedTop => T("Öncelik #1 sırasına alındı", "Promoted to #1 priority", "已置顶为第 1 优先级", "Movido a prioridad #1", "Перемещено на 1-е место", "Auf Priorität #1 gesetzt", "Placé en priorité #1", "優先順位 1 位に移動しました", "우선순위 1위로 올렸습니다", "Movido para prioridade #1", "Promosso a priorità #1", "Przeniesiono na 1. miejsce", "Siirretty sijalle #1");
    public static string OsdSecondaryTitle => T("İkincil Rota", "Secondary Route", "次级路由", "Ruta secundaria", "Вторичный маршрут", "Sekundär-Route", "Route secondaire", "セカンダリルート", "보조 경로", "Rota Secundária", "Percorso secondario", "Drugi cel", "Toissijainen kohde");
    public static string OsdSecondaryEmpty => T("2. sırada aktif medya oturumu yok", "No secondary media session available", "没有可用的第 2 顺位媒体会话", "No hay una segunda sesión disponible", "Нет второй активной медиасессии", "Keine zweite Mediensitzung verfügbar", "Aucune session secondaire disponible", "2 番目のメディアセッションがありません", "사용 가능한 2순위 미디어 세션이 없습니다", "Nenhuma sessão secundária disponível", "Nessuna seconda sessione disponibile", "Brak drugiej aktywnej sesji mediów", "Toissijaista mediaistuntoa ei ole saatavilla");
    public static string OsdSecondaryPrefix => T("[2. Rota]", "[2nd]", "[次级]", "[2.ª]", "[2-я]", "[2. Ziel]", "[2e]", "[2番目]", "[2순위]", "[2º]", "[2°]", "[2.]", "[2.]");
    public static string OsdActionPaused => T("Duraklatıldı", "Paused", "已暂停", "Pausado", "На паузе", "Pausiert", "En pause", "一時停止", "일시정지", "Pausado", "In pausa", "Wstrzymano", "Tauolla");
    public static string OsdActionPlaying => T("Oynatılıyor", "Playing", "正在播放", "Reproduciendo", "Воспроизведение", "Wiedergabe", "Lecture", "再生中", "재생 중", "Reproduzindo", "In riproduzione", "Odtwarzanie", "Toistetaan");
    public static string OsdActionNext => T("Sonraki parça", "Next track", "下一首", "Siguiente", "Следующий трек", "Nächster Titel", "Suivant", "次のトラック", "다음 트랙", "Próxima faixa", "Traccia successiva", "Następny utwór", "Seuraava kappale");
    public static string OsdActionPrev => T("Önceki parça", "Previous track", "上一首", "Anterior", "Предыдущий трек", "Vorheriger Titel", "Précédent", "前のトラック", "이전 트랙", "Faixa anterior", "Traccia precedente", "Poprzedni utwór", "Edellinen kappale");
    public static string OsdSeekForward(int sec) => Current switch
    {
        AppLanguage.En => $"+{sec}s forward",
        AppLanguage.Zh => $"快进 +{sec} 秒",
        AppLanguage.Es => $"+{sec}s adelante",
        AppLanguage.Ru => $"+{sec}с вперёд",
        AppLanguage.De => $"+{sec}s vorwärts",
        AppLanguage.Fr => $"+{sec}s avant",
        AppLanguage.Ja => $"+{sec}秒 早送り",
        AppLanguage.Ko => $"+{sec}초 앞으로",
        AppLanguage.Pt => $"+{sec}s avançado",
        AppLanguage.It => $"+{sec}s avanti",
        AppLanguage.Pl => $"+{sec}s do przodu",
        AppLanguage.Fi => $"+{sec}s eteenpäin",
        _ => $"+{sec} sn ileri sarıldı"
    };
    public static string OsdSeekBackward(int sec) => Current switch
    {
        AppLanguage.En => $"-{sec}s backward",
        AppLanguage.Zh => $"快退 -{sec} 秒",
        AppLanguage.Es => $"-{sec}s atrás",
        AppLanguage.Ru => $"-{sec}с назад",
        AppLanguage.De => $"-{sec}s rückwärts",
        AppLanguage.Fr => $"-{sec}s arrière",
        AppLanguage.Ja => $"-{sec}秒 巻き戻し",
        AppLanguage.Ko => $"-{sec}초 뒤로",
        AppLanguage.Pt => $"-{sec}s retrocedido",
        AppLanguage.It => $"-{sec}s indietro",
        AppLanguage.Pl => $"-{sec}s do tyłu",
        AppLanguage.Fi => $"-{sec}s taaksepäin",
        _ => $"-{sec} sn geri sarıldı"
    };
    public static string OsdAppVolume(int pct) => Current switch
    {
        AppLanguage.En => $"App Volume: {pct}%",
        AppLanguage.Zh => $"应用音量: {pct}%",
        AppLanguage.Es => $"Volumen de app: {pct}%",
        AppLanguage.Ru => $"Громкость: {pct}%",
        AppLanguage.De => $"App-Lautstärke: {pct}%",
        AppLanguage.Fr => $"Volume de l'app : {pct}%",
        AppLanguage.Ja => $"アプリ音量: {pct}%",
        AppLanguage.Ko => $"앱 음량: {pct}%",
        AppLanguage.Pt => $"Volume do app: {pct}%",
        AppLanguage.It => $"Volume app: {pct}%",
        AppLanguage.Pl => $"Głośność aplikacji: {pct}%",
        AppLanguage.Fi => $"Sovelluksen ääni: {pct}%",
        _ => $"Uygulama Sesi: %{pct}"
    };
    public static string OsdMuted => T("Sessize alındı", "Muted", "已静音", "Silenciado", "Без звука", "Stummgeschaltet", "Son coupé", "ミュートしました", "음소거됨", "Silenciado", "Audio disattivato", "Wyciszono", "Mykistetty");
    public static string OsdUnmuted => T("Ses açıldı", "Unmuted", "已取消静音", "Sonido activado", "Звук включён", "Stummschaltung aus", "Son réactivé", "ミュート解除", "음소거 해제됨", "Som reativado", "Audio riattivato", "Odciszono", "Mykistys poistettu");
    public static string FormatPercent(int pct)
    {
        if ((uint)pct <= 100u)
            return Current == AppLanguage.Tr ? PercentTr[pct] : PercentOther[pct];
        return Current == AppLanguage.Tr ? $"%{pct}" : $"{pct}%";
    }

    // Auto-Updater & In-App Release Banner
    public static string UpdateBadgeNew => T("YENİ", "NEW", "新版", "NUEVO", "НОВОЕ", "NEU", "NOUVEAU", "新着", "새 버전", "NOVO", "NUOVO", "NOWOŚĆ", "UUSI");
    public static string UpdateAvailableBanner(string ver)
    {
        if (string.IsNullOrWhiteSpace(ver))
        {
            return Current switch
            {
                AppLanguage.En => "New update is available — click to download",
                AppLanguage.Zh => "发现新更新 — 点击立即下载",
                AppLanguage.Es => "Nueva actualización disponible — haz clic para descargar",
                AppLanguage.Ru => "Доступно новое обновление — нажмите для загрузки",
                AppLanguage.De => "Neues Update verfügbar — zum Herunterladen klicken",
                AppLanguage.Fr => "Nouvelle mise à jour disponible — cliquez pour télécharger",
                AppLanguage.Ja => "新しいアップデートが利用可能です — クリックしてダウンロード",
                AppLanguage.Ko => "새 업데이트 있음 — 클릭하여 다운로드",
                AppLanguage.Pt => "Nova atualização disponível — clique para baixar",
                AppLanguage.It => "Nuovo aggiornamento disponibile — clicca per scaricare",
                AppLanguage.Pl => "Dostępna nowa aktualizacja — kliknij, aby pobrać",
                AppLanguage.Fi => "Uusi päivitys saatavilla — lataa napsauttamalla",
                _ => "Yeni güncelleme hazır — indirmek için tıklayın"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"Cueway v{ver} is available — click to download",
            AppLanguage.Zh => $"Cueway v{ver} 新版本可用 — 点击立即下载",
            AppLanguage.Es => $"Cueway v{ver} disponible — haz clic para descargar",
            AppLanguage.Ru => $"Доступна версия Cueway v{ver} — нажмите для загрузки",
            AppLanguage.De => $"Cueway v{ver} verfügbar — zum Herunterladen klicken",
            AppLanguage.Fr => $"Cueway v{ver} disponible — cliquez pour télécharger",
            AppLanguage.Ja => $"Cueway v{ver} が利用可能です — クリックしてダウンロード",
            AppLanguage.Ko => $"Cueway v{ver} 업데이트 있음 — 클릭하여 다운로드",
            AppLanguage.Pt => $"Cueway v{ver} disponível — clique para baixar",
            AppLanguage.It => $"Cueway v{ver} disponibile — clicca per scaricare",
            AppLanguage.Pl => $"Dostępny Cueway v{ver} — kliknij, aby pobrać",
            AppLanguage.Fi => $"Cueway v{ver} saatavilla — lataa napsauttamalla",
            _ => $"Cueway v{ver} güncellemesi hazır — indirmek için tıklayın"
        };
    }
    public static string UpdateBtnDownload => T("İndir", "Download", "下载", "Descargar", "Скачать", "Laden", "Télécharger", "ダウンロード", "다운로드", "Baixar", "Scarica", "Pobierz", "Lataa");
    public static string UpdateDownloadingText(string ver, int pct, string progressMb)
    {
        if (string.IsNullOrWhiteSpace(ver))
        {
            string suffix = string.IsNullOrWhiteSpace(progressMb) ? string.Empty : $" ({progressMb})";
            return Current switch
            {
                AppLanguage.En => $"Downloading new update... {pct}%{suffix}",
                AppLanguage.Zh => $"正在下载新更新... {pct}%{suffix}",
                AppLanguage.Es => $"Descargando nueva actualización... {pct}%{suffix}",
                AppLanguage.Ru => $"Загрузка нового обновления... {pct}%{suffix}",
                AppLanguage.De => $"Lade neues Update... {pct}%{suffix}",
                AppLanguage.Fr => $"Téléchargement de la mise à jour... {pct}%{suffix}",
                AppLanguage.Ja => $"新しいアップデートをダウンロード中... {pct}%{suffix}",
                AppLanguage.Ko => $"새 업데이트 다운로드 중... {pct}%{suffix}",
                AppLanguage.Pt => $"Baixando nova atualização... {pct}%{suffix}",
                AppLanguage.It => $"Download nuovo aggiornamento... {pct}%{suffix}",
                AppLanguage.Pl => $"Pobieranie nowej aktualizacji... {pct}%{suffix}",
                AppLanguage.Fi => $"Ladataan uutta päivitystä... {pct}%{suffix}",
                _ => $"Yeni güncelleme indiriliyor... %{pct}{suffix}"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"Downloading v{ver}... {pct}% ({progressMb})",
            AppLanguage.Zh => $"正在下载 v{ver}... {pct}% ({progressMb})",
            AppLanguage.Es => $"Descargando v{ver}... {pct}% ({progressMb})",
            AppLanguage.Ru => $"Загрузка v{ver}... {pct}% ({progressMb})",
            AppLanguage.De => $"Lade v{ver}... {pct}% ({progressMb})",
            AppLanguage.Fr => $"Téléchargement v{ver}... {pct}% ({progressMb})",
            AppLanguage.Ja => $"v{ver} をダウンロード中... {pct}% ({progressMb})",
            AppLanguage.Ko => $"v{ver} 다운로드 중... {pct}% ({progressMb})",
            AppLanguage.Pt => $"Baixando v{ver}... {pct}% ({progressMb})",
            AppLanguage.It => $"Download v{ver}... {pct}% ({progressMb})",
            AppLanguage.Pl => $"Pobieranie v{ver}... {pct}% ({progressMb})",
            AppLanguage.Fi => $"Ladataan v{ver}... {pct}% ({progressMb})",
            _ => $"v{ver} indiriliyor... %{pct} ({progressMb})"
        };
    }
    public static string UpdateDownloadingIndetText(string ver, string doneMb)
    {
        if (string.IsNullOrWhiteSpace(ver))
        {
            string suffix = string.IsNullOrWhiteSpace(doneMb) ? string.Empty : $" ({doneMb})";
            return Current switch
            {
                AppLanguage.En => $"Downloading new update...{suffix}",
                AppLanguage.Zh => $"正在下载新更新...{suffix}",
                AppLanguage.Es => $"Descargando nueva actualización...{suffix}",
                AppLanguage.Ru => $"Загрузка нового обновления...{suffix}",
                AppLanguage.De => $"Lade neues Update...{suffix}",
                AppLanguage.Fr => $"Téléchargement de la mise à jour...{suffix}",
                AppLanguage.Ja => $"新しいアップデートをダウンロード中...{suffix}",
                AppLanguage.Ko => $"새 업데이트 다운로드 중...{suffix}",
                AppLanguage.Pt => $"Baixando nova atualização...{suffix}",
                AppLanguage.It => $"Download nuovo aggiornamento...{suffix}",
                AppLanguage.Pl => $"Pobieranie nowej aktualizacji...{suffix}",
                AppLanguage.Fi => $"Ladataan uutta päivitystä...{suffix}",
                _ => $"Yeni güncelleme indiriliyor...{suffix}"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"Downloading v{ver}... ({doneMb})",
            AppLanguage.Zh => $"正在下载 v{ver}... ({doneMb})",
            AppLanguage.Es => $"Descargando v{ver}... ({doneMb})",
            AppLanguage.Ru => $"Загрузка v{ver}... ({doneMb})",
            AppLanguage.De => $"Lade v{ver}... ({doneMb})",
            AppLanguage.Fr => $"Téléchargement v{ver}... ({doneMb})",
            AppLanguage.Ja => $"v{ver} をダウンロード中... ({doneMb})",
            AppLanguage.Ko => $"v{ver} 다운로드 중... ({doneMb})",
            AppLanguage.Pt => $"Baixando v{ver}... ({doneMb})",
            AppLanguage.It => $"Download v{ver}... ({doneMb})",
            AppLanguage.Pl => $"Pobieranie v{ver}... ({doneMb})",
            AppLanguage.Fi => $"Ladataan v{ver}... ({doneMb})",
            _ => $"v{ver} indiriliyor... ({doneMb})"
        };
    }
    public static string UpdateBtnCancel => T("İptal", "Cancel", "取消", "Cancelar", "Отмена", "Abbrechen", "Annuler", "キャンセル", "취소", "Cancelar", "Annulla", "Anuluj", "Peruuta");
    public static string UpdateReadyBanner(string ver)
    {
        if (string.IsNullOrWhiteSpace(ver))
        {
            return Current switch
            {
                AppLanguage.En => "New update downloaded — ready to install",
                AppLanguage.Zh => "新更新下载完成 — 可以安装",
                AppLanguage.Es => "Nueva actualización descargada — lista para instalar",
                AppLanguage.Ru => "Новое обновление загружено — готово к установке",
                AppLanguage.De => "Neues Update geladen — bereit zur Installation",
                AppLanguage.Fr => "Nouvelle mise à jour téléchargée — prête à installer",
                AppLanguage.Ja => "新しいアップデートの準備ができました",
                AppLanguage.Ko => "새 업데이트 다운로드 완료 — 설치 준비됨",
                AppLanguage.Pt => "Nova atualização baixada — pronta para instalar",
                AppLanguage.It => "Nuovo aggiornamento scaricato — pronto per l'installazione",
                AppLanguage.Pl => "Pobrano nową aktualizację — gotowa do instalacji",
                AppLanguage.Fi => "Uusi päivitys ladattu — valmis asennettavaksi",
                _ => "Yeni güncelleme indirildi — kuruluma hazır"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"Cueway v{ver} downloaded — ready to install",
            AppLanguage.Zh => $"Cueway v{ver} 下载完成 — 可以安装",
            AppLanguage.Es => $"Cueway v{ver} descargada — lista para instalar",
            AppLanguage.Ru => $"Версия Cueway v{ver} загружена — готова к установке",
            AppLanguage.De => $"Cueway v{ver} geladen — bereit zur Installation",
            AppLanguage.Fr => $"Cueway v{ver} téléchargée — prête à installer",
            AppLanguage.Ja => $"Cueway v{ver} の準備ができました",
            AppLanguage.Ko => $"Cueway v{ver} 다운로드 완료 — 설치 준비됨",
            AppLanguage.Pt => $"Cueway v{ver} baixado — pronto para instalar",
            AppLanguage.It => $"Cueway v{ver} scaricato — pronto per l'installazione",
            AppLanguage.Pl => $"Pobrano Cueway v{ver} — gotowy do instalacji",
            AppLanguage.Fi => $"Cueway v{ver} ladattu — valmis asennettavaksi",
            _ => $"Cueway v{ver} indirildi — kuruluma hazır"
        };
    }
    public static string UpdateBtnInstall => T("Kur ve Yeniden Başlat", "Install & Restart", "安装并重启", "Instalar y reiniciar", "Установить и перезапустить", "Installieren & Neu starten", "Installer et redémarrer", "インストールして再起動", "설치 및 다시 시작", "Instalar e Reiniciar", "Installa e riavvia", "Zainstaluj i uruchom ponownie", "Asenna ja käynnistä uudelleen");
    public static string UpdateFailedBanner => T("Güncelleme indirilemedi", "Update download failed", "更新下载失败", "Error al descargar la actualización", "Не удалось загрузить обновление", "Update-Download fehlgeschlagen", "Échec du téléchargement", "更新のダウンロードに失敗", "업데이트 다운로드 실패", "Falha ao baixar atualização", "Download aggiornamento non riuscito", "Nie udało się pobrać aktualizacji", "Päivityksen lataus epäonnistui");
    public static string UpdateBtnRetry => T("Tekrar Dene", "Retry", "重试", "Reintentar", "Повторить", "Erneut", "Réessayer", "再試行", "다시 시도", "Tentar Novamente", "Riprova", "Ponów", "Yritä uudelleen");

    public static string SetAutoUpdateTitle => T("Otomatik Güncelleme Kontrolü", "Automatic Update Checks", "自动检查更新", "Buscar actualizaciones automáticamente", "Автопроверка обновлений", "Automatisch nach Updates suchen", "Vérification automatique des mises à jour", "自動アップデート確認", "자동 업데이트 확인", "Verificar Atualizações Automaticamente", "Controllo automatico aggiornamenti", "Automatyczne sprawdzanie aktualizacji", "Automaattinen päivitysten tarkistus");
    public static string SetAutoUpdateSub => T(
        "Başlangıçta GitHub üzerinden yeni Cueway sürümü olup olmadığını sessizce kontrol et",
        "Check GitHub Releases silently at startup for new Cueway versions",
        "启动时自动检查 GitHub Releases 是否有新版本",
        "Comprueba en segundo plano si hay una nueva versión en GitHub",
        "Проверять новые релизы Cueway на GitHub при запуске",
        "Beim Start automatisch auf GitHub nach neuen Versionen suchen",
        "Vérifier automatiquement les nouvelles versions sur GitHub au démarrage",
        "起動時に GitHub の新しいリリースを自動確認します",
        "시작 시 GitHub 릴리스에서 새 버전을 자동으로 확인합니다",
        "Verificar silenciosamente no GitHub se há novas versões ao iniciar",
        "Controlla in background nuove versioni su GitHub all'avvio",
        "Sprawdzaj po cichu nowe wersje na GitHub podczas uruchamiania",
        "Tarkista uudet julkaisut GitHubista automaattisesti käynnistyksen yhteydessä");
    public static string SetAutoUpdateSubStore => T(
        "Başlangıçta Microsoft Store üzerinden yeni Cueway güncellemesi olup olmadığını sessizce kontrol et",
        "Check Microsoft Store silently at startup for new Cueway updates",
        "启动时自动检查 Microsoft Store 是否有新更新",
        "Comprueba en segundo plano si hay una nueva actualización en Microsoft Store",
        "Проверять новые обновления Cueway в Microsoft Store при запуске",
        "Beim Start automatisch im Microsoft Store nach neuen Updates suchen",
        "Vérifier automatiquement les mises à jour sur Microsoft Store au démarrage",
        "起動時に Microsoft Store の新しい更新を自動確認します",
        "시작 시 Microsoft Store에서 새 업데이트를 자동으로 확인합니다",
        "Verificar silenciosamente na Microsoft Store se há novas atualizações ao iniciar",
        "Controlla in background nuovi aggiornamenti su Microsoft Store all'avvio",
        "Sprawdzaj po cichu aktualizacje w Microsoft Store podczas uruchamiania",
        "Tarkista uudet päivitykset Microsoft Storesta automaattisesti käynnistyksen yhteydessä");
    public static string SetUpdateCheckTitle => T("Uygulama Güncellemeleri", "Application Updates", "应用更新", "Actualizaciones de la app", "Обновления приложения", "Anwendungs-Updates", "Mises à jour", "アプリの更新", "앱 업데이트", "Atualizações do App", "Aggiornamenti app", "Aktualizacje aplikacji", "Sovelluksen päivitykset");
    public static string SetUpdateSubCurrent(string cur) => Current switch
    {
        AppLanguage.En => $"Installed version: v{cur}",
        AppLanguage.Zh => $"当前版本：v{cur}",
        AppLanguage.Es => $"Versión instalada: v{cur}",
        AppLanguage.Ru => $"Установлена версия: v{cur}",
        AppLanguage.De => $"Installierte Version: v{cur}",
        AppLanguage.Fr => $"Version installée : v{cur}",
        AppLanguage.Ja => $"現在のバージョン: v{cur}",
        AppLanguage.Ko => $"현재 버전: v{cur}",
        AppLanguage.Pt => $"Versão instalada: v{cur}",
        AppLanguage.It => $"Versione installata: v{cur}",
        AppLanguage.Pl => $"Zainstalowana wersja: v{cur}",
        AppLanguage.Fi => $"Asennettu versio: v{cur}",
        _ => $"Mevcut sürüm: v{cur}"
    };
    public static string SetUpdateSubStoreManaged(string cur) => Current switch
    {
        AppLanguage.En => $"Version v{cur} • Updates are managed by Microsoft Store",
        AppLanguage.Zh => $"版本 v{cur} • 更新由 Microsoft Store 自动管理",
        AppLanguage.Es => $"Versión v{cur} • Las actualizaciones las gestiona Microsoft Store",
        AppLanguage.Ru => $"Версия v{cur} • Обновления управляются Microsoft Store",
        AppLanguage.De => $"Version v{cur} • Updates werden vom Microsoft Store verwaltet",
        AppLanguage.Fr => $"Version v{cur} • Mises à jour gérées par Microsoft Store",
        AppLanguage.Ja => $"バージョン v{cur} • 更新は Microsoft Store で管理されます",
        AppLanguage.Ko => $"버전 v{cur} • 업데이트는 Microsoft Store에서 관리됩니다",
        AppLanguage.Pt => $"Versão v{cur} • Atualizações gerenciadas pela Microsoft Store",
        AppLanguage.It => $"Versione v{cur} • Aggiornamenti gestiti da Microsoft Store",
        AppLanguage.Pl => $"Wersja v{cur} • Aktualizacjami zarządza Microsoft Store",
        AppLanguage.Fi => $"Versio v{cur} • Päivitykset hallitaan Microsoft Storen kautta",
        _ => $"Sürüm v{cur} • Güncellemeler Microsoft Store tarafından yönetilir"
    };
    public static string BtnOpenStore => "Microsoft Store";
    public static string SetUpdateSubChecking => T("GitHub üzerinden yeni sürüm kontrol ediliyor...", "Checking GitHub for updates...", "正在检查更新...", "Comprobando actualizaciones en GitHub...", "Проверка обновлений на GitHub...", "Suche nach Updates auf GitHub...", "Recherche de mises à jour sur GitHub...", "GitHub で更新を確認中...", "GitHub에서 업데이트 확인 중...", "Verificando atualizações no GitHub...", "Ricerca aggiornamenti su GitHub...", "Sprawdzanie aktualizacji na GitHub...", "Tarkistetaan päivityksiä GitHubista...");
    public static string SetUpdateSubCheckingStore => T("Microsoft Store üzerinden yeni güncelleme kontrol ediliyor...", "Checking Microsoft Store for updates...", "正在检查 Microsoft Store 更新...", "Comprobando actualizaciones en Microsoft Store...", "Проверка обновлений в Microsoft Store...", "Suche nach Updates im Microsoft Store...", "Recherche de mises à jour sur Microsoft Store...", "Microsoft Store で更新を確認中...", "Microsoft Store에서 업데이트 확인 중...", "Verificando atualizações na Microsoft Store...", "Ricerca aggiornamenti su Microsoft Store...", "Sprawdzanie aktualizacji w Microsoft Store...", "Tarkistetaan päivityksiä Microsoft Storesta...");
    public static string SetUpdateSubUpToDate(string cur) => Current switch
    {
        AppLanguage.En => $"You're up to date (v{cur})",
        AppLanguage.Zh => $"已是最新版本 (v{cur})",
        AppLanguage.Es => $"Estás al día (v{cur})",
        AppLanguage.Ru => $"У вас актуальная версия (v{cur})",
        AppLanguage.De => $"Sie sind auf dem neuesten Stand (v{cur})",
        AppLanguage.Fr => $"Vous utilisez la dernière version (v{cur})",
        AppLanguage.Ja => $"最新バージョンです (v{cur})",
        AppLanguage.Ko => $"최신 버전입니다 (v{cur})",
        AppLanguage.Pt => $"Você está atualizado (v{cur})",
        AppLanguage.It => $"L'app è aggiornata (v{cur})",
        AppLanguage.Pl => $"Masz najnowszą wersję (v{cur})",
        AppLanguage.Fi => $"Käytössä on uusin versio (v{cur})",
        _ => $"Güncel sürüm kullanıyorsunuz (v{cur})"
    };
    public static string SetUpdateSubAvailable(string latest)
    {
        if (string.IsNullOrWhiteSpace(latest))
        {
            return Current switch
            {
                AppLanguage.En => "New update available",
                AppLanguage.Zh => "发现新更新",
                AppLanguage.Es => "Nueva actualización disponible",
                AppLanguage.Ru => "Найдено новое обновление",
                AppLanguage.De => "Neues Update gefunden",
                AppLanguage.Fr => "Nouvelle mise à jour disponible",
                AppLanguage.Ja => "新しいアップデートが見つかりました",
                AppLanguage.Ko => "새 업데이트 발견",
                AppLanguage.Pt => "Nova atualização encontrada",
                AppLanguage.It => "Nuovo aggiornamento disponibile",
                AppLanguage.Pl => "Znaleziono nową aktualizację",
                AppLanguage.Fi => "Uusi päivitys löytyi",
                _ => "Yeni güncelleme bulundu"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"New release found: v{latest}",
            AppLanguage.Zh => $"发现新版本：v{latest}",
            AppLanguage.Es => $"Nueva versión encontrada: v{latest}",
            AppLanguage.Ru => $"Найдена новая версия: v{latest}",
            AppLanguage.De => $"Neue Version gefunden: v{latest}",
            AppLanguage.Fr => $"Nouvelle version disponible : v{latest}",
            AppLanguage.Ja => $"新しいバージョンが見つかりました: v{latest}",
            AppLanguage.Ko => $"새 버전 발견: v{latest}",
            AppLanguage.Pt => $"Nova versão encontrada: v{latest}",
            AppLanguage.It => $"Nuova versione trovata: v{latest}",
            AppLanguage.Pl => $"Znaleziono nową wersję: v{latest}",
            AppLanguage.Fi => $"Uusi julkaisu löytyi: v{latest}",
            _ => $"Yeni sürüm bulundu: v{latest}"
        };
    }
    public static string SetUpdateSubFailed => T("GitHub sürüm sunucusuna ulaşılamadı", "Could not reach GitHub Releases", "无法连接到 GitHub 更新服务器", "No se pudo conectar con GitHub", "Не удалось связаться с GitHub", "GitHub konnte nicht erreicht werden", "Impossible de joindre GitHub", "GitHub に接続できませんでした", "GitHub 서버에 연결할 수 없습니다", "Não foi possível conectar ao GitHub", "Impossibile contattare GitHub", "Nie udało się połączyć z GitHub", "Yhteyttä GitHubiin ei saatu");
    public static string SetUpdateSubFailedStore => T("Microsoft Store güncelleme servisine ulaşılamadı", "Could not reach Microsoft Store", "无法连接到 Microsoft Store 更新服务", "No se pudo conectar con Microsoft Store", "Не удалось связаться с Microsoft Store", "Microsoft Store konnte nicht erreicht werden", "Impossible de joindre Microsoft Store", "Microsoft Store に接続できませんでした", "Microsoft Store에 연결할 수 없습니다", "Não foi possível conectar à Microsoft Store", "Impossibile contattare Microsoft Store", "Nie udało się połączyć z Microsoft Store", "Yhteyttä Microsoft Storeen ei saatu");
    public static string BtnCheckUpdates => T("Kontrol Et", "Check Now", "检查更新", "Buscar ahora", "Проверить", "Jetzt prüfen", "Vérifier", "今すぐ確認", "지금 확인", "Verificar", "Controlla", "Sprawdź", "Tarkista");
    public static string BtnCheckingUpdates => T("Kontrol...", "Checking...", "检查中...", "Buscando...", "Проверка...", "Prüfe...", "Recherche...", "確認中...", "확인 중...", "Verificando...", "Verifica...", "Sprawdzam...", "Tarkistaa...");
    public static string TrayMenuUpdateAvailable(string ver)
    {
        if (string.IsNullOrWhiteSpace(ver))
        {
            return Current switch
            {
                AppLanguage.En => "New Update Available",
                AppLanguage.Zh => "发现新更新",
                AppLanguage.Es => "Nueva actualización disponible",
                AppLanguage.Ru => "Доступно обновление",
                AppLanguage.De => "Neues Update verfügbar",
                AppLanguage.Fr => "Nouvelle mise à jour disponible",
                AppLanguage.Ja => "新しいアップデートあり",
                AppLanguage.Ko => "새 업데이트 사용 가능",
                AppLanguage.Pt => "Nova atualização disponível",
                AppLanguage.It => "Nuovo aggiornamento disponibile",
                AppLanguage.Pl => "Dostępna nowa aktualizacja",
                AppLanguage.Fi => "Uusi päivitys saatavilla",
                _ => "Yeni Güncelleme Mevcut"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"Update Available (v{ver})",
            AppLanguage.Zh => $"发现新版本 (v{ver})",
            AppLanguage.Es => $"Actualización disponible (v{ver})",
            AppLanguage.Ru => $"Доступно обновление (v{ver})",
            AppLanguage.De => $"Update verfügbar (v{ver})",
            AppLanguage.Fr => $"Mise à jour disponible (v{ver})",
            AppLanguage.Ja => $"更新が利用可能 (v{ver})",
            AppLanguage.Ko => $"업데이트 사용 가능 (v{ver})",
            AppLanguage.Pt => $"Atualização disponível (v{ver})",
            AppLanguage.It => $"Aggiornamento disponibile (v{ver})",
            AppLanguage.Pl => $"Dostępna aktualizacja (v{ver})",
            AppLanguage.Fi => $"Päivitys saatavilla (v{ver})",
            _ => $"Güncelleme Mevcut (v{ver})"
        };
    }
    public static string OsdUpdateTitle => T("Cueway Güncellemesi", "Cueway Update", "Cueway 更新", "Actualización de Cueway", "Обновление Cueway", "Cueway-Update", "Mise à jour Cueway", "Cueway アップデート", "Cueway 업데이트", "Atualização do Cueway", "Aggiornamento Cueway", "Aktualizacja Cueway", "Cueway-päivitys");
    public static string OsdUpdateBody(string ver)
    {
        if (string.IsNullOrWhiteSpace(ver))
        {
            return Current switch
            {
                AppLanguage.En => "New update available — open Cueway to download",
                AppLanguage.Zh => "发现新更新 — 打开 Cueway 即可下载",
                AppLanguage.Es => "Nueva actualización disponible — abre Cueway para descargar",
                AppLanguage.Ru => "Доступно обновление — откройте Cueway",
                AppLanguage.De => "Neues Update verfügbar — Cueway öffnen",
                AppLanguage.Fr => "Nouvelle mise à jour disponible — ouvrez Cueway",
                AppLanguage.Ja => "新しいアップデートあり — Cueway でダウンロード",
                AppLanguage.Ko => "새 업데이트 있음 — Cueway에서 다운로드",
                AppLanguage.Pt => "Nova atualização disponível — abra o Cueway para baixar",
                AppLanguage.It => "Nuovo aggiornamento disponibile — apri Cueway per scaricare",
                AppLanguage.Pl => "Dostępna nowa aktualizacja — otwórz Cueway, aby pobrać",
                AppLanguage.Fi => "Uusi päivitys saatavilla — avaa Cueway ladataksesi",
                _ => "Yeni güncelleme hazır — indirmek için Cueway'i açın"
            };
        }
        return Current switch
        {
            AppLanguage.En => $"v{ver} available — open Cueway to download",
            AppLanguage.Zh => $"v{ver} 已发布 — 打开 Cueway 即可下载",
            AppLanguage.Es => $"v{ver} disponible — abre Cueway para descargar",
            AppLanguage.Ru => $"Доступна версия v{ver} — откройте Cueway",
            AppLanguage.De => $"v{ver} verfügbar — Cueway öffnen",
            AppLanguage.Fr => $"v{ver} disponible — ouvrez Cueway",
            AppLanguage.Ja => $"v{ver} が公開中 — Cueway でダウンロード",
            AppLanguage.Ko => $"v{ver} 출시됨 — Cueway에서 다운로드",
            AppLanguage.Pt => $"v{ver} disponível — abra o Cueway para baixar",
            AppLanguage.It => $"v{ver} disponibile — apri Cueway per scaricare",
            AppLanguage.Pl => $"Dostępna v{ver} — otwórz Cueway, aby pobrać",
            AppLanguage.Fi => $"v{ver} saatavilla — avaa Cueway ladataksesi",
            _ => $"v{ver} hazır — indirmek için Cueway'i açın"
        };
    }
    public static string MsgUpdateLaunchCancelled => T("Güncelleme kurulumu iptal edildi.", "Update installation cancelled.", "已取消更新安装。", "Instalación de actualización cancelada.", "Установка обновления отменена.", "Update-Installation abgebrochen.", "Installation annulée.", "アップデートのインストールをキャンセルしました。", "업데이트 설치가 취소되었습니다.", "Instalação da atualização cancelada.", "Installazione aggiornamento annullata.", "Anulowano instalację aktualizacji.", "Päivityksen asennus peruutettiin.");

    // What's New Modal
    public static string WhatsNewTitle => T("Yenilikler", "What's New", "新功能", "Novedades", "Что нового", "Was ist neu", "Nouveautés", "新機能", "새로운 기능", "Novidades", "Novità", "Co nowego", "Uutta");
    public static string WhatsNewSubtitle(string ver) => Current switch
    {
        AppLanguage.En => $"Highlights in Cueway v{ver}",
        AppLanguage.Zh => $"Cueway v{ver} 主要更新",
        AppLanguage.Es => $"Lo más destacado de Cueway v{ver}",
        AppLanguage.Ru => $"Главное в Cueway v{ver}",
        AppLanguage.De => $"Neuerungen in Cueway v{ver}",
        AppLanguage.Fr => $"Nouveautés de Cueway v{ver}",
        AppLanguage.Ja => $"Cueway v{ver} の新機能",
        AppLanguage.Ko => $"Cueway v{ver} 주요 변경 사항",
        AppLanguage.Pt => $"Destaques do Cueway v{ver}",
        AppLanguage.It => $"Novità in Cueway v{ver}",
        AppLanguage.Pl => $"Najważniejsze zmiany w Cueway v{ver}",
        AppLanguage.Fi => $"Uutta Cueway v{ver} -versiossa",
        _ => $"Cueway v{ver} ile gelen öne çıkan yenilikler"
    };
    public static string WhatsNewBtnGotIt => T("Anladım", "Got it", "知道了", "Entendido", "Понятно", "Verstanden", "Compris", "OK", "확인", "Entendi", "Ho capito", "Rozumiem", "Selvä");
    public static string BtnWhatsNew => T("Yenilikler", "What's New", "更新内容", "Novedades", "Что нового", "Neuerungen", "Nouveautés", "新機能", "새 기능", "Novidades", "Novità", "Co nowego", "Uutta");
    public static string WhatsNewCatAdded => T("YENİ", "ADDED", "新增", "NUEVO", "НОВОЕ", "NEU", "NOUVEAU", "新機能", "추가됨", "NOVO", "NOVITÀ", "NOWOŚCI", "UUTTA");
    public static string WhatsNewCatImproved => T("İYİLEŞTİRME", "IMPROVED", "改进", "MEJORAS", "УЛУЧШЕНИЯ", "VERBESSERT", "AMÉLIORATIONS", "改善", "개선", "MELHORIAS", "MIGLIORAMENTI", "ULEPSZENIA", "PARANNUKSET");
    public static string WhatsNewCatFixed => T("DÜZELTME", "FIXED", "修复", "CORRECCIONES", "ИСПРАВЛЕНИЯ", "BEHOBEN", "CORRECTIONS", "修正", "수정", "CORREÇÕES", "CORREZIONI", "POPRAWKI", "KORJAUKSET");
    public static string WhatsNewBtnGitHub => T("GitHub'da Gör", "View on GitHub", "在 GitHub 查看", "Ver en GitHub", "Открыть на GitHub", "Auf GitHub ansehen", "Voir sur GitHub", "GitHubで見る", "GitHub에서 보기", "Ver no GitHub", "Vedi su GitHub", "Zobacz na GitHubie", "Näytä GitHubissa");

    // Per-Site Volume Memory, Voice Call Mic Ducking, Audio Device Switcher & Sleep Timer
    public static string SetSiteVolMemTitle => T(
        "Site Bazlı Ses Hafızası",
        "Remember Volume per Website",
        "记住网站独立音量",
        "Recordar volumen por sitio web",
        "Память громкости для сайтов",
        "Lautstärke pro Website merken",
        "Mémoriser le volume par site",
        "サイトごとの音量を記憶",
        "웹사이트별 음량 기억",
        "Lembrar Volume por Site",
        "Ricorda volume per sito web",
        "Zapamiętuj głośność stron",
        "Muista sivuston äänenvoimakkuus");
    public static string SetSiteVolMemSub => T(
        "Tarayıcı sekmelerinde ayarladığınız son ses seviyesini hatırla ve yeni sekmelerde otomatik uygula",
        "Remember your adjusted volume per website and automatically apply it to newly opened tabs",
        "记住每个网站的调整音量，并在新打开同类标签页时自动应用",
        "Guarda el volumen ajustado de cada sitio web y aplícalo al instante en pestañas nuevas",
        "Запоминает настроенную громкость для каждого сайта и применяет её к новым вкладкам",
        "Merkt sich die eingestellte Lautstärke pro Website und wendet sie auf neue Tabs an",
        "Mémorise le volume réglé par site et l'applique automatiquement aux nouveaux onglets",
        "サイトごとに設定した音量を記憶し、新しいタブを開いた際に自動で適用します",
        "웹사이트별로 조절한 음량을 기억해 새 탭을 열 때 자동으로 적용합니다",
        "Salva o volume ajustado para cada site e aplica automaticamente ao abrir novas abas",
        "Ricorda il volume impostato per ciascun sito e lo applica automaticamente alle nuove schede",
        "Zapamiętuje ustawioną głośność dla każdej strony i stosuje ją w nowych kartach",
        "Muistaa sivustolle asetetun äänenvoimakkuuden ja käyttää sitä uusissa välilehdissä");
    public static string BtnClearSavedVols(int count) => Current switch
    {
        AppLanguage.En => $"Clear ({count})",
        AppLanguage.Zh => $"清除 ({count})",
        AppLanguage.Es => $"Borrar ({count})",
        AppLanguage.Ru => $"Сброс ({count})",
        AppLanguage.De => $"Löschen ({count})",
        AppLanguage.Fr => $"Vider ({count})",
        AppLanguage.Ja => $"消去 ({count})",
        AppLanguage.Ko => $"초기화 ({count})",
        AppLanguage.Pt => $"Limpar ({count})",
        AppLanguage.It => $"Cancella ({count})",
        AppLanguage.Pl => $"Wyczyść ({count})",
        AppLanguage.Fi => $"Tyhjennä ({count})",
        _ => $"Temizle ({count})"
    };
    public static string MsgSavedVolsCleared => T(
        "Kayıtlı site ses seviyeleri temizlendi.",
        "Saved per-site volume levels cleared.",
        "已清除保存的网站音量记忆。",
        "Se borraron los volúmenes guardados por sitio.",
        "Сохранённые уровни громкости сайтов очищены.",
        "Gespeicherte Website-Lautstärken gelöscht.",
        "Volumes mémorisés par site effacés.",
        "保存されたサイトごとの音量を消去しました。",
        "저장된 사이트별 음량 설정이 초기화되었습니다.",
        "Os volumes salvos por site foram limpos.",
        "Volumi salvati per sito web cancellati.",
        "Wyczyszczono zapisane głośności stron.",
        "Tallennetut sivustokohtaiset äänenvoimakkuudet tyhjennetty.");

    public static string SetMicDuckTitle => T(
        "Sesli Görüşmede Otomatik Kısma",
        "Voice Call Auto-Ducking",
        "语音通话自动降音",
        "Atenuar música en llamadas de voz",
        "Автоприглушение при звонке",
        "Bei Sprachanruf automatisch leiser",
        "Atténuation pendant les appels",
        "通話中の自動音量低下",
        "음성 통화 시 자동 덕킹",
        "Redução Automática em Chamadas",
        "Attenuazione automatica in chiamata",
        "Automatyczne ściszanie podczas rozmów",
        "Vaimennus äänipuhelun aikana");
    public static string SetMicDuckSub => T(
        "Mikrofon veya sesli görüşme (Discord, Meet, oyun içi) aktifken medyayı yumuşakça kıs",
        "Smoothly duck background media while your microphone is active in Discord, Meet, or games",
        "当 Discord、会议或游戏内麦克风处于活动状态时平滑降低背景媒体音量",
        "Baja suavemente el volumen multimedia mientras el micrófono esté activo en llamadas o juegos",
        "Плавно приглушает медиа, пока микрофон активен в Discord, Meet или играх",
        "Senkt laufende Medien sanft ab, sobald das Mikrofon in Discord, Meet oder Spielen aktiv ist",
        "Baisse doucement les médias lorsque votre micro est actif dans Discord, Meet ou en jeu",
        "Discord や通話、ゲームでマイク使用中に再生中のメディア音量を滑らかに下げます",
        "Discord, 회의 또는 게임 등에서 마이크가 활성화되면 미디어 소리를 부드럽게 낮춥니다",
        "Reduz suavemente a mídia em segundo plano enquanto o microfone estiver ativo em chamadas",
        "Abbassa dolcemente i media quando il microfono è attivo su Discord, Meet o nei giochi",
        "Płynnie ścisza multimedia w tle, gdy mikrofon jest aktywny w Discordzie, Meet lub grach",
        "Vaimentaa taustamedian pehmeästi, kun mikrofoni on aktiivisena puhelussa tai pelissä");

    public static string SetHkCycleAudioTitle => T(
        "Ses Çıkış Cihazını Değiştir",
        "Switch Audio Output Device",
        "切换音频输出设备",
        "Cambiar dispositivo de salida de audio",
        "Переключить аудиовыход",
        "Audio-Ausgabegerät wechseln",
        "Changer de sortie audio",
        "オーディオ出力デバイスを切替",
        "오디오 출력 장치 전환",
        "Alternar Dispositivo de Saída",
        "Cambia dispositivo audio",
        "Przełącz urządzenie wyjściowe audio",
        "Vaihda äänilähtölaite");
    public static string SetHkCycleAudioSub => T(
        "Varsayılan ses çıkışını (kulaklık / hoparlör) tek kısayolla sıradaki cihaza geçir",
        "Cycle default Windows audio output (headphones / speakers) with a single shortcut",
        "使用单个快捷键在默认音频输出设备之间切换（如耳机 / 扬声器）",
        "Alterna la salida de audio predeterminada (auriculares / altavoces) con un atajo",
        "Переключает устройство вывода звука (наушники / колонки) одним сочетанием",
        "Wechselt per Tastenkürzel direkt zwischen Standard-Audiogeräten (Kopfhörer / Lautsprecher)",
        "Bascule la sortie audio Windows par défaut (casque / haut-parleurs) d'un raccourci",
        "ヘッドホンやスピーカーなど Windows の既定オーディオ出力をワンキーで切り替えます",
        "헤드폰 / 스피커 등 기본 오디오 출력 장치를 단축키 하나로 전환합니다",
        "Alterna rapidamente o dispositivo de saída padrão (fone / caixas) com um atalho",
        "Passa da un dispositivo audio predefinito all'altro (cuffie / altoparlanti) con un tasto",
        "Przełącza domyślne wyjście audio (słuchawki / głośniki) jednym skrótem",
        "Vaihtaa Windowsin oletusäänilähdön (kuulokkeet / kaiuttimet) pikanäppäimellä");

    public static string FlyoutAudioDeviceFallback => T(
        "Ses Çıkışı", "Output Device", "输出设备", "Salida de audio", "Аудиовыход",
        "Ausgabegerät", "Sortie audio", "出力デバイス", "출력 장치",
        "Dispositivo de Saída", "Dispositivo audio", "Wyjście audio", "Äänilähtö");
    public static string FlyoutNoAudioDevices => T(
        "Aktif ses çıkış cihazı bulunamadı", "No active output devices", "未找到可用输出设备", "Sin dispositivos de salida",
        "Активные устройства не найдены", "Keine aktiven Ausgabegeräte", "Aucun périphérique actif", "有効な出力デバイスがありません",
        "활성 출력 장치가 없습니다", "Nenhum dispositivo de saída ativo", "Nessun dispositivo attivo",
        "Brak aktywnych urządzeń", "Ei aktiivisia äänilähtölaitteita");
    public static string FlyoutSleepLabel => T(
        "Uyku", "Sleep", "定时", "Temporiz.", "Таймер",
        "Sleep", "Minuteur", "スリープ", "취침",
        "Sono", "Sleep", "Wyłącznik", "Ajastin");
    public static string FlyoutSleepCancel => T(
        "İptal Et", "Cancel", "取消", "Cancelar", "Отмена",
        "Abbrechen", "Annuler", "解除", "취소",
        "Cancelar", "Annulla", "Anuluj", "Peruuta");
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(AppLanguage, int), string> FlyoutSleepMinCache = new();

    public static string FlyoutSleepMinutes(int m)
    {
        var lang = Current;
        var key = (lang, m);
        if (FlyoutSleepMinCache.TryGetValue(key, out string? cached))
            return cached;

        string text = lang switch
        {
            AppLanguage.En => $"{m}m",
            AppLanguage.Zh => $"{m}分",
            AppLanguage.Es => $"{m} min",
            AppLanguage.Ru => $"{m}м",
            AppLanguage.De => $"{m} Min.",
            AppLanguage.Fr => $"{m} min",
            AppLanguage.Ja => $"{m}分",
            AppLanguage.Ko => $"{m}분",
            AppLanguage.Pt => $"{m} min",
            AppLanguage.It => $"{m}m",
            AppLanguage.Pl => $"{m} min",
            AppLanguage.Fi => $"{m} min",
            _ => $"{m} dk"
        };
        if (FlyoutSleepMinCache.Count < 128)
            FlyoutSleepMinCache[key] = text;
        return text;
    }

    public static string TrayMenuSleepTimer => T(
        "Uyku Zamanlayıcısı", "Sleep Timer", "睡眠定时器", "Temporizador", "Таймер сна",
        "Sleep-Timer", "Minuterie de veille", "スリープタイマー", "취침 예약",
        "Temporizador", "Timer spegnimento", "Wyłącznik czasowy", "Uniajastin");
    public static string TrayMenuSleepMinutes(int m) => Current switch
    {
        AppLanguage.En => $"{m} minutes",
        AppLanguage.Zh => $"{m} 分钟",
        AppLanguage.Es => $"{m} minutos",
        AppLanguage.Ru => $"{m} минут",
        AppLanguage.De => $"{m} Minuten",
        AppLanguage.Fr => $"{m} minutes",
        AppLanguage.Ja => $"{m} 分",
        AppLanguage.Ko => $"{m}분",
        AppLanguage.Pt => $"{m} minutos",
        AppLanguage.It => $"{m} minuti",
        AppLanguage.Pl => $"{m} minut",
        AppLanguage.Fi => $"{m} minuuttia",
        _ => $"{m} dakika"
    };
    public static string TrayMenuSleepRemaining(string mmss) => Current switch
    {
        AppLanguage.En => $"Active: {mmss} remaining",
        AppLanguage.Zh => $"进行中：剩余 {mmss}",
        AppLanguage.Es => $"Activo: queda {mmss}",
        AppLanguage.Ru => $"Активен: осталось {mmss}",
        AppLanguage.De => $"Aktiv: noch {mmss}",
        AppLanguage.Fr => $"Actif : {mmss} restant",
        AppLanguage.Ja => $"動作中: 残り {mmss}",
        AppLanguage.Ko => $"실행 중: {mmss} 남음",
        AppLanguage.Pt => $"Ativo: faltam {mmss}",
        AppLanguage.It => $"Attivo: {mmss} rimanenti",
        AppLanguage.Pl => $"Aktywny: pozostało {mmss}",
        AppLanguage.Fi => $"Käynnissä: {mmss} jäljellä",
        _ => $"Aktif: {mmss} kaldı"
    };
    public static string TrayMenuSleepCancel => T(
        "Zamanlayıcıyı İptal Et", "Cancel Sleep Timer", "取消定时器", "Cancelar temporizador", "Отменить таймер",
        "Timer abbrechen", "Annuler le minuteur", "タイマーを解除", "취침 예약 취소",
        "Cancelar Temporizador", "Annulla timer", "Anuluj wyłącznik", "Peruuta ajastin");

    public static string OsdAudioDeviceTitle => T(
        "Ses Çıkışı", "Audio Output", "音频输出", "Salida de audio", "Аудиовыход",
        "Audioausgabe", "Sortie audio", "オーディオ出力", "오디오 출력",
        "Saída de Áudio", "Uscita audio", "Wyjście audio", "Äänilähtö");
    public static string OsdSleepTimerTitle => T(
        "Uyku Zamanlayıcısı", "Sleep Timer", "睡眠定时器", "Temporizador", "Таймер сна",
        "Sleep-Timer", "Minuterie de veille", "スリープタイマー", "취침 예약",
        "Temporizador", "Timer", "Wyłącznik", "Uniajastin");
    public static string OsdSleepTimerSet(int m) => Current switch
    {
        AppLanguage.En => $"Media will fade and pause in {m} min",
        AppLanguage.Zh => $"将在 {m} 分钟后渐弱并暂停播放",
        AppLanguage.Es => $"La reproducción se pausará suavemente en {m} min",
        AppLanguage.Ru => $"Медиа затихнет и встанет на паузу через {m} мин",
        AppLanguage.De => $"Medien werden in {m} Min. ausgeblendet & pausiert",
        AppLanguage.Fr => $"Fondu et pause des médias dans {m} min",
        AppLanguage.Ja => $"{m} 分後にフェードアウトして一時停止します",
        AppLanguage.Ko => $"{m}분 후 서서히 소리를 줄이고 일시정지합니다",
        AppLanguage.Pt => $"A mídia será suavizada e pausada em {m} min",
        AppLanguage.It => $"Dissolvenza e pausa tra {m} min",
        AppLanguage.Pl => $"Multimedia wyciszą się i zatrzymają za {m} min",
        AppLanguage.Fi => $"Toisto vaimenee ja pysähtyy {m} min kuluttua",
        _ => $"{m} dk sonra medya yumuşakça kısılıp durdurulacak"
    };
    public static string OsdSleepTimerCancelled => T(
        "Uyku zamanlayıcısı iptal edildi", "Sleep timer cancelled", "睡眠定时器已取消", "Temporizador cancelado",
        "Таймер сна отменён", "Sleep-Timer abgebrochen", "Minuteur annulé", "タイマーを解除しました",
        "취침 예약이 취소되었습니다", "Temporizador cancelado", "Timer annullato",
        "Wyłącznik czasowy anulowany", "Uniajastin peruutettu");
    public static string OsdSleepTimerDone => T(
        "Süre doldu — medya duraklatıldı", "Time's up — playback paused", "时间到 — 已暂停播放", "Tiempo cumplido — reproducción pausada",
        "Время вышло — воспроизведение приостановлено", "Zeit abgelaufen — Wiedergabe pausiert", "Temps écoulé — lecture en pause", "終了 — 再生を一時停止しました",
        "시간 종료 — 재생이 일시정지되었습니다", "Tempo esgotado — reprodução pausada", "Tempo scaduto — riproduzione in pausa",
        "Czas minął — odtwarzanie wstrzymane", "Aika täynnä — toisto pysäytetty");

    public static string AudioDeviceSystemDefault => T(
        "Varsayılan (Sistem)", "System Default", "系统默认", "Predeterminado del sistema",
        "По умолчанию (система)", "Systemstandard", "Par défaut (système)", "システム既定",
        "시스템 기본값", "Padrão do Sistema", "Predefinito di sistema", "Domyślne systemu", "Järjestelmän oletus");

    public static string FlyoutAppAudioTitle(string appName) => Current switch
    {
        AppLanguage.En => $"{appName} — Output",
        AppLanguage.Zh => $"{appName} — 输出",
        AppLanguage.Es => $"{appName} — Salida",
        AppLanguage.Ru => $"{appName} — Вывод",
        AppLanguage.De => $"{appName} — Ausgabe",
        AppLanguage.Fr => $"{appName} — Sortie",
        AppLanguage.Ja => $"{appName} — 出力",
        AppLanguage.Ko => $"{appName} — 출력",
        AppLanguage.Pt => $"{appName} — Saída",
        AppLanguage.It => $"{appName} — Uscita",
        AppLanguage.Pl => $"{appName} — Wyjście",
        AppLanguage.Fi => $"{appName} — Lähtö",
        _ => $"{appName} — Ses Çıkışı"
    };

    public static string BrowserOutputScopeNotice(string browserName) => Current switch
    {
        AppLanguage.En => $"Windows audio routing switches all {browserName} tabs together.",
        AppLanguage.Zh => $"Windows 音频路由会同时切换所有 {browserName} 标签页。",
        AppLanguage.Es => $"El enrutamiento de audio de Windows cambia todas las pestañas de {browserName} juntas.",
        AppLanguage.Ru => $"Маршрутизация звука Windows переключает все вкладки {browserName} вместе.",
        AppLanguage.De => $"Windows-Audio-Routing schaltet alle {browserName}-Tabs gemeinsam um.",
        AppLanguage.Fr => $"Le routage audio Windows bascule tous les onglets {browserName} ensemble.",
        AppLanguage.Ja => $"Windowsの音声出力切替は{browserName}の全タブにまとめて適用されます。",
        AppLanguage.Ko => $"Windows 오디오 라우팅은 모든 {browserName} 탭을 함께 전환합니다.",
        AppLanguage.Pt => $"O roteamento de áudio do Windows alterna todas as abas do {browserName} juntas.",
        AppLanguage.It => $"Il routing audio di Windows sposta insieme tutte le schede di {browserName}.",
        AppLanguage.Pl => $"Kierowanie dźwięku Windows przełącza wszystkie karty {browserName} razem.",
        AppLanguage.Fi => $"Windowsin äänenreititys vaihtaa kaikki {browserName}-välilehdet yhdessä.",
        _ => $"Windows ses yönlendirmesi tüm {browserName} sekmelerini birlikte geçirir."
    };

    public static string BtnDontShowAgain => T(
        "Bir daha gösterme", "Don't show again", "不再显示", "No volver a mostrar",
        "Больше не показывать", "Nicht mehr anzeigen", "Ne plus afficher", "今後表示しない",
        "다시 표시 안 함", "Não mostrar novamente", "Non mostrare più", "Nie pokazuj ponownie", "Älä näytä uudelleen");

    // Redesigned Console UI Navigation & C1+C3 Labels
    public static string TabControl => T(
        "Kontrol", "Control", "控制", "Control", "Контроль",
        "Steuerung", "Contrôle", "コントロール", "제어",
        "Controle", "Controllo", "Sterowanie", "Hallinta");

    public static string TabApps => T(
        "Uygulamalar", "Apps", "应用", "Apps", "Приложения",
        "Apps", "Apps", "アプリ", "앱",
        "Apps", "App", "Aplikacje", "Sovellukset");

    public static string TabAudioRules => T(
        "Ses & Kurallar", "Audio & Rules", "音频与规则", "Audio y reglas", "Звук и правила",
        "Audio & Regeln", "Audio & Règles", "音声とルール", "오디오 및 규칙",
        "Áudio e Regras", "Audio e Regole", "Dźwięk i reguły", "Ääni ja säännöt");

    public static string TabThemes => T(
        "Temalar", "Themes", "主题", "Temas", "Темы",
        "Themes", "Thèmes", "テーマ", "테마",
        "Temas", "Temi", "Motywy", "Teemat");

    public static string TabHotkeys => T(
        "Kısayollar", "Shortcuts", "快捷键", "Atajos", "Горячие клавиши",
        "Tastenkürzel", "Raccourcis", "ショートカット", "단축키",
        "Atalhos", "Scorciatoie", "Skróty", "Pikanäppäimet");

    public static string QuickPriorityLabel => T(
        "HIZLI ÖNCELİK", "QUICK PRIORITY", "快速优先级", "PRIORIDAD RÁPIDA", "БЫСТРЫЙ ПРИОРИТЕТ",
        "SCHNELLPRIORITÄT", "PRIORITÉ RAPIDE", "クイック優先", "빠른 우선순위",
        "PRIORIDADE RÁPIDA", "PRIORITÀ RAPIDA", "SZYBKI PRIORYTET", "PIKAPRIO");

    public static string BtnManageAll => T(
        "Tümünü Düzenle →", "Manage All →", "全部管理 →", "Gestionar todo →", "Управлять →",
        "Alle verwalten →", "Tout gérer →", "すべて管理 →", "모두 관리 →",
        "Gerenciar Tudo →", "Gestisci tutto →", "Zarządzaj →", "Hallitse kaikkia →");

    public static string SetReducedAnimTitle => T(
        "Animasyonları Azalt", "Reduce Animations", "减弱动画效果", "Reducir animaciones", "Уменьшить анимацию",
        "Animationen reduzieren", "Réduire les animations", "アニメーションを減らす", "애니메이션 줄이기",
        "Reduzir Animações", "Riduci animazioni", "Ogranicz animacje", "Vähennä animaatioita");

    public static string SetReducedAnimSub => T(
        "Sekme geçişi ve görsel efektleri kapatarak anında çizime geçer",
        "Disable tab transitions and visual effects for instant rendering",
        "关闭标签切换和视觉动效以实现即时绘制",
        "Desactiva las transiciones y efectos visuales para un dibujo instantáneo",
        "Отключает переходы вкладок и эффекты для мгновенной отрисовки",
        "Deaktiviert Tab-Übergänge und visuelle Effekte für sofortige Darstellung",
        "Désactive les transitions d'onglets et effets visuels pour un rendu instantané",
        "タブ切り替えや視覚効果をオフにして即時描画します",
        "탭 전환 및 시각 효과를 꺼서 즉시 렌더링합니다",
        "Desativa transições de abas e efeitos visuais para renderização instantânea",
        "Disattiva transizioni ed effetti visivi per un rendering istantaneo",
        "Wyłącza przejścia kart i efekty wizualne dla natychmiastowego rysowania",
        "Poistaa välilehtisiirtymät ja tehosteet välittömään piirtoon");

    public static string DockMediaKeysOn => T(
        "Medya Tuşu: Aktif", "Media Keys: On", "媒体键：开启", "Teclas: Activas", "Клавиши: Вкл.",
        "Medientasten: Ein", "Touches : Actives", "メディアキー: 有効", "미디어 키: 켜짐",
        "Teclas: Ativas", "Tasti: Attivi", "Klawisze: Wł.", "Näppäimet: Päällä");

    public static string DockDefaultOutput => T(
        "Varsayılan Çıkış", "Default Output", "默认输出", "Salida predeterminada", "Выход по умолч.",
        "Standardausgabe", "Sortie par défaut", "既定の出力", "기본 출력",
        "Saída Padrão", "Uscita predefinita", "Wyjście domyślne", "Oletuslähtö");

    // RustyFiles Add-on Edition
    public static string SetFollowRustyFilesTitle => T(
        "RustyFiles görünümünü takip et",
        "Follow RustyFiles appearance",
        "跟随 RustyFiles 外观",
        "Seguir la apariencia de RustyFiles",
        "Следовать оформлению RustyFiles",
        "RustyFiles-Erscheinungsbild übernehmen",
        "Suivre l'apparence de RustyFiles",
        "RustyFiles の外観に合わせる",
        "RustyFiles 모양 따르기",
        "Seguir aparência do RustyFiles",
        "Segui l'aspetto di RustyFiles",
        "Dopasuj do wyglądu RustyFiles",
        "Seuraa RustyFilesin ulkoasua");

    public static string SetFollowRustyFilesSub => T(
        "Tema, vurgu rengi, yazı tipi, metin boyutu, dil ve pencere materyalini RustyFiles ile eşitle",
        "Sync theme, accent color, font, text size, language, and window material with RustyFiles",
        "与 RustyFiles 同步主题、强调色、字体、文字大小、语言与窗口材质",
        "Sincroniza tema, color de énfasis, fuente, tamaño de texto, idioma y material de ventana con RustyFiles",
        "Синхронизация темы, акцента, шрифта, размера текста, языка и материала окна с RustyFiles",
        "Synchronisiert Design, Akzentfarbe, Schriftart, Textgröße, Sprache und Fenstermaterial mit RustyFiles",
        "Synchronise le thème, la couleur d'accent, la police, la taille du texte, la langue et le matériau avec RustyFiles",
        "テーマ、アクセント色、フォント、文字サイズ、言語、ウィンドウ素材を RustyFiles と同期します",
        "테마, 강조 색, 글꼴, 텍스트 크기, 언어 및 창 재질을 RustyFiles와 동기화합니다",
        "Sincroniza tema, cor de destaque, fonte, tamanho do texto, idioma e material da janela com o RustyFiles",
        "Sincronizza tema, colore principale, carattere, dimensione testo, lingua e materiale finestra con RustyFiles",
        "Synchronizuje motyw, kolor akcentu, czcionkę, rozmiar tekstu, język i materiał okna z RustyFiles",
        "Synkronoi teeman, korostusvärin, fontin, tekstikoon, kielen ja ikkunamateriaalin RustyFilesin kanssa");

    public static string SecWindowMaterial => T(
        "PENCERE MATERYALİ", "WINDOW MATERIAL", "窗口材质", "MATERIAL DE VENTANA", "МАТЕРИАЛ ОКНА",
        "FENSTERMATERIAL", "MATÉRIAU DE FENÊTRE", "ウィンドウ素材", "창 재질",
        "MATERIAL DA JANELA", "MATERIALE FINESTRA", "MATERIAŁ OKNA", "IKKUNAMATERIAALI");

    public static string WindowMaterialTitle => T(
        "Pencere Materyali", "Window Material", "窗口材质", "Material de ventana", "Материал окна",
        "Fenstermaterial", "Matériau de fenêtre", "ウィンドウ素材", "창 재질",
        "Material da Janela", "Materiale finestra", "Materiał okna", "Ikkunamateriaali");

    public static string WindowMaterialSub => T(
        "RustyFiles ile otomatik eşitle veya herhangi bir tema için özel pencere materyali seç",
        "Sync automatically with RustyFiles or choose a custom window material for any theme",
        "自动与 RustyFiles 同步，或为任意主题选择自定义窗口材质",
        "Sincroniza automáticamente con RustyFiles o elige un material personalizado para cualquier tema",
        "Автосинхронизация с RustyFiles или выбор собственного материала окна для любой темы",
        "Automatisch mit RustyFiles synchronisieren oder ein eigenes Fenstermaterial für jedes Design wählen",
        "Synchroniser avec RustyFiles ou choisir un matériau de fenêtre personnalisé pour n'importe quel thème",
        "RustyFiles と自動同期するか、任意のテーマにカスタムウィンドウ素材を選択します",
        "RustyFiles와 자동 동기화하거나 모든 테마에 원하는 창 재질을 선택합니다",
        "Sincronize automaticamente com o RustyFiles ou escolha um material personalizado para qualquer tema",
        "Sincronizza automaticamente con RustyFiles o scegli un materiale personalizzato per qualsiasi tema",
        "Synchronizuj automatycznie z RustyFiles lub wybierz własny materiał okna dla dowolnego motywu",
        "Synkronoi automaattisesti RustyFilesin kanssa tai valitse ikkunamateriaali mille tahansa teemalle");

    public static string MaterialAuto => T(
        "Otomatik", "Auto", "自动", "Automático", "Авто",
        "Automatisch", "Auto", "自動", "자동",
        "Automático", "Automatico", "Automatycznie", "Automaattinen");

    public static string MaterialSolid => T(
        "Düz", "Solid", "纯色", "Sólido", "Сплошной",
        "Einfarbig", "Uni", "単色", "단색",
        "Sólido", "Tinta unita", "Jednolity", "Tasainen");

    public static string MaterialAcrylic => T(
        "Akrilik", "Acrylic", "亚克力", "Acrílico", "Акрил",
        "Acryl", "Acrylique", "アクリル", "아크릴",
        "Acrílico", "Acrilico", "Akryl", "Akryyli");

    public static string SetUpdateSubRustyFilesManaged(string cur) => Current switch
    {
        AppLanguage.En => $"Version v{cur} • Updates are managed by RustyFiles.",
        AppLanguage.Zh => $"版本 v{cur} • 更新由 RustyFiles 管理。",
        AppLanguage.Es => $"Versión v{cur} • Las actualizaciones las gestiona RustyFiles.",
        AppLanguage.Ru => $"Версия v{cur} • Обновления управляются через RustyFiles.",
        AppLanguage.De => $"Version v{cur} • Updates werden von RustyFiles verwaltet.",
        AppLanguage.Fr => $"Version v{cur} • Les mises à jour sont gérées par RustyFiles.",
        AppLanguage.Ja => $"バージョン v{cur} • 更新は RustyFiles によって管理されています。",
        AppLanguage.Ko => $"버전 v{cur} • 업데이트는 RustyFiles에서 관리합니다.",
        AppLanguage.Pt => $"Versão v{cur} • As atualizações são gerenciadas pelo RustyFiles.",
        AppLanguage.It => $"Versione v{cur} • Gli aggiornamenti sono gestiti da RustyFiles.",
        AppLanguage.Pl => $"Wersja v{cur} • Aktualizacjami zarządza RustyFiles.",
        AppLanguage.Fi => $"Versio v{cur} • Päivityksiä hallitsee RustyFiles.",
        _ => $"Sürüm v{cur} • Güncellemeler RustyFiles tarafından yönetiliyor."
    };

    public static string BadgeRustyFilesManaged => T(
        "RustyFiles Yönetimli", "Managed by RustyFiles", "由 RustyFiles 管理", "Gestionado por RustyFiles", "Управляется RustyFiles",
        "Von RustyFiles verwaltet", "Géré par RustyFiles", "RustyFiles 管理", "RustyFiles 관리",
        "Gerenciado pelo RustyFiles", "Gestito da RustyFiles", "Zarządzane przez RustyFiles", "RustyFiles hallitsee");

    public static string MsgAnotherCuewayRunningTitle => T(
        "Cueway Zaten Çalışıyor", "Cueway Is Already Running", "Cueway 已在运行", "Cueway ya está en ejecución", "Cueway уже запущен",
        "Cueway läuft bereits", "Cueway est déjà en cours d'exécution", "Cueway はすでに実行中です", "Cueway가 이미 실행 중입니다",
        "Cueway já está em execução", "Cueway è già in esecuzione", "Cueway już działa", "Cueway on jo käynnissä");

    public static string MsgAnotherCuewayRunningBody => T(
        "Başka bir Cueway sürümü şu anda çalışıyor. Medya tuşu ve tarayıcı köprüsü çakışmasını önlemek için önce çalışan sürümü kapatın.",
        "Another Cueway edition is currently running. Close the running edition first to prevent media key and browser bridge conflicts.",
        "另一个版本的 Cueway 正在运行。请先关闭正在运行的版本，以避免媒体键和浏览器桥接冲突。",
        "Otra edición de Cueway está en ejecución. Ciérrala primero para evitar conflictos con las teclas multimedia y la extensión del navegador.",
        "Другая версия Cueway уже запущена. Сначала закройте её, чтобы избежать конфликтов медиаклавиш и моста браузера.",
        "Eine andere Cueway-Edition läuft bereits. Schließen Sie diese zuerst, um Konflikte bei Medientasten und Browser-Brücke zu vermeiden.",
        "Une autre édition de Cueway est déjà en cours d'exécution. Fermez-la d'abord pour éviter tout conflit de touches multimédias ou de pont navigateur.",
        "別の Cueway エディションが実行中です。メディアキーやブラウザ連携の競合を防ぐため、先に実行中のバージョンを終了してください。",
        "다른 Cueway 에디션이 이미 실행 중입니다. 미디어 키와 브라우저 브리지 충돌을 방지하려면 실행 중인 버전을 먼저 종료하세요.",
        "Outra edição do Cueway já está em execução. Feche a edição em execução primeiro para evitar conflitos de teclas de mídia e ponte do navegador.",
        "Un'altra edizione di Cueway è già in esecuzione. Chiudi prima l'edizione attiva per evitare conflitti di tasti multimediali e bridge del browser.",
        "Inna edycja Cueway jest już uruchomiona. Najpierw zamknij działającą wersję, aby uniknąć konfliktów klawiszy multimedialnych i mostka przeglądarki.",
        "Toinen Cueway-versio on jo käynnissä. Sulje käynnissä oleva versio ensin, jotta medianäppäimet ja selainyhteys eivät mene ristiin.");

    public static string SetBrowserSessionScanTitle => T(
        "Tarayıcı oturumlarını tara",
        "Scan browser sessions",
        "扫描浏览器会话",
        "Escanear sesiones del navegador",
        "Сканировать сессии браузера",
        "Browsersitzungen scannen",
        "Analyser les sessions du navigateur",
        "ブラウザセッションをスキャン",
        "브라우저 세션 스캔",
        "Verificar sessões do navegador",
        "Scansiona sessioni del browser",
        "Skanuj sesje przeglądarki",
        "Skannaa selainistunnot");

    public static string SetBrowserSessionScanSub => T(
        "Companion eklentisi olmadan desteklenen açık sekmeleri algılamak için tarayıcının yerel oturum dosyalarını okur. Bu dosyalar açık sekmelerin adreslerini ve başlıklarını içerir. Veriler cihazınızdan dışarı gönderilmez.",
        "Reads local browser session files to detect supported open tabs without the Companion extension. These files contain the addresses and titles of open tabs. No browsing data leaves your device.",
        "在未安装 Companion 扩展时读取浏览器本地会话文件，以检测受支持的已打开标签页。这些文件包含已打开标签页的地址和标题。任何浏览数据都不会离开您的设备。",
        "Lee los archivos de sesión locales del navegador para detectar pestañas abiertas compatibles sin la extensión Companion. Estos archivos contienen las direcciones y títulos de las pestañas abiertas. Ningún dato de navegación sale de tu dispositivo.",
        "Читает локальные файлы сессий браузера для определения поддерживаемых открытых вкладок без расширения Companion. Эти файлы содержат адреса и заголовки открытых вкладок. Данные просмотра не покидают ваше устройство.",
        "Liest lokale Browsersitzungsdateien, um unterstützte offene Tabs ohne die Companion-Erweiterung zu erkennen. Diese Dateien enthalten Adressen und Titel offener Tabs. Keine Browserdaten verlassen Ihr Gerät.",
        "Lit les fichiers de session locaux du navigateur pour détecter les onglets ouverts pris en charge sans l’extension Companion. Ces fichiers contiennent les adresses et titres des onglets ouverts. Aucune donnée de navigation ne quitte votre appareil.",
        "Companion 拡張機能なしで対応する開いているタブを検出するため、ブラウザのローカルセッションファイルを読み取ります。これらのファイルには開いているタブのアドレスとタイトルが含まれます。閲覧データがデバイス外に送信されることはありません。",
        "Companion 확장 프로그램 없이 지원되는 열린 탭을 감지하기 위해 브라우저의 로컬 세션 파일을 읽습니다. 이 파일에는 열린 탭의 주소와 제목이 포함됩니다. 탐색 데이터는 기기 외부로 전송되지 않습니다.",
        "Lê arquivos locais de sessão do navegador para detectar abas abertas compatíveis sem a extensão Companion. Esses arquivos contêm os endereços e títulos das abas abertas. Nenhum dado de navegação sai do seu dispositivo.",
        "Legge i file di sessione locali del browser per rilevare le schede aperte supportate senza l’estensione Companion. Questi file contengono gli indirizzi e i titoli delle schede aperte. Nessun dato di navigazione lascia il tuo dispositivo.",
        "Odczytuje lokalne pliki sesji przeglądarki, aby wykrywać obsługiwane otwarte karty bez rozszerzenia Companion. Pliki te zawierają adresy i tytuły otwartych kart. Żadne dane przeglądania nie opuszczają Twojego urządzenia.",
        "Lukee selaimen paikallisia istuntotiedostoja tunnistaakseen tuetut avoimet välilehdet ilman Companion-laajennusta. Nämä tiedostot sisältävät avointen välilehtien osoitteet ja otsikot. Mitään selaustietoja ei lähetetä laitteeltasi.");

    public static string SetBrowserSessionScanOffNote => T(
        "Companion eklentisi çalışmaya devam eder.",
        "The Companion extension continues to work.",
        "Companion 扩展仍可正常工作。",
        "La extensión Companion sigue funcionando.",
        "Расширение Companion продолжает работать.",
        "Die Companion-Erweiterung funktioniert weiterhin.",
        "L’extension Companion continue de fonctionner.",
        "Companion 拡張機能は引き続き動作します。",
        "Companion 확장 프로그램은 계속 작동합니다.",
        "A extensão Companion continua funcionando.",
        "L’estensione Companion continua a funzionare.",
        "Rozszerzenie Companion nadal działa.",
        "Companion-laajennus toimii edelleen.");

    // Audio & Rules categorized headers
    public static string SecPlaybackIntelligence => T(
        "OYNATMA KONTROLÜ", "PLAYBACK INTELLIGENCE", "播放智能控制", "CONTROL DE REPRODUCCIÓN",
        "УПРАВЛЕНИЕ ВОСПРОИЗВЕДЕНИЕМ", "WIEDERGABESTEUERUNG", "CONTRÔLE DE LECTURE", "再生コントロール",
        "재생 제어", "CONTROLE DE REPRODUÇÃO", "CONTROLLO RIPRODUZIONE", "STEROWANIE ODTWARZANIEM", "TOISTON HALLINTA");

    public static string SecVoiceDucking => T(
        "SES VE DUCKING", "VOICE & DUCKING", "语音与自动降音", "VOZ Y ATENUACIÓN",
        "ГОЛОС И ПРИГЛУШЕНИЕ", "SPRACHE & DUCKING", "VOIX ET ATTÉNUATION", "音声とダッキング",
        "음성 및 덕킹", "VOZ E ATENUAÇÃO", "VOCE E ATTENUAZIONE", "GŁOS I WYCISZANIE", "ÄÄNI JA VAIMENNUS");

    public static string SecProtectionGuards => T(
        "KORUMA VE OYUN", "PROTECTION & GAMING", "保护与游戏模式", "PROTECCIÓN Y JUEGOS",
        "ЗАЩИТА И ИГРЫ", "SCHUTZ & GAMING", "PROTECTION ET JEU", "保護とゲーム",
        "보호 및 게임", "PROTEÇÃO E JOGOS", "PROTEZIONE E GIOCO", "OCHRONA I GRY", "SUOJAUS JA PELAAMINEN");

    public static string SecVolumeNotifications => T(
        "SES YÖNETİMİ VE BİLDİRİMLER", "VOLUME & NOTIFICATIONS", "音量管理与通知", "VOLUMEN Y NOTIFICACIONES",
        "ГРОМКОСТЬ И УВЕДОМЛЕНИЯ", "LAUTSTÄRKE & HINWEISE", "VOLUME ET NOTIFICATIONS", "音量と通知",
        "볼륨 및 알림", "VOLUME E NOTIFICAÇÕES", "VOLUME E NOTIFICHE", "GŁOŚNOŚĆ I POWIADOMIENIA", "ÄÄNENVOIMAKKUUS JA ILMOITUKSET");

    // Shortcuts groups, conflict & actions
    public static string SecHkWindowLock => T(
        "PENCERE VE KİLİT", "WINDOW & LOCK", "窗口与锁定", "VENTANA Y BLOQUEO",
        "ОКНО И БЛОКИРОВКА", "FENSTER & SPERRE", "FENÊTRE ET VERROUILLAGE", "ウィンドウとロック",
        "창 및 잠금", "JANELA E BLOQUEIO", "FINESTRA E BLOCCO", "OKNO I BLOKADA", "IKKUNA JA LUKITUS");

    public static string SecHkPlaybackSeek => T(
        "OYNATMA VE SARMA", "PLAYBACK & SEEK", "播放与跳转", "REPRODUCCIÓN Y SALTO",
        "ВОСПРОИЗВЕДЕНИЕ И ПЕРЕМОТКА", "WIEDERGABE & SPRUNG", "LECTURE ET NAVIGATION", "再生とシーク",
        "재생 및 탐색", "REPRODUÇÃO E AVANÇO", "RIPRODUZIONE E RICERCA", "ODTWARZANIE I PRZEWIJANIE", "TOISTO JA KELAA");

    public static string SecHkVolumeAudio => T(
        "SES VE ÇIKIŞ CİHAZI", "VOLUME & AUDIO", "音量与音频设备", "VOLUMEN Y AUDIO",
        "ГРОМКОСТЬ И АУДИО", "LAUTSTÄRKE & AUDIO", "VOLUME ET AUDIO", "音量とオーディオ",
        "볼륨 및 오디오", "VOLUME E ÁUDIO", "VOLUME E AUDIO", "GŁOŚNOŚĆ I AUDIO", "ÄÄNENVOIMAKKUUS JA ÄÄNI");

    public static string BtnAssignHotkey => T(
        "+ Ata", "+ Assign", "+ 分配", "+ Asignar",
        "+ Назначить", "+ Zuweisen", "+ Assigner", "+ 割り当て",
        "+ 지정", "+ Atribuir", "+ Assegna", "+ Przypisz", "+ Määritä");

    public static string BtnResetHotkeys => T(
        "Kısayolları Sıfırla", "Reset Hotkeys", "重置快捷键", "Restablecer atajos",
        "Сбросить клавиши", "Kürzel zurücksetzen", "Réinitialiser", "ショートカットをリセット",
        "단축키 초기화", "Redefinir atalhos", "Ripristina scorciatoie", "Resetuj skróty", "Nollaa pikanäppäimet");

    public static string MsgHotkeysReset => T(
        "Global kısayollar sıfırlandı.", "Global shortcuts reset.", "已重置全局快捷键。", "Atajos globales restablecidos.",
        "Глобальные клавиши сброшены.", "Globale Kürzel zurückgesetzt.", "Raccourcis globaux réinitialisés.", "グローバルショートカットをリセットしました。",
        "전역 단축키가 초기화되었습니다.", "Atalhos globais redefinidos.", "Scorciatoie globali ripristinate.", "Zresetowano skróty globalne.", "Yleiset pikanäppäimet nollattu.");

    public static string BadgeHotkeyConflict => T(
        "Çakışma", "Conflict", "冲突", "Conflicto",
        "Конфликт", "Konflikt", "Conflit", "競合",
        "충돌", "Conflito", "Conflitto", "Konflikt", "Ristiriita");

    // Apps search & filter pills
    public static string AppsSearchPlaceholder => T(
        "Uygulama veya site ara...", "Search apps or websites...", "搜索应用或网站...", "Buscar aplicaciones o sitios...",
        "Поиск приложений или сайтов...", "Apps oder Websites suchen...", "Rechercher une app ou un site...", "アプリまたはサイトを検索...",
        "앱 또는 웹사이트 검색...", "Pesquisar apps ou sites...", "Cerca app o siti...", "Szukaj aplikacji lub stron...", "Hae sovelluksia tai sivustoja...");

    public static string FilterAll => T(
        "Tümü", "All", "全部", "Todos", "Все", "Alle", "Tous", "すべて", "전체", "Todos", "Tutti", "Wszystkie", "Kaikki");

    public static string FilterActive => T(
        "Aktif", "Active", "活跃", "Activos", "Активные", "Aktiv", "Actifs", "アクティブ", "활성", "Ativos", "Attivi", "Aktywne", "Aktiiviset");

    public static string FilterDesktopApps => T(
        "Uygulamalar", "Apps", "应用", "Apps", "Приложения", "Apps", "Apps", "アプリ", "앱", "Apps", "App", "Aplikacje", "Sovellukset");

    public static string FilterWebSites => T(
        "Web", "Web", "网页", "Web", "Веб", "Web", "Web", "Web", "웹", "Web", "Web", "Sieć", "Verkko");

    public static string FilterIgnored => T(
        "Gizlenenler", "Ignored", "已忽略", "Ignorados", "Скрытые", "Ignoriert", "Ignorés", "無視", "무시됨", "Ignorados", "Ignorati", "Ignorowane", "Ohitetut");

    // Themes filters & Windows accent
    public static string FilterAmoled => "AMOLED";

    public static string FilterDark => T(
        "Koyu", "Dark", "深色", "Oscuro", "Тёмные", "Dunkel", "Sombre", "ダーク", "다크", "Escuro", "Scuro", "Ciemne", "Tumma");

    public static string FilterLight => T(
        "Açık", "Light", "浅色", "Claro", "Светлые", "Hell", "Clair", "ライト", "라이트", "Claro", "Chiaro", "Jasne", "Vaalea");

    public static string FilterCustom => T(
        "Özel", "Custom", "自定义", "Personalizado", "Свои", "Eigene", "Perso", "カスタム", "사용자", "Personalizado", "Personali", "Własne", "Oma");

    public static string SetWinAccentTitle => T(
        "Windows vurgu rengini kullan", "Use Windows accent color", "使用 Windows 强调色", "Usar color de énfasis de Windows",
        "Использовать акцент Windows", "Windows-Akzentfarbe verwenden", "Utiliser la couleur d’accent Windows", "Windows のアクセントカラーを使用",
        "Windows 강조 색 사용", "Usar cor de destaque do Windows", "Usa colore principale di Windows", "Użyj koloru akcentu Windows", "Käytä Windowsin korostusväriä");

    public static string SetWinAccentSub => T(
        "Seçili temanın vurgusunu sistem Windows vurgu rengiyle değiştirir.",
        "Replaces the active theme accent with your Windows system accent color.",
        "使用 Windows 系统强调色替换当前主题的强调色。",
        "Reemplaza el color de énfasis del tema activo por el de Windows.",
        "Заменяет акцентный цвет текущей темы на системный цвет Windows.",
        "Ersetzt die Akzentfarbe des aktiven Themes durch die Windows-Systemfarbe.",
        "Remplace la couleur d’accent du thème actif par celle de Windows.",
        "現在のテーマのアクセントカラーを Windows のシステムカラーに置き換えます。",
        "현재 테마의 강조 색을 Windows 시스템 강조 색으로 대체합니다.",
        "Substitui a cor de destaque do tema ativo pela cor do sistema Windows.",
        "Sostituisce il colore principale del tema attivo con quello di Windows.",
        "Zastępuje kolor akcentu aktywnego motywu kolorem systemowym Windows.",
        "Korvaa aktiivisen teeman korostusvärin Windowsin järjestelmävärillä.");
}
