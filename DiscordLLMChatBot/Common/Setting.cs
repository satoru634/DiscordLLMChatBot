using System.IO;

namespace DiscordLLMChatBot.Common
{
    /// <summary>
    /// 設定データを JSON ファイルに永続化するクラス。
    /// （ComfyUILibs.Common.Setting から移植）
    /// </summary>
    /// <typeparam name="T">設定データの型</typeparam>
    public class Setting<T> where T : new()
    {
        /// <summary>設定データ本体。</summary>
        public T Data { get; set; } = new T();

        /// <summary>設定ファイルのパス。</summary>
        private string SettingPath { get; set; }

        /// <summary>
        /// 書き込みを 1 つずつ行うためのロック。
        /// 設定画面（UI スレッド）以外のスレッドからも保存されることがあるため（権限の設定など）、同じファイルへの同時書き込みを防ぐ。
        /// </summary>
        private readonly object _saveLock = new object();

        /// <summary>
        /// 設定ファイルのパスを指定して初期化する。
        /// </summary>
        /// <param name="settingPath">設定ファイルのパス</param>
        /// <param name="onLoad">true の場合、初期化時に <see cref="Load"/> を呼び出す</param>
        public Setting(string settingPath, bool onLoad = true)
        {
            SettingPath = settingPath;
            if (onLoad)
            {
                Load();
            }

            return;
        }

        /// <summary>
        /// 設定ファイルを読み込む。ファイルが存在しない場合は現在のデータ（既定値）で新規作成する。
        /// </summary>
        public void Load()
        {
            if (!File.Exists(SettingPath))
            {
                Save();
                return;
            }

            Data = JsonLoader.ReadJson<T>(SettingPath);
            return;
        }

        /// <summary>
        /// 現在の設定データを設定ファイルに書き込む。
        /// </summary>
        public void Save()
        {
            lock (_saveLock)
            {
                JsonLoader.WriteJson(SettingPath, Data);
            }
            return;
        }
    }
}
