/**
 * index-script.js
 * Landing Page - Versão Modular
 *
 * Página inicial do portfólio com cards de apps e relógio/data
 */

import { App } from './src/core/app.js';
import { i18n } from './src/core/i18n.js';

// ============================================
// VERSÕES DOS APLICATIVOS
// ============================================

// Versões padrão (fallback se config/versions.json estiver indisponível).
// Mantidas alinhadas ao versions.json — varredura geral 2026-06: todos os apps
// promovidos a 2.0.0.
const versoesAppsPadrao = {
    'sobre': '2.0.0',
    'iluminacao': '2.0.0',
    'bitola': '2.0.0',
    'helice': '2.0.0',
    'mutuo': '2.0.0',
    'bugs': '2.0.0',
    'arcondicionado': '2.0.0',
    'aquecimento': '2.0.0',
    'solar': '2.0.0',
    'fazenda': '2.0.0',
    'chuva': '2.0.0',
    'ventilacao': '2.0.0',
    'bombaagua': '2.0.0',
    'salario': '2.0.0',
    'previsao': '2.0.0',
    'br12c': '2.0.0'
};

// ============================================
// CLASSE PRINCIPAL
// ============================================

class IndexApp extends App {
    constructor() {
        super({
            appName: 'index',
            callbacks: {
                aoInicializar: () => this.inicializarIndex(),
                aoTrocarIdioma: () => this.atualizarAposTrocaIdioma()
            }
        });

        this.intervaloRelogio = null;
        this.versoesApps = { ...versoesAppsPadrao };
        this.totalVisitas = null;
        this.toquesEasterEgg = [];
        this.janelaToquesEasterEggMs = 6000;
        this.easterEggDesbloqueado = false;
        this.elementoDockVisitantes = null;
        this.elementoDockViewport = null;
        this.elementoDockTrack = null;
        this.elementoMarcaPrincipal = null;
        this.elementoMarcaFinal = null;
        this.elementoVisitantesChip = null;
        this.elementoGapAposMarca = null;
        this.elementoGapAposVisitantes = null;
        this.timeoutEncerramentoEasterEgg = null;
        this._atualizarAnimacaoDockAoRedimensionar = () => this.prepararDockEasterEgg();
    }

    async carregarTraducoes() {
        if (this.config.traducoes && Object.keys(this.config.traducoes).length > 0) {
            return;
        }
        try {
            // index.html está na raiz do repo, então usa ./ em vez de ../
            const response = await fetch(`./src/i18n/${this.config.appName}.json`);
            if (!response.ok) throw new Error(`HTTP error! status: ${response.status}`);
            this.config.traducoes = await response.json();
        } catch (erro) {
            console.error(`Erro ao carregar traduções de ${this.config.appName}:`, erro);
            throw erro;
        }
    }

    async inicializarIndex() {
        await this.carregarVersoesDoServidor();
        this.configurarRelogio();
        this.adicionarVersoesNosIcones();
        this.inicializarEasterEggVisitantes();
        this.inicializarWidgetVisitantes();
        this.sortAppsForLocale();
    }

    async carregarVersoesDoServidor() {
        try {
            const response = await fetch(`./config/versions.json?t=${Date.now()}`, {
                cache: 'no-store'
            });

            if (!response.ok) {
                return;
            }

            const dados = await response.json();
            this.versoesApps = {
                ...this.versoesApps,
                ...dados
            };
        } catch (_erro) {
            // Mantem versoes padrao caso versions.json esteja indisponivel.
        }
    }

    atualizarAposTrocaIdioma() {
        this.atualizarHorario();
        this.renderizarContagemVisitantes();
        this.sortAppsForLocale();
    }

