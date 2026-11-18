namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// 「プリセット」画面の一覧の 1 項目（仕様 7.3.4）。
    /// </summary>
    public partial class PresetListItem : ObservableObject
    {
        /// <param name="id">プリセットの ID</param>
        /// <param name="isReadOnly">プラグインのプリセット（読み取り専用）かどうか（仕様 7.3.5）</param>
        public PresetListItem(string id, bool isReadOnly = false)
        {
            Id = id;
            IsReadOnly = isReadOnly;
        }

        /// <summary>プリセットの ID。</summary>
        public string Id { get; }

        /// <summary>プラグインのプリセット（読み取り専用）かどうか（仕様 7.3.5）。</summary>
        public bool IsReadOnly { get; }

        /// <summary>名前。</summary>
        [ObservableProperty]
        private string _name = string.Empty;

        /// <summary>説明。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDescription))]
        private string _description = string.Empty;

        /// <summary>既定のプリセットかどうか。</summary>
        [ObservableProperty]
        private bool _isDefault;

        /// <summary>割り当てているチャンネルの数。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasAssignments))]
        private int _assignmentCount;

        /// <summary>割り当てているチャンネルの数の表示文言（現在の表示言語）。</summary>
        [ObservableProperty]
        private string _assignmentText = string.Empty;

        /// <summary>説明があるかどうか。</summary>
        public bool HasDescription => !string.IsNullOrEmpty(Description);

        /// <summary>チャンネルに割り当てているかどうか。</summary>
        public bool HasAssignments => AssignmentCount > 0;
    }

    /// <summary>
    /// 「プリセット」画面の、チャンネルへの割り当ての一覧の 1 項目（仕様 7.3.4）。
    /// </summary>
    /// <param name="ChannelId">チャンネル ID（スレッドの場合はスレッドの ID）</param>
    /// <param name="Location">表示用の場所</param>
    /// <param name="PresetName">割り当てているプリセットの名前</param>
    public sealed record PresetAssignmentItem(ulong ChannelId, string Location, string PresetName);
}
