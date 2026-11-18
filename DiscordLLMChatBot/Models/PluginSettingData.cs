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
    }
}
