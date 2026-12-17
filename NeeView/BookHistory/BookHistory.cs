using CommunityToolkit.Mvvm.ComponentModel;
using NeeLaboratory.IO.Search;
using NeeView.Collections;
using System;
using System.IO;
using System.Text.Json.Serialization;
using System.Threading;

namespace NeeView
{
    public interface IBookHistory
    {
        string Path { get; set; }
        DateTime LastAccessTime { get; set; }
    }

    public class BookHistory : ObservableObject, IHasPage, IHasName, IHasKey<string>, ISearchItem, IBookHistory
    {
        private string _path;
        private BookMementoUnit? _unit;
        private DateTime _lastAccessTime;
        private string? _fingerprint;
        private int _pageCount;


        public BookHistory() : this("", default)
        {
        }

        public BookHistory(BookMementoUnit unit, DateTime lastAccessTime) : this(unit.Path, lastAccessTime)
        {
            Unit = unit;
        }

        public BookHistory(string path, DateTime lastAccessTime)
        {
            _path = path;
            LastAccessTime = lastAccessTime;
        }

        public string Key => _path;

        public string Path
        {
            get { return _path; }
            set
            {
                if (SetProperty(ref _path, value))
                {
                    _unit = null;
                    OnPropertyChanged("");
                }
            }
        }

        public DateTime LastAccessTime
        {
            get { return _lastAccessTime; }
            set { SetProperty(ref _lastAccessTime, value); }
        }

        /// <summary>
        /// 中身の構成フィンガープリント。移動・変換後も既読判定に使う。未計算なら null。
        /// </summary>
        public string? Fingerprint
        {
            get { return _fingerprint; }
            set { SetProperty(ref _fingerprint, value); }
        }

        /// <summary>
        /// フィンガープリント計算時のページ数(画像数)。不明なら 0。
        /// </summary>
        public int PageCount
        {
            get { return _pageCount; }
            set { SetProperty(ref _pageCount, value); }
        }

        public Page ArchivePage => Unit.ArchivePage;

        public string Name => Unit.Memento.Name;
        public string? Note => Unit.ArchivePage.ArchiveEntry?.RootArchiveName;
        public string Detail => Path + "\n" + LastAccessTime;

        public IThumbnail Thumbnail => Unit.ArchivePage.Thumbnail;

        public BookMementoUnit Unit
        {
            get { return _unit = _unit ?? BookMementoCollection.Current.Set(Path); }
            private set { _unit = value; }
        }

        public override string? ToString()
        {
            return Name;
        }

        public Page GetPage()
        {
            return Unit.ArchivePage;
        }

        public long GetLength()
        {
            var file = new FileInfo(_path);
            if (FileIO.Exists(file)) return file.Length;

            return -1;
        }

        public SearchValue GetValue(SearchPropertyProfile profile, string? parameter, CancellationToken token)
        {
            switch (profile.Name)
            {
                case "text":
                    return new StringSearchValue(Name);
                case "date":
                    return new DateTimeSearchValue(LastAccessTime);
                case "size":
                    return new IntegerSearchValue(GetLength());
                case "bookmark":
                    return new BooleanSearchValue(BookmarkCollection.Current.Contains(_path));
                case "history":
                    return new BooleanSearchValue(true);
                default:
                    throw new NotSupportedException($"Not supported SearchProperty: {profile.Name}");
            }
        }

        public BookHistoryMemento CreateMemento()
        {
            var memento = new BookHistoryMemento();
            memento.Path = Path;
            memento.LastAccessTime = LastAccessTime;
            memento.Page = Unit.Memento.Page;
            memento.Props = Unit.Memento.ToPropertiesString();
            memento.Fingerprint = Fingerprint;
            memento.PageCount = PageCount;
            return memento;
        }
    }


    public class BookHistoryMemento : IBookHistory
    {
        public string Path { get; set; } = "";

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public DateTime LastAccessTime { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Page { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Props { get; set; }

        // 中身の構成フィンガープリント。旧形式の履歴には存在しない。
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Fingerprint { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int PageCount { get; set; }
    }
}
