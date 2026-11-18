using System.IO;

namespace DiscordLLMChatBot.Common
{
    /// <summary>
    /// アプリが読み書きするファイルの保存先。
    /// いずれも実行ファイル（exe）のあるフォルダーを基準にし、起動時の作業フォルダーには左右されない
    /// （作業フォルダーが異なるショートカットやスタートアップから起動しても、同じ設定・ログを使うため）。
    /// </summary>
    public static class AppPaths
    {
        /// <summary>設定ファイル名。</summary>
        public const string SettingFileName = "DiscordLLMChatBot_setting.json";

        /// <summary>ログフォルダー名。</summary>
        public const string LogDirectoryName = "logs";

        /// <summary>プラグインのフォルダー名。</summary>
        public const string PluginDirectoryName = "plugins";

        /// <summary>実行ファイルのあるフォルダー。</summary>
        public static string BaseDirectory => AppContext.BaseDirectory;

        /// <summary>設定ファイルのパス（実行ファイルのあるフォルダー直下）。</summary>
        public static string SettingFilePath => Path.Combine(BaseDirectory, SettingFileName);

        /// <summary>ログフォルダーのパス（実行ファイルのあるフォルダー直下。仕様 4.2）。</summary>
        public static string LogDirectory => Path.Combine(BaseDirectory, LogDirectoryName);

        /// <summary>プラグインのフォルダーのパス（実行ファイルのあるフォルダー直下。仕様 7.6.1）。</summary>
        public static string PluginDirectory => Path.Combine(BaseDirectory, PluginDirectoryName);
    }
}
