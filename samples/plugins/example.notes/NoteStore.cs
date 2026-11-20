using System.Text.Encodings.Web;
using System.Text.Json;

namespace ExampleNotes
{
    /// <summary>メモ 1 件。</summary>
    /// <param name="Id">番号（1 から順に振る。削除しても使い回さない）</param>
    /// <param name="Text">本文</param>
    /// <param name="CreatedAt">追加した日時</param>
    public sealed record Note(int Id, string Text, DateTimeOffset CreatedAt);

    /// <summary>
    /// メモを JSON ファイルに保存する。
    /// MCP のツールは同時に呼ばれることがあるため、読み書きはロックで 1 つずつ行う。
    /// </summary>
    public sealed class NoteStore
    {
        /// <summary>メモ 1 件の本文の最大の長さ。</summary>
        public const int MaxTextLength = 500;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private readonly object _lock = new object();
        private readonly TimeProvider _timeProvider;

        /// <param name="filePath">保存するファイル</param>
        /// <param name="maxNotes">保存できるメモの数</param>
        /// <param name="timeProvider">現在時刻（null の場合は TimeProvider.System）</param>
        public NoteStore(string filePath, int maxNotes, TimeProvider? timeProvider = null)
        {
            FilePath = Path.GetFullPath(filePath);
            MaxNotes = Math.Max(1, maxNotes);
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        /// <summary>保存するファイル。</summary>
        public string FilePath { get; }

        /// <summary>保存できるメモの数。</summary>
        public int MaxNotes { get; }

        /// <summary>メモを追加する。</summary>
        /// <exception cref="NoteException">本文が空・長すぎる、またはメモの数が上限に達している</exception>
        public Note Add(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0)
            {
                throw new NoteException("メモの本文が空です。");
            }

            if (text.Length > MaxTextLength)
            {
                throw new NoteException($"メモの本文は {MaxTextLength} 文字以内にしてください。");
            }

            lock (_lock)
            {
                NoteFile file = Load();
                if (file.Notes.Count >= MaxNotes)
                {
                    throw new NoteException($"メモは {MaxNotes} 件までです。不要なメモを削除してください。");
                }

                Note note = new Note(file.NextId, text, _timeProvider.GetLocalNow());
                file.Notes.Add(note);
                file.NextId++;
                Save(file);
                return note;
            }
        }

        /// <summary>メモの一覧（追加した順）。</summary>
        public IReadOnlyList<Note> GetAll()
        {
            lock (_lock)
            {
                return Load().Notes.ToList();
            }
        }

        /// <summary>メモを削除する。</summary>
        /// <returns>削除したメモ</returns>
        /// <exception cref="NoteException">その番号のメモがない</exception>
        public Note Delete(int id)
        {
            lock (_lock)
            {
                NoteFile file = Load();
                Note note = file.Notes.FirstOrDefault(n => n.Id == id)
                    ?? throw new NoteException($"メモ #{id} は見つかりません。");
                file.Notes.Remove(note);
                Save(file);
                return note;
            }
        }

        private NoteFile Load()
        {
            if (!File.Exists(FilePath))
            {
                return new NoteFile();
            }

            NoteFile? file = JsonSerializer.Deserialize<NoteFile>(File.ReadAllText(FilePath), JsonOptions);
            return file ?? new NoteFile();
        }

        private void Save(NoteFile file)
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // 書き込みの途中で終了してもファイルが壊れないよう、一時ファイルに書いてから置き換える
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(file, JsonOptions));
            File.Move(temporary, FilePath, overwrite: true);
        }

        /// <summary>保存するファイルの中身。</summary>
        private sealed class NoteFile
        {
            public int NextId { get; set; } = 1;

            public List<Note> Notes { get; set; } = new List<Note>();
        }
    }

    /// <summary>メモの操作が受け付けられないときの例外（メッセージは、そのまま利用者・LLM に返す）。</summary>
    public sealed class NoteException : Exception
    {
        public NoteException(string message)
            : base(message)
        {
        }
    }
}
