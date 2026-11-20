using System.IO;
using DiscordLLMChatBotTests.Fakes;
using ExampleNotes;

namespace DiscordLLMChatBotTests.Samples.ExampleNotes
{
    /// <summary>
    /// サンプルのプラグイン「メモ帳」（samples/plugins/example.notes）の、メモの保存のテスト。
    /// </summary>
    public sealed class NoteStoreTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "NoteStoreTests_" + Guid.NewGuid().ToString("N"));
        private readonly FakeTimeProvider _time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 10, 30, 0, TimeSpan.FromHours(9)));

        private string FilePath => Path.Combine(_directory, "sub", "notes.json");

        public void Dispose()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        private NoteStore Create(int maxNotes = 10) => new NoteStore(FilePath, maxNotes, _time);

        [Fact]
        public void GetAll_NoFile_Empty()
        {
            Assert.Empty(Create().GetAll());
            Assert.False(File.Exists(FilePath));
        }

        [Fact]
        public void Add_SavesTrimmedTextWithIdAndTime()
        {
            NoteStore store = Create();

            Note first = store.Add("  牛乳を買う  ");
            Note second = store.Add("会議は15時");

            Assert.Equal(new Note(1, "牛乳を買う", _time.GetLocalNow()), first);
            Assert.Equal(2, second.Id);
            Assert.Equal(new[] { first, second }, store.GetAll());
            Assert.True(File.Exists(FilePath));
        }

        [Fact]
        public void Add_PersistsAcrossInstances()
        {
            Create().Add("牛乳を買う");

            NoteStore reopened = Create();

            Assert.Equal("牛乳を買う", Assert.Single(reopened.GetAll()).Text);
            Assert.Equal(2, reopened.Add("次").Id);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Add_EmptyText_Throws(string text)
        {
            NoteException ex = Assert.Throws<NoteException>(() => Create().Add(text));

            Assert.Equal("メモの本文が空です。", ex.Message);
        }

        [Fact]
        public void Add_TooLong_Throws()
        {
            NoteStore store = Create();
            store.Add(new string('あ', NoteStore.MaxTextLength));

            NoteException ex = Assert.Throws<NoteException>(() => store.Add(new string('あ', NoteStore.MaxTextLength + 1)));

            Assert.Equal("メモの本文は 500 文字以内にしてください。", ex.Message);
        }

        [Fact]
        public void Add_OverMaxNotes_Throws()
        {
            NoteStore store = Create(maxNotes: 2);
            store.Add("1");
            store.Add("2");

            NoteException ex = Assert.Throws<NoteException>(() => store.Add("3"));

            Assert.Equal("メモは 2 件までです。不要なメモを削除してください。", ex.Message);
            Assert.Equal(2, store.GetAll().Count);
        }

        [Fact]
        public void Constructor_MaxNotesBelowOne_UsesOne()
        {
            Assert.Equal(1, Create(maxNotes: 0).MaxNotes);
        }

        [Fact]
        public void Delete_RemovesNoteAndDoesNotReuseId()
        {
            NoteStore store = Create();
            store.Add("1");
            store.Add("2");

            Note deleted = store.Delete(2);
            Note added = store.Add("3");

            Assert.Equal("2", deleted.Text);
            Assert.Equal(3, added.Id);
            Assert.Equal(new[] { 1, 3 }, store.GetAll().Select(n => n.Id));
        }

        [Fact]
        public void Delete_Missing_Throws()
        {
            NoteStore store = Create();
            store.Add("1");

            NoteException ex = Assert.Throws<NoteException>(() => store.Delete(9));

            Assert.Equal("メモ #9 は見つかりません。", ex.Message);
            Assert.Single(store.GetAll());
        }

        [Fact]
        public async Task Add_Concurrently_AllSaved()
        {
            NoteStore store = Create(maxNotes: 100);

            await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() => store.Add("メモ" + i), TestContext.Current.CancellationToken)));

            Assert.Equal(Enumerable.Range(1, 20), store.GetAll().Select(n => n.Id).Order());
        }
    }
}
