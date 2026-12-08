import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { JSDOM } from '../local/node_modules/jsdom/lib/api.js';
import { buildDashboardDocument } from './dashboard-document.mjs';
const data = JSON.parse(readFileSync(new URL('./research-data.json', import.meta.url)));
const template = readFileSync(new URL('./dashboard-source.txt', import.meta.url), 'utf8');
const model = readFileSync(new URL('./research-model.mjs', import.meta.url), 'utf8');
const localization = readFileSync(new URL('./dashboard-localization.mjs', import.meta.url), 'utf8');
const tableControls = readFileSync(new URL('./dashboard-table.mjs', import.meta.url), 'utf8');
const translations = JSON.parse(readFileSync(new URL('./dashboard-translations.json', import.meta.url), 'utf8'));
function create(saved, locale = 'pt-BR', research = data, columnWidths) {
    const html = buildDashboardDocument({ template, research, model, localization, tableControls, translations, locale });
    return new JSDOM(html, { url: 'https://engnata.eu/casasuica/', runScripts: 'dangerously', beforeParse(window) {
        if (saved) {
            window.localStorage.setItem('casa-suica-v1', saved);
        }
        if (columnWidths) {
            window.localStorage.setItem('casa-suica-column-widths-v1', columnWidths);
        }
    } });
}

test('column widths can be changed independently of sorting and restored', () => {
    const dom = create();
    const { document, KeyboardEvent, localStorage } = dom.window;
    const handle = document.querySelector('[data-column-resize="rent"]');
    const reset = document.getElementById('research-reset-columns');
    const initialWidth = Number(handle.getAttribute('aria-valuenow'));
    const ordering = document.getElementById('research-order').textContent;
    handle.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    assert.equal(Number(handle.getAttribute('aria-valuenow')), initialWidth + 16);
    assert.equal(document.getElementById('research-order').textContent, ordering);
    assert.equal(reset.disabled, false);
    const savedWidths = localStorage.getItem('casa-suica-column-widths-v1');
    const reopened = create(null, 'pt-BR', data, savedWidths);
    const reopenedHandle = reopened.window.document.querySelector('[data-column-resize="rent"]');
    assert.equal(Number(reopenedHandle.getAttribute('aria-valuenow')), initialWidth + 16);
    reset.click();
    assert.equal(Number(handle.getAttribute('aria-valuenow')), initialWidth);
    assert.equal(localStorage.getItem('casa-suica-column-widths-v1'), null);
    dom.window.close();
    reopened.window.close();
});

test('the pinned property column leaves space at narrow widths without losing its saved size', () => {
    const savedWidths = JSON.stringify({ town: 660 });
    const dom = create(null, 'pt-BR', data, savedWidths);
    const { document, Event, localStorage } = dom.window;
    const handle = document.querySelector('[data-column-resize="town"]');
    const scroller = document.getElementById('research-table-wrap');
    let width = 300;
    Object.defineProperty(scroller, 'clientWidth', { get: () => width });
    dom.window.dispatchEvent(new Event('resize'));
    assert.equal(handle.getAttribute('aria-valuenow'), '150');
    assert.equal(handle.getAttribute('aria-valuemax'), '150');
    assert.equal(scroller.style.scrollPaddingInlineStart, '150px');
    assert.equal(localStorage.getItem('casa-suica-column-widths-v1'), savedWidths);

    width = 1500;
    dom.window.dispatchEvent(new Event('resize'));
    assert.equal(handle.getAttribute('aria-valuenow'), '660');
    dom.window.close();
});

