// Limpeza Windows — pagina de apresentacao e download do aplicativo.
//
// Nao ha calculo aqui: o app e informativo. O instalador (LimpezaWindows-Setup.exe)
// fica em public/limpeza/ e e copiado como esta para o build; o codigo-fonte do
// aplicativo de Windows esta em limpeza/app/.
//
// PARA QUEM NUNCA PROGRAMOU
// Uma pagina da web tem tres arquivos, cada um com um papel:
//   limpeza.html         o CONTEUDO: titulos, paragrafos, o botao de download.
//   limpeza-styles.css   a APARENCIA: cores, tamanhos, espacos.
//   limpeza-script.js    o COMPORTAMENTO: este arquivo.
// Aqui o comportamento e quase nenhum, porque a pagina so informa. O que este arquivo
// faz e ligar a pagina ao "motor" comum do site Engenharia NATA, que cuida de duas
// coisas iguais em todos os apps: a troca de idioma (portugues, italiano, sueco) e o
// tema claro/escuro. Os textos traduzidos ficam em src/i18n/limpeza.json; no HTML,
// cada trecho traz um data-i18n="..." dizendo qual texto do JSON vai naquele lugar.

// "import" traz para ca algo pronto de outro arquivo: a base de todos os apps do site.
import { App } from '../src/core/app.js';

// "class ... extends App" quer dizer: este app e um App comum, com o que for dito abaixo.
class LimpezaApp extends App {
    constructor() {
        super({
            // O nome diz ao motor qual arquivo de textos carregar (limpeza.json).
            appName: 'limpeza',
            callbacks: {
                // Chamado quando a pagina termina de carregar. Vazio: nao ha nada a calcular.
                aoInicializar: () => {}
            }
        });
    }
}

// Cria o app e da a partida.
new LimpezaApp().inicializar();
