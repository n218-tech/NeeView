using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NeeView
{
    /// <summary>
    /// ブックの中身の構成フィンガープリント。
    /// フォルダ移動やImgConv2等での変換(リサイズ、WebP/BPG化、ZIP再圧縮)を経ても
    /// 変わりにくい要素(内部の画像ファイル名一覧とページ数)から生成する。
    /// ファイルサイズや内容ハッシュは変換で変わるため使用しない。
    /// </summary>
    public sealed record BookFingerprintInfo(string Fingerprint, int PageCount);

    public static class BookFingerprint
    {
        // 画像として扱う拡張子。変換で変わり得るもの(WebP/BPG等)も含める。
        private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".jfif", ".png", ".gif", ".webp", ".bpg", ".bmp", ".dib",
            ".tif", ".tiff", ".avif", ".jxl", ".heic", ".heif", ".ico", ".svg",
            ".jp2", ".j2k", ".tga", ".dds", ".exr", ".hdr", ".qoi",
        };

        // ブック名の本体を取り出す際に除去してよい拡張子
        private static readonly HashSet<string> BookExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".zip", ".rar", ".7z", ".cbz", ".cbr", ".cb7", ".lzh", ".cab", ".tar", ".gz", ".bz2", ".xz", ".zst",
            ".pdf", ".epub", ".mobi", ".azw", ".azw3", ".xps", ".cbx",
        };

        // 変換やOSの都合で増減しやすいため無視するエントリ
        private static bool IsIgnoredEntry(string normalizedPath)
        {
            var segments = normalizedPath.Split('/');
            if (segments.Any(e => e == "__macosx")) return true;
            var last = segments[^1];
            return last is ".ds_store" or "thumbs.db" or "desktop.ini" or ".directory";
        }

        public static bool IsImageEntry(string entryName)
        {
            return ImageExtensions.Contains(Path.GetExtension(entryName.Replace('\\', '/')));
        }

        /// <summary>
        /// 名前の正規化。Unicode互換正規化(NFKC)で全角/半角や表記ゆれを吸収し、
        /// 空白を1つにまとめ、小文字化する。
        /// </summary>
        public static string NormalizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var normalized = name.Normalize(NormalizationForm.FormKC);
            var builder = new StringBuilder(normalized.Length);
            var pendingSpace = false;
            foreach (var c in normalized)
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = builder.Length > 0;
                    continue;
                }
                if (pendingSpace)
                {
                    builder.Append(' ');
                    pendingSpace = false;
                }
                builder.Append(char.ToLowerInvariant(c));
            }
            return builder.ToString();
        }

        /// <summary>
        /// ブック名の本体(拡張子を除く、正規化済み)。履歴候補の絞り込みに使う。
        /// </summary>
        public static string GetBookStem(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            var name = path.TrimEnd('/', '\\');
            var separatorIndex = name.LastIndexOfAny(new[] { '/', '\\' });
            if (separatorIndex >= 0) name = name[(separatorIndex + 1)..];

            var extension = Path.GetExtension(name);
            if (extension.Length > 0 && (BookExtensions.Contains(extension) || ImageExtensions.Contains(extension)))
            {
                name = name[..^extension.Length];
            }
            return NormalizeName(name);
        }

        /// <summary>
        /// 内部エントリ名の正規化。フォルダー構造を含め、画像拡張子は除去する
        /// (WebP/BPG化で拡張子が変わっても一致させるため)。
        /// </summary>
        public static string NormalizeEntryName(string entryName)
        {
            var segments = entryName.Replace('\\', '/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Where(e => e != "." && e != "..")
                .ToList();
            if (segments.Count == 0) return "";

            var last = segments[^1];
            var extension = Path.GetExtension(last);
            if (extension.Length > 0 && ImageExtensions.Contains(extension))
            {
                segments[^1] = last[..^extension.Length];
            }
            return string.Join("/", segments.Select(NormalizeName));
        }

        /// <summary>
        /// エントリ名一覧からフィンガープリントを計算する。
        /// 非画像ファイルは、変換やOSの都合で増減しやすく安定性を下げるため含めない。
        /// 画像が1つもない場合は null。
        /// </summary>
        public static BookFingerprintInfo? ComputeFromEntryNames(IEnumerable<string> entryNames)
        {
            var names = entryNames
                .Where(IsImageEntry)
                .Select(NormalizeEntryName)
                .Where(e => e.Length > 0 && !IsIgnoredEntry(e))
                .ToList();
            if (names.Count == 0) return null;

            // 全エントリが単一のルートフォルダー配下にある場合は、そのルート名を除去する。
            // 変換時にラッパーフォルダーが付いたり外れたりしても一致させるため。
            if (names.All(e => e.Contains('/')))
            {
                var roots = names.Select(e => e[..e.IndexOf('/')]).Distinct(StringComparer.Ordinal).ToList();
                if (roots.Count == 1)
                {
                    names = names.Select(e => e[(e.IndexOf('/') + 1)..]).ToList();
                }
            }

            names.Sort(StringComparer.Ordinal);

            var payload = $"v1\n{names.Count}\n{string.Join("\n", names)}";
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
            return new BookFingerprintInfo(Convert.ToHexString(hash).ToLowerInvariant(), names.Count);
        }

        /// <summary>
        /// パス(アーカイブファイル/ディレクトリ/単体画像)からフィンガープリントを計算する。
        /// 開けない・壊れている・画像がない場合は null。例外は投げない。
        /// </summary>
        public static async Task<BookFingerprintInfo?> ComputeAsync(string path, CancellationToken token)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;

                if (Directory.Exists(path))
                {
                    var names = await Task.Run(() =>
                        Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                            .Select(e => Path.GetRelativePath(path, e))
                            .ToList(), token).ConfigureAwait(false);
                    return ComputeFromEntryNames(names);
                }

                if (!File.Exists(path)) return null;

                if (IsImageEntry(path))
                {
                    return ComputeFromEntryNames(new[] { Path.GetFileName(path) });
                }

                var source = StaticFolderArchive.Default.CreateArchiveEntry(path, ArchiveHint.None);
                var archive = await ArchiveManager.Current.CreateArchiveAsync(source, false, token).ConfigureAwait(false);
                var entries = await archive.GetEntriesAsync(false, token).ConfigureAwait(false);
                return ComputeFromEntryNames(entries.Where(e => !e.IsDirectory).Select(e => e.EntryName));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 履歴候補との照合判定(純粋関数)。
        /// 戻り値: true=既読確定、false=未読確定、null=未判定(フィンガープリント計算が必要)。
        /// </summary>
        /// <param name="target">対象ブックのフィンガープリント。未計算/計算不可なら null。</param>
        /// <param name="candidates">ファイル名本体が一致する履歴候補。</param>
        public static bool? Evaluate(
            BookFingerprintInfo? target,
            IEnumerable<(string? Fingerprint, int PageCount, bool OldPathExists)> candidates)
        {
            var list = candidates.ToList();
            if (list.Count == 0) return false;

            if (target is not null)
            {
                foreach (var candidate in list)
                {
                    if (candidate.Fingerprint is not null
                        && string.Equals(candidate.Fingerprint, target.Fingerprint, StringComparison.Ordinal)
                        && (candidate.PageCount <= 0 || candidate.PageCount == target.PageCount))
                    {
                        return true;
                    }
                }
            }

            // 旧履歴(フィンガープリントなし)で旧ファイルも残っていない場合は、
            // 移動・変換済みとみなしてファイル名一致で既読扱いにする。
            if (list.Any(e => e.Fingerprint is null && !e.OldPathExists))
            {
                return true;
            }

            // 旧履歴で旧ファイルが残っている場合は、旧ファイルから補完すれば判定できる。
            // (target が null の場合は対象を開けなかったものとして未読に倒す)
            if (list.Any(e => e.Fingerprint is null && e.OldPathExists))
            {
                return null;
            }

            return false;
        }
    }
}