test('workplace scope migrates saved commute settings and keeps the active limit on reset', () => {
    const saved = JSON.stringify({
        list: [{ id: 'my-choice', title: 'Favorito', status: 'Salvo' }], prefs: {}, checks: [],
        researchFilters: { mode: 'archive', travelMode: 'transit', maxMinutes: 45, maxWalkMinutes: 35, maxTransitMinutes: 20, sort: 'bike', maxPrice: 2400 }
    });
    const reference = { ...data.walkingReference, name: 'Lam Research', address: 'Langsägestrasse 2, 6010 Kriens', maxMinutes: 60 };
    const dom = create(saved, 'pt-BR', { ...data, rows: [], workplaceWalk: true, walkingReference: reference });
    const { document, localStorage } = dom.window;
    const filters = () => JSON.parse(localStorage.getItem('casa-suica-v1')).researchFilters;
    assert.equal(filters().maxPrice, 2400);
    assert.equal(filters().maxMinutes, 60);
    assert.equal(filters().maxWalkMinutes, null);
    assert.equal(filters().maxTransitMinutes, null);
    assert.equal(filters().mode, 'candidates');
    assert.equal(filters().sort, 'walk');
    assert.equal(document.getElementById('research-travel-mode').value, 'walk');
    assert.equal(document.getElementById('research-minutes').disabled, true);
    assert.equal(document.querySelector('#research-mode option[value="archive"]'), null);
    assert.equal(JSON.parse(localStorage.getItem('casa-suica-v1')).list[0].id, 'my-choice');
    dom.window.resetResearchFilters();
    assert.equal(filters().maxMinutes, 60);
    assert.equal(filters().travelMode, 'walk');
    dom.window.close();
});

test('walking estimates from locality centers show an approximation and the origin of the route', () => {
    const row = {
        ...data.rows[0], id: 'locality-center', rent: 1500, availabilityStatus: 'ativo',
        walk: { minutes: 55, approximate: true, confirmed: false, originBasis: 'city-center', resolvedOrigin: 'Obernau' }
    };
    const dom = create(null, 'pt-BR', { ...data, rows: [row], workplaceWalk: true, walkingReference: { ...data.walkingReference, maxMinutes: 60 } });
    const { document } = dom.window;
    const listing = document.querySelector('[data-property-id="locality-center"]');
    assert.equal(listing.querySelector('[data-column="walk"]').textContent, '≈ 55 min');
    assert.match(listing.textContent, /Caminhada aproximada a partir do centro da localidade/);
    assert.match(listing.querySelector('details').textContent, /Origem estimada: Obernau/);
    assert.match(document.getElementById('research-method').textContent, /símbolo ≈ indica partida no centro da localidade/);
    dom.window.close();
});

test('local source coverage distinguishes the agency inventory from analyzed galleries', () => {
    const research = {
        ...data, localCatalog: true,
        coverage: { organizations: 342, sitesVisited: 100 },
        coverageTotals: { listings: 90, towns: 37, galleries: 7, analyses: 4 }
    };
    const dom = create(null, 'pt-BR', research);
    const doc = dom.window.document;
    assert.match(doc.getElementById('coverage-note').textContent, /90 anúncios.*37 localidades/);
    assert.match(doc.getElementById('coverage-local').textContent, /342 organizações.*100 sites consultados/);
    assert.match(doc.getElementById('coverage-media').textContent, /7 anúncios com galeria.*4 com análise/);
    assert.equal(doc.getElementById('coverage-download').getAttribute('href'), '/casasuica/_coverage.json');
    assert.equal(doc.getElementById('coverage-download').hidden, false);
    dom.window.close();
});

test('bathroom review shows distinct shower fixtures, a minimum count, and safe evidence links', () => {
    const fixtures = {
        shower: 'Ducha independente', tub: 'Banheira', 'over-tub': 'Ducha sobre a banheira',
        both: 'Ducha independente e banheira', unknown: 'Tipo de banho a confirmar'
    };
    const rows = Object.entries(fixtures).map(([id]) => ({
        ...data.rows[0], id, rent: 1600, bathrooms: 1, guestWC: 1, availabilityStatus: 'ativo',
        galleryUrl: id === 'shower' ? 'https://example.com/unit-gallery' : 'javascript:alert(1)',
        interiorReview: {
            fixture: id, evidence: 'Conferência da planta e das imagens da unidade.',
            sources: ['https://example.com/unit-plan.pdf', 'javascript:alert(1)'], bathroomsMinimum: id === 'unknown'
        }
    }));
    const dom = create(null, 'pt-BR', { ...data, rows });
    const { document } = dom.window;
    for (const [id,label] of Object.entries(fixtures)) {
        const row = document.querySelector(`[data-property-id="${id}"]`);
        assert.equal(row.querySelector('.fixture-tag').textContent, label);
        assert.equal(row.querySelector('a[href="https://example.com/unit-plan.pdf"]').textContent, 'Fonte da conferência 1 ↗');
        assert.equal(row.querySelector('a[href^="javascript:"]'), null);
    }
    assert.equal(document.querySelector('a[href="https://example.com/unit-gallery"]').textContent, 'Ver fotos na fonte ↗');
    assert.match(document.querySelector('[data-property-id="unknown"]').textContent,/≥ 1.*lavabo separado/);
    dom.window.close();
});

