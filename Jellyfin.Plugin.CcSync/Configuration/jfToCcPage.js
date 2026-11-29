import { setupTabs, bindConfigForm } from './configurationpage?name=CcSyncCommon.js';

export default function (view) {
    const load = bindConfigForm(view, view.querySelector('#ccSyncJfToCcForm'), {
        checkboxes: ['WriteBackEnabled', 'ManualMarkCreatesPending', 'ResetWatchLaterOnWatch'],
        numbers: { WatchedThreshold: 0.9, DedupMinutes: 60, StartCoalesceMinutes: 10 },
        texts: { HistoryComment: '' }
    });

    view.addEventListener('viewshow', function () {
        load();
        setupTabs(view, 'CcSyncJfToCc');
    });
}
