using System.IO;
using DiscordLLMChatBot.Common;

namespace DiscordLLMChatBotTests.Common
{
    [Collection(ProcessStateCollection.Name)]
    public class AppPathsTests
    {
        [Fact]
        public void SettingFilePath_IsDirectlyUnderBaseDirectory()
        {
            Assert.Equal(Path.Combine(AppContext.BaseDirectory, "DiscordLLMChatBot_setting.json"), AppPaths.SettingFilePath);
            Assert.True(Path.IsPathFullyQualified(AppPaths.SettingFilePath));
        }

        [Fact]
        public void LogDirectory_IsDirectlyUnderBaseDirectory()
        {
            Assert.Equal(Path.Combine(AppContext.BaseDirectory, "logs"), AppPaths.LogDirectory);
            Assert.True(Path.IsPathFullyQualified(AppPaths.LogDirectory));
        }

        [Fact]
        public void Paths_DoNotDependOnCurrentDirectory()
        {
            // 作業フォルダーが異なるショートカットやスタートアップから起動しても、同じ設定ファイル・ログを使う
            string original = Environment.CurrentDirectory;
            string otherDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(otherDirectory);
            try
            {
                string settingBefore = AppPaths.SettingFilePath;
                string logBefore = AppPaths.LogDirectory;

                Environment.CurrentDirectory = otherDirectory;

                Assert.Equal(settingBefore, AppPaths.SettingFilePath);
                Assert.Equal(logBefore, AppPaths.LogDirectory);
                Assert.NotEqual(Path.GetFullPath(AppPaths.SettingFileName), AppPaths.SettingFilePath);
            }
            finally
            {
                Environment.CurrentDirectory = original;
                Directory.Delete(otherDirectory, recursive: true);
            }
        }
    }
}
