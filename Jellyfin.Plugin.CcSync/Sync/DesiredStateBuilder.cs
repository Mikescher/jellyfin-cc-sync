using Jellyfin.Plugin.CcSync.ClipCorn.Model;
using Jellyfin.Plugin.CcSync.Configuration;

namespace Jellyfin.Plugin.CcSync.Sync;

public sealed record SyncOptions(
    bool SyncPlayed,
    bool SyncPlayCount,
    bool SyncLastPlayed,
    bool SyncFavorites,
    IReadOnlySet<int> FavoriteScores,
    bool RatingTags,
    bool GroupTags,
    bool GroupTagsIncludeParents,
    bool AnimeSeasonTags,
    bool WatchLaterTags,
    bool WatchAgainTags,
    bool WatchContinueTags,
    bool WatchCombinedTags,
    bool ShowStatusTags,
    bool VersionTags,
    bool ResetWatchLaterOnWatch,
    IReadOnlySet<CcKind> RatingKinds,
    TimeZoneInfo Zone,
    TimeOnly DateOnlyTime)
{
    public static SyncOptions From(PluginConfiguration config, TimeZoneInfo zone, TimeOnly dateOnlyTime)
    {
        var kinds = new HashSet<CcKind>();
        if (config.ApplyRatingsToMovies)
        {
            kinds.Add(CcKind.Movie);
        }

        if (config.ApplyRatingsToSeries)
        {
            kinds.Add(CcKind.Series);
        }

        if (config.ApplyRatingsToSeasons)
        {
            kinds.Add(CcKind.Season);
        }

        if (config.ApplyRatingsToEpisodes)
        {
            kinds.Add(CcKind.Episode);
        }

        return new SyncOptions(
            config.SyncPlayed,
            config.SyncPlayCount,
            config.SyncLastPlayed,
            config.SyncFavorites,
            config.FavoriteScores.ToHashSet(),
            config.RatingTagsEnabled,
            config.GroupTagsEnabled,
            config.GroupTagsIncludeParents,
            config.AnimeSeasonTagsEnabled,
            config.WatchLaterTagsEnabled,
            config.WatchAgainTagsEnabled,
            config.WatchContinueTagsEnabled,
            config.WatchCombinedTagsEnabled,
            config.ShowStatusTagsEnabled,
            config.VersionTagsEnabled,
            config.ResetWatchLaterOnWatch,
            kinds,
            zone,
            dateOnlyTime);
    }
}

/// <summary>A not-yet-written Jellyfin watch, overlaid on jClipCorn's history.</summary>
public sealed record PendingOverlay(Guid JfItemId, string? CcId, DateTime WatchedAtUtc);

/// <summary>
/// What one Jellyfin item should look like. A null field is not owned by this run and stays as it
/// is; <see cref="Tags"/> null leaves the item's <c>jcc-*</c> tags alone.
/// </summary>
public sealed record DesiredItem(
    JfItemInfo Item,
    CcElement? Element,
    bool? Played,
    int? PlayCount,
    bool OwnsLastPlayed,
    DateTime? LastPlayed,
    bool? Favorite,
    IReadOnlySet<string>? Tags);

/// <summary>
/// Desired Jellyfin state from jClipCorn plus pending updates (<c>docs/sync-semantics.md</c> §
/// Viewed state, § Favourites and tags).
/// </summary>
public static class DesiredStateBuilder
{
    public static IReadOnlyList<DesiredItem> Build(
        CcLibrary library,
        MatchResult match,
        IReadOnlyList<JfItemInfo> items,
        IReadOnlyList<PendingOverlay> pending,
        SyncOptions options)
    {
        var byItem = match.Matched.ToDictionary(m => m.Item.Id);
        var overlay = BuildOverlay(library, byItem, pending, options.Zone);
        var empty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var result = new List<DesiredItem>(items.Count);
        foreach (var item in items)
        {
            if (!byItem.TryGetValue(item.Id, out var matched))
            {
                result.Add(new DesiredItem(item, null, null, null, false, null, null, empty));
                continue;
            }

            var element = matched.Element;
            if (element.Problem is not null)
            {
                result.Add(new DesiredItem(item, element, null, null, false, null, null, null));
                continue;
            }

            bool? played = null;
            int? playCount = null;
            DateTime? lastPlayed = null;
            var ownsLastPlayed = false;

            var history = element switch
            {
                CcMovie movie => movie.History,
                CcEpisode episode => episode.History,
                _ => null,
            };

            if (history is not null)
            {
                history = WithOverlay(history, element.Id, overlay);
                played = options.SyncPlayed ? history.IsViewed : null;
                playCount = options.SyncPlayCount ? history.Count : null;
                ownsLastPlayed = options.SyncLastPlayed;
                lastPlayed = options.SyncLastPlayed ? history.LatestUtc(options.Zone, options.DateOnlyTime) : null;
            }

            var rated = options.RatingKinds.Contains(element.Kind);
            bool? favorite = options.SyncFavorites && rated ? options.FavoriteScores.Contains(element.Score.Stored) : null;

            result.Add(new DesiredItem(item, element, played, playCount, ownsLastPlayed, lastPlayed, favorite, Tags(library, element, rated, overlay, options)));
        }

        return result;
    }

