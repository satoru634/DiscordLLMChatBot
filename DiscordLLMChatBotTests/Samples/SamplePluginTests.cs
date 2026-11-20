using System.Globalization;
using System.IO;
using System.Text.Json;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Services.Plugins;
using McpHostLib.Models;
using McpHostLib.Services;

namespace DiscordLLMChatBotTests.Samples
{
    /// <summary>
    /// サンプルのプラグイン（samples/plugins）が、本体で読み込めて動くことのテスト。
    /// C# 版（example.notes）は、実際に PluginHost で起動する（Python 版は、Python と SDK が必要なため起動しない）。
    /// </summary>
    public sealed class SamplePluginTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private readonly string _workDirectory = Path.Combine(Path.GetTempPath(), "SamplePluginTests_" + Guid.NewGuid().ToString("N"));

        public SamplePluginTests()
        {
            Directory.CreateDirectory(_workDirectory);
        }

        public void Dispose()
        {
            if (Directory.Exists(_workDirectory))
            {
                Directory.Delete(_workDirectory, true);
            }
        }

        /// <summary>リポジトリの samples/plugins フォルダー（テストの出力フォルダーから、ソリューションのあるフォルダーを探す）。</summary>
        private static string SamplesDirectory
        {
            get
            {
                DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
                while (directory != null && !File.Exists(Path.Combine(directory.FullName, "DiscordLLMChatBot.sln")))
                {
                    directory = directory.Parent;
                }

                Assert.NotNull(directory);
                return Path.Combine(directory.FullName, "samples", "plugins");
            }
        }

        private static PluginManifest LoadManifest(string id) =>
            PluginManifestLoader.LoadAll(SamplesDirectory, Japanese).Manifests.Single(m => m.Id == id);

        private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

        [Fact]
        public void Manifests_LoadWithoutErrors()
        {
            PluginDiscoveryResult result = PluginManifestLoader.LoadAll(SamplesDirectory, Japanese);

            Assert.Empty(result.Errors);
            Assert.Equal(new[] { "example.dice", "example.notes" }, result.Manifests.Select(m => m.Id));
        }

        [Fact]
        public void DiceManifest_HasSettingsAndCommands()
        {
            PluginManifest dice = LoadManifest("example.dice");

            Assert.Equal(@".venv\Scripts\python.exe", dice.Command);
            Assert.Equal(new[] { "server.py" }, dice.Args);
            Assert.Equal(
                new (string, PluginSettingType, string?)[] { ("MAX_DICE", PluginSettingType.Number, "10"), ("DEFAULT_SIDES", PluginSettingType.Choice, "6"), ("SHOW_EACH", PluginSettingType.Boolean, "true") },
                dice.Settings.Select(s => (s.Key, s.Type, s.DefaultValue)));
            Assert.Equal(new[] { ("roll_dice", "dice"), ("flip_coin", "coin") }, dice.SlashCommands.Select(c => (c.Tool, c.Name)));
        }

        [Fact]
        public void NotesSample_ExecutableIsCopiedToOutput()
        {
            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "ExampleNotes.exe")));
        }

        [Fact]
        public async Task NotesSample_RunsOnPluginHost()
        {
            // プラグインのフォルダーは作業用のフォルダーにし、実行ファイルはテストの出力フォルダーのものを使う
            PluginManifest manifest = LoadManifest("example.notes") with
            {
                Directory = _workDirectory,
                Command = Path.Combine(AppContext.BaseDirectory, "ExampleNotes.exe"),
            };
            Dictionary<string, string> env = new Dictionary<string, string>
            {
                ["NOTES_FILE"] = "data\\notes.json",
                ["MAX_NOTES"] = "2",
                ["SHOW_CREATED_AT"] = "false",
            };

            await using PluginHost host = new PluginHost(new PluginHostOptions { MaxRestarts = 0 });
            await host.StartAsync(new[] { new PluginStartInfo(manifest, env) }, Ct);

            PluginStatus status = Assert.Single(host.GetPlugins());
            Assert.Equal(PluginState.Running, status.State);
            Assert.Equal(new[] { "add_note", "list_notes", "delete_note" }, status.Tools.Select(t => t.Name));
            Assert.Equal(new[] { new PluginPrompt("secretary", "メモを管理する秘書として振る舞う。", false) }, status.Prompts);

            // マニフェストのコマンドは、すべてスラッシュコマンドに変換できる
            foreach (PluginSlashCommandDefinition command in manifest.SlashCommands)
            {
                PluginTool tool = status.Tools.Single(t => t.Name == command.Tool);
                Assert.True(PluginCommandOptions.TryConvert(tool.InputSchema, out IReadOnlyList<SlashCommandOptionDefinition> options), command.Name);
                Assert.All(options, o => Assert.True(o.IsRequired));
            }

            Assert.Equal(new PluginToolResult("メモはありません。", false), await host.CallToolAsync("example.notes", "list_notes", Json("{}"), Ct));
            Assert.Equal(new PluginToolResult("メモ #1 を追加しました。", false), await host.CallToolAsync("example.notes", "add_note", Json("""{"text":"牛乳を買う"}"""), Ct));
            Assert.Equal(new PluginToolResult("メモ #2 を追加しました。", false), await host.CallToolAsync("example.notes", "add_note", Json("""{"text":"会議は15時"}"""), Ct));

            // 設定（MAX_NOTES）を超えると失敗（isError）の結果になる
            Assert.Equal(
                new PluginToolResult("メモは 2 件までです。不要なメモを削除してください。", true),
                await host.CallToolAsync("example.notes", "add_note", Json("""{"text":"三つ目"}"""), Ct));
            Assert.Equal(new PluginToolResult("メモ #9 は見つかりません。", true), await host.CallToolAsync("example.notes", "delete_note", Json("""{"id":9}"""), Ct));
            Assert.Equal(new PluginToolResult("メモ #1（牛乳を買う）を削除しました。", false), await host.CallToolAsync("example.notes", "delete_note", Json("""{"id":1}"""), Ct));
            Assert.Equal(new PluginToolResult("#2: 会議は15時", false), await host.CallToolAsync("example.notes", "list_notes", Json("{}"), Ct));

            // 相対パスの NOTES_FILE は、プラグインのフォルダー（作業フォルダー）から
            Assert.True(File.Exists(Path.Combine(_workDirectory, "data", "notes.json")));

            string prompt = await host.GetPromptTextAsync("example.notes", "secretary", Ct);
            Assert.StartsWith("あなたは几帳面な秘書です。", prompt);

            await host.StopAsync();
        }
    }
}