    sortAppsForLocale() {
        const lang   = typeof i18n.obterIdiomaAtual === 'function' ? i18n.obterIdiomaAtual() : 'pt-BR';
        // localeCompare aceita a tag BCP-47 direto. Importa para o sueco, que
        // ordena Å, Ä e Ö no FIM do alfabeto — a colação portuguesa as trataria
        // como variantes de A e O.
        const locale = lang;
        const ABOUT  = 'app-about';
        const BUGS   = 'app-bugs';

        const getName = (key) => {
            const span = document.querySelector(`.apps-grid .app-icon[data-i18n-aria="${key}"] .app-name`);
            return span ? span.textContent.trim() : key;
        };

        const grid = document.querySelector('.apps-grid');
        if (grid) {
            const icons  = [...grid.querySelectorAll(':scope > .app-icon')];
            const about  = icons.find(el => el.dataset.i18nAria === ABOUT);
            const bugs   = icons.find(el => el.dataset.i18nAria === BUGS);
            const secretos = icons.filter(el => el.hasAttribute('data-app-secreto'));
            const others = icons.filter(el =>
                el.dataset.i18nAria !== ABOUT &&
                el.dataset.i18nAria !== BUGS &&
                !el.hasAttribute('data-app-secreto'));
            others.sort((a, b) =>
                (a.querySelector('.app-name')?.textContent || '').localeCompare(
                 b.querySelector('.app-name')?.textContent || '', locale));
            const frag = document.createDocumentFragment();
            if (about) frag.appendChild(about);
            others.forEach(el => frag.appendChild(el));
            if (bugs)  frag.appendChild(bugs);
            secretos.forEach(el => frag.appendChild(el)); // apps secretos: sempre por último
            grid.appendChild(frag);
        }

        const list = document.querySelector('.apps-list');
        if (list) {
            const cards  = [...list.querySelectorAll(':scope > .app-card')];
            const about  = cards.find(el => el.querySelector(`[data-i18n-aria="${ABOUT}"]`));
            const bugs   = cards.find(el => el.querySelector(`[data-i18n-aria="${BUGS}"]`));
            const others = cards.filter(el =>
                !el.querySelector(`[data-i18n-aria="${ABOUT}"]`) &&
                !el.querySelector(`[data-i18n-aria="${BUGS}"]`));
            others.sort((a, b) => {
                const keyA = a.querySelector('[data-i18n-aria]')?.getAttribute('data-i18n-aria') || '';
                const keyB = b.querySelector('[data-i18n-aria]')?.getAttribute('data-i18n-aria') || '';
                return getName(keyA).localeCompare(getName(keyB), locale);
            });
            const frag = document.createDocumentFragment();
            if (about) frag.appendChild(about);
            others.forEach(el => frag.appendChild(el));
            if (bugs)  frag.appendChild(bugs);
            list.appendChild(frag);
        }
    }

    configurarRelogio() {
        // Atualizar imediatamente
        this.atualizarHorario();

        // Atualizar a cada segundo
        this.intervaloRelogio = setInterval(() => {
            this.atualizarHorario();
        }, 1000);
    }

    atualizarHorario() {
        const elementoHorario = document.getElementById('horario');
        const elementoData = document.getElementById('data');

        if (!elementoHorario || !elementoData) return;

        const agora = new Date();

        // Formata horário com zero à esquerda
        const horas = String(agora.getHours()).padStart(2, '0');
        const minutos = String(agora.getMinutes()).padStart(2, '0');
        const segundos = String(agora.getSeconds()).padStart(2, '0');

        // Traduz dias da semana
        const diasSemana = [
            i18n.t('dia-dom'),
            i18n.t('dia-seg'),
            i18n.t('dia-ter'),
            i18n.t('dia-qua'),
            i18n.t('dia-qui'),
            i18n.t('dia-sex'),
            i18n.t('dia-sab')
        ];
        const diaSemana = diasSemana[agora.getDay()];

        // Traduz meses
        const meses = [
            i18n.t('mes-jan'),
            i18n.t('mes-fev'),
            i18n.t('mes-mar'),
            i18n.t('mes-abr'),
            i18n.t('mes-mai'),
            i18n.t('mes-jun'),
            i18n.t('mes-jul'),
            i18n.t('mes-ago'),
            i18n.t('mes-set'),
            i18n.t('mes-out'),
            i18n.t('mes-nov'),
            i18n.t('mes-dez')
        ];
        const mesAbreviado = meses[agora.getMonth()];
        const dia = agora.getDate();

        // Atualiza elementos na página
        elementoHorario.textContent = `${horas}:${minutos}:${segundos}`;
        elementoData.textContent = `${diaSemana} ${dia} ${mesAbreviado}`;
    }

