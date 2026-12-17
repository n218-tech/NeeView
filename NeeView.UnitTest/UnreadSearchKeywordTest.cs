using Xunit;

namespace NeeView.UnitTest
{
    public class UnreadSearchKeywordTest
    {
        [Theory]
        [InlineData("/unread", true)]
        [InlineData("ABC /UNREAD", true)]
        [InlineData("/unread ABC", true)]
        [InlineData("ABC/unread", false)]
        [InlineData("/unreadABC", false)]
        [InlineData("ABC", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void ContainsTest(string? keyword, bool expected)
        {
            Assert.Equal(expected, UnreadSearchKeyword.Contains(keyword));
        }

        [Theory]
        [InlineData(null, "/unread")]
        [InlineData("", "/unread")]
        [InlineData("ABC", "ABC /unread")]
        [InlineData("ABC /unread", "ABC /unread")]
        public void AddTest(string? keyword, string expected)
        {
            Assert.Equal(expected, UnreadSearchKeyword.Add(keyword));
        }

        [Theory]
        [InlineData(null, "")]
        [InlineData("/unread", "")]
        [InlineData("ABC /unread DEF", "ABC DEF")]
        [InlineData("/unread ABC", "ABC")]
        [InlineData("ABC", "ABC")]
        public void RemoveTest(string? keyword, string expected)
        {
            Assert.Equal(expected, UnreadSearchKeyword.Remove(keyword));
        }

        [Fact]
        public void BookSearchProfileHasUnreadAliasTest()
        {
            var profile = new BookSearchProfile();

            Assert.Equal(new[] { "/p.history", "/m.eq", "false" }, profile.Alias["/unread"]);
        }
    }
}
