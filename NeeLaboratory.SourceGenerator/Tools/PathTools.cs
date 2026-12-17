using Microsoft.CodeAnalysis;
using System;
using System.Linq;

namespace NeeLaboratory.SourceGenerator.Tools;

public static class PathTools
{
    public static string ReplaceInvalidFileNameChars(string s)
    {
        if (s is null) return "";

        // Linuxでは '<' 等がファイル名として有効なため、RoslynのhintName制約に合わせて明示的に除去する
        var invalidChars = System.IO.Path.GetInvalidFileNameChars()
            .Concat(new[] { '<', '>', ':', '"', '|', '?', '*' })
            .ToArray();
        return string.Concat(s.Select(c => invalidChars.Contains(c) ? '_' : c));
    }
}