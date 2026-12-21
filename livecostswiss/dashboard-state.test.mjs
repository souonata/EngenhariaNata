import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { JSDOM } from '../local/node_modules/jsdom/lib/api.js';

import { renderDashboard } from './dashboard-language.mjs';
const translations = JSON.parse(readFileSync(new URL('../src/i18n/livecostswiss-dashboard.json', import.meta.url), 'utf8'));
const template = readFileSync(new URL('./dashboard-source.txt', import.meta.url), 'utf8');
function dashboard(saved) {
    return new JSDOM(renderDashboard(template, translations, 'it-IT'), {
        url: 'https://engnata.eu/livecostswiss/',
        runScripts: 'dangerously',
        beforeParse(window) {
            window.structuredClone = structuredClone;
            if (saved) window.localStorage.setItem('livecost-swiss-v1', saved);
        }
    });
}
function change(w, id, value, event = 'input') {
    const field = w.document.getElementById(id);
    field.value = value;
    field.dispatchEvent(new w.Event(event));
}
function amount(element) {
    return Number(element.textContent.replace(/[^\d-]/g, ''));
}
// Termos privados que não podem chegar ao template público. Ficam só como SHA-256 da
// expressão normalizada (minúsculas, sem acentos, palavras separadas por um espaço),
// para que o próprio teste não publique a lista. Para incluir um termo, gere o hash
// da forma normalizada e acrescente-o aqui; a expressão pode ter até 5 palavras.
const TERMOS_PRIVADOS_SHA256 = new Set([
    '3c73fac64b334a12d67baf7b5434dd8e7d082619a58a2500618594693bc0e776',
    '7989e4a0d8282735301cbe56938a72a33f6069847ee79f0eca00e03c99f93cb4',
    '320ca20f494c7463376b7075c798614e0949f5a658d5ee543e00a2cf5701e8aa'
]);
const PALAVRAS_POR_TERMO = 5;
function termosPrivadosEncontrados(texto) {
    const palavras = texto.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
        .split(/[^\p{L}]+/u).filter(Boolean);
    const achados = new Set();
    for (let i = 0; i < palavras.length; i++) {
        for (let n = 1; n <= PALAVRAS_POR_TERMO && i + n <= palavras.length; n++) {
            const hash = createHash('sha256').update(palavras.slice(i, i + n).join(' ')).digest('hex');
            if (TERMOS_PRIVADOS_SHA256.has(hash)) achados.add(hash);
        }
    }
    return [...achados];
}
test('dashboard renders costs, pie and salary scenarios without remote dependencies', () => {
    const dom = dashboard(), w = dom.window, doc = w.document;
    assert.equal(doc.getElementById('kb-rent').value, '2500');
    assert.equal(amount(doc.querySelector('#kb-cost-table td')), 2500);
    assert.match(doc.getElementById('kb-net').textContent, /6.689/);
    assert.match(doc.getElementById('kb-cost-total').textContent, /5.666/);
    assert.equal(doc.querySelectorAll('#kb-cost-table tr').length, 18);
    assert.match(doc.getElementById('kb-pie').getAttribute('aria-label'), /Abitazione/);
    assert.ok(doc.getElementById('kb-legend').children.length >= 6);
    assert.equal(doc.querySelectorAll('script[src]').length, 0);
    change(w, 'kb-salary', '70000');
    assert.match(doc.getElementById('kb-net').textContent, /4.831/);
    assert.match(doc.getElementById('kb-save').textContent, /-/);
    dom.window.close();
});
test('theme, rent, family and custom costs survive reopening without touching Casa Suica', () => {
    const dom = dashboard(), w = dom.window;
    w.localStorage.setItem('casa-suica-v1', 'keep');
    change(w, 'kb-theme', 'dark', 'change');
    change(w, 'kb-rent', '2100');
    change(w, 'kb-child', '1');
    const cost = w.document.querySelector('[data-expense="Waste bags / fees"]');
    cost.value = '42'; cost.dispatchEvent(new w.Event('input'));
    assert.equal(w.localStorage.getItem('casa-suica-v1'), 'keep');
    const saved = w.localStorage.getItem('livecost-swiss-v1'); dom.window.close();
    const reopened = dashboard(saved), d = reopened.window.document;
    assert.equal(d.documentElement.dataset.kbTheme, 'dark');
    assert.equal(d.getElementById('kb-rent').value, '2100');
    assert.equal(d.getElementById('kb-child').value, '1');
    assert.equal(d.querySelector('[data-expense="Waste bags / fees"]').value, '42');
    assert.match(d.getElementById('kb-cost-table').textContent, /Assicurazione sanitaria bambino/);
    change(reopened.window, 'kb-theme', 'light', 'change');
    assert.equal(d.documentElement.dataset.kbTheme, 'light');
    change(reopened.window, 'kb-theme', 'auto', 'change');
    assert.equal(d.documentElement.hasAttribute('data-kb-theme'), false);
    reopened.window.close();
});
test('default rent action recalculates and saves CHF 2,500 with the existing budget', () => {
    const saved = JSON.stringify({ privateContent: { rent: 2100, child: 1, fx: 1 } });
    const dom = dashboard(saved), w = dom.window, doc = w.document;
    const total = '#kb-cost-total th.kb-num';
    const savings = doc.getElementById('kb-save');
    const previousCost = amount(doc.querySelector(total));
    const previousSavings = amount(savings);
    assert.equal(doc.getElementById('kb-rent').value, '2100');
    doc.getElementById('kb-default-rent').click();
    assert.equal(doc.getElementById('kb-rent').value, '2500');
    assert.equal(amount(doc.querySelector(total)), previousCost + 400);
    assert.equal(amount(savings), previousSavings - 400);
    const updated = w.localStorage.getItem('livecost-swiss-v1');
    assert.equal(JSON.parse(updated).modelContent.rentCHF, 2500);
    dom.window.close();
    const reopened = dashboard(updated);
    assert.equal(reopened.window.document.getElementById('kb-rent').value, '2500');
    assert.equal(reopened.window.document.getElementById('kb-child').value, '1');
    assert.equal(reopened.window.document.getElementById('kb-fx').value, '1');
    reopened.window.close();
});
test('malformed stored JSON falls back to usable defaults', () => {
    const dom = dashboard('{bad');
    assert.match(dom.window.document.getElementById('kb-net').textContent, /6.689/);
    dom.window.close();
});
test('gate blocks wrong password, opens locally, then relocks on click and navigation', () => {
    const html = readFileSync(new URL('./index.html', import.meta.url), 'utf8');
    const source = readFileSync(new URL('./livecostswiss-script.js', import.meta.url), 'utf8')
        .replace(/^import .*;\n/gm, '');
    const dom = new JSDOM(html, { url: 'https://engnata.eu/livecostswiss/', runScripts: 'outside-only' });
    const w = dom.window, d = w.document;
    w.App = class {
        constructor(config) { this.config = config; }
        inicializar() { this.config.callbacks.aoInicializar(); }
    };
    w.dashboardTemplate = '<p>Budget ready</p>';
    w.traducoes = {};
    w.dashboardTranslations = translations;
    w.renderDashboard = renderDashboard;
    w.i18n = { idiomaAtual: 'it-IT', trocarIdioma() {} };
    w.eval(source);
    const submit = value => {
        d.getElementById('swiss-password').value = value;
        d.getElementById('swiss-gate').dispatchEvent(new w.Event('submit', { cancelable: true }));
    };
    const frame = d.getElementById('swiss-frame');
    assert.equal(frame.hasAttribute('srcdoc'), false);
    submit('wrong');
    assert.equal(d.getElementById('swiss-error').hidden, false);
    assert.equal(frame.hasAttribute('srcdoc'), false);
    submit('swiss');
    assert.match(frame.srcdoc, /Budget ready/);
    assert.equal(d.getElementById('swiss-dashboard').hidden, false);
    d.getElementById('swiss-lock').click();
    assert.equal(frame.hasAttribute('srcdoc'), false);
    submit('swiss');
    w.dispatchEvent(new w.Event('pagehide'));
    assert.equal(frame.hasAttribute('srcdoc'), false);
    assert.equal(d.getElementById('swiss-shell').hidden, false);
    dom.window.close();
});
test('launcher stays hidden, noindex and omitted from public sitemap', () => {
    const index = readFileSync(new URL('../index.html', import.meta.url), 'utf8');
    const dom = new JSDOM(index), { document } = dom.window;
    for (const id of ['appLivecostSwiss', 'appCasaSuica', 'appSolutionAtlas']) {
        const launcher = document.getElementById(id);
        assert.ok(launcher.hidden);
        assert.ok(!launcher.hasAttribute('data-app-secreto'));
        assert.equal(launcher.style.display, 'none');
        assert.equal(launcher.getAttribute('aria-hidden'), 'true');
        assert.equal(launcher.getAttribute('tabindex'), '-1');
    }
    assert.doesNotMatch(readFileSync(new URL('../sitemap.xml', import.meta.url), 'utf8'), /livecostswiss/);
    assert.match(readFileSync(new URL('./index.html', import.meta.url), 'utf8'), /noindex, nofollow/);
    assert.deepEqual(termosPrivadosEncontrados(template), []);
    dom.window.close();
});