    adicionarVersoesNosIcones() {
        const hrefParaApp = {
            'sobre/sobre.html': 'sobre',
            'iluminacao/iluminacao.html': 'iluminacao',
            'bitola/bitola.html': 'bitola',
            'helice/helice.html': 'helice',
            'mutuo/mutuo.html': 'mutuo',
            'bugs/bugs.html': 'bugs',
            'arcondicionado/arcondicionado.html': 'arcondicionado',
            'aquecimento/aquecimento.html': 'aquecimento',
            'solar/solar.html': 'solar',
            'fazenda/fazenda.html': 'fazenda',
            'chuva/chuva.html': 'chuva',
            'ventilacao/ventilacao.html': 'ventilacao',
            'bombaagua/bombaagua.html': 'bombaagua',
            'salario/salario.html': 'salario',
            'previsao/previsao.html': 'previsao',
            'br12c/index.html': 'br12c',
            'audiolab/audiolab.html': 'audiolab',
            'limpeza/limpeza.html': 'limpeza',
            'calha/index.html': 'calha'
        };

        const appIcons = document.querySelectorAll('.app-icon');

        appIcons.forEach(appIcon => {
            const href = appIcon.getAttribute('href');
            if (!href) return;

            const appKey = hrefParaApp[href];
            if (!appKey || !this.versoesApps[appKey]) return;

            const iconDiv = appIcon.querySelector('.icon');
            if (!iconDiv) return;

            const svg = iconDiv.querySelector('svg');
            if (!svg) return;

            // Evita duplicação
            if (svg.querySelector('.version-text')) return;

            // Cria badge de versão no SVG
            const versionText = document.createElementNS('http://www.w3.org/2000/svg', 'text');
            versionText.setAttribute('class', 'version-text');
            versionText.setAttribute('x', '30');
            versionText.setAttribute('y', '56');
            versionText.setAttribute('text-anchor', 'middle');
            versionText.setAttribute('font-size', '8');
            versionText.setAttribute('font-weight', '500');
            versionText.setAttribute('fill', 'rgba(255, 255, 255, 0.85)');
            versionText.setAttribute('style', 'filter: drop-shadow(0 1px 2px rgba(0,0,0,0.6));');
            versionText.textContent = `V. ${this.versoesApps[appKey]}`;

            svg.appendChild(versionText);
        });
    }

    // ============================================
    // CONTADOR DE VISITANTES (display LED retrô)
    // ============================================

    inicializarEasterEggVisitantes() {
        this.elementoDockVisitantes = document.getElementById('easterEggDock');
        this.elementoDockViewport = document.getElementById('dockMarqueeViewport');
        this.elementoDockTrack = document.getElementById('dockMarqueeTrack');
        this.elementoMarcaPrincipal = document.getElementById('dockBrandPrimary');
        this.elementoMarcaFinal = document.getElementById('dockBrandSecondary');
        this.elementoVisitantesChip = document.getElementById('dockVisitorsChip');
        this.elementoGapAposMarca = document.getElementById('dockGapAfterBrand');
        this.elementoGapAposVisitantes = document.getElementById('dockGapAfterVisitors');

        const botaoEasterEgg = document.getElementById('dockEasterEggTrigger');
        if (
            !this.elementoDockVisitantes ||
            !this.elementoDockViewport ||
            !this.elementoDockTrack ||
            !this.elementoMarcaPrincipal ||
            !this.elementoMarcaFinal ||
            !this.elementoVisitantesChip ||
            !this.elementoGapAposMarca ||
            !this.elementoGapAposVisitantes ||
            !botaoEasterEgg
        ) return;

        const registrarToque = (evento) => {
            if (this.easterEggDesbloqueado) return;

            if (evento.type === 'keydown') {
                if (evento.key !== 'Enter' && evento.key !== ' ') return;
                evento.preventDefault();
            }

            this.registrarToqueEasterEgg();
        };

        botaoEasterEgg.addEventListener('pointerdown', registrarToque);
        botaoEasterEgg.addEventListener('keydown', registrarToque);
        window.addEventListener('resize', this._atualizarAnimacaoDockAoRedimensionar);

        this.observarRevelacaoAppSecreto();

        if (document && document.fonts && document.fonts.ready) {
            document.fonts.ready.then(() => {
                this.prepararDockEasterEgg();
            }).catch(() => {
                // Ignora: a animacao segue com as metricas disponiveis.
            });
        }

        this.prepararDockEasterEgg();
    }

    registrarToqueEasterEgg() {
        const agora = performance.now();

        this.toquesEasterEgg.push(agora);
        this.toquesEasterEgg = this.toquesEasterEgg.filter((instante) => {
            return agora - instante <= this.janelaToquesEasterEggMs;
        });

        if (this.toquesEasterEgg.length >= 9) {
            this.desbloquearEasterEggVisitantes();
        }
    }

