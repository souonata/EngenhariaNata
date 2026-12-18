// Limpeza Windows — pagina de apresentacao e download do aplicativo.
//
// Nao ha calculo aqui: o app e informativo. O instalador (LimpezaWindows-Setup.exe)
// fica em public/limpeza/ e e copiado como esta para o build; o codigo-fonte do
// aplicativo de Windows esta em limpeza/app/.

import { App } from '../src/core/app.js';

class LimpezaApp extends App {
    constructor() {
        super({
            appName: 'limpeza',
            callbacks: {
                aoInicializar: () => {}
            }
        });
    }
}

new LimpezaApp().inicializar();
