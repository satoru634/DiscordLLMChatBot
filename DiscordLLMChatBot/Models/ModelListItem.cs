namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// 設定画面の使用モデルの選択肢 1 つ（仕様 3.6・7.4.2）。
    /// </summary>
    public partial class ModelListItem : ObservableObject
    {
        /// <param name="name">モデル名</param>
        /// <param name="supportsTools">ツールに対応しているかどうか（未確認なら null）</param>
        public ModelListItem(string name, bool? supportsTools = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _supportsTools = supportsTools;
        }

        /// <summary>モデル名。</summary>
        public string Name { get; }

        /// <summary>
        /// ツールに対応しているかどうか。確認中・確認していない（Ollama の一覧にない設定済みのモデル）場合は null。
        /// 確認できなかった場合は false（ツールに対応していないものとして扱う。仕様 7.4.2）。
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsToolSupported))]
        private bool? _supportsTools;

        /// <summary>ツールに対応していることを確認できたかどうか（「ツール対応」の表示に使う）。</summary>
        public bool IsToolSupported => SupportsTools == true;

        /// <inheritdoc />
        public override string ToString() => Name;
    }
}
