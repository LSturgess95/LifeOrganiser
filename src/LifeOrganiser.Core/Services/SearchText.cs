namespace LifeOrganiser.Core.Services;

/// <summary>A piece of text split around the first match, so the match can be highlighted.</summary>
public sealed record TextMatch(string Before, string Hit, string After);

public static class SearchText
{
    /// <summary>Finds <paramref name="query"/> anywhere in <paramref name="text"/>, ignoring case. Null if it isn't there.</summary>
    public static TextMatch? Find(string? text, string query)
    {
        query = query.Trim();
        if (string.IsNullOrEmpty(text) || query.Length == 0) return null;
        var i = text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
        return i < 0 ? null : new TextMatch(text[..i], text.Substring(i, query.Length), text[(i + query.Length)..]);
    }

    /// <summary>
    /// A LIKE pattern that matches the query anywhere, with % and _ treated as ordinary characters
    /// (escaped with \). SQLite's LIKE already ignores case for A-Z.
    /// </summary>
    public static string LikePattern(string query) =>
        "%" + query.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
