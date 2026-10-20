using System.Resources;

namespace DiscordLLMChatBot.Resources
{
    /// <summary>
    /// Strings.resx（既定・日本語）/ Strings.en.resx（英語）を参照する <see cref="ResourceManager"/> を公開する静的クラス。
    /// <see cref="Helpers.LocalizationManager"/> から利用される。
    /// </summary>
    internal static class Strings
    {
        public static readonly ResourceManager ResourceManager =
            new("DiscordLLMChatBot.Resources.Strings", typeof(Strings).Assembly);

        /// <summary>
        /// 指定した言語で文言を取得する。見つからない場合はキーをそのまま返す。
        /// </summary>
        public static string Get(string key, System.Globalization.CultureInfo culture)
            => ResourceManager.GetString(key, culture) ?? key;

        /// <summary>
        /// 指定した言語で文言を取得し、引数を埋め込む。
        /// </summary>
        public static string Format(string key, System.Globalization.CultureInfo culture, params object?[] args)
            => string.Format(culture, Get(key, culture), args);
    }
}
