// TESTES DA PÁGINA DE DOWNLOAD (para quem nunca programou)
// Um "teste" é um código que confere outro código. Estes dois rodam com o comando
// "npm test" (na pasta local/) e protegem contra dois descuidos:
//   1. publicar um instalador novo e esquecer de atualizar a página (versão, tamanho, SHA-256);
//   2. quebrar o motor de limpeza ou o agendamento sem perceber.
// "expect(x).toContain(y)" quer dizer "espero que x contenha y"; se não contiver, o teste falha.

// Ferramentas prontas do Node.js: rodar outro programa, calcular o SHA-256, ler arquivos
// e converter endereços. "expect" e "test" vêm do Vitest, a ferramenta de testes do site.
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { expect, test } from 'vitest';

// Lê um arquivo a partir da pasta deste teste ("import.meta.url" é o endereço deste arquivo).
const ler = caminho => readFileSync(new URL(caminho, import.meta.url));

// Teste 1: o que a página promete tem de ser exatamente o arquivo que ela entrega.
test('a página e as traduções correspondem ao instalador oferecido', () => {
    // Os quatro ingredientes: o instalador, a página, os textos traduzidos e a lista de versões.
    const exe = ler('../public/limpeza/LimpezaWindows-Setup.exe');
    const html = ler('limpeza.html').toString();
    const textos = JSON.parse(ler('../src/i18n/limpeza.json'));
    const versao = JSON.parse(ler('../config/versions.json')).limpeza;
    // O tamanho em KB, arredondado para cima, e o SHA-256: a "impressão digital" do arquivo,
    // que muda por completo se um único byte mudar.
    const tamanho = Math.ceil(exe.length / 1024);
    const hash = createHash('sha256').update(exe).digest('hex').toUpperCase();

    // O botão de download aponta para o instalador e a página mostra o SHA-256 verdadeiro.
    expect(html).toContain('href="LimpezaWindows-Setup.exe" download');
    expect(html).toContain(`<code>${hash}</code>`);
    // Dentro do .exe estão a versão certa e a exigência de administrador (vêm do manifesto).
    expect(exe.includes(Buffer.from(`version="${versao}.0" name="EngNata.LimpezaWindows"`))).toBe(true);
    expect(exe.includes(Buffer.from('level="requireAdministrator"'))).toBe(true);
    // A página e os três idiomas citam a mesma versão e o mesmo tamanho.
    expect(html).toContain(textos['pt-BR'].baixar.versao);
    for (const idioma of ['pt-BR', 'it-IT', 'sv-SE']) {
        const { intro, versao: rotulo } = textos[idioma].baixar;
        expect(rotulo).toContain(versao);
        for (const texto of [intro, rotulo]) expect(texto.toUpperCase()).toContain(`${tamanho} KB`);
    }
});

// Teste 2: só roda no Windows ("runIf"), porque compila e executa o programa de verdade.
// Chama o app/test.ps1, que trabalha numa pasta descartável; se o script falhar, o teste
// falha. Os números são prazos em milissegundos: 45 segundos para o script e 50 para o teste.
test.runIf(process.platform === 'win32')('motor e agendamento em área temporária', () => {
    const script = fileURLToPath(new URL('app/test.ps1', import.meta.url));
    execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'RemoteSigned', '-File', script], {
        windowsHide: true,
        timeout: 45000
    });
}, 50000);
