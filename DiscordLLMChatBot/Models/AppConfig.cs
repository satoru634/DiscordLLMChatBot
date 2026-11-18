using DiscordLLMChatBot.Base;
using DiscordLLMChatBot.Services;
using System.IO;
using System.Text.Json.Serialization;
using Wpf.Ui.Appearance;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// ウィンドウの表示状態（位置・サイズ・テーマ・ペイン開閉）を保持するデータクラス。
    /// <see cref="AppConfig"/> の一部として JSON に永続化される。
    /// </summary>
    public partial class WindowSettingData : ObservableObject
    {
        /// <summary>ウィンドウの左上座標（スクリーン座標系）。</summary>
        [ObservableProperty]
        private ObservablePoint _windowPos;

        /// <summary>ウィンドウの幅と高さ（ピクセル）。</summary>
        [ObservableProperty]
        private ObservableSize _windowSize;

        /// <summary>ウィンドウの表示状態（Normal / Minimized / Maximized）。</summary>
        [ObservableProperty]
        private WindowState _state;

        /// <summary>アプリケーションのテーマ（Light / Dark）。</summary>
        [ObservableProperty]
        private ApplicationTheme _theme;

        /// <summary>ナビゲーションペインが開いているかどうか。</summary>
        [ObservableProperty]
        private bool _isPaneOpen;

        /// <summary>
        /// フィールドを既定値で初期化する。JSON デシリアライズ時にも呼ばれるため、
        /// ここでは暫定の値のみを設定し、実際のデフォルト値は <see cref="AppConfig"/> のコンストラクターで上書きする。
        /// </summary>
        public WindowSettingData()
        {
            _windowPos = new ObservablePoint(0, 0);
            _windowSize = new ObservableSize(0, 0);
            _state = WindowState.Normal;
            _theme = ApplicationTheme.Light;
            _isPaneOpen = false;
        }
    }

    /// <summary>
    /// ボット関連の設定（仕様 3.4）を保持するデータクラス。
    /// <see cref="AppConfig"/> の一部として JSON に永続化される。
    /// 値の範囲チェックは設定画面で行い、ここでは保持だけを行う。
    /// </summary>
    public partial class BotSettingData : ObservableObject
    {
        /// <summary>Ollama の URL の既定値。</summary>
        public const string DefaultOllamaUrl = "http://localhost:11434";

        /// <summary>システムプロンプトの既定値（日本語。英語は Strings.en.resx の BotSetting_DefaultSystemPrompt）。</summary>
        public const string DefaultSystemPrompt = "あなたは Discord サーバーで会話する親切なアシスタントです。簡潔に、分かりやすく答えてください。";

        /// <summary>
        /// Discord ボットトークンを DPAPI で暗号化した値（Base64。未設定の場合は空文字列）。
        /// 平文のトークンは保存しない（仕様 3.5）。暗号化・復号には <see cref="ITokenProtector"/> を使う。
        /// </summary>
        [ObservableProperty]
        private string _encryptedDiscordToken = string.Empty;

        /// <summary>Ollama の URL。</summary>
        [ObservableProperty]
        private string _ollamaUrl = DefaultOllamaUrl;

        /// <summary>使用モデル（未選択の場合は空文字列）。</summary>
        [ObservableProperty]
        private string _model = string.Empty;

        /// <summary>
        /// 以前の設定項目「システムプロンプト」（仕様 3.4）。プリセット（仕様 7.3）へ移行するために読み込むだけで、移行後は null にして書き出さない。
        /// システムプロンプトの読み書きは <see cref="IPresetService"/> を通して行う。
        /// </summary>
        [ObservableProperty]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        private string? _systemPrompt;

        /// <summary>会話履歴の保持件数（1〜100）。</summary>
        [ObservableProperty]
        private int _historyMaxCount = ConversationHistoryStore.DefaultMaxCount;

        /// <summary>ログの保持日数（1〜365）。</summary>
        [ObservableProperty]
        private int _logRetentionDays = BotLogService.DefaultRetentionDays;

        /// <summary>アプリ起動時にボットを自動起動するかどうか。</summary>
        [ObservableProperty]
        private bool _autoStart;

        /// <summary>1 回の応答でツールを呼べる回数（1〜20。仕様 7.4.1）。</summary>
        [ObservableProperty]
        private int _toolCallLimit = ChatBotSettings.DefaultToolCallLimit;

        /// <summary>使用したツールの名前を応答の末尾に表示するかどうか（仕様 7.4.1）。</summary>
        [ObservableProperty]
        private bool _showUsedTools = true;

        /// <summary>
        /// スラッシュコマンドを登録するサーバーの ID（仕様 7.2.1。既定は空 = どのサーバーにも登録しない）。
        /// 変更するときは、変更を通知するため、新しいリストに差し替える（要素を直接追加・削除しない）。
        /// </summary>
        [ObservableProperty]
        private List<ulong> _commandGuildIds = new List<ulong>();
    }

    /// <summary>
    /// アプリケーション全体の設定を保持するルートクラス。
    /// <c>Setting&lt;AppConfig&gt;</c> 経由で <c>DiscordLLMChatBot_setting.json</c> に永続化される。
    /// </summary>
    public partial class AppConfig : ObservableObject
    {
        /// <summary>ウィンドウ状態の設定グループ。</summary>
        [ObservableProperty]
        private WindowSettingData _windowSetting;

        /// <summary>GUI の表示言語（"ja" / "en"）。OS ロケールに関わらず既定は "ja"。</summary>
        [ObservableProperty]
        private string _language = "ja";

        /// <summary>
        /// ボット関連の設定グループ（仕様 3.4）。
        /// 以前の設定ファイルにこの項目がない場合は、既定値のまま読み込まれる。
        /// </summary>
        [ObservableProperty]
        private BotSettingData _botSetting = new BotSettingData();

        /// <summary>
        /// ツールとコマンドの権限（仕様 7.5）。保存していないツール・コマンドには既定値を使う。
        /// 読み書きは <see cref="IPermissionService"/> を通して行う。
        /// </summary>
        [ObservableProperty]
        private PermissionSettingData _permissionSetting = new PermissionSettingData();

        /// <summary>
        /// システムプロンプトのプリセット（仕様 7.3）。読み書きは <see cref="IPresetService"/> を通して行う。
        /// プリセットがない場合（以前の設定ファイル・新規）は、<see cref="IPresetService"/> が既定のプリセットを作る。
        /// </summary>
        [ObservableProperty]
        private PresetSettingData _presetSetting = new PresetSettingData();

        /// <summary>
        /// プラグインの設定（有効にしたプラグインと設定値。仕様 7.6.3）。読み込みは <see cref="IPluginService"/> が行う。
        /// </summary>
        [ObservableProperty]
        private PluginSettingData _pluginSetting = new PluginSettingData();

        /// <summary>
        /// 初回起動時のデフォルト値を設定する。
        /// 設定ファイルが存在する場合は JSON デシリアライズ後に上書きされる。
        /// </summary>
        public AppConfig()
        {
            _windowSetting = new WindowSettingData();

            _windowSetting.WindowPos = new ObservablePoint(100, 100);
            _windowSetting.WindowSize = new ObservableSize(1000, 800);
            _windowSetting.State = WindowState.Normal;
            _windowSetting.Theme = ApplicationTheme.Light;
            _windowSetting.IsPaneOpen = false;
        }
    }
}
