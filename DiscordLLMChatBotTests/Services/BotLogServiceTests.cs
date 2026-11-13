using System.IO;
using System.Text;
using System.Text.Json;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Services;
using DiscordLLMChatBotTests.Fakes;

namespace DiscordLLMChatBotTests.Services
{
    public class BotLogServiceTests : IDisposable
    {
        private static readonly TimeSpan Jst = TimeSpan.FromHours(9);

        private readonly string _logDir;
        private readonly FakeTimeProvider _time;
        private readonly BotLogService _service;

        public BotLogServiceTests()
        {
            _logDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "logs");
            _time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 8, 12, 34, 56, Jst));
            _service = new BotLogService(_logDir, _time);
        }

        public void Dispose()
        {
            string root = Path.GetDirectoryName(_logDir)!;
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }

        private string FilePath(string date) => Path.Combine(_logDir, date + ".jsonl");

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        // ── WriteAsync ─────────────────────────────────────────────────────

        [Fact]
        public async Task WriteAsync_CreatesDirectoryAndDailyFile()
        {
            await _service.WriteAsync(BotLogKind.System, "ボットを起動しました。");

            Assert.True(File.Exists(FilePath("2026-10-08")));
        }

        [Fact]
        public async Task WriteAsync_ReturnsEntryWithLocalTimestamp()
        {
            BotLogEntry entry = await _service.WriteAsync(
                BotLogKind.Received, "こんにちは", location: "テストサーバー#general", author: "たろう");

            Assert.Equal(new DateTimeOffset(2026, 10, 8, 12, 34, 56, Jst), entry.Timestamp);
            Assert.Equal(Jst, entry.Timestamp.Offset);
            Assert.Equal(BotLogKind.Received, entry.Kind);
            Assert.Equal("こんにちは", entry.Message);
            Assert.Equal("テストサーバー#general", entry.Location);
            Assert.Equal("たろう", entry.Author);
        }

        [Fact]
        public async Task WriteAsync_WritesOneLineOfJsonWithoutEscapingJapanese()
        {
            await _service.WriteAsync(BotLogKind.Response, "元気です！\n2 行目", location: "DM", model: "gemma3:12b");

            byte[] bytes = await File.ReadAllBytesAsync(FilePath("2026-10-08"), Ct);
            string text = Encoding.UTF8.GetString(bytes);

            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM が付いている");
            Assert.EndsWith("\n", text);
            Assert.Single(text.TrimEnd('\n').Split('\n'));
            Assert.Contains("元気です！", text);
            Assert.DoesNotContain("\\u", text);

            using JsonDocument json = JsonDocument.Parse(text);
            JsonElement root = json.RootElement;
            Assert.Equal("Response", root.GetProperty("kind").GetString());
            Assert.Equal("元気です！\n2 行目", root.GetProperty("message").GetString());
            Assert.Equal("DM", root.GetProperty("location").GetString());
            Assert.Equal("gemma3:12b", root.GetProperty("model").GetString());
            Assert.Equal("2026-10-08T12:34:56+09:00", root.GetProperty("timestamp").GetString());
            Assert.False(root.TryGetProperty("author", out _), "null の項目が出力されている");
            Assert.False(root.TryGetProperty("errorDetail", out _), "null の項目が出力されている");
        }

        [Fact]
        public async Task WriteAsync_AppendsToSameFileOnSameDay()
        {
            await _service.WriteAsync(BotLogKind.Received, "1 件目");
            _time.Advance(TimeSpan.FromHours(1));
            await _service.WriteAsync(BotLogKind.Response, "2 件目");

            string[] lines = File.ReadAllLines(FilePath("2026-10-08"));
            Assert.Equal(2, lines.Length);
        }

        [Fact]
        public async Task WriteAsync_UsesLocalDateForFileName()
        {
            // UTC では 10/8 の 15:30 だが、日本時間では 10/9 の 0:30
            _time.UtcNow = new DateTimeOffset(2026, 10, 8, 15, 30, 0, TimeSpan.Zero);

            await _service.WriteAsync(BotLogKind.System, "日付の境目");

            Assert.True(File.Exists(FilePath("2026-10-09")));
            Assert.False(File.Exists(FilePath("2026-10-08")));
        }

        [Fact]
        public async Task WriteAsync_RaisesEntryWritten()
        {
            List<BotLogEntry> raised = new List<BotLogEntry>();
            _service.EntryWritten += (_, e) => raised.Add(e);

            BotLogEntry entry = await _service.WriteAsync(BotLogKind.Error, "失敗しました", errorDetail: "System.Exception: x");

            Assert.Equal(new[] { entry }, raised);
        }

        [Fact]
        public async Task WriteAsync_ConcurrentWrites_AllLinesAreValid()
        {
            await Task.WhenAll(Enumerable.Range(0, 100).Select(i =>
                Task.Run(() => _service.WriteAsync(BotLogKind.Received, $"メッセージ {i}", location: $"サーバー#ch{i % 5}"), Ct)));

            IReadOnlyList<BotLogEntry> entries = await _service.ReadAsync(new DateOnly(2026, 10, 8), Ct);
            Assert.Equal(100, entries.Count);
            Assert.Equal(100, File.ReadAllLines(FilePath("2026-10-08")).Length);
            Assert.Equal(
                Enumerable.Range(0, 100).Select(i => $"メッセージ {i}").OrderBy(s => s),
                entries.Select(e => e.Message).OrderBy(s => s));
        }

        [Fact]
        public async Task WriteAsync_Tool_WritesToolInfoAsNestedObject()
        {
            BotLogToolInfo tool = new BotLogToolInfo("get_weather", ToolCaller.Llm, """{"city":"東京"}""", true, 12);

            BotLogEntry entry = await _service.WriteAsync(
                BotLogKind.Tool, "ツール「get_weather」を実行しました。", "サーバー#general", "たろう", tool: tool);

            Assert.Equal(tool, entry.Tool);
            string text = await File.ReadAllTextAsync(FilePath("2026-10-08"), Ct);
            Assert.Single(text.TrimEnd('\n').Split('\n'));
            Assert.Contains("東京", text);
            using JsonDocument json = JsonDocument.Parse(text);
            JsonElement root = json.RootElement;
            Assert.Equal("Tool", root.GetProperty("kind").GetString());
            JsonElement saved = root.GetProperty("tool");
            Assert.Equal("get_weather", saved.GetProperty("name").GetString());
            Assert.Equal("Llm", saved.GetProperty("caller").GetString());
            Assert.Equal("""{"city":"東京"}""", saved.GetProperty("arguments").GetString());
            Assert.True(saved.GetProperty("succeeded").GetBoolean());
            Assert.Equal(12, saved.GetProperty("durationMs").GetInt64());
        }

        [Fact]
        public async Task WriteAsync_WithoutTool_DoesNotWriteToolProperty()
        {
            BotLogEntry entry = await _service.WriteAsync(BotLogKind.Received, "こんにちは");

            Assert.Null(entry.Tool);
            using JsonDocument json = JsonDocument.Parse(await File.ReadAllTextAsync(FilePath("2026-10-08"), Ct));
            Assert.False(json.RootElement.TryGetProperty("tool", out _), "null の項目が出力されている");
        }

        // ── ReadAsync ──────────────────────────────────────────────────────

        [Fact]
        public async Task ReadAsync_Tool_RoundTrip()
        {
            BotLogToolInfo tool = new BotLogToolInfo("slow_tool", ToolCaller.Command, "{}", false, 30001);
            BotLogEntry written = await _service.WriteAsync(
                BotLogKind.Tool, "ツール「slow_tool」の実行に失敗しました。", "DM", "たろう", errorDetail: "System.Exception: x", tool: tool);

            BotLogEntry read = Assert.Single(await _service.ReadAsync(new DateOnly(2026, 10, 8), Ct));

            Assert.Equal(written, read);
        }

        [Fact]
        public async Task ReadAsync_OldEntryWithoutTool_ReadsAsNull()
        {
            Directory.CreateDirectory(_logDir);
            await File.WriteAllTextAsync(
                FilePath("2026-10-08"),
                "{\"timestamp\":\"2026-10-08T12:00:00+09:00\",\"kind\":\"Response\",\"message\":\"以前のログ\",\"model\":\"gemma3:12b\"}\n",
                Ct);

            BotLogEntry read = Assert.Single(await _service.ReadAsync(new DateOnly(2026, 10, 8), Ct));

            Assert.Equal("以前のログ", read.Message);
            Assert.Null(read.Tool);
        }

        [Fact]
        public async Task ReadAsync_RoundTrip_ReturnsEntriesInWrittenOrder()
        {
            BotLogEntry first = await _service.WriteAsync(BotLogKind.Received, "こんにちは", "サーバー#general", "たろう");
            _time.Advance(TimeSpan.FromSeconds(5));
            BotLogEntry second = await _service.WriteAsync(BotLogKind.Response, "こんにちは！", "サーバー#general", model: "gemma3:12b");
            _time.Advance(TimeSpan.FromSeconds(5));
            BotLogEntry third = await _service.WriteAsync(BotLogKind.Error, "失敗", errorDetail: "OllamaLib.OllamaException: x");

            IReadOnlyList<BotLogEntry> entries = await _service.ReadAsync(new DateOnly(2026, 10, 8), Ct);

            Assert.Equal(new[] { first, second, third }, entries);
        }

        [Fact]
        public async Task ReadAsync_FileNotExists_ReturnsEmpty()
        {
            Assert.Empty(await _service.ReadAsync(new DateOnly(2026, 1, 1), Ct));
        }

        [Fact]
        public async Task ReadAsync_SkipsBlankAndInvalidLines()
        {
            await _service.WriteAsync(BotLogKind.System, "正常 1");
            await File.AppendAllTextAsync(FilePath("2026-10-08"), "\n{壊れた行\n{\"kind\":\"System\"}\n", Ct);
            await _service.WriteAsync(BotLogKind.System, "正常 2");

            IReadOnlyList<BotLogEntry> entries = await _service.ReadAsync(new DateOnly(2026, 10, 8), Ct);

            Assert.Equal(new[] { "正常 1", "正常 2" }, entries.Select(e => e.Message));
        }

        [Fact]
        public async Task ReadAsync_TruncatedLastLine_IsSkipped()
        {
            await _service.WriteAsync(BotLogKind.System, "正常");
            await File.AppendAllTextAsync(FilePath("2026-10-08"), "{\"timestamp\":\"2026-10-08T12:35:00+09:00\",\"kind\":\"Rec", Ct);

            IReadOnlyList<BotLogEntry> entries = await _service.ReadAsync(new DateOnly(2026, 10, 8), Ct);

            Assert.Equal(new[] { "正常" }, entries.Select(e => e.Message));
        }

        // ── GetAvailableDates ──────────────────────────────────────────────

        [Fact]
        public void GetAvailableDates_DirectoryNotExists_ReturnsEmpty()
        {
            Assert.Empty(_service.GetAvailableDates());
        }

        [Fact]
        public void GetAvailableDates_ReturnsValidDatesNewestFirst()
        {
            Directory.CreateDirectory(_logDir);
            foreach (string name in new[] { "2026-10-01.jsonl", "2026-10-08.jsonl", "2026-09-30.jsonl", "2026-13-01.jsonl", "memo.jsonl", "2026-10-05.txt", "2026-10-05.jsonl.bak" })
            {
                File.WriteAllText(Path.Combine(_logDir, name), string.Empty);
            }

            IReadOnlyList<DateOnly> dates = _service.GetAvailableDates();

            Assert.Equal(new[] { new DateOnly(2026, 10, 8), new DateOnly(2026, 10, 1), new DateOnly(2026, 9, 30) }, dates);
        }

        // ── DeleteExpiredLogs ──────────────────────────────────────────────

        [Fact]
        public void DeleteExpiredLogs_DeletesOnlyFilesOlderThanRetention()
        {
            // 今日は 2026-10-08。保持日数 30 日なら 9/8 は残し、9/7 以前を削除する（仕様 4.3）
            Directory.CreateDirectory(_logDir);
            foreach (string name in new[] { "2026-10-08", "2026-09-08", "2026-09-07", "2026-08-01", "2025-12-31" })
            {
                File.WriteAllText(FilePath(name), string.Empty);
            }

            int deleted = _service.DeleteExpiredLogs(30);

            Assert.Equal(3, deleted);
            Assert.Equal(new[] { new DateOnly(2026, 10, 8), new DateOnly(2026, 9, 8) }, _service.GetAvailableDates());
        }

        [Fact]
        public void DeleteExpiredLogs_IgnoresFilesWithOtherNames()
        {
            Directory.CreateDirectory(_logDir);
            string other = Path.Combine(_logDir, "memo.jsonl");
            string oldText = Path.Combine(_logDir, "2020-01-01.txt");
            File.WriteAllText(other, string.Empty);
            File.WriteAllText(oldText, string.Empty);

            int deleted = _service.DeleteExpiredLogs(1);

            Assert.Equal(0, deleted);
            Assert.True(File.Exists(other));
            Assert.True(File.Exists(oldText));
        }

        [Fact]
        public void DeleteExpiredLogs_DirectoryNotExists_ReturnsZero()
        {
            Assert.Equal(0, _service.DeleteExpiredLogs(30));
        }

        [Fact]
        public void DeleteExpiredLogs_RetentionOne_KeepsYesterday()
        {
            Directory.CreateDirectory(_logDir);
            File.WriteAllText(FilePath("2026-10-07"), string.Empty);
            File.WriteAllText(FilePath("2026-10-06"), string.Empty);

            Assert.Equal(1, _service.DeleteExpiredLogs(1));
            Assert.Equal(new[] { new DateOnly(2026, 10, 7) }, _service.GetAvailableDates());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(366)]
        [InlineData(-1)]
        public void DeleteExpiredLogs_OutOfRange_Throws(int retentionDays)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _service.DeleteExpiredLogs(retentionDays));
        }

        // ── FormatException ────────────────────────────────────────────────

        [Fact]
        public void FormatException_SingleException_TypeAndMessage()
        {
            Assert.Equal(
                "System.InvalidOperationException: 失敗しました",
                BotLogService.FormatException(new InvalidOperationException("失敗しました")));
        }

        [Fact]
        public void FormatException_WithInnerException_IncludesChain()
        {
            Exception ex = new IOException("外側", new UnauthorizedAccessException("内側"));

            Assert.Equal(
                "System.IO.IOException: 外側 ---> System.UnauthorizedAccessException: 内側",
                BotLogService.FormatException(ex));
        }
    }
}
