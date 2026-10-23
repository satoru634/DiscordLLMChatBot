using System.Collections.ObjectModel;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// チェックボックスで選ぶ項目 1 つ（サーバー・チャンネル・ロール。仕様 7.5.3）。
    /// 選択が変わると、コンストラクターで受け取った関数を呼ぶ。
    /// </summary>
    public partial class SelectableItem : ObservableObject
    {
        private readonly Action? _onSelectionChanged;

        /// <param name="id">ID（サーバー ID・チャンネル ID・ロール ID）</param>
        /// <param name="name">表示名</param>
        /// <param name="isSelected">選択済みかどうか</param>
        /// <param name="isUnknown">保存済みだが、Discord から取得した一覧にない項目かどうか</param>
        /// <param name="onSelectionChanged">選択が変わったときに呼ぶ関数</param>
        public SelectableItem(ulong id, string name, bool isSelected, bool isUnknown, Action? onSelectionChanged)
        {
            Id = id;
            Name = name;
            _isSelected = isSelected;
            IsUnknown = isUnknown;
            _onSelectionChanged = onSelectionChanged;
        }

        /// <summary>ID。</summary>
        public ulong Id { get; }

        /// <summary>表示名。</summary>
        public string Name { get; }

        /// <summary>保存済みだが、Discord から取得した一覧にない項目かどうか。</summary>
        public bool IsUnknown { get; }

        /// <summary>選択されているかどうか。</summary>
        [ObservableProperty]
        private bool _isSelected;

        partial void OnIsSelectedChanged(bool value) => _onSelectionChanged?.Invoke();
    }

    /// <summary>
    /// サーバーごとにまとめた、チェックボックスで選ぶ項目の一覧（チャンネル・ロール）。
    /// </summary>
    /// <param name="Name">見出し（サーバー名、または「不明」）</param>
    /// <param name="Items">項目</param>
    public sealed record SelectableGroup(string Name, ObservableCollection<SelectableItem> Items);

    /// <summary>
    /// 「ツールとコマンド」画面の一覧の 1 項目（仕様 7.5.3）。
    /// </summary>
    public partial class FeatureListItem : ObservableObject
    {
        /// <param name="kind">ツールかコマンドか</param>
        /// <param name="name">ツール名・コマンド名</param>
        public FeatureListItem(FeatureKind kind, string name)
        {
            Kind = kind;
            Name = name;
        }

        /// <summary>ツールかコマンドか。</summary>
        public FeatureKind Kind { get; }

        /// <summary>ツール名・コマンド名。</summary>
        public string Name { get; }

        /// <summary>コマンドかどうか。</summary>
        public bool IsCommand => Kind == FeatureKind.Command;

        /// <summary>表示名（コマンドは <c>/コマンド名</c>）。</summary>
        public string DisplayName => IsCommand ? "/" + Name : Name;

        /// <summary>有効かどうか。</summary>
        [ObservableProperty]
        private bool _isEnabled;

        /// <summary>既定から変更しているかどうか（保存した権限があるかどうか）。</summary>
        [ObservableProperty]
        private bool _isCustomized;
    }
}
