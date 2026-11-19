using System.Globalization;
using DiscordLLMChatBot.Helpers;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBotTests.Fakes;
using McpHostLib.Models;

namespace DiscordLLMChatBotTests.Models
{
    /// <summary>
    /// 「プラグイン」画面の一覧の項目・設定項目（仕様 7.6.3）のテスト。文言は表示言語に依存するため、言語を固定して実行する。
    /// </summary>
    [Collection(LocalizationCollection.Name)]
    public class PluginListItemTests : IDisposable
    {
        private readonly CultureInfo _originalCulture;
        private readonly FakePluginService _service = new FakePluginService();

        public PluginListItemTests()
        {
            _originalCulture = LocalizationManager.Instance.CurrentCulture;
            LocalizationManager.Instance.CurrentCulture = new CultureInfo("ja");
        }

        public void Dispose()
        {
            LocalizationManager.Instance.CurrentCulture = _originalCulture;
        }

        private static PluginManifest Manifest(string version = "1.0.0", string command = "node", params string[] args)
            => new PluginManifest("p", "天気", version, "作者", "説明", command, args.Length == 0 ? new[] { "server.js" } : args,
                Array.Empty<PluginSettingDefinition>(), Array.Empty<PluginSlashCommandDefinition>(), @"C:\plugins\p");

        private static PluginSettingDefinition Setting(PluginSettingType type, string? defaultValue = null, params string[] choices)
            => new PluginSettingDefinition("KEY", "表示名", type, defaultValue, "説明", choices);

        private PluginSettingItem Item(PluginSettingType type, string? defaultValue = null, params string[] choices)
            => new PluginSettingItem(_service, "p", Setting(type, defaultValue, choices));

        private string? Saved => _service.GetConfig("p")?.Values.GetValueOrDefault("KEY");

        // ── 一覧の項目 ─────────────────────────────────────────────────────

        [Fact]
        public void GetStatus_FromConfig()
        {
            PluginManifest manifest = Manifest();
            Assert.Equal(PluginEnableStatus.Disabled, PluginListItem.GetStatus(manifest, null));
            Assert.Equal(PluginEnableStatus.Disabled, PluginListItem.GetStatus(manifest, new PluginConfig { IsEnabled = false }));

            PluginConfig approved = new PluginConfig { IsEnabled = true, ApprovedVersion = "1.0.0", ApprovedCommand = "node", ApprovedArgs = new List<string> { "server.js" } };
            Assert.Equal(PluginEnableStatus.Enabled, PluginListItem.GetStatus(manifest, approved));
            Assert.Equal(PluginEnableStatus.NeedsApproval, PluginListItem.GetStatus(Manifest(version: "1.1.0"), approved));
        }

        [Fact]
        public void Status_UpdatesFlags()
        {
            PluginListItem item = new PluginListItem(Manifest());
            List<string> changed = new List<string>();
            item.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

            Assert.True(item.IsDisabled);
            Assert.True(item.CanEnable);
            Assert.False(item.CanDisable);

            item.Status = PluginEnableStatus.NeedsApproval;
            Assert.True(item.NeedsApproval);
            Assert.True(item.CanEnable);
            Assert.True(item.CanDisable);

            item.Status = PluginEnableStatus.Enabled;
            Assert.True(item.IsEnabled);
            Assert.False(item.CanEnable);
            Assert.True(item.CanDisable);
            Assert.Contains(nameof(PluginListItem.CanEnable), changed);
            Assert.Contains(nameof(PluginListItem.IsDisabled), changed);
        }

        [Fact]
        public void Properties_FromManifest()
        {
            PluginListItem item = new PluginListItem(Manifest());

            Assert.Equal("p", item.Id);
            Assert.Equal("天気", item.Name);
            Assert.Equal("1.0.0", item.Version);
            Assert.Equal("作者", item.Author);
            Assert.Equal("説明", item.Description);
            Assert.True(item.HasDescription);
            Assert.Equal(@"C:\plugins\p", item.Directory);
            Assert.Equal("node server.js", item.CommandLine);
            Assert.False(item.HasRuntimeText);
            item.RuntimeText = "動作中";
            Assert.True(item.HasRuntimeText);
        }

        [Theory]
        [InlineData(new[] { "server.js" }, "node server.js")]
        [InlineData(new[] { "C:\\my plugins\\server.js", "--name", "a\"b" }, "node \"C:\\my plugins\\server.js\" --name \"a\\\"b\"")]
        [InlineData(new[] { "" }, "node \"\"")]
        public void FormatCommandLine_QuotesArgumentsWithSpacesOrQuotes(string[] args, string expected)
        {
            Assert.Equal(expected, PluginListItem.FormatCommandLine("node", args));
        }

        // ── 設定項目（string・number） ───────────────────────────────────

        [Fact]
        public void String_SavesTextAndClearsWhenEmpty()
        {
            PluginSettingItem item = Item(PluginSettingType.String, "大阪");
            Assert.True(item.IsText);
            Assert.Equal(string.Empty, item.TextValue);
            Assert.Equal("既定値: 大阪", item.DefaultText);
            Assert.False(item.HasSavedValue);

            item.TextValue = " 東京 ";
            Assert.Equal(" 東京 ", Saved);
            Assert.True(item.HasSavedValue);

            item.TextValue = "  ";
            Assert.Null(Saved);
            Assert.False(item.HasSavedValue);
        }

