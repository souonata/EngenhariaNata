import test from 'node:test';
import assert from 'node:assert/strict';
import { evaluateProperty as evaluateModel, filterResearchRows as filterModel, DEFAULT_FILTERS as WALK_DEFAULT_FILTERS, estimateBicycleMinutes, withinWalkingScope } from './research-model.mjs';
// Existing transit/currency cases keep their original explicit search scenario.
const DEFAULT_FILTERS = { ...WALK_DEFAULT_FILTERS, travelMode: 'transit', maxMinutes: 45, leaseMonths: '0' };
const evaluateProperty = (row, filters = DEFAULT_FILTERS) => evaluateModel(row, filters);
const filterResearchRows = (rows, filters = DEFAULT_FILTERS) => filterModel(rows, filters);
const row = { id: 'a', town: 'Horw', rent: 2758.2, totalConfirmed: true, bedrooms: 2, bathrooms: 1, garden: 'Privativo com área verde', pets: 'Sim', commute: { minutes: 45, confirmed: true }, availabilityStatus: 'observado' };
test('workplace scope includes exactly one hour on foot from an address or locality center', () => {
    const destination = { latitude: 47.0374, longitude: 8.2922 };
    const ref = { destination, maxMinutes: 60 };
    const walk = { durationSeconds: 3600, minutes: 60, confirmed: true, approximate: false, originBasis: 'address', destinationCoordinates: destination };
    assert.equal(withinWalkingScope({ walk }, ref), true);
    const fromCenter = { ...walk, confirmed: false, approximate: true, originBasis: 'city-center' };
    assert.equal(withinWalkingScope({ walk: fromCenter }, ref), true);
    assert.equal(withinWalkingScope({ walk: { ...fromCenter, durationSeconds: 3600.1, minutes: 61 } }, ref), false);
    for (const invalid of [null, { ...walk, durationSeconds: 3600.1, minutes: 61 },
        { ...walk, approximate: true }, { ...walk, originBasis: 'city-center' },
        { ...walk, destinationCoordinates: { ...destination, latitude: 47.038 } }]) {
        assert.equal(withinWalkingScope({ walk: invalid }, ref), false);
    }
});
test('EUR 3000 converts to CHF 2758.20; both exact limits are inclusive', () => assert.equal(evaluateProperty(row).confirmed, true));
test('CHF 2758.21 exceeds the EUR limit', () => assert.ok(evaluateProperty({ ...row, rent: 2758.21 }).excluded.includes('Acima do preço máximo')));
test('CHF filter does not apply currency conversion', () => assert.equal(evaluateProperty({ ...row, rent: 3000 }, { ...DEFAULT_FILTERS, currency: 'CHF' }).confirmed, true));
test('unknown bedroom count is pending, not zero or inferred from Zimmer', () => {
    const x = evaluateProperty({ ...row, bedrooms: null, rooms: 4.5 }); assert.equal(x.excluded.length, 0); assert.equal(x.confirmed, false);
});
test('two complete bathrooms excludes a one-bathroom plus guest WC home', () => assert.ok(evaluateProperty({ ...row, guestWC: 1 }, { ...DEFAULT_FILTERS, minBathrooms: 2 }).excluded.length));
test('garden and upper floors impose no restriction by default', () => {
    for (const garden of ['Compartilhado', 'Não', 'A confirmar']) {
        assert.equal(evaluateProperty({ ...row, garden, floor: 3 }).confirmed, true);
    }
});
test('private garden option excludes shared garden and flags unknown exclusivity', () => {
    const filters = { ...DEFAULT_FILTERS, garden: 'private' };
    assert.ok(evaluateProperty({ ...row, garden: 'Compartilhado' }, filters).excluded.length);
    assert.equal(evaluateProperty({ ...row, garden: 'A confirmar' }, filters).confirmed, false);
    assert.equal(evaluateProperty(row, filters).confirmed, true);
});
test('ground floor option accepts zero, excludes upper floors and preserves unknowns as pending', () => {
    const filters = { ...DEFAULT_FILTERS, groundFloorOnly: true };
    assert.equal(evaluateProperty({ ...row, floor: 0 }, filters).confirmed, true);
    assert.ok(evaluateProperty({ ...row, floor: 2 }, filters).excluded.includes('Não é térreo'));
    for (const floor of [undefined, null, '']) {
        const result = evaluateProperty({ ...row, floor }, filters);
        assert.equal(result.excluded.length, 0);
        assert.ok(result.pending.includes('Andar não informado'));
    }
});
test('no pet permission is excluded', () => assert.ok(evaluateProperty({ ...row, pets: 'Não' }).excluded.length));
test('46 minute commute exceeds radius', () => assert.ok(evaluateProperty({ ...row, commute: { minutes: 46, confirmed: true } }).excluded.length));
test('cycling estimate uses distance and returns unknown for missing coordinates', () => {
    const origin = { latitude: 47, longitude: 8 };
    const nearby = estimateBicycleMinutes(origin, { latitude: 47.01, longitude: 8 });
    assert.ok(nearby >= 8 && nearby <= 10);
    assert.equal(estimateBicycleMinutes(origin, origin), 3);
    assert.equal(estimateBicycleMinutes(origin, { latitude: null, longitude: 8 }), null);
    assert.equal(estimateBicycleMinutes(origin, { latitude: 100, longitude: 8 }), null);
});
test('bike and either modes apply the time limit without confirming approximate cycling', () => {
    const r = { ...row, commute: { minutes: 55, confirmed: true }, bike: { minutes: 35, approximate: true } };
    assert.ok(evaluateProperty(r).excluded.length);
    for (const travelMode of ['bike', 'either']) {
        const result = evaluateProperty(r, { ...DEFAULT_FILTERS, travelMode });
        assert.equal(result.excluded.length, 0);
        assert.equal(result.confirmed, false);
    }
    assert.ok(evaluateProperty({ ...r, bike: { minutes: 46 } }, { ...DEFAULT_FILTERS, travelMode: 'either' }).excluded.length);
    assert.equal(evaluateProperty({ ...row, bike: { minutes: 46 } }, { ...DEFAULT_FILTERS, travelMode: 'either' }).confirmed, true);
});
test('station-only commute cannot confirm a property', () => assert.equal(evaluateProperty({ ...row, commute: { minutes: 30, confirmed: false } }).confirmed, false));
test('mandatory charges are counted through the total, not headline base rent', () => assert.ok(evaluateProperty({ ...row, rent: 3330, net: 2680, charges: 300, mandatoryExtras: 350 }).excluded.length));
test('expired listings remain in archive but not candidate list', () => {
    const r = { ...row, availabilityStatus: 'expirado' }; assert.equal(filterResearchRows([r]).length, 0); assert.equal(filterResearchRows([r], { ...DEFAULT_FILTERS, mode: 'archive' }).length, 1);
});
test('unknown toggle removes pending rows without deleting archive', () => {
    const rows = [row, { ...row, id: 'b', bedrooms: null }]; assert.equal(filterResearchRows(rows).length, 2); assert.equal(filterResearchRows(rows, { ...DEFAULT_FILTERS, includeUnknown: false }).length, 1); assert.equal(rows.length, 2);
});
test('all numeric columns toggle ascending/descending and keep unknown values last', () => {
    for (const field of ['rent', 'area', 'bedrooms', 'bathrooms', 'floor', 'transit', 'bike']) {
        const set = (id, value) => ({ ...row, id, ...(field === 'transit' ? { commute: { minutes: value } } : field === 'bike' ? { bike: { minutes: value } } : { [field]: value }) });
        const rows = [set('unknown', null), set('high', 10), set('low', 0)];
        assert.deepEqual(filterResearchRows(rows, { ...DEFAULT_FILTERS, mode: 'archive', sort: field, sortDirection: 'asc' }).map(r => r.row.id), ['low', 'high', 'unknown'], field);
        assert.deepEqual(filterResearchRows(rows, { ...DEFAULT_FILTERS, mode: 'archive', sort: field, sortDirection: 'desc' }).map(r => r.row.id), ['high', 'low', 'unknown'], field);
        assert.deepEqual(rows.map(r => r.id), ['unknown', 'high', 'low']);
    }
});
test('text and status columns sort both ways without reordering ties', () => {
    const rows = [{ ...row, id: 'z', town: 'Zürich' }, { ...row, id: 'a1', town: 'Adligenswil' }, { ...row, id: 'a2', town: 'Adligenswil' }];
    assert.deepEqual(filterResearchRows(rows, { ...DEFAULT_FILTERS, sort: 'town' }).map(r => r.row.id), ['a1', 'a2', 'z']);
    assert.deepEqual(filterResearchRows(rows, { ...DEFAULT_FILTERS, sort: 'town', sortDirection: 'desc' }).map(r => r.row.id), ['z', 'a1', 'a2']);
    for (const field of ['garden', 'pets']) {
        const values = [{ ...row, id: 'unknown', [field]: 'A confirmar' }, { ...row, id: 'b', [field]: 'B' }, { ...row, id: 'a', [field]: 'A' }];
        assert.deepEqual(filterResearchRows(values, { ...DEFAULT_FILTERS, mode: 'archive', sort: field }).map(r => r.row.id), ['a', 'b', 'unknown']);
        assert.deepEqual(filterResearchRows(values, { ...DEFAULT_FILTERS, mode: 'archive', sort: field, sortDirection: 'desc' }).map(r => r.row.id), ['b', 'a', 'unknown']);
    }
    const statuses = [row, { ...row, id: 'pending', bedrooms: null }, { ...row, id: 'excluded', pets: 'Não' }];
    assert.deepEqual(filterResearchRows(statuses, { ...DEFAULT_FILTERS, mode: 'archive', sort: 'status' }).map(r => r.row.id), ['a', 'pending', 'excluded']);
    assert.deepEqual(filterResearchRows(statuses, { ...DEFAULT_FILTERS, mode: 'archive', sort: 'status', sortDirection: 'desc' }).map(r => r.row.id), ['excluded', 'pending', 'a']);
});
test('translated enum labels determine text order while unknown values stay last', () => {
    const rows = [{ ...row, id: 'unknown', pets: 'A confirmar' }, { ...row, id: 'no', pets: 'Não' }, { ...row, id: 'yes', pets: 'Sim' }];
    const filters = { ...DEFAULT_FILTERS, mode: 'archive', sort: 'pets', locale: 'sv-SE', translations: { 'A confirmar': 'Ej bekräftat', 'Não': 'Nej', 'Sim': 'Ja' } };
    assert.deepEqual(filterResearchRows(rows, filters).map(result => result.row.id), ['yes', 'no', 'unknown']);
    assert.deepEqual(filterResearchRows(rows, { ...filters, sortDirection: 'desc' }).map(result => result.row.id), ['no', 'yes', 'unknown']);
});
test('quantity column filters honor exact bounds and flag missing or estimated values', () => {
    const filters = { ...DEFAULT_FILTERS, minArea: 80, maxFloor: 0, maxTransitMinutes: 45, maxBikeMinutes: 35 };
    const home = { ...row, area: 80, floor: 0, bike: { minutes: 35, approximate: true } };
    const exact = evaluateProperty(home, filters);
    assert.equal(exact.excluded.length, 0);
    assert.equal(exact.confirmed, false);
    assert.ok(exact.pending.includes('Tempo de bicicleta aproximado'));
    for (const change of [{ area: 79.9 }, { floor: 1 }, { commute: { minutes: 46 } }, { bike: { minutes: 36 } }]) {
        assert.ok(evaluateProperty({ ...home, ...change }, filters).excluded.length);
    }
    const missing = evaluateProperty({ ...home, area: null, floor: null, commute: {}, bike: {} }, filters);
    assert.equal(missing.excluded.length, 0);
    assert.ok(missing.pending.includes('Área não informada'));
    assert.ok(missing.pending.includes('Andar não informado'));
    assert.equal(filterResearchRows([{ ...home, floor: 1 }], { ...filters, mode: 'archive' }).length, 1);
});

