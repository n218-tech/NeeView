using NeeLaboratory.IO.Search;
using System.Text.RegularExpressions;

namespace NeeView
{
    public class BookSearchProfile : SearchProfile
    {
        public BookSearchProfile()
        {
            Options.Add(BookSearchPropertyProfiles.IsBookmark);
            Options.Add(BookSearchPropertyProfiles.IsHistory);

            Alias.Add("/bookmark", new() { "/p.bookmark", "/m.eq", "true" });
            Alias.Add("/history", new() { "/p.history", "/m.eq", "true" });
            Alias.Add("/read", new() { "/p.history", "/m.eq", "true" });
            Alias.Add(UnreadSearchKeyword.Option, new() { "/p.history", "/m.eq", "false" });
        }
    }

    public static class BookSearchPropertyProfiles
    {
        public static SearchPropertyProfile IsBookmark { get; } = new SearchPropertyProfile("bookmark", BooleanSearchValue.Default);
        public static SearchPropertyProfile IsHistory { get; } = new SearchPropertyProfile("history", BooleanSearchValue.Default);
    }


    /// <summary>
    /// 未読（履歴に残っていないブック）のみを抽出する検索オプションのキーワード操作
    /// </summary>
    public static class UnreadSearchKeyword
    {
        public const string Option = "/unread";

        private static readonly Regex _optionRegex = new(@"(?<!\S)/unread(?!\S)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool Contains(string? keyword)
        {
            return !string.IsNullOrEmpty(keyword) && _optionRegex.IsMatch(keyword);
        }

        public static string Add(string? keyword)
        {
            if (Contains(keyword))
            {
                return keyword!.Trim();
            }

            return string.IsNullOrWhiteSpace(keyword) ? Option : $"{keyword.Trim()} {Option}";
        }

        public static string Remove(string? keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return "";
            }

            var result = _optionRegex.Replace(keyword, "");
            return Regex.Replace(result, @"\s+", " ").Trim();
        }

        public static string Set(string? keyword, bool isEnabled)
        {
            return isEnabled ? Add(keyword) : Remove(keyword);
        }
    }


    public class FileSearchProfile : SearchProfile
    {
        public FileSearchProfile()
        {
            Options.Add(FileSearchPropertyProfiles.IsDirectory);

            Alias.Add("/directory", new() { "/p.directory", "/m.eq" });
        }
    }

    public static class FileSearchPropertyProfiles
    {
        public static SearchPropertyProfile IsDirectory { get; } = new SearchPropertyProfile("directory", BooleanSearchValue.Default);
    }

}