        [Fact]
        public void Number_ValidatesAndSavesTrimmed()
        {
            PluginSettingItem item = Item(PluginSettingType.Number, "3");

            item.TextValue = "1,5";
            Assert.Equal("数値を入力してください（小数点は「.」）。", item.Error);
            Assert.True(item.HasError);
            Assert.Null(Saved);

            item.TextValue = " 1.5 ";
            Assert.Null(item.Error);
            Assert.Equal("1.5", Saved);

            item.TextValue = "NaN";
            Assert.NotNull(item.Error);
            Assert.Equal("1.5", Saved);

            item.TextValue = "";
            Assert.Null(item.Error);
            Assert.Null(Saved);
        }

        [Fact]
        public void Load_ShowsSavedValue_AndResetToDefaultRemovesIt()
        {
            _service.SetValue("p", "KEY", "保存した値");
            PluginSettingItem item = Item(PluginSettingType.String, "既定");

            Assert.Equal("保存した値", item.TextValue);
            Assert.True(item.ResetToDefaultCommand.CanExecute(null));

            item.ResetToDefaultCommand.Execute(null);

            Assert.Null(Saved);
            Assert.Equal(string.Empty, item.TextValue);
            Assert.False(item.ResetToDefaultCommand.CanExecute(null));
        }

        // ── 設定項目（boolean・choice） ──────────────────────────────────

        [Fact]
        public void Boolean_ShowsDefault_AndSavesWhenToggled()
        {
            PluginSettingItem item = Item(PluginSettingType.Boolean, "true");
            Assert.True(item.IsBoolean);
            Assert.True(item.BoolValue);
            Assert.Null(Saved);

            item.BoolValue = false;
            Assert.Equal("false", Saved);

            Assert.False(Item(PluginSettingType.Boolean).BoolValue);
            Assert.Equal("既定値: なし", Item(PluginSettingType.Boolean).DefaultText);
        }

        [Fact]
        public void Choice_ShowsDefault_AndSavesSelection()
        {
            Assert.Null(Item(PluginSettingType.Choice, null, "c", "f").SelectedChoice);
            PluginSettingItem item = Item(PluginSettingType.Choice, "f", "c", "f");
            Assert.True(item.IsChoice);
            Assert.Equal(new[] { "c", "f" }, item.Choices);
            Assert.Equal("f", item.SelectedChoice);
            Assert.Null(Saved);

            item.SelectedChoice = "c";
            Assert.Equal("c", Saved);
        }

        [Fact]
        public void Choice_SavedValueNotInChoices_ShowsNothing()
        {
            _service.SetValue("p", "KEY", "x");
            Assert.Null(Item(PluginSettingType.Choice, null, "c", "f").SelectedChoice);
        }

        // ── 設定項目（secret） ───────────────────────────────────────────

        [Fact]
        public void Secret_SaveAndDelete_NeverShowsValue()
        {
            PluginSettingItem item = Item(PluginSettingType.Secret);
            Assert.True(item.IsSecret);
            Assert.Equal(string.Empty, item.DefaultText);
            Assert.Equal(PluginSecretState.NotSet, item.SecretState);
            Assert.Equal("未設定", item.SecretStateText);
            Assert.False(item.SaveSecretCommand.CanExecute(null));
            Assert.False(item.DeleteSecretCommand.CanExecute(null));
            Assert.False(item.HasSavedValue);

            item.SecretInput = " 秘密 ";
            Assert.True(item.SaveSecretCommand.CanExecute(null));
            item.SaveSecretCommand.Execute(null);

            Assert.Equal("enc:秘密", Saved);
            Assert.Equal(string.Empty, item.SecretInput);
            Assert.Equal(PluginSecretState.Set, item.SecretState);
            Assert.Equal("設定済み（保存した値は表示しません）", item.SecretStateText);
            Assert.False(item.HasSavedValue);
            Assert.True(item.DeleteSecretCommand.CanExecute(null));

            item.DeleteSecretCommand.Execute(null);
            Assert.Null(Saved);
            Assert.Equal(PluginSecretState.NotSet, item.SecretState);
        }

        [Fact]
        public void Secret_Undecryptable_IsReported()
        {
            _service.SetValue("p", "KEY", "壊れた値");

            PluginSettingItem item = Item(PluginSettingType.Secret);

            Assert.Equal(PluginSecretState.Undecryptable, item.SecretState);
            Assert.Equal("復号できません。設定し直してください。", item.SecretStateText);
            Assert.Equal(string.Empty, item.SecretInput);
        }

        [Fact]
        public void RefreshTexts_FollowsLanguage()
        {
            PluginSettingItem item = Item(PluginSettingType.Number, "3");
            item.TextValue = "x";
            List<string> changed = new List<string>();
            item.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

            LocalizationManager.Instance.CurrentCulture = new CultureInfo("en");
            item.RefreshTexts();

            Assert.Equal("Default: 3", item.DefaultText);
            Assert.Equal("Enter a number (use \".\" as the decimal point).", item.Error);
            Assert.Contains(nameof(PluginSettingItem.DefaultText), changed);
        }
    }
}
