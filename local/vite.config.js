import { defineConfig } from 'vite';
import { resolve, relative } from 'path';
import { cpSync, mkdirSync, readdirSync, statSync } from 'fs';

const projectRoot = resolve(__dirname, '..');

// Descobre automaticamente todas as páginas .html para as entradas multipage do
// build. Evita o esquecimento de apps novos na lista de inputs (foi o que deixou
// o br12c de fora). Pastas em IGNORAR ficam sempre fora do build.
const IGNORAR = new Set([
    'node_modules',
    'dist',
    '.vite',
    '.git',
    'local',
    'public',
    'dalie',
    'template-app',
    // Pintor keeps private manuals, review exports, generated dashboards, models, and diagnostic
    // HTML below these directories. They must never become Vite HTML entry points or reach Pages.
    'workspaces',
    'library',
    'markups',
    'assets',
    'original_wiring_diagram',
    'legacy',
    'tests',
    'docs',
    // br12c é standalone (scripts clássicos próprios). Não passa pelo bundle:
    // é copiado verbatim para o dist pelo workflow de deploy.
    'br12c',
    // calha (NBR 10844) também é standalone: o plugin copiarStandalone o põe no dist.
    'calha',
    // Bancada local não versionada do calha, com os PDFs das normas: nunca entra no build.
    'calha2'
]);

function descobrirPaginasHtml(dir, acc = {}) {
    for (const nome of readdirSync(dir)) {
        if (IGNORAR.has(nome) || nome.startsWith('.')) {
            continue;
        }
        const full = resolve(dir, nome);
        if (statSync(full).isDirectory()) {
            descobrirPaginasHtml(full, acc);
        } else if (nome.endsWith('.html')) {
            const rel = relative(projectRoot, full).replace(/\\/g, '/');
            const chave =
                rel === 'index.html' ? 'main' : rel.replace(/\.html$/, '').replace(/\//g, '-');
            acc[chave] = full;
        }
    }
    return acc;
}

// Apps standalone de scripts clássicos não passam pelo bundle: ao fim do build,
// os arquivos do app (html, css, js, imagens PNG e SVG, sem testes nem notas) são copiados como estão.
function copiarStandalone(pasta) {
    return {
        name: `copiar-standalone-${pasta}`,
        apply: 'build',
        closeBundle() {
            const origem = resolve(projectRoot, pasta);
            const destino = resolve(__dirname, 'dist', pasta);
            mkdirSync(destino, { recursive: true });
            for (const nome of readdirSync(origem)) {
                if (/\.(html|css|js|png|svg)$/.test(nome) && !nome.endsWith('.test.js')) {
                    cpSync(resolve(origem, nome), resolve(destino, nome));
                }
            }
        }
    };
}

export default defineConfig(({ command }) => ({
    // Diretório raiz do projeto
    root: projectRoot,

    // Diretório público (assets não processados, copiados como estão)
    publicDir: resolve(projectRoot, 'public'),

    plugins: [copiarStandalone('calha')],

    // Base RELATIVA no build: os assets resolvem a partir da localização do HTML,
    // então o site funciona tanto em https://souonata.github.io/EngenhariaNata/
    // quanto servido na raiz de um domínio próprio (https://engnata.eu/). Isso
    // permite migrar para custom domain sem janela de site quebrado. Os fetch()
    // de runtime (i18n, config/versions.json) já usam caminhos relativos.
    // Em dev/preview mantém a raiz ('/') para não quebrar o fluxo local.
    base: command === 'build' ? './' : '/',

    // Configurações do servidor de desenvolvimento
    server: {
        port: Number(process.env.VITE_PORT || 5173),
        open: true,
        cors: true,
        strictPort: true
    },

    // Configurações de build
    build: {
        outDir: resolve(__dirname, 'dist'),
        assetsDir: 'assets',
        emptyOutDir: true,
        sourcemap: true,
        minify: 'terser',

        // Opções do Terser para minificação
        terserOptions: {
            compress: {
                drop_console: true,
                drop_debugger: true
            },
            format: {
                comments: false
            }
        },

        // Entradas multipage descobertas automaticamente
        rollupOptions: {
            input: descobrirPaginasHtml(projectRoot),
            output: {
                // Nome dos chunks com hash para cache-busting
                chunkFileNames: 'assets/js/[name]-[hash].js',
                entryFileNames: 'assets/js/[name]-[hash].js',
                assetFileNames: 'assets/[ext]/[name]-[hash].[ext]'
            }
        },

        // Limite de aviso de tamanho (em KB)
        chunkSizeWarningLimit: 500
    },

    // Otimizações
    optimizeDeps: {
        include: []
    },

    // Resolve aliases para imports mais limpos
    resolve: {
        alias: {
            '@': projectRoot,
            '@assets': resolve(projectRoot, 'assets'),
            '@config': resolve(projectRoot, 'config'),
            pocketbase: resolve(__dirname, 'node_modules/pocketbase/dist/pocketbase.es.mjs')
        }
    },

    // CSS
    css: {
        devSourcemap: true
    }
}));
