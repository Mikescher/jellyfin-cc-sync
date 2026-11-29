using System.Text;
using Jellyfin.Plugin.CcSync.ClipCorn.Model;

namespace Jellyfin.Plugin.CcSync.Sync;

/// <summary>
/// Names of the plugin's Jellyfin tags. Every tag starting with <see cref="Prefix"/>
/// (case-insensitive) belongs to the plugin.
/// </summary>
public static class TagSlug
{
    public const string Prefix = "jcc-";

    public const string RatingPrefix = Prefix + "rating-";

    public const string AnimeSeasonPrefix = Prefix + "anime-";

    public const string VersionPrefix = Prefix + "version-";

    public const string ShowStatusPrefix = Prefix + "status-";

    public const string WatchPrefix = Prefix + "watch-";

    public const string WatchLater = WatchPrefix + "later";

    public const string WatchAgain = WatchPrefix + "again";

    public const string WatchContinue = WatchPrefix + "continue";

    public const string WatchCombined = WatchPrefix + "combined";

    /// <summary>Prefixes of the generated tags; a group tag starting with one of them is reported.</summary>
    private static readonly string[] ReservedPrefixes = [RatingPrefix, AnimeSeasonPrefix, VersionPrefix, ShowStatusPrefix, WatchPrefix];

    public static bool IsOwned(string tag) => tag.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Lower-case; letters, digits and '_' are kept, apostrophes dropped, every other run of
    /// characters becomes one '-', no leading or trailing '-'.
    /// </summary>
    public static string Slugify(string value)
    {
        var builder = new StringBuilder(value.Length);
        var pendingDash = false;

        foreach (var c in value)
        {
            if (c is '\'' or '’' or '‘' or '`')
            {
                continue;
            }

            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                pendingDash = builder.Length > 0;
                continue;
            }

            if (pendingDash)
            {
                builder.Append('-');
                pendingDash = false;
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    /// <summary>The rating tag of a score, or null for "No rating".</summary>
    public static string? RatingTag(CcScore score) => score.IsRated ? RatingPrefix + score.Slug : null;

    /// <summary>The tag of a group, or null when the name has nothing left to slug.</summary>
    public static string? GroupTag(string group) => Prefixed(Prefix, group);

    public static string? AnimeSeasonTag(string season) => Prefixed(AnimeSeasonPrefix, season);

    public static string? VersionTag(string version) => Prefixed(VersionPrefix, version);

    /// <summary>The tag of a show status, or null for "Unknown".</summary>
    public static string? ShowStatusTag(CcShowStatus status) => status switch
    {
        CcShowStatus.Unfinished => ShowStatusPrefix + "unfinished",
        CcShowStatus.Finished => ShowStatusPrefix + "finished",
        CcShowStatus.Cancelled => ShowStatusPrefix + "cancelled",
        _ => null,
    };

    /// <summary>
    /// Groups whose tags coincide with another group's or fall into the namespace of a generated
    /// tag. Such tags are simply shared; the result is only reported.
    /// </summary>
    public static IReadOnlyList<string> FindCollisions(IEnumerable<string> groupNames)
    {
        var warnings = new List<string>();
        var ratingTags = CcScore.All.Select(RatingTag).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var clash in groupNames
                     .Distinct(StringComparer.Ordinal)
                     .Select(name => (Name: name, Tag: GroupTag(name)))
                     .GroupBy(x => x.Tag ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var names = string.Join(", ", clash.Select(x => "\"" + x.Name + "\"").Order(StringComparer.Ordinal));

            if (clash.Key.Length == 0)
            {
                warnings.Add($"Group {names} has no usable tag name and is not tagged.");
                continue;
            }

            if (clash.Count() > 1)
            {
                warnings.Add($"Groups {names} share the tag {clash.Key}.");
            }

            if (ratingTags.Contains(clash.Key))
            {
                warnings.Add($"Group {names} shares the tag {clash.Key} with a rating.");
            }
            else if (ReservedPrefixes.FirstOrDefault(p => clash.Key.StartsWith(p, StringComparison.OrdinalIgnoreCase)) is { } prefix)
            {
                warnings.Add($"Group {names} uses the prefix {prefix} of generated tags: {clash.Key}.");
            }
        }

        return warnings;
    }

    private static string? Prefixed(string prefix, string value)
    {
        var slug = Slugify(value);
        return slug.Length == 0 ? null : prefix + slug;
    }
}
