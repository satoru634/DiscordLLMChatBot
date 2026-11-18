using System.Text.Json.Serialization;
using DiscordBotLib.Models;

namespace DiscordLLMChatBot.Models
{
    /// <summary>
    /// システムプロンプトのプリセット 1 つ（仕様 7.3.1）。設定ファイルに JSON で保存するため、値を保持するだけの可変のクラスにしている。
    /// </summary>
    public sealed class PromptPreset
    {
        /// <summary>名前の最大文字数。</summary>
        public const int MaxNameLength = 50;

        /// <summary>説明の最大文字数。</summary>
        public const int MaxDescriptionLength = 100;

        /// <summary>ID（作成時に決め、変えない。既定のプリセット・チャンネルへの割り当てはこの ID で記録する）。</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>名前（1〜50 文字。ほかのプリセットと重ならない）。</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>説明（0〜100 文字）。</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>システムプロンプトの本文（空も可）。</summary>
        public string Prompt { get; set; } = string.Empty;

        /// <summary>
        /// プラグインのプロンプトから作った、読み取り専用のプリセットの場合は、そのプラグインの id（仕様 7.3.5）。
        /// 利用者が作ったプリセットは null。設定ファイルには保存しない。
        /// </summary>
        [JsonIgnore]
        public string? PluginId { get; set; }

        /// <summary>読み取り専用（プラグインのプリセット）かどうか（仕様 7.3.5）。</summary>
        [JsonIgnore]
        public bool IsReadOnly => PluginId != null;

        /// <summary>プラグインのプリセットの ID を作る（<c>plugin:&lt;プラグインの id&gt;:&lt;プロンプト名&gt;</c>。仕様 7.3.5）。</summary>
        public static string GetPluginPresetId(string pluginId, string promptName) => $"plugin:{pluginId}:{promptName}";

        /// <summary>内容を複製する。</summary>
        public PromptPreset Clone() => new PromptPreset
        {
            Id = Id,
            Name = Name,
            Description = Description,
            Prompt = Prompt,
            PluginId = PluginId,
        };
    }

    /// <summary>
    /// チャンネルへのプリセットの割り当て（仕様 7.3.2）。
    /// </summary>
    public sealed class ChannelPresetAssignment
    {
        /// <summary>割り当てたプリセットの ID。</summary>
        public string PresetId { get; set; } = string.Empty;

        /// <summary>表示用の場所（<c>サーバー名#チャンネル名</c>。割り当てた時点のもの）。</summary>
        public string Location { get; set; } = string.Empty;

        /// <summary>内容を複製する。</summary>
        public ChannelPresetAssignment Clone() => new ChannelPresetAssignment { PresetId = PresetId, Location = Location };
    }

    /// <summary>
    /// プリセットの設定（仕様 7.3）。<see cref="AppConfig"/> の一部として JSON に永続化される。
    /// 読み書きは <see cref="Services.IPresetService"/> を通して行う。
    /// </summary>
    public sealed class PresetSettingData
    {
        /// <summary>プリセットの一覧（作成した順）。</summary>
        public List<PromptPreset> Presets { get; set; } = new List<PromptPreset>();

        /// <summary>既定のプリセットの ID。</summary>
        public string DefaultPresetId { get; set; } = string.Empty;

        /// <summary>チャンネル ID（スレッドの場合はスレッドの ID）ごとの割り当て。</summary>
        public Dictionary<ulong, ChannelPresetAssignment> ChannelPresets { get; set; } = new Dictionary<ulong, ChannelPresetAssignment>();
    }

    /// <summary>
    /// プリセットを決める対象の場所（仕様 7.3.2）。
    /// </summary>
    /// <param name="IsDirectMessage">DM かどうか</param>
    /// <param name="ChannelId">チャンネル ID（スレッドの場合はスレッドの ID）</param>
    /// <param name="ParentChannelId">スレッドの親チャンネルの ID（スレッドでない場合は null）</param>
    public sealed record PresetTarget(bool IsDirectMessage, ulong ChannelId, ulong? ParentChannelId)
    {
        /// <summary>サーバーのチャンネル（スレッドでない）を表す。</summary>
        public static PresetTarget Channel(ulong channelId) => new PresetTarget(false, channelId, null);

        /// <summary>受信した発言から作る。</summary>
        public static PresetTarget From(IIncomingMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            return new PresetTarget(message.IsDirectMessage, message.ChannelId, message.ParentChannelId);
        }

        /// <summary>受信したスラッシュコマンドから作る（スラッシュコマンドはサーバーでのみ使える）。</summary>
        public static PresetTarget From(ISlashCommandContext command)
        {
            ArgumentNullException.ThrowIfNull(command);
            return new PresetTarget(false, command.ChannelId, command.ParentChannelId);
        }
    }
}
