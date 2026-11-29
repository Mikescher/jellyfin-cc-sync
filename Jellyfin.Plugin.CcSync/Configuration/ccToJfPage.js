import { escapeHtml, setupTabs, bindConfigForm } from './configurationpage?name=CcSyncCommon.js';

// Stored score values in rank order; the stored value is not the rank (see docs/clipcorn-db.md).
const scores = [
    [5, 'Masterpiece'], [4, 'Favourite'], [3, 'Recommended'], [7, 'Average'],
    [2, 'Not recommended'], [1, 'Bad'], [0, 'Crap']
];

export default function (view) {
    const load = bindConfigForm(view, view.querySelector('#ccSyncCcToJfForm'), {
        checkboxes: [
            'SyncEnabled', 'SyncPlayed', 'SyncPlayCount', 'SyncLastPlayed', 'SyncFavorites',
            'RatingTagsEnabled', 'ApplyRatingsToMovies', 'ApplyRatingsToSeries', 'ApplyRatingsToSeasons', 'ApplyRatingsToEpisodes',
            'GroupTagsEnabled', 'GroupTagsIncludeParents', 'AnimeSeasonTagsEnabled', 'VersionTagsEnabled', 'ShowStatusTagsEnabled',
            'WatchLaterTagsEnabled', 'WatchAgainTagsEnabled', 'WatchContinueTagsEnabled', 'WatchCombinedTagsEnabled',
            'LockTagsField', 'DryRun'
        ],
        numbers: { MaxChangesPerRun: 100, MaxUnwatchPerRun: 20 },
        load(config) {
            const favourite = new Set(config.FavoriteScores || []);
            view.querySelector('#ccSyncFavoriteScores').innerHTML = scores.map(([value, label]) =>
                '<label class="checkboxContainer"><input is="emby-checkbox" type="checkbox" class="ccSyncScore" data-score="' + value + '"'
                + (favourite.has(value) ? ' checked' : '') + ' /><span>' + escapeHtml(label) + '</span></label>').join('');
        },
        save(config) {
            config.FavoriteScores = Array.from(view.querySelectorAll('.ccSyncScore'))
                .filter((el) => el.checked)
                .map((el) => Number(el.getAttribute('data-score')));
        }
    });

    view.addEventListener('viewshow', function () {
        load();
        setupTabs(view, 'CcSyncCcToJf');
    });
}
