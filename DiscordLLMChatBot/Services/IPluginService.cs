using System.Globalization;
using DiscordLLMChatBot.Models;
using McpHostLib.Models;
using DiscordLLMChatBot.Services.Commands;
using DiscordLLMChatBot.Services.Tools;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// 有効なプラグインの起動・停止と、プラグインのツール・コマンド・プロンプトの取り込み（仕様 7.2.3・7.3.5・7.6）。
    /// 一覧の取得は、応答の処理（スレッドプール）・コマンド・画面から同時に呼んでよい。
    /// </summary>
    public interface IPluginService
    {
        /// <summary>
        /// プラグインのツール・コマンド・プリセットの一覧、またはプラグインの状態が変わったときに発生する。
        /// プラグインを動かしているスレッドから発生することがある。
        /// </summary>
        event EventHandler? PluginsChanged;

        /// <summary>
        /// このアプリを起動してから一度でも起動したプラグインのツール（読み込んだ順）。「ツールとコマンド」画面の一覧に使う（仕様 7.5.3）。
        /// </summary>
        IReadOnlyList<IChatTool> GetKnownTools();

        /// <summary>動いている（起動済みの）プラグインのツール（読み込んだ順）。LLM に渡せるもの（仕様 7.6.4）。</summary>
        IReadOnlyList<IChatTool> GetRunningTools();

        /// <summary>
        /// このアプリを起動してから一度でも起動したプラグインのコマンド（読み込んだ順。名前が重なるものは除いてある）。
        /// 一覧の表示と、受信したコマンドの振り分けに使う。
        /// </summary>
        IReadOnlyList<ISlashCommandHandler> GetKnownCommands();

        /// <summary>
        /// Discord に登録するプラグインのコマンド。<see cref="GetKnownCommands"/> から、起動し直すのをやめた（使えなくなった）プラグインのものを除いたもの（仕様 7.2.3）。
        /// </summary>
        IReadOnlyList<ISlashCommandHandler> GetActiveCommands();

        /// <summary>
        /// プラグインのプロンプトから作った、読み取り専用のプリセット（読み込んだ順。仕様 7.3.5）。
        /// ほかのプリセットとの名前の重なりは、<see cref="IPresetService"/> が除く。
        /// </summary>
        IReadOnlyList<PromptPreset> GetPresets();

        /// <summary>
        /// <c>plugins/</c> を読み込み、有効なプラグインを起動する（仕様 7.6.3・7.6.4）。最初の起動が終わるまで待つ。
        /// 動いているプラグインがあれば、先に停止する。例外は外に出さない（ログに記録する）。
        /// </summary>
        Task StartAsync();

        /// <summary>すべてのプラグインを停止する。例外は外に出さない（ログに記録する）。</summary>
        Task StopAsync();

        /// <summary>
        /// 状態の変化のログ・例外のメッセージの言語を変更する（GUI の表示言語を切り替えたときに呼ぶ。仕様 2.8）。
        /// </summary>
        void UpdateCulture(CultureInfo culture);

        // ── 「プラグイン」画面（仕様 7.6.3） ─────────────────────────────

        /// <summary>
        /// プラグインを起動している間（<see cref="StartAsync"/> の後、<see cref="StopAsync"/> の前）かどうか。
        /// </summary>
        bool IsActive { get; }

        /// <summary><c>plugins/</c> を読み込む（読み込めない理由は、現在の GUI の表示言語）。</summary>
        PluginDiscoveryResult LoadManifests();

        /// <summary>
        /// 起動を指示したプラグインの、現在の動作の状態を返す（このボットの起動で起動を指示していなければ null）。
        /// </summary>
        PluginState? GetState(string pluginId);

        /// <summary>プラグインの設定（有効かどうか・確認した内容・設定値）の複製を返す。保存していなければ null。</summary>
        PluginConfig? GetConfig(string pluginId);

        /// <summary>
        /// プラグインを有効にし、確認した <c>version</c>・<c>command</c>・<c>args</c> を保存する（設定値は残す）。
        /// 反映するには <see cref="ApplyChangesAsync"/> を呼ぶ。
        /// </summary>
        void Enable(PluginManifest manifest);

        /// <summary>プラグインを無効にする（設定値は残す）。反映するには <see cref="ApplyChangesAsync"/> を呼ぶ。</summary>
        void Disable(string pluginId);

        /// <summary>
        /// <c>secret</c> 以外の設定値を保存する。null の場合は、保存した値を消す（既定値を使う）。
        /// </summary>
        void SetValue(string pluginId, string key, string? value);

        /// <summary>
        /// <c>secret</c> 型の設定値を暗号化して保存する。null・空の場合は、保存した値を消す。
        /// </summary>
        void SetSecret(string pluginId, string key, string? plainText);

        /// <summary><c>secret</c> 型の設定値の状態を返す（値そのものは返さない）。</summary>
        PluginSecretState GetSecretState(string pluginId, string key);

        /// <summary>
        /// 有効・無効・設定値の変更を反映する（仕様 7.6.3）。プラグインを起動している間は、すべてのプラグインを起動し直す（最初の起動が終わるまで待つ）。
        /// 停止している間は、有効でなくなったプラグインのツール・コマンド・プリセットを一覧から除く。例外は外に出さない。
        /// </summary>
        Task ApplyChangesAsync();
    }
}