test('walking scope accepts exactly 40 routed minutes and excludes 41; approximate origins stay pending', () => {
    const r = { ...row, walk: { minutes: 40, confirmed: true }, lease: { minMonths: 3, maxMonths: 18 } };
    assert.equal(WALK_DEFAULT_FILTERS.travelMode, 'walk');
    assert.equal(WALK_DEFAULT_FILTERS.maxMinutes, 40);
    assert.equal(evaluateModel(r).confirmed, true);
    assert.ok(evaluateModel({ ...r, walk: { minutes: 41, confirmed: true } }).excluded.includes('Trajeto consultado acima do limite'));
    const approximate = evaluateModel({ ...r, walk: { minutes: 20, approximate: true } });
    assert.equal(approximate.excluded.length, 0);
    assert.ok(approximate.pending.includes('Caminhada aproximada: origem sem endereço exato'));
    assert.ok(evaluateModel(r, { ...WALK_DEFAULT_FILTERS, maxWalkMinutes: 39 }).excluded.length);
});
test('short leases need mutual renewal; fixed non-renewable ends and minimum terms are respected', () => {
    const r = { ...row, walk: { minutes: 20, confirmed: true }, lease: { minMonths: 3, maxMonths: 6, renewal: 'unknown' } };
    const result = evaluateModel(r);
    assert.equal(result.excluded.length, 0);
    assert.ok(result.pending.includes('Estadia depende de renovação por acordo mútuo'));
    assert.ok(evaluateModel(r, { ...WALK_DEFAULT_FILTERS, allowRenewal: false }).excluded.length);
    assert.ok(evaluateModel({ ...r, lease: { ...r.lease, renewal: 'no' } }).excluded.length);
    assert.ok(evaluateModel({ ...r, lease: { minMonths: 18 } }).excluded.length);
    assert.equal(evaluateModel({ ...r, lease: { minMonths: 3, maxMonths: 12 } }).confirmed, true);
    assert.ok(evaluateModel({ ...r, lease: { renewal: 'by-agreement' } }).pending.includes('Renovação anunciada por acordo; confirmar duração total'));
    assert.ok(evaluateModel({ ...r, checkedAt: '14/11/2026', lease: { startDate: '2026-12-01', endDate: '2027-03-31', renewal: 'no' } }).excluded.length);
    assert.ok(evaluateModel({ ...r, availabilityStatus: 'reservado' }).excluded.includes('Anúncio reservado na consulta'));
});
test('walking sort keeps unknown last in both directions', () => {
    const rows = [null, 40, 0].map((minutes, i) => ({ ...row, id: String(i), walk: { minutes } }));
    assert.deepEqual(filterModel(rows, { ...WALK_DEFAULT_FILTERS, mode: 'archive', sort: 'walk' }).map(x => x.row.id), ['2', '1', '0']);
    assert.deepEqual(filterModel(rows, { ...WALK_DEFAULT_FILTERS, mode: 'archive', sort: 'walk', sortDirection: 'desc' }).map(x => x.row.id), ['1', '2', '0']);
});
