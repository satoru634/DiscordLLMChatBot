using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// システムプロンプトのプリセットの管理と、チャンネルへの割り当て（仕様 7.3）。
    /// 応答の処理（スレッドプール）・コマンド・設定画面から同時に呼んでよい。
    /// 返すプリセット・割り当ては複製で、変更しても設定には反映されない（反映するには各メソッドを呼ぶ）。
    /// 変更はその場で設定ファイルに保存する。
    /// </summary>
    public interface IPresetService
    {
        /// <summary>プリセットの一覧（作成した順）を返す。</summary>
        IReadOnlyList<PromptPreset> GetPresets();

        /// <summary>既定のプリセットを返す。</summary>
        PromptPreset GetDefaultPreset();

        /// <summary>ID でプリセットを探す（見つからなければ null）。</summary>
        PromptPreset? FindById(string id);

        /// <summary>名前でプリセットを探す（前後の空白を除き、大文字・小文字を区別しない。見つからなければ null）。</summary>
        PromptPreset? FindByName(string name);

        /// <summary>指定した場所で使うプリセットを返す（仕様 7.3.2）。</summary>
        PromptPreset Resolve(PresetTarget target);

        /// <summary>
        /// 名前を検証する。問題がなければ null、あれば理由（GUI の表示言語）を返す。
        /// </summary>
        /// <param name="name">名前</param>
        /// <param name="excludeId">重なりの確認から除くプリセットの ID（編集中のプリセット。追加の場合は null）</param>
        string? ValidateName(string? name, string? excludeId = null);

        /// <summary>説明を検証する。問題がなければ null、あれば理由（GUI の表示言語）を返す。</summary>
        string? ValidateDescription(string? description);

        /// <summary>プリセットを追加する。</summary>
        /// <exception cref="ArgumentException">名前・説明が制限を満たさない場合（メッセージは GUI の表示言語）</exception>
        PromptPreset Add(string name, string? description, string? prompt);

        /// <summary>プリセットの名前・説明・本文を変更する。</summary>
        /// <exception cref="ArgumentException">名前・説明が制限を満たさない場合</exception>
        /// <exception cref="KeyNotFoundException">プリセットが見つからない場合</exception>
        PromptPreset Update(string id, string name, string? description, string? prompt);

        /// <summary>プリセットを複製する（名前は「〜のコピー」。重なる場合は番号を付ける）。</summary>
        /// <exception cref="KeyNotFoundException">プリセットが見つからない場合</exception>
        PromptPreset Duplicate(string id);

        /// <summary>
        /// プリセットを削除する。割り当てていたチャンネルは既定のプリセットに戻し、そのチャンネルの会話履歴を消去する。
        /// </summary>
        /// <exception cref="InvalidOperationException">既定のプリセットを削除しようとした場合</exception>
        /// <exception cref="KeyNotFoundException">プリセットが見つからない場合</exception>
        void Delete(string id);

        /// <summary>既定のプリセットを変える。自身に割り当てがあるチャンネル以外の会話履歴を消去する（仕様 7.3.2）。</summary>
        /// <exception cref="KeyNotFoundException">プリセットが見つからない場合</exception>
        void SetDefault(string id);

        /// <summary>チャンネルへの割り当ての一覧（チャンネル ID → 割り当て）を返す。</summary>
        IReadOnlyDictionary<ulong, ChannelPresetAssignment> GetAssignments();

        /// <summary>
        /// チャンネル（スレッドの中ではそのスレッド）にプリセットを割り当てる。使うプリセットが変わる場合は、そのチャンネルの会話履歴を消去する。
        /// </summary>
        /// <param name="target">割り当てる場所</param>
        /// <param name="presetId">プリセットの ID</param>
        /// <param name="location">表示用の場所（<c>サーバー名#チャンネル名</c>）</param>
        /// <returns>使うプリセットが変わった（会話履歴を消去した）場合は true</returns>
        /// <exception cref="ArgumentException">DM を指定した場合</exception>
        /// <exception cref="KeyNotFoundException">プリセットが見つからない場合</exception>
        bool Assign(PresetTarget target, string presetId, string location);

        /// <summary>
        /// チャンネルへの割り当てを解除する。使うプリセットが変わる場合は、そのチャンネルの会話履歴を消去する。
        /// </summary>
        /// <returns>使うプリセットが変わった（会話履歴を消去した）場合は true</returns>
        bool Unassign(PresetTarget target);

        /// <summary>プリセット・既定のプリセット・割り当てが変わったときに発生する（変更したスレッドから発生する）。</summary>
        event EventHandler? PresetsChanged;
    }
}
