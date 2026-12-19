// PARA QUEM NUNCA PROGRAMOU
// Este é o único script da página do Limpeza Windows, e ele quase não faz nada sozinho:
// a página só explica o programa e oferece o download. O trabalho de limpar o PC é do
// aplicativo em limpeza/app/LimpezaWindows.cs, não deste arquivo.
//
// "import" pega emprestado um código que já existe em outro arquivo. "App" é o núcleo
// comum a todos os apps do Engenharia NATA (fica em src/core/app.js).
import { App } from '../src/core/app.js';

// O núcleo do site inicializa o tema e os idiomas da página de download.
// Pelo nome 'limpeza' ele sabe quais textos buscar (src/i18n/limpeza.json) e troca, na
// página, cada elemento marcado como traduzível pelo texto no idioma escolhido. Também
// cria os botões flutuantes de idioma (as bandeiras) e de tema claro ou escuro.
new App({ appName: 'limpeza' }).inicializar();