test('all dashboard text has PT/IT/SV translations and switching preserves values', () => {
    const parsed = new JSDOM(template);
    const walker = parsed.window.document.createTreeWalker(
        parsed.window.document.getElementById('kriens-budget'), 4
    );
    let text;
    while ((text = walker.nextNode())) {
        const key = text.nodeValue.trim();
        if (!key || key === '·' || /^CHF \d+k$/.test(key)) continue;
        for (const locale of ['pt-BR', 'it-IT', 'sv-SE']) {
            assert.ok(translations[locale][key], locale + ': ' + key);
        }
    }
    parsed.window.close();
    const dom = dashboard(), w = dom.window, doc = w.document;
    change(w, 'kb-rent', '2200');
    change(w, 'kb-child', '1');
    const expected = {
        'pt-BR': ['Custos mensais', 'Seguro-saúde da criança', 'Líquido estimado'],
        'sv-SE': ['Månadskostnader', 'Barnets sjukförsäkring', 'Beräknat netto'],
        'it-IT': ['Costi mensili', 'Assicurazione sanitaria bambino', 'Netto stimato']
    };
    for (const [locale, words] of Object.entries(expected)) {
        const saved = w.localStorage.getItem('livecost-swiss-v1');
        w.dispatchEvent(new w.MessageEvent('message', {
            data: { type: 'livecost-language', locale },
            source: w,
            origin: 'https://engnata.eu'
        }));
        assert.equal(doc.documentElement.lang, locale);
        for (const word of words) assert.ok(doc.getElementById('kriens-budget').textContent.includes(word), word);
        assert.equal(doc.getElementById('kb-rent').value, '2200');
        assert.equal(doc.getElementById('kb-child').value, '1');
        assert.equal(w.localStorage.getItem('livecost-swiss-v1'), saved);
        change(w, 'kb-salary', '130000');
        assert.ok(doc.getElementById('kb-compare').textContent.includes(words[2]));
    }
    w.dispatchEvent(new w.MessageEvent('message', {
        data: { type: 'livecost-language', locale: 'pt-BR' }, source: w, origin: 'https://other.example'
    }));
    assert.equal(doc.documentElement.lang, 'it-IT');
    dom.window.close();
});