    private static CcViewedHistory WithOverlay(CcViewedHistory history, string id, Dictionary<string, List<CcViewedEntry>> overlay)
    {
        foreach (var entry in overlay.GetValueOrDefault(id) ?? [])
        {
            history = history.Add(entry, out _);
        }

        return history;
    }

    private static HashSet<string> Tags(CcLibrary library, CcElement element, bool rated, Dictionary<string, List<CcViewedEntry>> overlay, SyncOptions options)
    {
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (options.RatingTags && rated && TagSlug.RatingTag(element.Score) is { } rating)
        {
            tags.Add(rating);
        }

        var groups = element switch
        {
            CcMovie movie => movie.Groups,
            CcSeries series => series.Groups,
            _ => [],
        };

        if (options.GroupTags)
        {
            foreach (var group in groups)
            {
                var names = options.GroupTagsIncludeParents ? library.AncestorsOf(group).Prepend(group) : [group];
                foreach (var name in names)
                {
                    if (TagSlug.GroupTag(name) is { } tag)
                    {
                        tags.Add(tag);
                    }
                }
            }
        }

        if (options.AnimeSeasonTags)
        {
            var seasons = element switch
            {
                CcMovie movie => movie.AnimeSeasons,
                CcSeason season => season.AnimeSeasons,
                CcSeries series => library.SeasonsOf(series).SelectMany(s => s.AnimeSeasons),
                _ => [],
            };

            tags.UnionWith(seasons.Select(TagSlug.AnimeSeasonTag).OfType<string>());
        }

        if (options.VersionTags)
        {
            var versions = element switch
            {
                CcMovie movie => movie.SpecialVersions,
                CcSeries series => series.SpecialVersions,
                _ => [],
            };

            tags.UnionWith(versions.Select(TagSlug.VersionTag).OfType<string>());
        }

        if (options.ShowStatusTags && element is CcSeries { ShowStatus: var status } && TagSlug.ShowStatusTag(status) is { } statusTag)
        {
            tags.Add(statusTag);
        }

        if (WatchLater(library, element, overlay, options) is { } state)
        {
            if (options.WatchCombinedTags)
            {
                tags.Add(TagSlug.WatchCombined);
            }

            var (enabled, tag) = state switch
            {
                WatchState.Again => (options.WatchAgainTags, TagSlug.WatchAgain),
                WatchState.Continue => (options.WatchContinueTags, TagSlug.WatchContinue),
                _ => (options.WatchLaterTags, TagSlug.WatchLater),
            };

            if (enabled)
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    /// <summary>
    /// Null without jClipCorn's "Watch later" tag, else the icon jClipCorn draws for it: "again"
    /// when viewed, "continue" for a series with some but not all episodes viewed, else "later".
    /// A pending watch that will remove the tag on write (<c>ResetWatchLaterOnWatch</c>) counts
    /// as removed already.
    /// </summary>
    private static WatchState? WatchLater(CcLibrary library, CcElement element, Dictionary<string, List<CcViewedEntry>> overlay, SyncOptions options)
    {
        switch (element)
        {
            case CcMovie movie when movie.Tags.Contains(CcTagList.WatchLater):
                return options.ResetWatchLaterOnWatch && overlay.ContainsKey(movie.Id) ? null : Single(WithOverlay(movie.History, movie.Id, overlay).IsViewed);

            case CcEpisode episode when episode.Tags.Contains(CcTagList.WatchLater):
                return options.ResetWatchLaterOnWatch && overlay.ContainsKey(episode.Id) ? null : Single(WithOverlay(episode.History, episode.Id, overlay).IsViewed);

            case CcSeries series when series.Tags.Contains(CcTagList.WatchLater):
                var episodes = library.EpisodesOf(series).ToList();
                if (options.ResetWatchLaterOnWatch && episodes.Any(e => overlay.ContainsKey(e.Id)))
                {
                    return null;
                }

                var viewed = episodes.Count(e => WithOverlay(e.History, e.Id, overlay).IsViewed);
                return viewed == 0 ? WatchState.Later
                    : viewed == episodes.Count ? WatchState.Again
                    : WatchState.Continue;

            default:
                return null;
        }

        static WatchState Single(bool viewed) => viewed ? WatchState.Again : WatchState.Later;
    }

    private enum WatchState
    {
        Later,
        Again,
        Continue,
    }

    /// <summary>
    /// Pending entries per element, without comment: only the dates reach Jellyfin. The element is
    /// found through the Jellyfin item's match, or the clipcorn id stored on the pending update when
    /// the item is not in the index.
    /// </summary>
    private static Dictionary<string, List<CcViewedEntry>> BuildOverlay(
        CcLibrary library,
        Dictionary<Guid, MatchedItem> byItem,
        IReadOnlyList<PendingOverlay> pending,
        TimeZoneInfo zone)
    {
        var overlay = new Dictionary<string, List<CcViewedEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var update in pending)
        {
            var element = byItem.TryGetValue(update.JfItemId, out var matched)
                ? matched.Element
                : update.CcId is { } ccId ? library.Find(ccId) : null;

            if (element is not (CcMovie or CcEpisode))
            {
                continue;
            }

            if (!overlay.TryGetValue(element.Id, out var entries))
            {
                overlay[element.Id] = entries = [];
            }

            entries.Add(CcViewedEntry.Create(CcDateTime.FromUtc(update.WatchedAtUtc, zone), string.Empty));
        }

        return overlay;
    }
}
