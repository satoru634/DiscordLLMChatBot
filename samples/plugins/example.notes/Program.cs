// サンプルのプラグイン「メモ帳」（C# 版）。
// MCP の C# SDK（ModelContextProtocol）で書いた、標準入出力で通信する MCP サーバー。
// dotnet publish の出力フォルダーを DiscordLLMChatBot の plugins フォルダーに置き、「プラグイン」画面で有効にして使う。
//
// - ツール: add_note（メモを追加）・list_notes（一覧）・delete_note（削除）
// - プロンプト: secretary（引数なし。プリセット「メモ帳: secretary」になる）
// - 設定（plugin.json の settings）: 環境変数 NOTES_FILE・MAX_NOTES・SHOW_CREATED_AT で受け取る
using System.Globalization;
using System.Text;
using ExampleNotes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// 標準出力は MCP の通信に使う。Console.WriteLine などで標準出力に書いてはいけない。
// 本体は標準エラーを UTF-8 として読む（異常終了したときの詳細に、最後の 10 行が記録される）。
Console.OutputEncoding = Encoding.UTF8;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// ログはすべて標準エラーに出す（既定のままだと標準出力に出てしまい、通信が壊れる）
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

// 設定は起動するときに環境変数で渡される（ホストの構成に環境変数が含まれるため、IConfiguration で読める）。
// 作業フォルダーはプラグインのフォルダーになるため、相対パスはプラグインのフォルダーから。
string notesFile = builder.Configuration["NOTES_FILE"] is { Length: > 0 } file ? file : "notes.json";
int maxNotes = double.TryParse(builder.Configuration["MAX_NOTES"], NumberStyles.Float, CultureInfo.InvariantCulture, out double max)
    ? (int)Math.Clamp(max, 1, 1000)
    : 50;
bool showCreatedAt = string.Equals(builder.Configuration["SHOW_CREATED_AT"], "true", StringComparison.OrdinalIgnoreCase);

builder.Services.AddSingleton(new NoteStore(notesFile, maxNotes));
builder.Services.AddSingleton(new NoteOptions(showCreatedAt));
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<NoteTools>()
    .WithPrompts<NotePrompts>();

await builder.Build().RunAsync();
