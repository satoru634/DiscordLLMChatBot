using System.ComponentModel;
using System.Globalization;
using System.Text;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace ExampleNotes
{
    /// <summary>
    /// メモのツール。[McpServerTool] を付けたメソッドが MCP のツールになる（Program.cs の WithTools&lt;NoteTools&gt;）。
    /// メソッドの [Description] がツールの説明に、引数の型と [Description] が JSON Schema（inputSchema）になる。
    /// </summary>
    [McpServerToolType]
    public sealed class NoteTools
    {
        private readonly NoteStore _store;
        private readonly NoteOptions _options;

        public NoteTools(NoteStore store, NoteOptions options)
        {
            _store = store;
            _options = options;
        }

        [McpServerTool(Name = "add_note")]
        [Description("メモを追加します。利用者に、覚えておいて・メモして、と頼まれたときに使います。")]
        public CallToolResult AddNote(
            [Description("メモの本文（500 文字以内）")] string text)
        {
            try
            {
                Note note = _store.Add(text);
                return Success($"メモ #{note.Id} を追加しました。");
            }
            catch (NoteException ex)
            {
                return Failure(ex.Message);
            }
        }

        [McpServerTool(Name = "list_notes")]
        [Description("保存しているメモの一覧（番号と本文）を返します。メモの内容を確かめるとき、削除するメモの番号を調べるときに使います。")]
        public CallToolResult ListNotes()
        {
            IReadOnlyList<Note> notes = _store.GetAll();
            if (notes.Count == 0)
            {
                return Success("メモはありません。");
            }

            StringBuilder text = new StringBuilder();
            foreach (Note note in notes)
            {
                text.Append('#').Append(note.Id);
                if (_options.ShowCreatedAt)
                {
                    text.Append("（").Append(note.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append("）");
                }

                text.Append(": ").AppendLine(note.Text);
            }

            return Success(text.ToString().TrimEnd());
        }

        [McpServerTool(Name = "delete_note")]
        [Description("指定した番号のメモを削除します。番号は list_notes で調べます。")]
        public CallToolResult DeleteNote(
            [Description("削除するメモの番号")] int id)
        {
            try
            {
                Note note = _store.Delete(id);
                return Success($"メモ #{note.Id}（{note.Text}）を削除しました。");
            }
            catch (NoteException ex)
            {
                return Failure(ex.Message);
            }
        }

        /// <summary>成功の結果（テキスト 1 つ）。</summary>
        private static CallToolResult Success(string text) => new CallToolResult
        {
            Content = [new TextContentBlock { Text = text }],
        };

        /// <summary>
        /// 失敗の結果。isError を true にすると、本体は失敗として扱い、本文をそのまま LLM（またはコマンドの返信）に渡す。
        /// McpException を投げても、そのメッセージを本文にした失敗になる。それ以外の例外は、本文が決まった英語の文言になる。
        /// </summary>
        private static CallToolResult Failure(string text) => new CallToolResult
        {
            Content = [new TextContentBlock { Text = text }],
            IsError = true,
        };
    }

    /// <summary>
    /// メモのプロンプト。[McpServerPrompt] を付けたメソッドが MCP のプロンプトになる（Program.cs の WithPrompts&lt;NotePrompts&gt;）。
    /// 引数のないプロンプトは、本体の読み取り専用のプリセット（システムプロンプト）になる。
    /// </summary>
    [McpServerPromptType]
    public sealed class NotePrompts
    {
        [McpServerPrompt(Name = "secretary")]
        [Description("メモを管理する秘書として振る舞う。")]
        public static string Secretary() =>
            "あなたは几帳面な秘書です。丁寧な言葉で、簡潔に答えてください。"
            + "覚えておくように頼まれたことは、ツール add_note でメモに追加してください。"
            + "メモの内容を聞かれたら、ツール list_notes で確かめてから答えてください。";
    }

    /// <summary>メモの表示の設定（plugin.json の settings から、環境変数で受け取る）。</summary>
    /// <param name="ShowCreatedAt">一覧に追加した日時を表示するかどうか</param>
    public sealed record NoteOptions(bool ShowCreatedAt);
}