// Cenário padrão do painel, descrito pelo que ele contém. Os rótulos que o script do template
// gera em tempo de execução (linhas de custo, grupos do gráfico, comparação e meta) não estão
// no HTML estático, por isso ficam listados aqui, ao lado das linhas de despesa editáveis.
const despesasPadrao = [
    'Service charges / heating / water',
    'Electricity',
    'Health insurance · two adults',
    'Groceries / household consumables',
    'Internet / two mobiles',
    'Public transport / bicycle upkeep',
    'Medical / dental reserve',
    'Restaurants / leisure',
    'Clothes / personal / replacements',
    'Household insurance / liability',
    'Broadcasting fee / Serafe',
    'German lessons / other provision',
    'Car ownership · zero initially',
    'Waste bags / fees',
    'Banking / currency exchange',
    'Service-charge adjustment reserve'
];
const rotulosGerados = [
    'Base rent',
    'Travel provision',
    'Child health insurance',
    'Child supplies / food / clothing',
    'Housing / utilities',
    'Health / insurance',
    'Food / daily life',
    'Transport / banking',
    'Travel',
    'Child supplies',
    'Learning / leisure',
    'Total',
    'Monthly costs total CHF',
    'Above target by €',
    'Below target by €',
    ' / month',
    'Estimated net',
    'Expenses including rent',
    'Retained savings · EUR',
    'Ordinary-month net · CHF'
];