test('only the verified individual link opens and multiple angles appear under the same bathroom', () => {
    const base = { ...data.rows[0], rent: 3500, propertyType: 'Estúdio', availabilityStatus: 'ativo' };
    const current = {
        ...base, id: 'checked', url: 'https://www.homegate.ch/mieten/4000000000', linkStatus: 'verified',
        analysis: {
            status: 'ready', reviewed: true,
            observedRoomCount: 1, observedBathroomCount: 1,
            rooms: [{ id: 'bath', type: 'bathroom', description: 'Azulejos claros', bathFixture: 'shower', photoIds: ['a', 'b'] }],
            photos: [
                { id: 'a', url: '/casasuica/_photos/a.jpg', description: 'Vista da ducha' },
                { id: 'b', url: '/casasuica/_photos/b.jpg', description: 'Vista da pia' },
                { id: 'c', url: 'https://example.com/not-local.jpg', description: 'Sem arquivo local' }
            ]
        }
    };
    const archive = { ...base, id: 'old', url: 'https://www.homegate.ch/mieten/wohnung/ort-kriens/trefferliste', linkStatus: 'generic', archiveOnly: true };
    const dom = create(null, 'pt-BR', { ...data, rows: [current, archive] });
    const { document } = dom.window;
    assert.equal(document.querySelectorAll('#research-rows > tr').length, 1);
    assert.equal(document.querySelector('[data-property-id="checked"] a').href, current.url);
    document.getElementById('photo-dialog').showModal = () => {};
    document.querySelector('[data-photos="checked"]').click();
    const room = document.querySelector('.photo-room');
    assert.match(room.textContent, /Banheiro.*Ducha independente.*Vista da ducha.*Vista da pia/);
    assert.equal(room.querySelectorAll('img').length, 2);
    assert.match(document.getElementById('photo-content').textContent, /Análise conferida visualmente/);
    assert.match(document.getElementById('photo-content').textContent, /Ambientes: 1 · Banheiros: 1/);
    const mode = document.getElementById('research-mode');
    mode.value = 'archive'; mode.dispatchEvent(new dom.window.Event('change'));
    const archived = document.querySelector('[data-property-id="old"]');
    assert.match(archived.textContent, /Só havia link de resultados/);
    assert.equal(archived.querySelector('a[href*="trefferliste"]'), null);
    dom.window.close();
});
test('a verified alternate listing opens directly without repeating the gallery link', () => {
    const url = 'https://example.com/property/12';
    const preferredListingUrl = 'https://example.net/listing/12';
    const base = { ...data.rows[0], rent: 1600, url, linkStatus: 'verified', mediaStatus: 'restricted' };
    const rows = [
        { ...base, id: 'alternate', preferredListingUrl, galleryUrl: preferredListingUrl },
        { ...base, id: 'fallback', preferredListingUrl: 'https://example.net/search/results' },
    ];
    const dom = create(null, 'pt-BR', { ...data, rows });
    const { document } = dom.window;
    const alternate = document.querySelector('[data-property-id="alternate"]');
    const fallback = document.querySelector('[data-property-id="fallback"]');
    assert.equal(alternate.querySelector('a').textContent, 'Ver anúncio direto ↗');
    assert.equal(alternate.querySelector('a').href, preferredListingUrl);
    assert.equal(alternate.querySelectorAll('a[href="https://example.net/listing/12"]').length, 1);
    assert.equal(fallback.querySelector('a').href, url);
    dom.window.close();
});
test('all source rows are cached even when filters hide them; filters survive reopening', () => {
    const dom = create(), w = dom.window;
    assert.equal(JSON.parse(w.localStorage.getItem('casa-suica-v1')).researchCatalog.rows.length, data.rows.length);
    const price = w.document.getElementById('research-price'); price.value = '2000'; price.dispatchEvent(new w.Event('input'));
    const baths = w.document.getElementById('research-bathrooms'); baths.value = '2'; baths.dispatchEvent(new w.Event('input'));
    const garden = w.document.getElementById('research-garden'); garden.value = 'private'; garden.dispatchEvent(new w.Event('change'));
    const ground = w.document.getElementById('research-ground-floor'); ground.checked = true; ground.dispatchEvent(new w.Event('change'));
    const travel = w.document.getElementById('research-travel-mode'); travel.value = 'either'; travel.dispatchEvent(new w.Event('change'));
    const saved = w.localStorage.getItem('casa-suica-v1'); dom.window.close();
    const reopened = create(saved);
    assert.equal(reopened.window.document.getElementById('research-price').value, '2000');
    assert.equal(reopened.window.document.getElementById('research-bathrooms').value, '2');
    assert.equal(reopened.window.document.getElementById('research-garden').value, 'private');
    assert.equal(reopened.window.document.getElementById('research-ground-floor').checked, true);
    assert.equal(reopened.window.document.getElementById('research-travel-mode').value, 'either');
    assert.equal(JSON.parse(reopened.window.localStorage.getItem('casa-suica-v1')).researchCatalog.rows.length, data.rows.length);
    const mode = reopened.window.document.getElementById('research-mode'); mode.value = 'archive'; mode.dispatchEvent(new reopened.window.Event('change'));
    assert.equal(reopened.window.document.querySelectorAll('#research-rows > tr').length, data.rows.length);
    reopened.window.close();
});
test('optional defaults migrate old filters; separate index listings can both be shortlisted', () => {
    const dom = create(JSON.stringify({ list: [], prefs: { garden: true }, researchFilters: { maxPrice: 3000 } }));
    const w = dom.window;
    assert.equal(w.document.getElementById('research-garden').value, 'any');
    assert.equal(w.document.getElementById('research-ground-floor').checked, false);
    assert.equal(w.document.getElementById('garden').checked, false);
    const rows = data.rows.filter(r => r.sourceIndex && r.town === 'Kriens').slice(0, 2);
    rows.forEach(r => w.saveResearch(r.id));
    assert.equal(JSON.parse(w.localStorage.getItem('casa-suica-v1')).list.length, 2);
    w.resetResearchFilters();
    assert.equal(w.document.getElementById('research-garden').value, 'any');
    assert.equal(w.document.getElementById('research-ground-floor').checked, false);
    dom.window.close();
});
test('every archived home has routed walking and estimated cycling to the exact new destination', () => {
    for (const row of data.rows) {
        assert.ok(Number.isFinite(row.walk.minutes), row.id);
        assert.equal(row.walk.minutes, Math.ceil(row.walk.durationSeconds / 60));
        assert.equal(row.commute.minutes, null, 'old transit is not presented for the new destination');
        assert.deepEqual(row.walk.destinationCoordinates, data.walkingReference.destination);
        assert.ok(Number.isFinite(row.bike.minutes), row.id);
        const origin = row.commute.originCoordinates;
        assert.ok(origin.latitude > 46.75 && origin.latitude < 47.35 && origin.longitude > 7.85 && origin.longitude < 8.55, row.id + ': reject a resolved place outside the search region');
        if (row.walk.originBasis !== 'address') {
            assert.equal(row.walk.approximate, true);
            assert.equal(row.walk.confirmed, false);
        }
        assert.equal(row.bike.approximate, true);
    }
    const dom = create();
    const w = dom.window;
    const mode = w.document.getElementById('research-mode'); mode.value = 'archive'; mode.dispatchEvent(new w.Event('change'));
    for (const tr of w.document.querySelectorAll('#research-rows > tr')) {
        assert.equal(tr.querySelector('[data-column="transit"]').textContent, '—');
        assert.match(tr.querySelector('[data-column="walk"]').textContent, /^(≈ )?\d+ min$/);
        assert.match(tr.querySelector('[data-column="bike"]').textContent, /^≈ \d+ min$/);
        assert.equal(tr.querySelectorAll('[data-column] a, [data-column] small, [data-column] details').length, 0);
    }
    dom.window.close();
});
test('header clicks reverse sort, expose accessible direction and persist through filtering/reopening', () => {
    const dom = create(), w = dom.window, doc = w.document;
    const mode = doc.getElementById('research-mode'); mode.value = 'archive'; mode.dispatchEvent(new w.Event('change'));
    const button = doc.querySelector('[data-sort="rent"]'); button.focus(); button.click();
    assert.equal(doc.activeElement, button);
    assert.equal(button.closest('th').getAttribute('aria-sort'), 'descending');
    assert.equal(button.querySelector('.sort-icon').textContent, '↓');
    const displayed = () => [...doc.querySelectorAll('#research-rows > tr')].map(tr => data.rows.find(row => row.id === tr.dataset.propertyId));
    assert.equal(displayed()[0].rent, Math.max(...data.rows.map(row => row.rent ?? 0)));
    assert.equal(displayed().at(-1).rent, null);
    button.click();
    assert.equal(button.closest('th').getAttribute('aria-sort'), 'ascending');
    assert.equal(displayed()[0].rent, Math.min(...data.rows.filter(row => row.rent !== null).map(row => row.rent)));
    for (const field of ['walk', 'transit', 'bike']) {
        const sort = doc.querySelector('[data-sort="' + field + '"]'); sort.click(); sort.click();
        assert.equal(sort.closest('th').getAttribute('aria-sort'), 'descending');
        assert.equal(button.closest('th').getAttribute('aria-sort'), 'none');
    }
    const price = doc.getElementById('research-price'); price.value = '2500'; price.dispatchEvent(new w.Event('input'));
    const saved = w.localStorage.getItem('casa-suica-v1'); dom.window.close();
    const reopened = create(saved), restored = reopened.window.document;
    assert.equal(restored.querySelector('[data-sort="bike"]').closest('th').getAttribute('aria-sort'), 'descending');
    assert.equal(restored.getElementById('column-price').value, '2500');
    assert.equal(restored.querySelectorAll('th[aria-sort="descending"]').length, 1);
    reopened.window.close();
});
test('quantity filters above columns synchronize with top controls and can be cleared/reset', () => {
    const dom = create(), w = dom.window, doc = w.document;
    const change = (id, value) => {
        const el = doc.getElementById(id); el.value = value; el.dispatchEvent(new w.Event('input'));
    };
    change('column-price', '2300'); assert.equal(doc.getElementById('research-price').value, '2300');
    change('research-price', '10000'); assert.equal(doc.getElementById('column-price').value, '10000');
    change('column-bedrooms', '3'); assert.equal(doc.getElementById('research-bedrooms').value, '3');
    change('research-bedrooms', '0'); assert.equal(doc.getElementById('column-bedrooms').value, '0');
    change('column-bathrooms', '2'); assert.equal(doc.getElementById('research-bathrooms').value, '2');
    change('research-bathrooms', '0'); assert.equal(doc.getElementById('column-bathrooms').value, '0');
    change('research-minutes', '200'); change('column-area', '100'); change('column-floor', '0'); change('column-transit', '20'); change('column-bike', '35');
    const visible = [...doc.querySelectorAll('#research-rows > tr[data-property-id]')].map(tr => data.rows.find(row => row.id === tr.dataset.propertyId));
    assert.ok(visible.length > 0);
    assert.ok(visible.every(row => row.area === null || row.area >= 100));
    assert.ok(visible.every(row => row.floor === null || row.floor <= 0));
    assert.ok(visible.every(row => row.commute.minutes <= 20 && row.bike.minutes <= 35));
    const saved = w.localStorage.getItem('casa-suica-v1');
    const reopened = create(saved);
    assert.equal(reopened.window.document.getElementById('column-area').value, '100');
    assert.equal(reopened.window.document.getElementById('column-floor').value, '0');
    reopened.window.close();
    change('column-transit', '');
    assert.equal(JSON.parse(w.localStorage.getItem('casa-suica-v1')).researchFilters.maxTransitMinutes, null);
    w.resetResearchFilters();
    assert.equal(doc.getElementById('column-price').value, '3500');
    assert.equal(doc.getElementById('column-area').value, '0');
    for (const id of ['column-floor', 'column-walk', 'column-transit', 'column-bike']) {
        assert.equal(doc.getElementById(id).value, '');
    }
    dom.window.close();
});
test('HTML download includes dataset and current state and has no runtime template markers', async () => {
    const dom = create(), w = dom.window; let captured;
    w.Blob = Blob; w.URL.createObjectURL = blob => {
        captured = blob; return 'blob:test';
    }; w.URL.revokeObjectURL = () => {}; w.HTMLAnchorElement.prototype.click = () => {};
    const area = w.document.getElementById('column-area'); area.value = '100'; area.dispatchEvent(new w.Event('input'));
    const bedrooms = w.document.querySelector('[data-sort="bedrooms"]'); bedrooms.click(); bedrooms.click();
    w.downloadOffline(); const html = await captured.text();
    assert.ok(html.includes('wolhusen-tutti83780261'));
    assert.ok(html.includes('state.researchCatalog'));
    assert.ok(!html.includes('/*RESEARCH_DATA*/'));
    assert.ok(!html.includes('/*RESEARCH_MODEL*/'));
    const reopened = new JSDOM(html, { url: 'https://offline.example/', runScripts: 'dangerously' });
    assert.equal(JSON.parse(reopened.window.localStorage.getItem('casa-suica-v1')).researchCatalog.rows.length, data.rows.length);
    assert.equal(reopened.window.document.getElementById('column-area').value, '100');
    assert.equal(reopened.window.document.querySelector('[data-sort="bedrooms"]').closest('th').getAttribute('aria-sort'), 'descending');
    dom.window.close(); reopened.window.close();
});

