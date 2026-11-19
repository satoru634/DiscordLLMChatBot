namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// プラグインの設定（仕様 7.6.3）。<see cref="AppConfig"/> の一部として JSON に永続化される。
    /// </summary>
    public sealed class PluginSettingData
    {
        /// <summary>プラグインの id ごとの設定（有効にしたことのあるプラグインだけ）。</summary>
        public Dictionary<string, PluginConfig> Plugins { get; set; } = new Dictionary<string, PluginConfig>();
    }

    /// <summary>
    /// プラグイン 1 つの設定（仕様 7.6.3）。設定ファイルに JSON で保存するため、値を保持するだけの可変のクラスにしている。
    /// </summary>
    public sealed class PluginConfig
    {
        /// <summary>有効かどうか（利用者がマニフェストの内容を確認して有効にしたもの）。</summary>
        public bool IsEnabled { get; set; }

        /// <summary>有効にしたとき（確認したとき）のマニフェストの <c>version</c>。</summary>
        public string ApprovedVersion { get; set; } = string.Empty;

        /// <summary>有効にしたとき（確認したとき）のマニフェストの <c>command</c>。</summary>
        public string ApprovedCommand { get; set; } = string.Empty;

        /// <summary>有効にしたとき（確認したとき）のマニフェストの <c>args</c>。</summary>
        public List<string> ApprovedArgs { get; set; } = new List<string>();

        /// <summary>
        /// 設定値（<c>settings</c> のキー → 値）。<c>number</c> は数値の文字列、<c>boolean</c> は <c>true</c> / <c>false</c>、
        /// <c>secret</c> は DPAPI で暗号化した値（Base64）。
        /// </summary>
        public Dictionary<string, string> Values { get; set; } = new Dictionary<string, string>();

        /// <summary>内容を複製する（一覧が null の場合は空にする）。</summary>
        public PluginConfig Clone() => new PluginConfig
        {
            IsEnabled = IsEnabled,
            ApprovedVersion = ApprovedVersion ?? string.Empty,
            ApprovedCommand = ApprovedCommand ?? string.Empty,
            ApprovedArgs = new List<string>(ApprovedArgs ?? new List<string>()),
            Values = new Dictionary<string, string>(Values ?? new Dictionary<string, string>()),
        };
    }

    /// <summary>
    /// <c>secret</c> 型の設定値の状態（仕様 7.6.3）。
    /// </summary>
    public enum PluginSecretState
    {
        /// <summary>保存していない。</summary>
        NotSet,

        /// <summary>保存していて、復号できる。</summary>
        Set,

        /// <summary>保存しているが、復号できない（別の Windows ユーザー・PC で暗号化したものなど。設定し直しが必要）。</summary>
        Undecryptable,
    }
}
