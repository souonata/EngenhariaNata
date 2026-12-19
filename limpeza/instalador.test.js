import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { expect, test } from 'vitest';

const ler = caminho => readFileSync(new URL(caminho, import.meta.url));

test('a página e as traduções correspondem ao instalador oferecido', () => {
    const exe = ler('../public/limpeza/LimpezaWindows-Setup.exe');
    const html = ler('limpeza.html').toString();
    const textos = JSON.parse(ler('../src/i18n/limpeza.json'));
    const versao = JSON.parse(ler('../config/versions.json')).limpeza;
    const tamanho = Math.ceil(exe.length / 1024);
    const hash = createHash('sha256').update(exe).digest('hex').toUpperCase();

    expect(html).toContain('href="LimpezaWindows-Setup.exe" download');
    expect(html).toContain(`<code>${hash}</code>`);
    expect(exe.includes(Buffer.from(`version="${versao}.0" name="EngNata.LimpezaWindows"`))).toBe(true);
    expect(exe.includes(Buffer.from('level="requireAdministrator"'))).toBe(true);
    expect(html).toContain(textos['pt-BR'].baixar.versao);
    for (const idioma of ['pt-BR', 'it-IT', 'sv-SE']) {
        const { intro, versao: rotulo } = textos[idioma].baixar;
        expect(rotulo).toContain(versao);
        for (const texto of [intro, rotulo]) expect(texto.toUpperCase()).toContain(`${tamanho} KB`);
    }
});

test.runIf(process.platform === 'win32')('motor e agendamento em área temporária', () => {
    const script = fileURLToPath(new URL('app/test.ps1', import.meta.url));
    execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'RemoteSigned', '-File', script], {
        windowsHide: true,
        timeout: 45000
    });
}, 50000);