    desbloquearEasterEggVisitantes() {
        if (this.easterEggDesbloqueado || !this.elementoDockVisitantes) return;

        this.easterEggDesbloqueado = true;
        this.toquesEasterEgg = [];
        this.elementoDockVisitantes.dataset.easterState = 'running';
        this.renderizarContagemVisitantes();

        requestAnimationFrame(() => {
            this.executarAnimacaoDockVisitantes();
        });
    }

    /**
     * Observa o dock e revela o app secreto (Assistente Volvo) assim que o
     * easter egg de 9 toques coloca #easterEggDock em data-easter-state="running".
     * Desacoplado do desbloqueio: basta o estado virar "running".
     */
    observarRevelacaoAppSecreto() {
        const dock = this.elementoDockVisitantes;
        if (!dock) return;

        if (dock.dataset.easterState === 'running') {
            this.revelarAppSecreto();
            return;
        }

        const observador = new MutationObserver(() => {
            if (dock.dataset.easterState === 'running') {
                this.revelarAppSecreto();
                observador.disconnect();
            }
        });
        observador.observe(dock, { attributes: true, attributeFilter: ['data-easter-state'] });
    }

    /**
     * Revela TODOS os apps secretos (marcados com data-app-secreto) na grade:
     * limpa o display:none inline (volta ao display:flex de .app-icon), restaura
     * a acessibilidade e dispara a animação de entrada. Permanece visível até o
     * reload da página (não persiste entre sessões).
     */
    revelarAppSecreto() {
        const secretos = document.querySelectorAll('.app-icon[data-app-secreto]');
        secretos.forEach((appSecreto) => {
            if (appSecreto.classList.contains('is-unlocked')) return;
            appSecreto.style.display = '';
            appSecreto.classList.add('is-unlocked');
            appSecreto.removeAttribute('aria-hidden');
            appSecreto.removeAttribute('tabindex');
        });
    }

    inicializarWidgetVisitantes() {
        this.carregarTotalVisitas();
    }

    async carregarTotalVisitas() {
        if (window.goatcounter && window.goatcounter.scriptBlocked) {
            this.totalVisitas = null;
            this.renderizarContagemVisitantes();
            return;
        }

        // Primeiro tenta via API oficial do count.js (visit_count), conforme docs.
        const totalViaVisitCount = await this.carregarTotalVisitasViaVisitCount();
        if (Number.isFinite(totalViaVisitCount)) {
            this.totalVisitas = totalViaVisitCount;
            this.renderizarContagemVisitantes();
            return;
        }

        if (window.goatcounter && window.goatcounter.scriptBlocked) {
            this.totalVisitas = null;
            this.renderizarContagemVisitantes();
            return;
        }

        // Fallback para endpoint JSON direto (mantem compatibilidade).
        try {
            const resposta = await fetch('https://souonata.goatcounter.com/counter/TOTAL.json', {
                cache: 'no-store'
            });
            if (!resposta.ok) throw new Error(`HTTP ${resposta.status}`);
            const dados = await resposta.json();
            // GoatCounter retorna count como string formatada ("1,234"). Extrai apenas dígitos.
            const raw = dados && dados.count != null ? String(dados.count).replace(/[^\d]/g, '') : '';
            const n = raw.length > 0 ? parseInt(raw, 10) : NaN;
            this.totalVisitas = Number.isFinite(n) ? n : null;
        } catch (_erro) {
            this.totalVisitas = null;
        }
        this.renderizarContagemVisitantes();
    }

    async carregarTotalVisitasViaVisitCount() {
        const carregou = await this.aguardarVisitCountDisponivel(5000);
        if (!carregou) return null;

        const idContainer = `gc-total-tmp-${Date.now()}-${Math.floor(Math.random() * 10000)}`;
        const container = document.createElement('div');
        container.id = idContainer;
        container.style.display = 'none';
        container.setAttribute('aria-hidden', 'true');
        document.body.appendChild(container);

        try {
            window.goatcounter.visit_count({
                append: `#${idContainer}`,
                path: 'TOTAL',
                type: 'html',
                no_branding: true
            });

            // Aguarda o count.js renderizar o HTML do contador no container oculto.
            await this.esperar(350);

            const texto = (container.textContent || '').trim();
            const apenasDigitos = texto.replace(/[^\d]/g, '');
            if (!apenasDigitos) return null;

            const numero = parseInt(apenasDigitos, 10);
            return Number.isFinite(numero) ? numero : null;
        } catch (_erro) {
            return null;
        } finally {
            container.remove();
        }
    }

