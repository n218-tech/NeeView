using System.Text.Json;
using Xunit;

namespace NeeView.UnitTest
{
    public class BookFingerprintTest
    {
        [Fact]
        public void ExtensionChangeMatchesTest()
        {
            var before = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "002.png", "003.jpg" });
            var after = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp", "002.bpg", "003.webp" });

            Assert.NotNull(before);
            Assert.NotNull(after);
            Assert.Equal(before!.Fingerprint, after!.Fingerprint);
            Assert.Equal(3, after.PageCount);
        }

        [Fact]
        public void OrderDoesNotMatterTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "b/002.jpg", "a/001.jpg" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "a/001.jpg", "b/002.jpg" });

            Assert.Equal(a!.Fingerprint, b!.Fingerprint);
        }

        [Fact]
        public void DifferentPageCountDiffersTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "002.jpg" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "002.jpg", "003.jpg" });

            Assert.NotEqual(a!.Fingerprint, b!.Fingerprint);
            Assert.NotEqual(a.PageCount, b.PageCount);
        }

        [Fact]
        public void DifferentNamesDifferTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "002.jpg" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "003.jpg" });

            Assert.NotEqual(a!.Fingerprint, b!.Fingerprint);
        }

        [Fact]
        public void NonImageEntriesAreIgnoredTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "readme.txt", "Thumbs.db" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp" });

            Assert.Equal(a!.Fingerprint, b!.Fingerprint);
            Assert.Equal(1, a.PageCount);
        }

        [Fact]
        public void RootFolderWrapperIsIgnoredTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "Title/001.jpg", "Title/002.jpg" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp", "002.webp" });

            Assert.Equal(a!.Fingerprint, b!.Fingerprint);
        }

        [Fact]
        public void FolderStructureIsKeptTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "a/001.jpg", "b/001.jpg" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "a/001.jpg", "a/002.jpg" });

            Assert.NotEqual(a!.Fingerprint, b!.Fingerprint);
        }

        [Fact]
        public void NoImagesReturnsNullTest()
        {
            Assert.Null(BookFingerprint.ComputeFromEntryNames(new[] { "readme.txt" }));
            Assert.Null(BookFingerprint.ComputeFromEntryNames(Array.Empty<string>()));
        }

        [Theory]
        [InlineData(@"C:\Books\Title.zip", "title")]
        [InlineData(@"D:\Moved\TITLE.rar", "title")]
        [InlineData("/home/user/Ｔｉｔｌｅ.cbz", "title")]
        [InlineData(@"C:\Books\Title  Vol.1.zip", "title vol.1")]
        [InlineData(@"C:\Books\Title", "title")]
        public void BookStemNormalizationTest(string path, string expected)
        {
            Assert.Equal(expected, BookFingerprint.GetBookStem(path));
        }

        [Fact]
        public void EntryNormalizationTest()
        {
            var a = BookFingerprint.ComputeFromEntryNames(new[] { "００１.JPG", " 002 .png" });
            var b = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp", "002.bpg" });

            // "002 " の末尾空白は正規化で吸収される
            Assert.Equal(a!.Fingerprint, b!.Fingerprint);
        }

        [Fact]
        public void EvaluateMatchTest()
        {
            var target = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp", "002.webp" });
            var candidates = new (string?, int, bool)[] { (target!.Fingerprint, target.PageCount, false) };

            Assert.True(BookFingerprint.Evaluate(target, candidates));
        }

        [Fact]
        public void EvaluateMismatchTest()
        {
            var target = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp", "002.webp" });
            var other = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg", "003.jpg" });
            var candidates = new (string?, int, bool)[] { (other!.Fingerprint, other.PageCount, true) };

            Assert.False(BookFingerprint.Evaluate(target, candidates));
        }

        [Fact]
        public void EvaluateLegacyMissingOldFileIsReadTest()
        {
            var target = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp" });
            var candidates = new (string?, int, bool)[] { (null, 0, false) };

            Assert.True(BookFingerprint.Evaluate(target, candidates));
        }

        [Fact]
        public void EvaluateLegacyExistingOldFileIsPendingTest()
        {
            var target = BookFingerprint.ComputeFromEntryNames(new[] { "001.webp" });
            var candidates = new (string?, int, bool)[] { (null, 0, true) };

            Assert.Null(BookFingerprint.Evaluate(target, candidates));
        }

        [Fact]
        public void EvaluateBrokenTargetIsUnreadTest()
        {
            var other = BookFingerprint.ComputeFromEntryNames(new[] { "001.jpg" });
            var candidates = new (string?, int, bool)[] { (other!.Fingerprint, other.PageCount, true) };

            Assert.False(BookFingerprint.Evaluate(null, candidates));
        }

        [Fact]
        public void EvaluateNoCandidatesTest()
        {
            Assert.False(BookFingerprint.Evaluate(null, Array.Empty<(string?, int, bool)>()));
        }

        [Fact]
        public void LegacyHistoryMementoJsonTest()
        {
            // 旧形式(Fingerprint/PageCountなし)が読めること
            var json = """{"Path":"C:\\Books\\Title.zip","LastAccessTime":"2026-12-01T00:00:00"}""";
            var memento = JsonSerializer.Deserialize<BookHistoryMemento>(json);

            Assert.NotNull(memento);
            Assert.Null(memento!.Fingerprint);
            Assert.Equal(0, memento.PageCount);
        }

        [Fact]
        public void HistoryMementoRoundTripTest()
        {
            var memento = new BookHistoryMemento
            {
                Path = @"C:\Books\Title.zip",
                Fingerprint = "abc123",
                PageCount = 42,
            };
            var json = JsonSerializer.Serialize(memento);
            var restored = JsonSerializer.Deserialize<BookHistoryMemento>(json);

            Assert.Equal("abc123", restored!.Fingerprint);
            Assert.Equal(42, restored.PageCount);
        }
    }
}
