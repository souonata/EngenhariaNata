import { App, i18n } from '../src/core/app.js';
import traducoes from '../src/i18n/casasuica.json';
import dashboardTemplate from './dashboard-source.txt?raw';
import tableControls from './dashboard-table.mjs?raw';
import research from './research-data.json';
import current from './current-listings.json';
import researchModel from './research-model.mjs?raw';
import localization from './dashboard-localization.mjs?raw';
import translations from './dashboard-translations.json';
import currentTranslations from './current-listings-translations.json';
import { buildDashboardDocument } from './dashboard-document.mjs';
import { listingLink, walkingRouteTo, withinWalkingScope } from './research-model.mjs';

async function loadResearch() {
    let rows = [];
    let localCatalog = false;
    let coverage = null;
    if (['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname)) {
        try {
            const response = await fetch('/casasuica/_catalog.json', { cache: 'no-store', signal: AbortSignal.timeout(3000) });
            if (response.ok && response.headers.get('content-type')?.includes('application/json')) {
                const catalog = await response.json();
                if (Array.isArray(catalog.rows)) {
                    rows = catalog.rows;
                    coverage = catalog.coverage ?? null;
                    localCatalog = true;
                }
            }
        } catch {
            // The public snapshot also works when the local catalog is unavailable.
        }
    }

    const walkingReference = current.walkingReference;
    const active = new Map(current.rows.map(row => [row.id, { ...row, checkedAt: row.checkedAt || current.checkedAt }]));
    const idsByUrl = new Map(current.rows.map(row => [listingLink(row.url), row.id]));
    for (const row of rows) {
        const url = listingLink(row?.url);
        if (url && (row.linkStatus === 'verified' || active.has(row.id))) {
            const id = idsByUrl.get(url) ?? row.id;
            const snapshot = active.get(id);
            const snapshotWalk = row.address === snapshot?.address && walkingRouteTo(snapshot?.walk, walkingReference) ? snapshot.walk : undefined;
            const localWalk = walkingRouteTo(row.walk, walkingReference) ? row.walk : undefined;
            const walk = snapshotWalk?.confirmed && !localWalk?.confirmed ? snapshotWalk : localWalk ?? snapshotWalk;
            active.set(id, { ...snapshot, ...row, id, walk });
        }
    }
    const available = [...active.values()].filter(row => row.linkStatus === 'verified' &&
        !['expirado', 'removido', 'reservado'].includes(row.availabilityStatus) &&
        withinWalkingScope(row, walkingReference));
    return {
        ...research,
        ...current,
        scope: 'Cantão de Lucerna',
        workplaceWalk: true,
        coverage,
        expiredListingIds: [...active.values()].filter(row => row.linkStatus === 'expired').map(row => row.id),
        coverageTotals: {
            listings: available.length,
            towns: new Set(available.map(row => row.town)).size,
            galleries: available.filter(row => row.analysis?.photos?.length).length,
            analyses: available.filter(row => row.analysis?.status === 'ready').length,
            reviewedInteriors: available.filter(row => row.interiorReview).length,
            knownFixtures: available.filter(row => row.interiorReview?.fixture && row.interiorReview.fixture !== 'unknown').length
        },
        version: '2026-12-07',
        localCatalog,
        sources: [...(current.sources || []), ...research.sources],
        rows: available
    };
}

// Convenience gate for a static app. Passwords and browser data are not sent to a server.
class CasaSuicaApp extends App {
    constructor() {
        super({
            appName: 'casasuica',
            traducoes,
            callbacks: { aoInicializar: () => this.configurar() }
        });
    }

    configurar() {
        const form = document.getElementById('swiss-gate');
        const password = document.getElementById('swiss-password');
        const error = document.getElementById('swiss-error');
        const shell = document.getElementById('swiss-shell');
        const dashboard = document.getElementById('swiss-dashboard');
        const frame = document.getElementById('swiss-frame');
        let unlockRequest = 0;
        const lock = () => {
            unlockRequest++;
            form.reset();
            password.removeAttribute('aria-invalid');
            error.hidden = true;
            frame.removeAttribute('srcdoc');
            dashboard.hidden = true;
            shell.hidden = false;
            document.body.classList.remove('swiss-dashboard-open');
            document.documentElement.classList.remove('swiss-dashboard-open');
        };

        lock();
        form.addEventListener('submit', async event => {
            event.preventDefault();
            const valid = password.value === 'swiss';
            password.value = '';
            if (!valid) {
                error.hidden = false;
                password.setAttribute('aria-invalid', 'true');
                password.focus();
                return;
            }
            password.removeAttribute('aria-invalid');
            error.hidden = true;
            const locale = i18n.obterIdiomaAtual();
            const request = ++unlockRequest;
            const catalog = await loadResearch();
            if (request !== unlockRequest) {
                return;
            }
            frame.srcdoc = buildDashboardDocument({
                tableControls,
                template: dashboardTemplate, research: catalog, model: researchModel,
                localization, locale, translations: { [locale]: { ...translations[locale], ...currentTranslations[locale] } }
            });
            shell.hidden = true;
            dashboard.hidden = false;
            document.body.classList.add('swiss-dashboard-open');
            document.documentElement.classList.add('swiss-dashboard-open');
            document.getElementById('swiss-lock').focus();
        });
        password.addEventListener('input', () => {
            error.hidden = true;
            password.removeAttribute('aria-invalid');
        });
        document.getElementById('swiss-lock').addEventListener('click', () => {
            lock();
            password.focus();
        });
        window.addEventListener('pagehide', lock);
        window.addEventListener('pageshow', event => {
            if (event.persisted) {
                lock();
            }
        });
    }
}

new CasaSuicaApp().inicializar();
