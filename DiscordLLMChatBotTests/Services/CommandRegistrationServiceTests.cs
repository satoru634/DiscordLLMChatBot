using System.Globalization;
using System.IO;
using DiscordBotLib;
using DiscordBotLib.Models;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Services
{
    public class CommandRegistrationServiceTests : IDisposable
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private const ulong GuildA = 1;
        private const ulong GuildB = 2;

        private readonly string _tempDir;
        private readonly Setting<AppConfig> _config;
        private readonly PermissionService _permissions;
        private readonly FakeDiscordBotClient _discord = new FakeDiscordBotClient();
        private readonly FakeSlashCommandService _commands = new FakeSlashCommandService();
        private readonly FakeBotLogService _log = new FakeBotLogService();
        private CultureInfo _culture = Japanese;

        public CommandRegistrationServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
            _config = new Setting<AppConfig>(Path.Combine(_tempDir, "setting.json"), onLoad: false);
            _permissions = new PermissionService(_config);
            _discord.Guilds.Add(new GuildInfo(GuildA, "サーバーA", Array.Empty<GuildChannelInfo>(), Array.Empty<GuildRoleInfo>()));
            _discord.Guilds.Add(new GuildInfo(GuildB, "サーバーB", Array.Empty<GuildChannelInfo>(), Array.Empty<GuildRoleInfo>()));
            _commands.Definitions.Add(new SlashCommandDefinition("reset", "説明"));
            _commands.Definitions.Add(new SlashCommandDefinition("model", "説明"));
        }

        public void Dispose()
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        private CommandRegistrationService CreateService()
            => new CommandRegistrationService(_discord, _commands, _permissions, _log, _config, () => _culture);

        private void SelectGuilds(params ulong[] ids) => _config.Data.BotSetting.CommandGuildIds = ids.ToList();

        private static async Task SyncAsync(CommandRegistrationService service)
        {
            service.RequestSync();
            await service.WhenIdleAsync();
        }

        [Fact]
        public async Task RequestSync_NotRunning_DoesNothing()
        {
            SelectGuilds(GuildA);
            CommandRegistrationService service = CreateService();

            await SyncAsync(service);

            Assert.Empty(_discord.Calls);
        }

        [Fact]
        public async Task RequestSync_RegistersSelectedAndClearsOthers()
        {
            _discord.SetState(BotConnectionState.Running);
            SelectGuilds(GuildA);

            await SyncAsync(CreateService());

            Assert.Equal(new[] { "reset", "model" }, _discord.RegisteredCommands[GuildA].Select(c => c.Name));
            Assert.Empty(_discord.RegisteredCommands[GuildB]);
            BotLogEntry log = Assert.Single(_log.Entries);
            Assert.Equal(BotLogKind.System, log.Kind);
            Assert.Equal("サーバー「サーバーA」にスラッシュコマンドを登録しました（2 個）。", log.Message);
        }

        [Fact]
        public async Task RequestSync_NoSelection_ClearsAllWithoutLog()
        {
            _discord.SetState(BotConnectionState.Running);

            await SyncAsync(CreateService());

            Assert.Empty(_discord.RegisteredCommands[GuildA]);
            Assert.Empty(_discord.RegisteredCommands[GuildB]);
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task RequestSync_SelectedGuildNotJoined_IsIgnored()
        {
            _discord.SetState(BotConnectionState.Running);
            SelectGuilds(GuildA, 999);

            await SyncAsync(CreateService());

            Assert.Equal(new[] { "Register:1", "Register:2" }, _discord.Calls);
        }

        [Fact]
        public async Task RequestSync_NullSelection_TreatedAsEmpty()
        {
            _discord.SetState(BotConnectionState.Running);
            _config.Data.BotSetting.CommandGuildIds = null!;

            await SyncAsync(CreateService());

            Assert.Empty(_discord.RegisteredCommands[GuildA]);
        }

        [Fact]
        public async Task RequestSync_UsesCurrentCulture()
        {
            _discord.SetState(BotConnectionState.Running);
            _culture = English;
            SelectGuilds(GuildA);

            await SyncAsync(CreateService());

            Assert.Equal(new[] { English }, _commands.DefinitionCultures);
            Assert.Equal("Registered 2 slash command(s) to the server \"サーバーA\".", Assert.Single(_log.Entries).Message);
        }

        [Fact]
        public async Task RequestSync_FailureOnOneGuild_LogsAndContinues()
        {
            _discord.SetState(BotConnectionState.Running);
            SelectGuilds(GuildA, GuildB);
            _discord.OnRegisterCommands = (guildId, _) => guildId == GuildA
                ? throw new DiscordBotException("登録できません")
                : Task.CompletedTask;

            await SyncAsync(CreateService());

            Assert.False(_discord.RegisteredCommands.ContainsKey(GuildA));
            Assert.Equal(2, _discord.RegisteredCommands[GuildB].Count);
            BotLogEntry error = Assert.Single(_log.Entries, e => e.Kind == BotLogKind.Error);
            Assert.Equal("登録できません", error.Message);
            Assert.Equal("サーバーA", error.Location);
        }

        [Fact]
        public async Task RequestSync_StoppedDuringSync_StopsSilently()
        {
            _discord.SetState(BotConnectionState.Running);
            SelectGuilds(GuildA, GuildB);
            _discord.OnRegisterCommands = (_, _) =>
            {
                _discord.SetState(BotConnectionState.Stopped);
                throw new InvalidOperationException("稼働中ではありません");
            };

            await SyncAsync(CreateService());

            Assert.Equal(new[] { "Register:1" }, _discord.Calls);
            Assert.Empty(_log.Entries);
        }

        [Fact]
        public async Task RequestSync_DuringSync_RunsOnceMoreAfterward()
        {
            _discord.SetState(BotConnectionState.Running);
            SelectGuilds(GuildA);
            _discord.Guilds.RemoveAt(1);
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int registerCount = 0;
            _discord.OnRegisterCommands = async (_, _) =>
            {
                if (Interlocked.Increment(ref registerCount) == 1)
                {
                    firstStarted.SetResult();
                    await release.Task;
                }
            };
            CommandRegistrationService service = CreateService();

            service.RequestSync();
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            service.RequestSync();
            service.RequestSync();
            service.RequestSync();
            release.SetResult();
            await service.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Equal(2, registerCount);
        }

        [Fact]
        public async Task CommandPermissionChanged_RequestsSync()
        {
            _discord.SetState(BotConnectionState.Running);
            SelectGuilds(GuildA);
            CommandRegistrationService service = CreateService();

            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = false });
            await service.WhenIdleAsync();

            Assert.Equal(new[] { "Register:1", "Register:2" }, _discord.Calls);
        }

        [Fact]
        public async Task CommandChannelChanged_AfterSync_DoesNotRequestSync()
        {
            // 登録するコマンドが変わらない変更（チャンネル・ロール）では登録し直さない（仕様 7.2.1）
            _discord.SetState(BotConnectionState.Running);
            CommandRegistrationService service = CreateService();
            await SyncAsync(service);
            _discord.Calls.Clear();

            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = true, AllChannels = false });
            await service.WhenIdleAsync();

            Assert.Empty(_discord.Calls);
        }

        [Fact]
        public async Task CommandEnabledChanged_AfterSync_RequestsSync()
        {
            // 定義の一覧（フェイク）が変わったことで、登録するコマンドが変わったとみなす
            _discord.SetState(BotConnectionState.Running);
            CommandRegistrationService service = CreateService();
            await SyncAsync(service);
            _discord.Calls.Clear();
            _commands.Definitions.RemoveAt(0);

            _permissions.SetPermission(FeatureKind.Command, "reset", new FeaturePermission { IsEnabled = false });
            await service.WhenIdleAsync();

            Assert.Equal(new[] { "Register:1", "Register:2" }, _discord.Calls);
        }

        [Fact]
        public async Task ToolPermissionChanged_DoesNotRequestSync()
        {
            _discord.SetState(BotConnectionState.Running);
            CommandRegistrationService service = CreateService();

            _permissions.SetPermission(FeatureKind.Tool, "get_current_time", new FeaturePermission { IsEnabled = false });
            await service.WhenIdleAsync();

            Assert.Empty(_discord.Calls);
        }

        // ── プラグインのコマンドの変化（仕様 7.2.1・7.2.3） ─────────────────────

        [Fact]
        public async Task CommandsChanged_WithNewCommand_RequestsSync()
        {
            _discord.SetState(BotConnectionState.Running);
            CommandRegistrationService service = CreateService();
            await SyncAsync(service);
            _discord.Calls.Clear();
            _commands.Definitions.Add(new SlashCommandDefinition("weather", "天気"));

            _commands.RaiseCommandsChanged();
            await service.WhenIdleAsync();

            Assert.Equal(new[] { "Register:1", "Register:2" }, _discord.Calls);
        }

        [Fact]
        public async Task CommandsChanged_WithChangedOptions_RequestsSync()
        {
            // 名前が同じでも、引数が変わったら登録し直す
            _discord.SetState(BotConnectionState.Running);
            _commands.Definitions.Add(new SlashCommandDefinition("weather", "天気"));
            CommandRegistrationService service = CreateService();
            await SyncAsync(service);
            _discord.Calls.Clear();
            _commands.Definitions[2] = new SlashCommandDefinition("weather", "天気", new[]
            {
                new SlashCommandOptionDefinition("city", "都市", SlashCommandOptionType.String),
            });

            _commands.RaiseCommandsChanged();
            await service.WhenIdleAsync();

            Assert.Equal(new[] { "Register:1", "Register:2" }, _discord.Calls);
        }

        [Fact]
        public async Task CommandsChanged_WithoutChange_DoesNotRequestSync()
        {
            _discord.SetState(BotConnectionState.Running);
            CommandRegistrationService service = CreateService();
            await SyncAsync(service);
            _discord.Calls.Clear();

            _commands.RaiseCommandsChanged();
            await service.WhenIdleAsync();

            Assert.Empty(_discord.Calls);
        }

        [Fact]
        public void GetFingerprint_DiffersByNameDescriptionAndOptions()
        {
            string a = CommandRegistrationService.GetFingerprint(new[] { new SlashCommandDefinition("a", "説明") });
            Assert.Equal(a, CommandRegistrationService.GetFingerprint(new[] { new SlashCommandDefinition("a", "説明") }));
            Assert.NotEqual(a, CommandRegistrationService.GetFingerprint(new[] { new SlashCommandDefinition("b", "説明") }));
            Assert.NotEqual(a, CommandRegistrationService.GetFingerprint(new[] { new SlashCommandDefinition("a", "別の説明") }));
            Assert.NotEqual(a, CommandRegistrationService.GetFingerprint(new[]
            {
                new SlashCommandDefinition("a", "説明", new[] { new SlashCommandOptionDefinition("x", "x", SlashCommandOptionType.Integer) }),
            }));
        }
    }
}
