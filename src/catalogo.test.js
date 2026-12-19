import { readFileSync } from 'node:fs';
import { JSDOM } from 'jsdom';
import { expect, test } from 'vitest';

function pagina(caminho) {
    const html = readFileSync(new URL('../' + caminho, import.meta.url), 'utf8');
    return new JSDOM(html, { url: 'https://engnata.eu/' + caminho }).window.document;
}

test('home e Sobre acompanham somente os atalhos públicos do catálogo', () => {
    const home = pagina('index.html');
    const sobre = pagina('sobre/sobre.html');
    const atalhos = [...home.querySelectorAll('a.app-icon:not([hidden]):not([data-app-secreto])')];
    const nomes = atalhos.map(link => link.dataset.i18nAria.slice(4)
        .replace(/^about$/, 'sobre').replace(/^hp12c$/, 'br12c'));
    const cards = [...home.querySelectorAll('.app-card')];
    expect(cards.map(card => card.querySelector('.app-link').href).sort())
        .toEqual(atalhos.map(link => link.href).sort());

    const resumo = [...sobre.querySelectorAll('[data-i18n^="apps."][data-i18n$=".name"]')];
    expect(resumo.map(el => el.dataset.i18n.split('.')[1]).sort()).toEqual([...nomes].sort());
    const detalhes = [...sobre.querySelectorAll('#apps-cards-container [data-app-key]')];
    expect(detalhes.map(el => el.dataset.appKey).sort())
        .toEqual(nomes.filter(nome => nome !== 'sobre').sort());
});
