import { escapeHtml, numberOr, setupTabs, bindConfigForm } from './configurationpage?name=CcSyncCommon.js';

const levelColors = { ok: '#52b54b', warn: '#e5a00d', error: '#cc3333' };

// Jellyfin renders ids with or without dashes depending on the endpoint.
function normalizeId(id) {
    return String(id || '').replace(/-/g, '').toLowerCase();
}

function renderUsers(select, users, selected) {
    select.innerHTML = '<option value="">— none —</option>' + users.map((u) =>
        '<option value="' + escapeHtml(u.Id) + '">' + escapeHtml(u.Name) + '</option>').join('');
    const match = users.find((u) => normalizeId(u.Id) === normalizeId(selected));
    select.value = match ? match.Id : '';
}

function renderLibraries(container, libraries, selected) {
    const chosen = new Set((selected || []).map(normalizeId));
    container.innerHTML = libraries.map((lib) =>
        '<label class="checkboxContainer">'
        + '<input is="emby-checkbox" type="checkbox" class="ccSyncLibrary" data-id="' + escapeHtml(lib.ItemId) + '"'
        + (chosen.has(normalizeId(lib.ItemId)) ? ' checked' : '') + ' />'
        + '<span>' + escapeHtml(lib.Name) + ' <span class="fieldDescription">(' + escapeHtml(lib.CollectionType || 'mixed') + ')</span></span>'
        + '</label>').join('');
}

export default function (view) {
    const probeResult = view.querySelector('#ccSyncProbeResult');
    const field = (id) => view.querySelector('#' + id);

    const load = bindConfigForm(view, view.querySelector('#ccSyncSettingsForm'), {
        checkboxes: ['WriteToActivityLog'],
        numbers: { LockStaleMinutes: 180, BackupCount: 20, HistoryRetentionDays: 0 },
        texts: { ClipCornDirectory: '', ClipCornTimeZone: '', DateOnlyTimeOfDay: '12:00' },
        extra: () => Promise.all([
            ApiClient.getUsers(),
            ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl('Library/VirtualFolders'), dataType: 'json' })
        ]),
        load(config, [users, libraries]) {
            renderUsers(field('SyncUserId'), users, config.SyncUserId);
            renderLibraries(view.querySelector('#ccSyncLibraries'), libraries || [], config.LibraryIds);
        },
        save(config) {
            config.SyncUserId = field('SyncUserId').value;
            config.LibraryIds = Array.from(view.querySelectorAll('.ccSyncLibrary'))
                .filter((el) => el.checked)
                .map((el) => el.getAttribute('data-id'));
        }
    });

    function renderProbe(response) {
        const checks = (response && response.Checks) || [];
        probeResult.innerHTML = checks.map((check) =>
            '<div style="margin: .3em 0;">'
            + '<strong style="color: ' + (levelColors[check.Level] || 'inherit') + ';">' + escapeHtml(check.Level.toUpperCase()) + '</strong> '
            + '<strong>' + escapeHtml(check.Name) + ':</strong> ' + escapeHtml(check.Message)
            + '</div>').join('');
    }

    function probe() {
        probeResult.textContent = 'Testing…';
        ApiClient.ajax({
            type: 'POST',
            url: ApiClient.getUrl('CcSync/Probe'),
            data: JSON.stringify({
                Directory: field('ClipCornDirectory').value.trim(),
                LockStaleMinutes: numberOr(field('LockStaleMinutes'), 180),
                TimeZone: field('ClipCornTimeZone').value.trim()
            }),
            contentType: 'application/json',
            dataType: 'json'
        }).then(renderProbe).catch((err) => {
            console.error('[CcSync] probe failed', err);
            probeResult.textContent = 'The test request failed; see the server log.';
        });
    }

    view.addEventListener('viewshow', function () {
        load();
        setupTabs(view, 'CcSync');
    });

    view.querySelector('#ccSyncProbe').addEventListener('click', probe);
}
