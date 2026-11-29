namespace Jellyfin.Plugin.CcSync.ClipCorn.Model;

/// <summary>
/// Main <c>SERIES.SHOWSTATUS</c> (<c>columnTypes/CCTVShowStatus.java</c>), schema 39 and later;
/// older databases read as <see cref="Unknown"/>.
/// </summary>
public enum CcShowStatus
{
    Unknown = 0,
    Unfinished = 1,
    Finished = 2,
    Cancelled = 3,
}
