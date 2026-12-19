import { readFileSync } from 'node:fs';
import { JSDOM } from 'jsdom';
import { expect, test } from 'vitest';
import textosHome from './i18n/index.json';
import textosSobre from './i18n/sobre.json';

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

    for (const card of cards) {
        const descricao = card.querySelector('.app-description');
        const chave = descricao.dataset.i18n;
        const id = chave.slice('app-'.length, -'-description'.length);
        const app = { about: 'sobre', hp12c: 'br12c' }[id] || id;
        const normalizar = el => el.textContent.trim().replace(/\s+/g, ' ');
        expect(normalizar(descricao), chave).toBe(textosHome['pt-BR'][chave]);
        if (app !== 'sobre') {
            const detalhe = sobre.querySelector(`[data-app-key="${app}"] [data-i18n="${app}.description"]`);
            expect(normalizar(detalhe), app).toBe(textosSobre['pt-BR'][app].description);
        }
        for (const idioma of ['pt-BR', 'it-IT', 'sv-SE']) {
            const texto = textosHome[idioma][chave];
            expect(texto, chave).toMatch(/\S/);
            expect(textosSobre[idioma].apps[app].desc, app).toMatch(/\S/);
            if (app !== 'sobre') {
                expect(textosSobre[idioma][app].description, app + ' ' + idioma).toBe(texto);
            }
        }
    }
});