    async aguardarVisitCountDisponivel(timeoutMs = 5000) {
        const inicio = Date.now();
        while (Date.now() - inicio < timeoutMs) {
            if (window.goatcounter && window.goatcounter.scriptBlocked) {
                return false;
            }
            if (
                window.goatcounter &&
                typeof window.goatcounter.visit_count === 'function'
            ) {
                return true;
            }
            await this.esperar(100);
        }
        return false;
    }

    esperar(ms) {
        return new Promise(resolve => {
            setTimeout(resolve, ms);
        });
    }

    renderizarContagemVisitantes() {
        const elementosContagem = document.querySelectorAll('.js-visitors-count');
        if (!elementosContagem.length) return;

        const texto = this.totalVisitas == null
            ? '—'
            : this.formatarNumeroVisitantes(this.totalVisitas);

        elementosContagem.forEach((elementoContagem) => {
            elementoContagem.textContent = texto;
        });

        this.prepararDockEasterEgg();
    }

    /**
     * Formata o número completo com separador de milhares, localizado.
     * Exemplos: 999 → "999", 1500 → "1.500", 999960 → "999.960",
     *           1234567 → "1.234.567" (pt-BR e it-IT usam "." como separador de milhares)
     */
    formatarNumeroVisitantes(n) {
        if (!Number.isFinite(n) || n < 0) return '—';
        const inteiro = Math.floor(n);
        const idioma = typeof i18n.obterIdiomaAtual === 'function' ? i18n.obterIdiomaAtual() : 'pt-BR';
        try {
            return new Intl.NumberFormat(idioma, { useGrouping: true, maximumFractionDigits: 0 }).format(inteiro);
        } catch (_erro) {
            // Fallback manual: insere ponto a cada 3 dígitos da direita pra esquerda
            return String(inteiro).replace(/\B(?=(\d{3})+(?!\d))/g, '.');
        }
    }

    prepararDockEasterEgg() {
        if (
            !this.elementoDockVisitantes ||
            !this.elementoDockViewport ||
            !this.elementoDockTrack ||
            !this.elementoMarcaPrincipal ||
            !this.elementoMarcaFinal ||
            !this.elementoVisitantesChip ||
            !this.elementoGapAposMarca ||
            !this.elementoGapAposVisitantes
        ) {
            return null;
        }

        if (this.elementoDockVisitantes.dataset.easterState === 'running') {
            return this.calcularMetricasDockEasterEgg();
        }

        this.elementoDockTrack.style.transition = 'none';
        this.elementoDockTrack.style.transform = '';
        this.elementoGapAposMarca.style.width = '0px';
        this.elementoGapAposVisitantes.style.width = '0px';

        return null;
    }

    calcularMetricasDockEasterEgg() {
        const larguraViewport = Math.ceil(this.elementoDockViewport.clientWidth);
        const larguraMarca = Math.ceil(this.elementoMarcaPrincipal.offsetWidth);
        const larguraVisitantes = Math.ceil(this.elementoVisitantesChip.offsetWidth);
        const larguraMarcaFinal = Math.ceil(this.elementoMarcaFinal.offsetWidth);

        if (
            !Number.isFinite(larguraViewport) || larguraViewport <= 0 ||
            !Number.isFinite(larguraMarca) || larguraMarca <= 0 ||
            !Number.isFinite(larguraVisitantes) || larguraVisitantes <= 0 ||
            !Number.isFinite(larguraMarcaFinal) || larguraMarcaFinal <= 0
        ) {
            return null;
        }

        const gapAposMarca = Math.max(48, larguraViewport - larguraMarca);
        const gapAposVisitantes = Math.max(48, larguraViewport - larguraVisitantes);

        this.elementoGapAposMarca.style.width = `${gapAposMarca}px`;
        this.elementoGapAposVisitantes.style.width = `${gapAposVisitantes}px`;

        const inicio = (larguraViewport - larguraMarca) / 2;
        const fim = (larguraViewport - larguraMarcaFinal) / 2 - this.elementoMarcaFinal.offsetLeft;
        const deslocamentoInicial = inicio - this.elementoMarcaPrincipal.offsetLeft;
        const distancia = Math.abs(deslocamentoInicial - fim);

        return {
            deslocamentoInicial,
            deslocamentoFinal: fim,
            distancia
        };
    }