test('regional search keeps explicit travel, budget and personal listings', () => {
    const old = { list: [{ id: 'mine', title: 'My home', town: 'Kriens' }], prefs: {}, researchFilters: { maxPrice: 2500, minBedrooms: 3, maxMinutes: 45, travelMode: 'transit' } };
    const dom = create(JSON.stringify(old)), w = dom.window, doc = w.document;
    assert.equal(doc.getElementById('research-travel-mode').value, 'transit');
    assert.equal(doc.getElementById('research-minutes').value, '45');
    assert.equal(doc.getElementById('research-price').value, '2500');
    assert.equal(doc.getElementById('research-bedrooms').value, '3');
    assert.ok(doc.getElementById('research-destination').textContent.includes('47.038013412537815'));
    const change = (id, value) => {
        const el = doc.getElementById(id); el.value = value; el.dispatchEvent(new w.Event('change'));
    };
    change('research-lease', '18');
    doc.getElementById('research-renewal').click();
    change('research-minutes', '35');
    const saved = w.localStorage.getItem('casa-suica-v1'); dom.window.close();
    const reopened = create(saved), d = reopened.window.document;
    assert.equal(d.getElementById('research-minutes').value, '35');
    assert.equal(d.getElementById('research-lease').value, '18');
    assert.equal(d.getElementById('research-renewal').checked, false);
    assert.equal(JSON.parse(reopened.window.localStorage.getItem('casa-suica-v1')).list[0].id, 'mine');
    assert.equal(d.querySelectorAll('#research-sources a').length, data.sources.length);
    reopened.window.close();
});
