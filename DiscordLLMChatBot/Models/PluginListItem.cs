using System.Globalization;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Services;
using McpHostLib.Models;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// プラグインを有効にしているかどうか（仕様 7.6.3）。
    /// </summary>
    public enum PluginEnableStatus
    {
        /// <summary>無効。</summary>
        Disabled,

        /// <summary>有効（確認した内容と同じ）。</summary>
        Enabled,

        /// <summary>有効にしたが、確認したときから <c>version</c>・<c>command</c>・<c>args</c> が変わった（起動しない）。</summary>
        NeedsApproval,
    }

    /// <summary>
    /// 「プラグイン」画面の一覧の、読み込めたプラグイン 1 つ（仕様 7.6.3）。
    /// </summary>
    public partial class PluginListItem : ObservableObject
    {
        /// <param name="manifest">マニフェストの内容</param>
        public PluginListItem(PluginManifest manifest)
        {
            Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            CommandLine = FormatCommandLine(manifest.Command, manifest.Args);
        }

        /// <summary>マニフェストの内容。</summary>
        public PluginManifest Manifest { get; }

        /// <summary>プラグインの id。</summary>
        public string Id => Manifest.Id;

        /// <summary>表示名。</summary>
        public string Name => Manifest.Name;

        /// <summary>バージョン。</summary>
        public string Version => Manifest.Version;

        /// <summary>作成者。</summary>
        public string Author => Manifest.Author;

        /// <summary>説明（ない場合は空）。</summary>
        public string Description => Manifest.Description ?? string.Empty;

        /// <summary>説明があるかどうか。</summary>
        public bool HasDescription => !string.IsNullOrWhiteSpace(Manifest.Description);

        /// <summary>プラグインのフォルダー。</summary>
        public string Directory => Manifest.Directory;

        /// <summary>起動するコマンドと引数（空白を含む引数は <c>"</c> で囲む）。</summary>
        public string CommandLine { get; }

        /// <summary>有効にしているかどうか。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEnabled), nameof(IsDisabled), nameof(NeedsApproval), nameof(CanEnable), nameof(CanDisable))]
        private PluginEnableStatus _status;

        /// <summary>状態の表示（現在の表示言語）。</summary>
        [ObservableProperty]
        private string _statusText = string.Empty;

        /// <summary>動作の状態の表示（起動を指示していなければ空）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasRuntimeText))]
        private string _runtimeText = string.Empty;

        /// <summary>有効（確認した内容と同じ）かどうか。</summary>
        public bool IsEnabled => Status == PluginEnableStatus.Enabled;

        /// <summary>無効かどうか。</summary>
        public bool IsDisabled => Status == PluginEnableStatus.Disabled;

        /// <summary>確認し直す必要があるかどうか。</summary>
        public bool NeedsApproval => Status == PluginEnableStatus.NeedsApproval;

        /// <summary>「有効にする」（「確認して有効にする」）を押せるかどうか。</summary>
        public bool CanEnable => Status != PluginEnableStatus.Enabled;

        /// <summary>「無効にする」を押せるかどうか。</summary>
        public bool CanDisable => Status != PluginEnableStatus.Disabled;

        /// <summary>動作の状態を表示するかどうか。</summary>
        public bool HasRuntimeText => !string.IsNullOrEmpty(RuntimeText);

        /// <summary>
        /// 設定から、有効にしているかどうかを決める（仕様 7.6.3）。
        /// </summary>
        public static PluginEnableStatus GetStatus(PluginManifest manifest, PluginConfig? config)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            if (config == null || !config.IsEnabled)
            {
                return PluginEnableStatus.Disabled;
            }

            return PluginService.IsApproved(manifest, config) ? PluginEnableStatus.Enabled : PluginEnableStatus.NeedsApproval;
        }

        /// <summary>
        /// コマンドと引数を、1 行の表示にする（空白・<c>"</c> を含む引数は <c>"</c> で囲む）。
        /// </summary>
        public static string FormatCommandLine(string command, IEnumerable<string> args)
        {
            ArgumentNullException.ThrowIfNull(command);
            ArgumentNullException.ThrowIfNull(args);
            return string.Join(" ", new[] { command }.Concat(args).Select(Quote));
        }

        private static string Quote(string value)
            => value.Length == 0 || value.Any(c => char.IsWhiteSpace(c) || c == '"')
                ? "\"" + value.Replace("\"", "\\\"") + "\""
                : value;
    }

    /// <summary>
    /// 「プラグイン」画面の、読み込めなかったフォルダー 1 つ（仕様 7.6.3）。
    /// </summary>
    /// <param name="Folder">フォルダー名</param>
    /// <param name="Message">理由（表示言語）</param>
    public sealed record PluginLoadErrorItem(string Folder, string Message);

    /// <summary>
    /// 「プラグイン」画面の、設定項目 1 つの入力欄（仕様 7.6.3）。変更した時点で <see cref="IPluginService"/> に保存する。
    /// </summary>
    public partial class PluginSettingItem : ObservableObject
    {
        private readonly IPluginService _service;
        private readonly string _pluginId;

        /// <summary>保存済みの値を読み込んでいる最中かどうか（その間の変更では保存しない）。</summary>
        private bool _isLoading;

        /// <param name="service">プラグイン（設定値の保存先）</param>
        /// <param name="pluginId">プラグインの id</param>
        /// <param name="definition">設定項目の定義</param>
        public PluginSettingItem(IPluginService service, string pluginId, PluginSettingDefinition definition)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _pluginId = pluginId ?? throw new ArgumentNullException(nameof(pluginId));
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Load();
        }

        /// <summary>設定項目の定義。</summary>
        public PluginSettingDefinition Definition { get; }

        /// <summary>キー（環境変数の名前）。</summary>
        public string Key => Definition.Key;

        /// <summary>表示名。</summary>
        public string Label => Definition.Label;

        /// <summary>説明（ない場合は空）。</summary>
        public string Description => Definition.Description ?? string.Empty;

        /// <summary>説明があるかどうか。</summary>
        public bool HasDescription => !string.IsNullOrWhiteSpace(Definition.Description);

        /// <summary>選択肢（<c>choice</c> 型）。</summary>
        public IReadOnlyList<string> Choices => Definition.Choices;

        /// <summary>テキストで入力する項目（<c>string</c>・<c>number</c>）かどうか。</summary>
        public bool IsText => Definition.Type is PluginSettingType.String or PluginSettingType.Number;

        /// <summary>真偽値（<c>boolean</c>）かどうか。</summary>
        public bool IsBoolean => Definition.Type == PluginSettingType.Boolean;

        /// <summary>選択肢（<c>choice</c>）かどうか。</summary>
        public bool IsChoice => Definition.Type == PluginSettingType.Choice;

        /// <summary>秘密の値（<c>secret</c>）かどうか。</summary>
        public bool IsSecret => Definition.Type == PluginSettingType.Secret;

        /// <summary>既定値の表示（現在の表示言語。<c>secret</c> は空）。</summary>
        public string DefaultText => IsSecret
            ? string.Empty
            : Definition.DefaultValue == null
                ? LocalizationManager.Instance["Plugins_NoDefault"]
                : string.Format(CultureInfo.CurrentCulture, LocalizationManager.Instance["Plugins_Default"], Definition.DefaultValue);

        /// <summary>テキストの入力欄の値（<c>string</c>・<c>number</c>）。</summary>
        [ObservableProperty]
        private string _textValue = string.Empty;

        /// <summary>トグルの値（<c>boolean</c>）。</summary>
        [ObservableProperty]
        private bool _boolValue;

        /// <summary>選んでいる選択肢（<c>choice</c>。未選択は null）。</summary>
        [ObservableProperty]
        private string? _selectedChoice;

        /// <summary>入力が正しくない理由（<c>number</c> で数値でない場合。正しければ null）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string? _error;

        /// <summary>値を保存しているかどうか（「既定に戻す」を押せるかどうか）。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ResetToDefaultCommand))]
        private bool _hasSavedValue;

        /// <summary><c>secret</c> の新しい値の入力欄。</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveSecretCommand))]
        private string _secretInput = string.Empty;

        /// <summary><c>secret</c> の状態。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SecretStateText))]
        [NotifyCanExecuteChangedFor(nameof(DeleteSecretCommand))]
        private PluginSecretState _secretState;

        /// <summary>エラーを表示するかどうか。</summary>
        public bool HasError => Error != null;

        /// <summary><c>secret</c> の状態の表示（現在の表示言語）。</summary>
        public string SecretStateText => LocalizationManager.Instance[SecretState switch
        {
            PluginSecretState.Set => "Plugins_SecretSet",
            PluginSecretState.Undecryptable => "Plugins_SecretUndecryptable",
            _ => "Plugins_SecretNotSet",
        }];

        /// <summary>
        /// 保存済みの値（なければ既定値）を入力欄に読み込む。
        /// </summary>
        public void Load()
        {
            _isLoading = true;
            try
            {
                string? saved = _service.GetConfig(_pluginId)?.Values?.GetValueOrDefault(Key);
                HasSavedValue = !IsSecret && saved != null;
                string? value = IsSecret ? null : saved ?? Definition.DefaultValue;
                switch (Definition.Type)
                {
                    case PluginSettingType.String:
                    case PluginSettingType.Number:
                        TextValue = saved ?? string.Empty;
                        break;
                    case PluginSettingType.Boolean:
                        BoolValue = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                        break;
                    case PluginSettingType.Choice:
                        SelectedChoice = value != null && Choices.Contains(value) ? value : null;
                        break;
                    case PluginSettingType.Secret:
                        SecretState = _service.GetSecretState(_pluginId, Key);
                        SecretInput = string.Empty;
                        break;
                }

                Error = null;
            }
            finally
            {
                _isLoading = false;
            }
        }

        /// <summary>表示言語が変わったときに、文言を更新する。</summary>
        public void RefreshTexts()
        {
            OnPropertyChanged(nameof(DefaultText));
            OnPropertyChanged(nameof(SecretStateText));
            if (Error != null)
            {
                Error = LocalizationManager.Instance["Plugins_NumberError"];
            }
        }

        partial void OnTextValueChanged(string value)
        {
            if (_isLoading)
            {
                return;
            }

            string trimmed = value.Trim();
            if (trimmed.Length == 0)
            {
                // 空にすると、保存した値を消す（既定値を使う）
                Error = null;
                Save(null);
                return;
            }

            if (Definition.Type == PluginSettingType.Number)
            {
                if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !double.IsFinite(number))
                {
                    Error = LocalizationManager.Instance["Plugins_NumberError"];
                    return;
                }

                Error = null;
                Save(trimmed);
                return;
            }

            Save(value);
        }

        partial void OnBoolValueChanged(bool value)
        {
            if (!_isLoading)
            {
                Save(value ? "true" : "false");
            }
        }

        partial void OnSelectedChoiceChanged(string? value)
        {
            if (!_isLoading && value != null)
            {
                Save(value);
            }
        }

        /// <summary>保存した値を消して、既定値に戻す（<c>secret</c> 以外）。</summary>
        [RelayCommand(CanExecute = nameof(HasSavedValue))]
        private void ResetToDefault()
        {
            _service.SetValue(_pluginId, Key, null);
            Load();
        }

        /// <summary><c>secret</c> の入力欄の値を暗号化して保存し、入力欄を空にする。</summary>
        [RelayCommand(CanExecute = nameof(CanSaveSecret))]
        private void SaveSecret()
        {
            string value = SecretInput.Trim();
            if (value.Length == 0)
            {
                return;
            }

            _service.SetSecret(_pluginId, Key, value);
            SecretInput = string.Empty;
            SecretState = _service.GetSecretState(_pluginId, Key);
        }

        private bool CanSaveSecret() => !string.IsNullOrWhiteSpace(SecretInput);

        /// <summary>保存した <c>secret</c> を消す。</summary>
        [RelayCommand(CanExecute = nameof(CanDeleteSecret))]
        private void DeleteSecret()
        {
            _service.SetSecret(_pluginId, Key, null);
            SecretState = _service.GetSecretState(_pluginId, Key);
        }

        private bool CanDeleteSecret() => SecretState != PluginSecretState.NotSet;

        private void Save(string? value)
        {
            _service.SetValue(_pluginId, Key, value);
            HasSavedValue = value != null;
        }
    }
}