    executarAnimacaoDockVisitantes() {
        if (!this.elementoDockVisitantes || !this.elementoDockTrack) return;
        if (this.elementoDockVisitantes.dataset.easterState !== 'running') return;

        const metricas = this.calcularMetricasDockEasterEgg();
        if (!metricas) {
            this.encerrarEasterEggVisitantes();
            return;
        }

        const velocidadePxPorSegundo = 72;
        const duracaoTotalMs = Math.max(900, Math.round((metricas.distancia / velocidadePxPorSegundo) * 1000));
        const direcao = Math.sign(metricas.deslocamentoFinal - metricas.deslocamentoInicial) || -1;
        const distanciaDesaceleracao = Math.min(
            Math.max(72, Math.round(metricas.distancia * 0.22)),
            160
        );
        const pontoDesaceleracao = Math.abs(metricas.distancia) > distanciaDesaceleracao
            ? metricas.deslocamentoFinal - (distanciaDesaceleracao * direcao)
            : metricas.deslocamentoInicial;
        const distanciaFaseLinear = Math.abs(metricas.deslocamentoInicial - pontoDesaceleracao);
        const distanciaFaseFinal = Math.abs(pontoDesaceleracao - metricas.deslocamentoFinal);
        const duracaoFaseLinearMs = distanciaFaseLinear > 0
            ? Math.max(240, Math.round((distanciaFaseLinear / Math.max(metricas.distancia, 1)) * duracaoTotalMs))
            : 0;
        const duracaoFaseFinalMs = Math.max(320, duracaoTotalMs - duracaoFaseLinearMs);

        this.elementoDockTrack.style.transition = 'none';
        this.elementoDockTrack.style.transform = `translateX(${metricas.deslocamentoInicial}px)`;

        requestAnimationFrame(() => {
            requestAnimationFrame(() => {
                if (!this.elementoDockTrack) return;

                const concluirAnimacao = () => {
                    this.timeoutEncerramentoEasterEgg = window.setTimeout(() => {
                        this.timeoutEncerramentoEasterEgg = null;
                        this.encerrarEasterEggVisitantes();
                    }, 140);
                };

                const aoFinalizarDesaceleracao = (evento) => {
                    if (evento.propertyName !== 'transform') return;
                    this.elementoDockTrack.removeEventListener('transitionend', aoFinalizarDesaceleracao);
                    concluirAnimacao();
                };

                const iniciarDesaceleracao = () => {
                    this.elementoDockTrack.style.transition = `transform ${duracaoFaseFinalMs}ms cubic-bezier(0.19, 1, 0.22, 1)`;
                    this.elementoDockTrack.style.transform = `translateX(${metricas.deslocamentoFinal}px)`;
                    this.elementoDockTrack.addEventListener('transitionend', aoFinalizarDesaceleracao);
                };

                if (duracaoFaseLinearMs <= 0 || distanciaFaseLinear <= 0) {
                    iniciarDesaceleracao();
                    return;
                }

                const aoFinalizarFaseLinear = (evento) => {
                    if (evento.propertyName !== 'transform') return;
                    this.elementoDockTrack.removeEventListener('transitionend', aoFinalizarFaseLinear);
                    iniciarDesaceleracao();
                };

                this.elementoDockTrack.style.transition = `transform ${duracaoFaseLinearMs}ms linear`;
                this.elementoDockTrack.style.transform = `translateX(${pontoDesaceleracao}px)`;
                this.elementoDockTrack.addEventListener('transitionend', aoFinalizarFaseLinear);
            });
        });
    }

    encerrarEasterEggVisitantes() {
        if (this.timeoutEncerramentoEasterEgg) {
            clearTimeout(this.timeoutEncerramentoEasterEgg);
            this.timeoutEncerramentoEasterEgg = null;
        }
        this.easterEggDesbloqueado = false;
        this.elementoDockVisitantes.dataset.easterState = 'locked';
        this.prepararDockEasterEgg();
    }
}

// ============================================
// INICIALIZAÇÃO
// ============================================

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', () => {
        const app = new IndexApp();
        app.inicializar();
    });
} else {
    const app = new IndexApp();
    app.inicializar();
}