test('cenário padrão: entradas, domicílio, comparação salarial e despesas editáveis', () => {
    const modelo = new JSDOM(template), m = modelo.window.document;
    assert.deepEqual(
        [...m.querySelectorAll('#kb-child option')].map(opcao => opcao.textContent),
        ['Two adults · no children', 'Two adults · one child']
    );
    assert.deepEqual(
        [...m.getElementById('kb-compare').closest('table').querySelectorAll('thead th')].map(th => th.textContent),
        ['Salary comparison · CHF/month', 'CHF 70k', 'CHF 100k', 'CHF 130k']
    );
    modelo.window.close();
    const dom = dashboard(), doc = dom.window.document;
    const entradas = {};
    for (const campo of ['salary', 'rent', 'child', 'fx', 'target', 'travel']) {
        entradas[campo] = doc.getElementById('kb-' + campo).value;
    }
    assert.deepEqual(entradas, { salary: '100000', rent: '2500', child: '0', fx: '0.93', target: '1000', travel: '3500' });
    // A meta padrão também entra no cálculo: €1.099 de economia ficam €99 acima dela.
    assert.equal(amount(doc.getElementById('kb-save')), 1099);
    assert.equal(amount(doc.getElementById('kb-goal')), 99);
    // O líquido de cada coluna corresponde ao salário do cabeçalho (70k, 100k e 130k).
    assert.deepEqual([...doc.querySelectorAll('#kb-compare tr:first-child td')].map(amount), [4831, 6689, 8480]);
    assert.deepEqual([...doc.querySelectorAll('[data-expense]')].map(campo => campo.dataset.expense), despesasPadrao);
    dom.window.close();
});

test('catálogo do painel tem só os textos do template e os rótulos gerados pelo script', () => {
    const modelo = new JSDOM(template), m = modelo.window.document;
    const raiz = m.getElementById('kriens-budget');
    const usados = new Set([...despesasPadrao, ...rotulosGerados]);
    const walker = m.createTreeWalker(raiz, 4);
    let texto;
    while ((texto = walker.nextNode())) {
        const chave = texto.nodeValue.trim();
        if (chave && chave !== '·' && !/^CHF \d+k$/.test(chave)) usados.add(chave);
    }
    raiz.querySelectorAll('[aria-label]').forEach(elemento => usados.add(elemento.getAttribute('aria-label')));
    modelo.window.close();
    for (const rotulo of rotulosGerados) assert.ok(template.includes(rotulo), rotulo);
    for (const locale of ['pt-BR', 'it-IT', 'sv-SE']) {
        assert.deepEqual(new Set(Object.keys(translations[locale])), usados, locale);
    }
});

test('site session language initializes the app and toolbar selection updates that session', () => {
    const html = readFileSync(new URL('./index.html', import.meta.url), 'utf8');
    const core = readFileSync(new URL('../src/core/i18n.js', import.meta.url), 'utf8').replaceAll('export ', '');
    const controller = readFileSync(new URL('./livecostswiss-script.js', import.meta.url), 'utf8').replace(/^import .*;\n/gm, '');
    const shellTranslations = JSON.parse(readFileSync(new URL('../src/i18n/livecostswiss.json', import.meta.url), 'utf8'));
    for (const locale of ['pt-BR', 'it-IT', 'sv-SE']) {
        const dom = new JSDOM(html, { url: 'https://engnata.eu/livecostswiss/', runScripts: 'outside-only' });
        const w = dom.window, doc = w.document;
        w.sessionStorage.setItem('engnata_idioma', locale);
        w.eval(core + '\nwindow.i18n = i18n;');
        w.App = class {
            constructor(config) { this.config = config; }
            inicializar() {
                w.i18n.registrarCallback(this.config.callbacks.aoTrocarIdioma);
                w.i18n.inicializar(this.config.traducoes);
                this.config.callbacks.aoInicializar();
            }
        };
        w.dashboardTemplate = template;
        w.dashboardTranslations = translations;
        w.renderDashboard = renderDashboard;
        w.traducoes = shellTranslations;
        w.eval(controller);
        assert.equal(doc.getElementById('swiss-language').value, locale);
        doc.getElementById('swiss-password').value = 'swiss';
        doc.getElementById('swiss-gate').dispatchEvent(new w.Event('submit', { cancelable: true }));
        const frame = doc.getElementById('swiss-frame');
        assert.ok(frame.srcdoc.includes('window.livecostLocale = ' + JSON.stringify(locale)));
        let message;
        frame.contentWindow.postMessage = data => { message = data; };
        change(w, 'swiss-language', 'pt-BR', 'change');
        assert.equal(w.sessionStorage.getItem('engnata_idioma'), 'pt-BR');
        assert.equal(message.locale, 'pt-BR');
        assert.equal(frame.srcdoc.includes('/*LIVECOST_TRANSLATIONS*/'), false);
        dom.window.close();
    }
});
