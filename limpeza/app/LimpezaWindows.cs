// Limpeza Windows - criado por engnata.eu (Engenharia NATA)
// Aplicativo único: interface gráfica, execução agendada (/auto), instalador e desinstalador.
// Trilíngue (português, italiano e sueco). Compila com o csc.exe do .NET Framework 4.x (C# 5).
//
// =====================================================================================
//  COMO LER ESTE ARQUIVO (para quem nunca programou)
// =====================================================================================
//  O programa inteiro está neste único arquivo, escrito na linguagem C#.
//  Tudo o que vem depois de "//" numa linha é COMENTÁRIO: o computador ignora, serve só
//  para explicar o código a quem lê. Os comentários daqui foram escritos para um leigo.
//
//  Algumas palavras que aparecem o tempo todo:
//    class      uma "caixa" que junta dados e ações sobre um mesmo assunto.
//    static     a caixa é única no programa (não se criam cópias dela).
//    void       ação que faz algo e não devolve resposta.
//    string     um texto.   int / long   um número inteiro.   bool   sim ou não (true/false).
//    if / else  "se... senão...".   foreach   "para cada item da lista, faça...".
//    try/catch  "tente fazer; se der erro, faça isto em vez de travar o programa".
//    return     termina a ação e devolve a resposta.
//
//  O arquivo está dividido em partes, nesta ordem:
//    1. Info        nomes, versão e endereços das pastas do próprio programa.
//    2. L           os textos em português, italiano e sueco.
//    3. Config      as preferências do usuário, guardadas no Registro do Windows.
//    4. Motor       o coração do programa: mede e apaga os arquivos.
//    5. Discos      descobre se o disco é SSD ou HD e cuida da desfragmentação.
//    6. Agenda      cria a limpeza automática no Agendador de Tarefas do Windows.
//    7. Instalador  instala e desinstala o programa.
//    8. Tema        cores do modo claro e do modo escuro.
//    9. SobreForm, SeletorIdioma e MainForm   as janelas que o usuário vê.
//   10. Programa    o ponto de partida: decide o que fazer quando o .exe é aberto.
//
//  Dica: para entender o que o programa APAGA, vá direto à parte 4 (Motor), em "Alvos".
// =====================================================================================

// As linhas "using" avisam quais "caixas de ferramentas" prontas do Windows/.NET vamos usar
// (arquivos, janelas, registro, etc.), para não precisar escrever tudo do zero.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// "Etiqueta" do arquivo .exe: é o que aparece em Propriedades > Detalhes no Windows.
[assembly: AssemblyTitle("Limpeza Windows")]
[assembly: AssemblyDescription("Limpeza de arquivos temporários, logs e sobras do Windows - criado por engnata.eu")]
[assembly: AssemblyCompany("Engenharia NATA (engnata.eu)")]
[assembly: AssemblyProduct("Limpeza Windows")]
[assembly: AssemblyCopyright("© 2026 Engenharia NATA - engnata.eu")]

namespace EngNata.LimpezaWindows
{
    // ------------------------------------------------------------------ 1. Informações fixas
    // O build lê a versão em config/versions.json e a grava no executável.
    static class Info
    {
        public const string Nome = "Limpeza Windows";
        // A versão não é escrita aqui: o programa pergunta ao próprio .exe qual versão foi
        // carimbada nele na compilação. "ToString(3)" fica só com os três primeiros números (3.1.2).
        public static readonly string Versao = typeof(Info).Assembly.GetName().Version.ToString(3);
        // O nome da tarefa no Agendador de Tarefas do Windows é o próprio nome do programa.
        public const string Tarefa = Nome;
        public const string Autor = "Engenharia NATA (engnata.eu)";
        public const string Site = "https://www.engnata.eu";
        public const string Email = "nata@engnata.eu";
        public const string GitHub = "https://github.com/souonata/EngenhariaNata";
        // O "Registro" é o grande caderno de anotações do Windows. Estes são os dois "endereços"
        // onde o programa escreve: um para as preferências do usuário e outro que faz o programa
        // aparecer na lista de aplicativos instalados (de onde se desinstala).
        public const string ChaveConfig = @"SOFTWARE\EngNata\LimpezaWindows";
        public const string ChaveDesinstalar = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LimpezaWindowsEngNata";

        // Cores da marca Engenharia NATA. Os três números são vermelho, verde e azul (0 a 255).
        public static readonly Color Verde = Color.FromArgb(78, 114, 98);
        public static readonly Color Destaque = Color.FromArgb(45, 159, 163);

        // Em vez de escrever "C:\Program Files" à mão, perguntamos ao Windows onde ficam as pastas.
        // Assim funciona mesmo se o Windows estiver noutra letra de disco ou noutro idioma.
        // Pf = Arquivos de Programas; Pd = ProgramData (dados comuns); Menu = menu Iniciar.
        static string Pf { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); } }
        static string Pd { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); } }
        static string Menu { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms); } }

        // Os endereços do próprio programa: onde o .exe fica instalado, onde ele guarda os
        // diários de cada limpeza (os "logs") e onde fica o atalho do menu Iniciar.
        // "Path.Combine" junta os pedaços de um endereço pondo as barras "\" no lugar certo.
        public static string PastaInstalacao { get { return Path.Combine(Pf, "LimpezaWindows"); } }
        public static string ExeInstalado { get { return Path.Combine(PastaInstalacao, "LimpezaWindows.exe"); } }
        public static string PastaDados { get { return Path.Combine(Pd, "LimpezaWindows"); } }
        public static string PastaLogs { get { return Path.Combine(PastaDados, "logs"); } }
        public static string Atalho { get { return Path.Combine(Menu, "Limpeza Windows.lnk"); } }

        // Transforma um número de bytes em texto legível: "512 KB", "37,9 MB", "1,25 GB".
        // "1L << 30" é um jeito curto de escrever 1.073.741.824 (os bytes de 1 GB);
        // "1L << 20" é 1.048.576 (1 MB).
        public static string Tamanho(long bytes)
        {
            if (bytes < 0) return "—";      // número negativo = "tamanho desconhecido"
            if (bytes >= 1L << 30) return (bytes / (double)(1L << 30)).ToString("N2", L.Cultura) + " GB";
            if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("N1", L.Cultura) + " MB";
            return (bytes / 1024.0).ToString("N0", L.Cultura) + " KB";
        }

        // Abre uma pasta ou um endereço da internet, como se o usuário tivesse dado dois cliques.
        public static void Abrir(string alvo)
        {
            // Via Explorer, para o navegador não abrir com privilégios de administrador.
            try { Process.Start("explorer.exe", "\"" + alvo + "\""); } catch { }
        }
    }

    // ------------------------------------------------------------------ 2. Idiomas
    // As chaves são os textos em português; a tabela traz italiano e sueco.
    //
    // Como funciona: no resto do código, todo texto que o usuário vê é escrito em português
    // dentro de L.T("..."). Essa ação procura o texto numa tabela, como num dicionário: se o
    // programa estiver em italiano ou sueco, devolve a tradução; se estiver em português (ou
    // se a tradução não existir), devolve o próprio texto. "L" é só um nome curto de "Língua".
    static class L
    {
        public static int Idioma = 1;                       // 1 português, 2 italiano, 3 sueco
        public static int Forcado = 0;                      // uso interno (testes)
        public static CultureInfo Cultura = new CultureInfo("pt-BR");
        static readonly Dictionary<string, string[]> tabela = new Dictionary<string, string[]>();

        // preferencia: 0 segue o Windows, 1 português, 2 italiano, 3 sueco
        // Escolhe o idioma. Se o usuário deixou em "Sistema" (0), olha em que língua está o
        // Windows: italiano -> 2, sueco -> 3, qualquer outra -> português.
        // A forma "condição ? A : B" significa "se a condição for verdadeira, A; senão, B".
        public static void Definir(int preferencia)
        {
            int i = Forcado > 0 ? Forcado : preferencia;
            if (i < 1 || i > 3)
            {
                string s = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                i = s == "it" ? 2 : s == "sv" ? 3 : 1;
            }
            Idioma = i;
            Cultura = new CultureInfo(i == 2 ? "it-IT" : i == 3 ? "sv-SE" : "pt-BR");
        }

        // T de "Traduzir": recebe o texto em português e devolve no idioma em uso.
        public static string T(string pt)
        {
            string[] v;
            if (Idioma > 1 && tabela.TryGetValue(pt, out v)) return v[Idioma - 2];
            return pt;
        }

        // F de "Formatar": traduz e depois troca os marcadores {0}, {1}, {2}... pelos valores
        // informados. Ex.: F("Disco {0}: {1} livres", "C", "300 GB") vira "Disco C: 300 GB livres".
        // A "Cultura" decide detalhes como vírgula ou ponto nos números e o nome dos meses.
        public static string F(string pt, params object[] args) { return string.Format(Cultura, T(pt), args); }

        // A de "Adicionar": guarda na tabela uma linha do dicionário (português, italiano, sueco).
        static void A(string pt, string it, string sv) { tabela[pt] = new[] { it, sv }; }

        // Este bloco roda uma única vez, quando o programa abre, e preenche o dicionário inteiro.
        // Cada linha A(...) é um texto nas três línguas. "\n" dentro de um texto é uma quebra de linha.
        static L()
        {
            // --- Janela principal
            A("Mantenha o PC leve  •  criado por engnata.eu", "Mantieni il PC leggero  •  creato da engnata.eu", "Håll datorn snabb  •  skapad av engnata.eu");
            A("Item a limpar", "Elemento da pulire", "Objekt att rensa");
            A("O que é removido", "Cosa viene rimosso", "Vad som tas bort");
            A("A limpar", "Da pulire", "Att rensa");
            A("Arquivos", "File", "Filer");
            A("Ocupado na pasta", "Occupato nella cartella", "Upptaget i mappen");
            A("Pasta", "Cartella", "Mapp");
            A("Analisar", "Analizza", "Analysera");
            A("Limpar agora", "Pulisci ora", "Rensa nu");
            A("Excluir todos os arquivos, independentemente da data do último uso (não recomendado)",
              "Elimina tutti i file, indipendentemente dalla data dell'ultimo utilizzo (sconsigliato)",
              "Ta bort alla filer, oavsett när de senast användes (rekommenderas inte)");
            A("Com esta opção, a limpeza apaga também os arquivos recentes dessas pastas, inclusive os que programas abertos ou instalações em andamento podem precisar.\n\nIsso pode fazer um programa falhar ou deixar o Windows mais lento nos primeiros dias (o Prefetch é recriado do zero).\n\nA opção vale também para a limpeza automática. Ativar mesmo assim?",
              "Con questa opzione la pulizia elimina anche i file recenti di queste cartelle, compresi quelli che possono servire a programmi aperti o a installazioni in corso.\n\nUn programma potrebbe bloccarsi e Windows potrebbe risultare più lento nei primi giorni (il Prefetch viene ricreato da zero).\n\nL'opzione vale anche per la pulizia automatica. Attivarla comunque?",
              "Med det här alternativet tar rensningen även bort nya filer i mapparna, också sådana som öppna program eller pågående installationer kan behöva.\n\nEtt program kan krascha och Windows kan bli långsammare de första dagarna (Prefetch byggs upp från noll).\n\nAlternativet gäller även den automatiska rensningen. Vill du aktivera det ändå?");
            A("Limpeza automática", "Pulizia automatica", "Automatisk rensning");
            A("Ativar a limpeza automática recorrente", "Attiva la pulizia automatica periodica", "Aktivera återkommande automatisk rensning");
            A("Frequência:", "Frequenza:", "Frekvens:");
            A("Diária", "Giornaliera", "Dagligen");
            A("Semanal", "Settimanale", "Varje vecka");
            A("Quinzenal", "Ogni due settimane", "Varannan vecka");
            A("Mensal", "Mensile", "Varje månad");
            A("Trimestral", "Trimestrale", "Varje kvartal");
            A("Anual", "Annuale", "Varje år");
            A("Dia:", "Giorno:", "Dag:");
            A("Mês:", "Mese:", "Månad:");
            A("A partir de:", "A partire da:", "Från och med:");
            A("Hora:", "Ora:", "Tid:");
            A("Salvar agendamento", "Salva pianificazione", "Spara schema");
            A("Adiar próxima limpeza  ▾", "Rimanda la prossima pulizia  ▾", "Skjut upp nästa rensning  ▾");
            A("Adiar 1 dia", "Rimanda di 1 giorno", "Skjut upp 1 dag");
            A("Adiar 3 dias", "Rimanda di 3 giorni", "Skjut upp 3 dagar");
            A("Adiar 1 semana", "Rimanda di 1 settimana", "Skjut upp 1 vecka");
            A("Adiar 1 mês", "Rimanda di 1 mese", "Skjut upp 1 månad");
            A("Cancelar adiamento", "Annulla il rinvio", "Ångra uppskjutningen");
            A("Verificar desfragmentação", "Verifica deframmentazione", "Kontrollera defragmentering");
            A("Abrir registros", "Apri i registri", "Öppna loggar");
            A("Sobre", "Informazioni", "Om");
            A("Idioma:", "Lingua:", "Språk:");
            A("Sistema", "Sistema", "System");
            A("Claro", "Chiaro", "Ljust");
            A("Escuro", "Scuro", "Mörkt");
            A("criado por engnata.eu", "creato da engnata.eu", "skapad av engnata.eu");

            // --- Discos
            A("Disco {0}: {1} livres de {2}  —  {3}", "Disco {0}: {1} liberi su {2}  —  {3}", "Disk {0}: {1} ledigt av {2}  —  {3}");
            A("SSD - desfragmentação não é necessária (o Windows já faz TRIM)", "SSD - la deframmentazione non serve (Windows esegue già il TRIM)", "SSD - defragmentering behövs inte (Windows kör redan TRIM)");
            A("HD - pode precisar de desfragmentação", "HDD - può richiedere la deframmentazione", "Hårddisk - kan behöva defragmenteras");
            A("tipo de disco não identificado - desfragmentação ignorada por segurança", "tipo di disco non identificato - deframmentazione ignorata per sicurezza", "okänd disktyp - defragmentering hoppas över för säkerhets skull");
            A("Nenhum disco fixo NTFS encontrado.", "Nessun disco fisso NTFS trovato.", "Ingen fast NTFS-disk hittades.");

            // --- Análise e limpeza
            A("Analisando pastas...", "Analisi delle cartelle...", "Analyserar mappar...");
            A("Selecionado para limpeza: {0} em {1:N0} arquivos", "Selezionato per la pulizia: {0} in {1:N0} file", "Valt för rensning: {0} i {1:N0} filer");
            A("indisponível", "non disponibile", "otillgänglig");
            A("Marque pelo menos um item da lista para limpar.", "Seleziona almeno un elemento dell'elenco da pulire.", "Markera minst ett objekt i listan att rensa.");
            A("Limpar agora os {0} itens marcados?", "Pulire ora i {0} elementi selezionati?", "Rensa de {0} markerade objekten nu?");
            A("Só são removidos arquivos antigos, conforme a coluna \"O que é removido\". Arquivos em uso são ignorados.",
              "Vengono rimossi solo i file vecchi, come indicato nella colonna \"Cosa viene rimosso\". I file in uso vengono ignorati.",
              "Bara gamla filer tas bort, enligt kolumnen \"Vad som tas bort\". Filer som används hoppas över.");
            A("ATENÇÃO: a opção de excluir todos os arquivos está ativa. Arquivos recentes também serão apagados; só os que estiverem em uso são ignorados.",
              "ATTENZIONE: l'opzione per eliminare tutti i file è attiva. Verranno eliminati anche i file recenti; vengono ignorati solo quelli in uso.",
              "VARNING: alternativet att ta bort alla filer är aktivt. Även nya filer tas bort; bara filer som används hoppas över.");
            A("Dependendo do tamanho, a remoção pode levar vários minutos ou até horas. Não desligue o PC durante o processo.",
              "A seconda delle dimensioni, la rimozione può richiedere diversi minuti o anche ore. Non spegnere il PC durante il processo.",
              "Beroende på storleken kan borttagningen ta flera minuter eller till och med timmar. Stäng inte av datorn under tiden.");
            A("Limpando: {0}...   Pode levar de minutos a horas. Não desligue o PC.", "Pulizia: {0}...   Può richiedere da minuti a ore. Non spegnere il PC.", "Rensar: {0}...   Kan ta minuter till timmar. Stäng inte av datorn.");
            A("Limpeza concluída.\n\nEspaço liberado: {0}\nArquivos removidos: {1:N0}", "Pulizia completata.\n\nSpazio liberato: {0}\nFile rimossi: {1:N0}", "Rensningen är klar.\n\nFrigjort utrymme: {0}\nBorttagna filer: {1:N0}");
            A("\nIgnorados (em uso ou protegidos): {0:N0}", "\nIgnorati (in uso o protetti): {0:N0}", "\nHoppades över (används eller skyddade): {0:N0}");

            // --- Agendamento
            A("Limpeza automática desativada.", "Pulizia automatica disattivata.", "Automatisk rensning är avstängd.");
            A("Próxima limpeza automática: {0:dddd, d 'de' MMMM 'de' yyyy} às {0:HH:mm}", "Prossima pulizia automatica: {0:dddd d MMMM yyyy} alle {0:HH:mm}", "Nästa automatiska rensning: {0:dddd d MMMM yyyy} kl. {0:HH:mm}");
            A("  (adiada)", "  (rimandata)", "  (uppskjuten)");
            A("Próxima limpeza automática: sem data definida.", "Prossima pulizia automatica: nessuna data definita.", "Nästa automatiska rensning: inget datum angivet.");
            A("A tarefa agendada não foi encontrada - clique em \"Salvar agendamento\".", "Attività pianificata non trovata - fai clic su \"Salva pianificazione\".", "Den schemalagda aktiviteten hittades inte - klicka på \"Spara schema\".");
            A("Última limpeza: ainda não foi executada.", "Ultima pulizia: non ancora eseguita.", "Senaste rensning: har inte körts ännu.");
            A("Última limpeza: {0:dd/MM/yyyy HH:mm}  —  {1} liberados ({2:N0} arquivos) - {3}", "Ultima pulizia: {0:dd/MM/yyyy HH:mm}  —  {1} liberati ({2:N0} file) - {3}", "Senaste rensning: {0:yyyy-MM-dd HH:mm}  —  {1} frigjort ({2:N0} filer) - {3}");
            A("automática", "automatica", "automatisk");
            A("manual", "manuale", "manuell");
            A("Agendamento salvo.", "Pianificazione salvata.", "Schemat har sparats.");
            A("Não foi possível atualizar o agendamento:\n\n{0}", "Impossibile aggiornare la pianificazione:\n\n{0}", "Det gick inte att uppdatera schemat:\n\n{0}");
            A("Não foi possível gravar as preferências.", "Impossibile salvare le preferenze.", "Det gick inte att spara inställningarna.");

            // --- Desfragmentação
            A("Desfragmentação", "Deframmentazione", "Defragmentering");
            A("Este computador não tem disco rígido (HD) para desfragmentar.\n\nDiscos SSD não precisam de desfragmentação: o Windows já faz a otimização (TRIM) automaticamente, e desfragmentar só causaria desgaste desnecessário.",
              "Questo computer non ha dischi rigidi (HDD) da deframmentare.\n\nI dischi SSD non richiedono deframmentazione: Windows esegue già l'ottimizzazione (TRIM) in automatico e deframmentare causerebbe solo usura inutile.",
              "Den här datorn har ingen hårddisk (HDD) att defragmentera.\n\nSSD-diskar behöver inte defragmenteras: Windows sköter redan optimeringen (TRIM) automatiskt, och defragmentering skulle bara ge onödigt slitage.");
            A("Analisando fragmentação...", "Analisi della frammentazione...", "Analyserar fragmentering...");
            A("{0}: {1}% fragmentado - não precisa desfragmentar.", "{0}: {1}% frammentato - non serve deframmentare.", "{0}: {1} % fragmenterad - behöver inte defragmenteras.");
            A("{0}: {1}% fragmentado - desfragmentação adiada por você.", "{0}: {1}% frammentato - deframmentazione rimandata da te.", "{0}: {1} % fragmenterad - du sköt upp defragmenteringen.");
            A("Desfragmentando {0}: (pode demorar)...", "Deframmentazione di {0}: (può richiedere tempo)...", "Defragmenterar {0}: (kan ta tid)...");
            A("{0}: desfragmentação concluída.", "{0}: deframmentazione completata.", "{0}: defragmenteringen är klar.");
            A("{0}: desfragmentação finalizada com código {1}.", "{0}: deframmentazione terminata con codice {1}.", "{0}: defragmenteringen avslutades med kod {1}.");
            A("{0}: falha - {1}", "{0}: errore - {1}", "{0}: fel - {1}");
            A("O disco {0}: está {1}% fragmentado e o Windows recomenda desfragmentar.\n\nDeseja desfragmentar agora?\n\nO processo pode demorar de alguns minutos a algumas horas. Você pode continuar usando o computador, mas ele pode ficar mais lento durante a tarefa. Não desligue o PC durante o processo.",
              "Il disco {0}: è frammentato al {1}% e Windows consiglia di deframmentarlo.\n\nVuoi deframmentare ora?\n\nIl processo può richiedere da alcuni minuti ad alcune ore. Puoi continuare a usare il computer, ma potrebbe essere più lento durante l'operazione. Non spegnere il PC durante il processo.",
              "Disken {0}: är {1} % fragmenterad och Windows rekommenderar defragmentering.\n\nVill du defragmentera nu?\n\nDet kan ta från några minuter till några timmar. Du kan fortsätta använda datorn, men den kan bli långsammare under tiden. Stäng inte av datorn under processen.");
            A("Desfragmentação do disco {0}: concluída.", "Deframmentazione del disco {0}: completata.", "Defragmenteringen av disk {0}: är klar.");

            // --- Instalação
            A("Instalar o {0} {1} neste computador?\n\n• Atalho no menu Iniciar\n• Limpeza automática mensal (pode ser alterada no aplicativo)\n• Desinstalação pelo Painel de Controle\n\nCriado por engnata.eu - Engenharia NATA",
              "Installare {0} {1} su questo computer?\n\n• Collegamento nel menu Start\n• Pulizia automatica mensile (modificabile nell'app)\n• Disinstallazione dal Pannello di controllo\n\nCreato da engnata.eu - Engenharia NATA",
              "Vill du installera {0} {1} på den här datorn?\n\n• Genväg på Start-menyn\n• Automatisk rensning varje månad (kan ändras i appen)\n• Avinstallation via Kontrollpanelen\n\nSkapad av engnata.eu - Engenharia NATA");
            A("Instalar {0}", "Installa {0}", "Installera {0}");
            A("{0} {1} foi instalado.\n\nVocê o encontra no menu Iniciar e pode desinstalá-lo pelo Painel de Controle.\n\nCriado por engnata.eu - Engenharia NATA",
              "{0} {1} è stato installato.\n\nLo trovi nel menu Start e puoi disinstallarlo dal Pannello di controllo.\n\nCreato da engnata.eu - Engenharia NATA",
              "{0} {1} har installerats.\n\nDu hittar appen på Start-menyn och kan avinstallera den via Kontrollpanelen.\n\nSkapad av engnata.eu - Engenharia NATA");
            A("Não foi possível instalar:\n\n{0}", "Impossibile installare:\n\n{0}", "Det gick inte att installera:\n\n{0}");
            A("Deseja remover o {0} e a limpeza automática agendada?", "Vuoi rimuovere {0} e la pulizia automatica pianificata?", "Vill du ta bort {0} och den schemalagda automatiska rensningen?");
            A("Desinstalar {0}", "Disinstalla {0}", "Avinstallera {0}");
            A("{0} foi removido deste computador.\n\nObrigado por usar - engnata.eu", "{0} è stato rimosso da questo computer.\n\nGrazie per averlo usato - engnata.eu", "{0} har tagits bort från den här datorn.\n\nTack för att du använde appen - engnata.eu");
            A("Limpeza de arquivos temporários do Windows - criado por engnata.eu", "Pulizia dei file temporanei di Windows - creato da engnata.eu", "Rensning av tillfälliga filer i Windows - skapad av engnata.eu");
            A("Remove arquivos temporários, logs e sobras antigas e verifica se o HD precisa de desfragmentação. Criado por engnata.eu.",
              "Rimuove file temporanei, log e residui vecchi e verifica se il disco rigido va deframmentato. Creato da engnata.eu.",
              "Tar bort tillfälliga filer, loggar och gamla rester och kontrollerar om hårddisken behöver defragmenteras. Skapad av engnata.eu.");

            // --- Sobre
            A("Sobre o {0}", "Informazioni su {0}", "Om {0}");
            A("Versão {0}", "Versione {0}", "Version {0}");
            A("Criado por engnata.eu", "Creato da engnata.eu", "Skapad av engnata.eu");
            A("Engenheiro Nata - Engenharia NATA\nFerramentas práticas de engenharia, energia e finanças.", "Ingegnere Nata - Engenharia NATA\nStrumenti pratici di ingegneria, energia e finanza.", "Ingenjör Nata - Engenharia NATA\nPraktiska verktyg för teknik, energi och ekonomi.");
            A("Mantém o PC leve removendo arquivos temporários, logs e sobras antigas do Windows, e avisa quando um disco rígido precisa de desfragmentação.",
              "Mantiene il PC leggero rimuovendo file temporanei, log e vecchi residui di Windows, e avvisa quando un disco rigido va deframmentato.",
              "Håller datorn snabb genom att ta bort tillfälliga filer, loggar och gamla rester i Windows, och säger till när en hårddisk behöver defragmenteras.");
            A("Fechar", "Chiudi", "Stäng");

            // --- Itens da lista
            A("Temporários do usuário (%TEMP%)", "File temporanei dell'utente (%TEMP%)", "Användarens tillfälliga filer (%TEMP%)");
            A("Temporários do Windows", "File temporanei di Windows", "Windows tillfälliga filer");
            A("Prefetch (entradas antigas)", "Prefetch (voci vecchie)", "Prefetch (gamla poster)");
            A("Downloads do Windows Update", "Download di Windows Update", "Hämtningar från Windows Update");
            A("Cache de Otimização de Entrega", "Cache di Ottimizzazione recapito", "Cache för Leveransoptimering");
            A("Backups de componentes do Windows", "Backup dei componenti di Windows", "Säkerhetskopior av Windows-komponenter");
            A("Relatórios de erro (sistema)", "Segnalazioni errori (sistema)", "Felrapporter (system)");
            A("Fila de relatórios (sistema)", "Coda segnalazioni (sistema)", "Rapportkö (system)");
            A("Relatórios de erro (usuário)", "Segnalazioni errori (utente)", "Felrapporter (användare)");
            A("Fila de relatórios (usuário)", "Coda segnalazioni (utente)", "Rapportkö (användare)");
            A("Despejos de falha de programas", "Dump di arresto dei programmi", "Kraschdumpar från program");
            A("Minidumps (tela azul)", "Minidump (schermata blu)", "Minidumpar (blåskärm)");
            A("Despejos do kernel", "Dump del kernel", "Kärndumpar");
            A("Despejo de memória completo", "Dump completo della memoria", "Fullständig minnesdump");
            A("Logs CBS compactados", "Log CBS compressi", "Komprimerade CBS-loggar");
            A("Logs CBS antigos", "Log CBS vecchi", "Gamla CBS-loggar");
            A("Logs do DISM", "Log di DISM", "DISM-loggar");
            A("Todo o cache", "Tutta la cache", "Hela cachen");
            A("Componentes substituídos", "Componenti sostituiti", "Ersatta komponenter");
            A("{0} com mais de {1} dias", "{0} più vecchi di {1} giorni", "{0} äldre än {1} dagar");
            A("{0} (todos)", "{0} (tutti)", "{0} (alla)");

            // --- Registros (logs)
            A("===== Limpeza automática - {0} {1} (engnata.eu) =====", "===== Pulizia automatica - {0} {1} (engnata.eu) =====", "===== Automatisk rensning - {0} {1} (engnata.eu) =====");
            A("===== Limpeza manual - {0} {1} (engnata.eu) =====", "===== Pulizia manuale - {0} {1} (engnata.eu) =====", "===== Manuell rensning - {0} {1} (engnata.eu) =====");
            A("Opção ativa: excluir todos os arquivos, independentemente da data.", "Opzione attiva: eliminare tutti i file, indipendentemente dalla data.", "Aktivt alternativ: ta bort alla filer oavsett datum.");
            A("{0,-40} {1,7} arquivos  {2,10}{3}", "{0,-40} {1,7} file  {2,10}{3}", "{0,-40} {1,7} filer  {2,10}{3}");
            A("  ({0} em uso/protegidos, ignorados)", "  ({0} in uso/protetti, ignorati)", "  ({0} används/skyddade, överhoppade)");
            A("{0}: DISM finalizado (código {1}).", "{0}: DISM terminato (codice {1}).", "{0}: DISM avslutades (kod {1}).");
            A("TOTAL removido: {0} arquivos, {1}", "TOTALE rimosso: {0} file, {1}", "TOTALT borttaget: {0} filer, {1}");
            A("--- Verificação de desfragmentação ---", "--- Verifica della deframmentazione ---", "--- Kontroll av defragmentering ---");
            A("{0}: HD com {1}% de fragmentação. Recomendado desfragmentar: {2}", "{0}: HDD frammentato al {1}%. Deframmentazione consigliata: {2}", "{0}: hårddisk med {1} % fragmentering. Defragmentering rekommenderas: {2}");
            A("{0}: usuário autorizou. Desfragmentando...", "{0}: autorizzato dall'utente. Deframmentazione...", "{0}: användaren godkände. Defragmenterar...");
            A("{0}: usuário optou por não desfragmentar agora.", "{0}: l'utente ha scelto di non deframmentare ora.", "{0}: användaren valde att inte defragmentera nu.");
            A("===== Fim =====", "===== Fine =====", "===== Slut =====");
        }
    }

    // ------------------------------------------------------------------ 3. Configuração (registro)
    // As preferências do usuário: se a limpeza automática está ligada, de quanto em quanto
    // tempo, a que horas, quais itens ele desmarcou, tema, idioma e o resultado da última limpeza.
    // "Carregar" lê tudo do Registro do Windows; "Salvar" grava de volta. É por isso que as
    // escolhas continuam lá depois de fechar o programa ou reiniciar o computador.
    // Os valores escritos abaixo (= true, = 3, = "11:00"...) são os PADRÕES de uma instalação nova.
    class Config
    {
        public bool Ativo = true;
        public int Frequencia = 3;          // 0 diária, 1 semanal, 2 quinzenal, 3 mensal, 4 trimestral, 5 anual
        public int DiaSemana = 0;           // 0 = domingo
        public int DiaMes = 1;
        public int Mes = DateTime.Now.Month;
        public string Hora = "11:00";
        public DateTime? AdiadaPara;        // data do adiamento; o "?" quer dizer "pode estar vazio"
        public string Desativados = "";     // itens desmarcados na lista, separados por vírgula
        public bool IgnorarIdade = false;   // excluir tudo, independentemente da data (não recomendado)
        public DateTime? UltimaExecucao;
        public long UltimoBytes;
        public int UltimoArqs;
        public bool UltimoAutomatico;
        public int Tema = 0;                // 0 segue o Windows, 1 claro, 2 escuro
        public int Idioma = 0;              // 0 segue o Windows, 1 português, 2 italiano, 3 sueco

        // Formato usado para guardar datas como texto: ano-mês-dia, "T", hora:minuto:segundo.
        // É um formato internacional, que não muda com o idioma do Windows.
        const string Iso = "yyyy-MM-ddTHH:mm:ss";

        // Converte o texto "11:00" numa hora de verdade. Se o texto estiver estragado, usa 11:00.
        public TimeSpan HoraTs
        {
            get
            {
                TimeSpan t;
                return TimeSpan.TryParse(Hora, CultureInfo.InvariantCulture, out t) ? t : new TimeSpan(11, 0, 0);
            }
        }

        // Responde se o usuário desmarcou um item da lista. As vírgulas em volta evitam confusão
        // entre apelidos parecidos: procurar ",log," não encontra nada dentro de ",cbs_log,".
        public bool EstaDesativado(string id) { return ("," + Desativados + ",").Contains("," + id + ","); }

        // Lê do Registro uma data guardada como texto. Se estiver vazia ou estragada, devolve
        // "sem data" (null) em vez de dar erro.
        static DateTime? LerData(RegistryKey k, string nome)
        {
            DateTime d;
            return DateTime.TryParseExact(Convert.ToString(k.GetValue(nome, "")), Iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? d : (DateTime?)null;
        }

        // Lê as preferências do Registro. Em cada linha, o segundo valor de GetValue("Nome", padrão)
        // é o que vale se aquela anotação ainda não existir. Se qualquer coisa der errado
        // (o "catch" vazio lá embaixo), o programa segue com os padrões em vez de travar.
        public static Config Carregar()
        {
            Config c = new Config();
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Info.ChaveConfig))
                {
                    if (k == null) return c;
                    c.Ativo = Convert.ToInt32(k.GetValue("Ativo", 1)) != 0;
                    c.Frequencia = Convert.ToInt32(k.GetValue("Frequencia", 3));
                    c.DiaSemana = Convert.ToInt32(k.GetValue("DiaSemana", 0));
                    c.DiaMes = Convert.ToInt32(k.GetValue("DiaMes", 1));
                    c.Mes = Convert.ToInt32(k.GetValue("Mes", DateTime.Now.Month));
                    c.Hora = Convert.ToString(k.GetValue("Hora", "11:00"));
                    c.Desativados = Convert.ToString(k.GetValue("Desativados", ""));
                    c.IgnorarIdade = Convert.ToInt32(k.GetValue("IgnorarIdade", 0)) != 0;
                    c.Tema = Convert.ToInt32(k.GetValue("Tema", 0));
                    c.Idioma = Convert.ToInt32(k.GetValue("Idioma", 0));
                    c.UltimaExecucao = LerData(k, "UltimaExecucao");
                    long b; long.TryParse(Convert.ToString(k.GetValue("UltimoBytes", "0")), out b); c.UltimoBytes = b;
                    c.UltimoArqs = Convert.ToInt32(k.GetValue("UltimoArqs", 0));
                    c.UltimoAutomatico = Convert.ToInt32(k.GetValue("UltimoAutomatico", 0)) != 0;
                    DateTime? adiada = LerData(k, "AdiadaPara");
                    if (adiada.HasValue && adiada.Value > DateTime.Now) c.AdiadaPara = adiada;
                }
            }
            catch { }
            return c;
        }

        // Anota o resultado de uma limpeza: quando foi, quanto liberou, quantos arquivos saíram
        // e se foi automática ou manual. É o que a janela mostra em "Última limpeza".
        public void RegistrarLimpeza(long bytes, int arquivos, bool automatica)
        {
            UltimaExecucao = DateTime.Now;
            UltimoBytes = bytes;
            UltimoArqs = arquivos;
            UltimoAutomatico = automatica;
            Salvar();
        }

        // Grava as preferências no Registro. Devolve true se conseguiu e false se não
        // (por exemplo, se o programa não estiver rodando como administrador).
        public bool Salvar()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Info.ChaveConfig))
                {
                    k.SetValue("Ativo", Ativo ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("Frequencia", Frequencia, RegistryValueKind.DWord);
                    k.SetValue("DiaSemana", DiaSemana, RegistryValueKind.DWord);
                    k.SetValue("DiaMes", DiaMes, RegistryValueKind.DWord);
                    k.SetValue("Mes", Mes, RegistryValueKind.DWord);
                    k.SetValue("Hora", Hora);
                    k.SetValue("Desativados", Desativados);
                    k.SetValue("IgnorarIdade", IgnorarIdade ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("Tema", Tema, RegistryValueKind.DWord);
                    k.SetValue("Idioma", Idioma, RegistryValueKind.DWord);
                    k.SetValue("UltimaExecucao", UltimaExecucao.HasValue ? UltimaExecucao.Value.ToString(Iso, CultureInfo.InvariantCulture) : "");
                    k.SetValue("UltimoBytes", UltimoBytes.ToString(CultureInfo.InvariantCulture));
                    k.SetValue("UltimoArqs", UltimoArqs, RegistryValueKind.DWord);
                    k.SetValue("UltimoAutomatico", UltimoAutomatico ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("AdiadaPara", AdiadaPara.HasValue ? AdiadaPara.Value.ToString(Iso, CultureInfo.InvariantCulture) : "");
                }
                return true;
            }
            catch { return false; }
        }
    }

    // ------------------------------------------------------------------ 4. Motor de limpeza
    // Há quatro "tipos" de coisa a limpar:
    //   Pasta         uma pasta comum: o programa olha arquivo por arquivo.
    //   Arquivo       um único arquivo (o MEMORY.DMP).
    //   CacheEntrega  limpo por um comando do próprio Windows.
    //   Dism          limpo pela ferramenta DISM do próprio Windows.
    enum TipoAlvo { Pasta, Arquivo, CacheEntrega, Dism }

    // Um "alvo" é uma linha da lista que aparece na janela: um lugar a ser limpo.
    class Alvo
    {
        // Id       apelido interno, usado para lembrar quais itens o usuário desmarcou.
        // Nome     o que aparece na janela.     Caminho  o endereço da pasta ou do arquivo.
        // Filtro   quais arquivos interessam: "*" = todos, "*.pf" = só os terminados em .pf.
        public string Id, Nome, Caminho, Filtro = "*";
        public int Dias;                    // só apaga o que tiver MAIS dias do que isto
        public bool Recursivo = true;       // true = entra também nas subpastas
        public TipoAlvo Tipo = TipoAlvo.Pasta;

        // O texto da coluna "O que é removido": por exemplo "*.pf com mais de 14 dias" ou,
        // com a opção não recomendada ligada, "*.pf (todos)".
        public string Criterio(bool ignorarIdade)
        {
            if (Tipo == TipoAlvo.CacheEntrega) return L.T("Todo o cache");
            if (Tipo == TipoAlvo.Dism) return L.T("Componentes substituídos");
            string f = Filtro == "*" || Tipo == TipoAlvo.Arquivo ? L.T("Arquivos") : Filtro;
            return ignorarIdade ? L.F("{0} (todos)", f) : L.F("{0} com mais de {1} dias", f, Dias);
        }
    }

    // O resultado de medir (ou limpar) um alvo: uma ficha com os números.
    class Medida
    {
        public long TotalBytes, RemBytes;       // quanto a pasta ocupa / quanto sai (ou saiu)
        public int TotalArqs, RemArqs, Falhas;  // quantos arquivos há / quantos saem / quantos não deu para apagar
        public bool Disponivel = true;          // false para caminhos ausentes ou bloqueados
    }

    // O "diário" de cada limpeza: um arquivo de texto (.log) onde o programa anota o que fez.
    // É o que o botão "Abrir registros" mostra. (Não confundir com o Registro do Windows.)
    class Registro : IDisposable
    {
        // "w" é a caneta que escreve no arquivo. Se não der para criar o arquivo, ela fica
        // vazia (null) e o programa segue limpando normalmente, só sem anotar.
        StreamWriter w;
        // Cria o arquivo do diário, com a data e a hora no nome: limpeza_2026-12-19_110000.log.
        public Registro()
        {
            try
            {
                Directory.CreateDirectory(Info.PastaLogs);
                string arquivo = Path.Combine(Info.PastaLogs, "limpeza_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".log");
                w = new StreamWriter(arquivo, false, new UTF8Encoding(true));
                w.AutoFlush = true;
            }
            catch { w = null; }
        }
        // Escreve uma linha no diário, com a hora na frente: "[11:00:03] ...".
        public void Escrever(string msg)
        {
            if (w == null) return;
            try { w.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg); } catch { }
        }
        // Ao terminar: fecha o arquivo e guarda só os 20 diários mais recentes, apagando os
        // mais velhos. Um programa de limpeza não pode ele mesmo acumular lixo.
        public void Dispose()
        {
            if (w != null) { try { w.Dispose(); } catch { } }
            try
            {
                foreach (FileInfo f in new DirectoryInfo(Info.PastaLogs).GetFiles("limpeza_*.log")
                             .OrderByDescending(x => x.LastWriteTime).Skip(20))
                    f.Delete();
            }
            catch { }
        }
    }

    // Cada operação mantém a opção de idade que estava ativa quando começou.
    //
    // O Motor é quem de fato mede e apaga. Ele tem duas ações principais: "Medir" (só conta,
    // não apaga nada: é a prévia que a janela mostra) e "LimparTudo" (apaga). As duas passam
    // pelo mesmo caminho de código, com um interruptor "apagar" desligado ou ligado. Por isso
    // a prévia e a limpeza sempre concordam sobre quais arquivos entram.
    // "ignorarIdade" é a opção não recomendada "excluir todos os arquivos".
    sealed class Motor
    {
        readonly bool ignorarIdade;

        public Motor(bool ignorarIdade)
        {
            this.ignorarIdade = ignorarIdade;
        }

        // *** A LISTA DO QUE O PROGRAMA LIMPA ***
        // Cada linha "l.Add(...)" abaixo é um item da lista da janela. Para saber exatamente
        // onde o programa mexe e com que prazo, basta ler estas linhas: Caminho é a pasta e
        // Dias é a idade mínima do arquivo para ser apagado. Nada fora desta lista é tocado.
        // (A página engnata.eu/limpeza explica para que o Windows usa cada uma destas pastas.)
        public static List<Alvo> Alvos()
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string dados = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            List<Alvo> l = new List<Alvo>();
            l.Add(new Alvo { Id = "temp_usuario", Nome = L.T("Temporários do usuário (%TEMP%)"), Caminho = Path.GetTempPath(), Dias = 2 });
            l.Add(new Alvo { Id = "temp_windows", Nome = L.T("Temporários do Windows"), Caminho = win + @"\Temp", Dias = 2 });
            l.Add(new Alvo { Id = "prefetch", Nome = L.T("Prefetch (entradas antigas)"), Caminho = win + @"\Prefetch", Dias = 14, Filtro = "*.pf", Recursivo = false });
            l.Add(new Alvo { Id = "wu_download", Nome = L.T("Downloads do Windows Update"), Caminho = win + @"\SoftwareDistribution\Download", Dias = 10 });
            l.Add(new Alvo { Id = "entrega", Nome = L.T("Cache de Otimização de Entrega"), Tipo = TipoAlvo.CacheEntrega,
                Caminho = win + @"\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache" });
            l.Add(new Alvo { Id = "dism", Nome = L.T("Backups de componentes do Windows"), Tipo = TipoAlvo.Dism, Caminho = win + @"\WinSxS" });
            l.Add(new Alvo { Id = "wer_sis_arq", Nome = L.T("Relatórios de erro (sistema)"), Caminho = dados + @"\Microsoft\Windows\WER\ReportArchive", Dias = 7 });
            l.Add(new Alvo { Id = "wer_sis_fila", Nome = L.T("Fila de relatórios (sistema)"), Caminho = dados + @"\Microsoft\Windows\WER\ReportQueue", Dias = 7 });
            l.Add(new Alvo { Id = "wer_usr_arq", Nome = L.T("Relatórios de erro (usuário)"), Caminho = local + @"\Microsoft\Windows\WER\ReportArchive", Dias = 7 });
            l.Add(new Alvo { Id = "wer_usr_fila", Nome = L.T("Fila de relatórios (usuário)"), Caminho = local + @"\Microsoft\Windows\WER\ReportQueue", Dias = 7 });
            l.Add(new Alvo { Id = "crashdumps", Nome = L.T("Despejos de falha de programas"), Caminho = local + @"\CrashDumps", Dias = 7 });
            l.Add(new Alvo { Id = "minidump", Nome = L.T("Minidumps (tela azul)"), Caminho = win + @"\Minidump", Dias = 30 });
            l.Add(new Alvo { Id = "kernel", Nome = L.T("Despejos do kernel"), Caminho = win + @"\LiveKernelReports", Dias = 30, Filtro = "*.dmp" });
            l.Add(new Alvo { Id = "memory_dmp", Nome = L.T("Despejo de memória completo"), Caminho = win + @"\MEMORY.DMP", Dias = 30, Tipo = TipoAlvo.Arquivo });
            l.Add(new Alvo { Id = "cbs_cab", Nome = L.T("Logs CBS compactados"), Caminho = win + @"\Logs\CBS", Dias = 30, Filtro = "*.cab", Recursivo = false });
            l.Add(new Alvo { Id = "cbs_log", Nome = L.T("Logs CBS antigos"), Caminho = win + @"\Logs\CBS", Dias = 30, Filtro = "CbsPersist*.log", Recursivo = false });
            l.Add(new Alvo { Id = "dism_log", Nome = L.T("Logs do DISM"), Caminho = win + @"\Logs\DISM", Dias = 30, Filtro = "*.log", Recursivo = false });
            return l;
        }

        // Transforma um filtro simples como "*.pf" numa regra que o computador sabe testar
        // contra o nome de cada arquivo ("*" = qualquer sequência de letras, "?" = uma letra).
        static Regex CriarFiltro(string padrao)
        {
            return new Regex("^" + Regex.Escape(padrao).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase);
        }

        // Uma junção em qualquer parte do caminho pode redirecionar a limpeza para outra pasta.
        // Uma "junção" é uma pasta que, na verdade, leva a outra pasta (um atalho que o Windows
        // segue sozinho). Esta ação sobe pelo endereço, pasta por pasta, até a raiz do disco. Se
        // encontrar uma junção ou algo que não existe, responde "não" e o alvo não é tocado.
        // É a trava que impede o programa de apagar arquivos fora dos lugares da lista.
        static bool CaminhoDireto(FileSystemInfo item)
        {
            while (item != null)
            {
                if (!item.Exists || (item.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                FileInfo arquivo = item as FileInfo;
                item = arquivo != null ? arquivo.Directory : ((DirectoryInfo)item).Parent;
            }
            return true;
        }

        // A prévia soma os candidatos. Ao limpar, só conta as exclusões bem-sucedidas.
        // Trata UM arquivo: soma o tamanho dele ao total da pasta e, se ele for "candidato"
        // (antigo o bastante e do tipo procurado), conta-o como removível ou o apaga de fato.
        // Arquivo em uso ou protegido não derruba o programa: entra na conta de "Falhas" e fica.
        // Dentro de uma pasta, a marca "somente leitura" é retirada antes de apagar; num arquivo
        // individual (o MEMORY.DMP) ela é respeitada.
        static void ProcessarArquivo(FileInfo arquivo, Alvo alvo, bool candidato, bool apagar, Medida m)
        {
            long tamanho = arquivo.Length;
            m.TotalBytes += tamanho;
            m.TotalArqs++;
            if (!candidato) return;
            if (apagar)
            {
                try
                {
                    if (alvo.Tipo == TipoAlvo.Pasta && arquivo.IsReadOnly) arquivo.IsReadOnly = false;
                    arquivo.Delete();
                }
                catch (IOException) { m.Falhas++; return; }
                catch (UnauthorizedAccessException) { m.Falhas++; return; }
            }
            m.RemBytes += tamanho;
            m.RemArqs++;
        }

        // Na análise, o total inclui subpastas mesmo quando só a raiz é limpa.
        // Passa por tudo o que há numa pasta. Para cada item:
        //   * junção: pula, sem entrar;
        //   * subpasta: entra nela chamando esta mesma ação (isso se chama "recursão") e, na
        //     limpeza, apaga a subpasta se ela ficou vazia e já era antiga;
        //   * arquivo: é candidato se for mais velho que o "limite" e o nome casar com o filtro.
        // "continue" quer dizer "passe para o próximo item".
        static void Percorrer(DirectoryInfo pasta, Alvo alvo, DateTime limite, Regex filtro, bool apagar, Medida m)
        {
            foreach (FileSystemInfo item in pasta.GetFileSystemInfos())
            {
                try
                {
                    // A lista pode ter sido obtida antes de uma mudança na subpasta.
                    if (apagar && item is DirectoryInfo) item.Refresh();
                    if ((item.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    DirectoryInfo subpasta = item as DirectoryInfo;
                    if (subpasta != null)
                    {
                        if (apagar && !alvo.Recursivo) continue;
                        DateTime modificada = subpasta.LastWriteTime;
                        // Sem filtro, a subpasta só contribui para o espaço ocupado.
                        Percorrer(subpasta, alvo, limite, alvo.Recursivo ? filtro : null, apagar, m);
                        if (apagar && modificada < limite && !subpasta.EnumerateFileSystemInfos().Any())
                            subpasta.Delete();
                        continue;
                    }

                    FileInfo arquivo = (FileInfo)item;
                    bool candidato = filtro != null && arquivo.LastWriteTime < limite && filtro.IsMatch(arquivo.Name);
                    ProcessarArquivo(arquivo, alvo, candidato, apagar, m);
                }
                // O arquivo pode desaparecer ou ficar inacessível durante a varredura.
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // Prepara e dispara o trabalho num alvo. O "limite" é a data de corte: agora menos os
        // dias do alvo. Arquivo modificado depois dela é recente demais e fica. Com a opção
        // "excluir todos" (ou no cache de entrega, sempre limpo por inteiro), o limite vira
        // "o fim dos tempos" (MaxValue), e então todo arquivo é mais antigo do que ele.
        // Antes de tudo, CaminhoDireto confere se o endereço é mesmo o que parece ser.
        Medida ProcessarArquivos(Alvo alvo, bool apagar)
        {
            Medida m = new Medida();
            DateTime limite = ignorarIdade || alvo.Tipo == TipoAlvo.CacheEntrega
                ? DateTime.MaxValue : DateTime.Now.AddDays(-alvo.Dias);
            try
            {
                if (alvo.Tipo == TipoAlvo.Arquivo)
                {
                    FileInfo arquivo = new FileInfo(alvo.Caminho);
                    m.Disponivel = CaminhoDireto(arquivo);
                    if (m.Disponivel) ProcessarArquivo(arquivo, alvo, arquivo.LastWriteTime < limite, apagar, m);
                }
                else
                {
                    DirectoryInfo pasta = new DirectoryInfo(alvo.Caminho);
                    // Uma pasta sem "pasta-mãe" seria a raiz de um disco (C:\): nunca é aceita como alvo.
                    m.Disponivel = pasta.Parent != null && CaminhoDireto(pasta);
                    if (m.Disponivel) Percorrer(pasta, alvo, limite, CriarFiltro(alvo.Filtro), apagar, m);
                }
            }
            catch (IOException) { m.Disponivel = false; }
            catch (UnauthorizedAccessException) { m.Disponivel = false; }
            return m;
        }

        // A prévia: conta o que seria removido, sem apagar nada.
        public Medida Medir(Alvo alvo)
        {
            // O espaço que o DISM vai liberar só é conhecido depois da execução.
            if (alvo.Tipo == TipoAlvo.Dism) return new Medida { TotalBytes = -1, RemBytes = -1 };
            return ProcessarArquivos(alvo, false);
        }

        // Roda outro programa do Windows sem mostrar janela e espera ele terminar.
        // Se passar do tempo máximo (em minutos), encerra-o. Devolve o "código de saída":
        // 0 costuma significar "deu certo"; -1 e -2 são avisos nossos de falha ou demora.
        static int Executar(string exe, string args, int minutos)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(minutos * 60000)) { try { p.Kill(); } catch { } return -2; }
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }

        // O cache e os componentes são geridos pelas ferramentas do Windows.
        // Limpa UM alvo, conforme o tipo, e anota o resultado no diário ("escrever"):
        //   CacheEntrega  chama o comando do próprio Windows (prazo de 10 minutos) e mede a
        //                 pasta antes e depois; a diferença é o que saiu.
        //   Dism          chama a ferramenta DISM, com prazo de 240 minutos (4 horas). Não dá
        //                 para saber quanto saiu, então só o código de saída é anotado.
        //   os demais     apaga arquivo por arquivo (ProcessarArquivos com "apagar" ligado).
        Medida Limpar(Alvo a, Action<string> escrever)
        {
            Medida m = new Medida();
            string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
            switch (a.Tipo)
            {
                case TipoAlvo.CacheEntrega:
                    Medida antes = Medir(a);
                    Executar(Path.Combine(sys, @"WindowsPowerShell\v1.0\powershell.exe"),
                        "-NoProfile -NonInteractive -Command \"Delete-DeliveryOptimizationCache -Force\"", 10);
                    Medida depois = Medir(a);
                    m.RemBytes = Math.Max(0, antes.TotalBytes - depois.TotalBytes);
                    m.RemArqs = Math.Max(0, antes.TotalArqs - depois.TotalArqs);
                    break;
                case TipoAlvo.Dism:
                    int cod = Executar(Path.Combine(sys, "Dism.exe"), "/Online /Cleanup-Image /StartComponentCleanup /Quiet /NoRestart", 240);
                    escrever(L.F("{0}: DISM finalizado (código {1}).", a.Nome, cod));
                    return m;
                default:
                    m = ProcessarArquivos(a, true);
                    break;
            }
            escrever(L.F("{0,-40} {1,7} arquivos  {2,10}{3}", a.Nome, m.RemArqs, Info.Tamanho(m.RemBytes),
                m.Falhas > 0 ? L.F("  ({0} em uso/protegidos, ignorados)", m.Falhas) : ""));
            return m;
        }

        // Limpa a lista informada; devolve o total liberado.
        // "progresso" é um aviso opcional: a cada item, o Motor conta à janela em qual está,
        // para ela mostrar "Limpando: ...". Na limpeza automática não há janela, então é vazio (null).
        public Medida LimparTudo(IEnumerable<Alvo> alvos, Action<string> escrever, Action<string> progresso = null)
        {
            Medida total = new Medida();
            if (ignorarIdade) escrever(L.T("Opção ativa: excluir todos os arquivos, independentemente da data."));
            foreach (Alvo a in alvos)
            {
                if (progresso != null) progresso(a.Nome);
                Medida m = Limpar(a, escrever);
                total.RemBytes += m.RemBytes; total.RemArqs += m.RemArqs; total.Falhas += m.Falhas;
            }
            escrever(L.F("TOTAL removido: {0} arquivos, {1}", total.RemArqs, Info.Tamanho(total.RemBytes)));
            return total;
        }

        // Execução agendada (sem janela). Pergunta ao usuário somente se um HD precisar de desfragmentação.
        // É isto que roda quando o Agendador de Tarefas chama o programa com "/auto":
        //   1. lê as preferências;  2. limpa os itens que o usuário deixou marcados;
        //   3. anota o resultado (é o "Última limpeza" da janela);
        //   4. confere os discos e, se um HD precisar, PERGUNTA antes de desfragmentar.
        public static void ExecucaoAutomatica()
        {
            Config c = Config.Carregar();
            L.Definir(c.Idioma);
            Motor motor = new Motor(c.IgnorarIdade);
            using (Registro log = new Registro())
            {
                log.Escrever(L.F("===== Limpeza automática - {0} {1} (engnata.eu) =====", Info.Nome, Info.Versao));
                Medida total = motor.LimparTudo(Alvos().Where(a => !c.EstaDesativado(a.Id)), log.Escrever);
                // Releia as preferências para preservar mudanças feitas durante a limpeza.
                Config.Carregar().RegistrarLimpeza(total.RemBytes, total.RemArqs, true);

                log.Escrever(L.T("--- Verificação de desfragmentação ---"));
                foreach (Disco d in Discos.Listar())
                {
                    // SSD (ou disco de tipo desconhecido): só anota e passa ao próximo. Nunca desfragmenta.
                    if (d.Tipo != "HDD") { log.Escrever(d.Letra + ": " + d.Descricao); continue; }
                    try
                    {
                        int pct; bool rec = Discos.Analisar(d.Letra, out pct);
                        log.Escrever(L.F("{0}: HD com {1}% de fragmentação. Recomendado desfragmentar: {2}", d.Letra, pct, rec));
                        if (!rec || !Environment.UserInteractive) continue;
                        if (Discos.Perguntar(d.Letra, pct))
                        {
                            log.Escrever(L.F("{0}: usuário autorizou. Desfragmentando...", d.Letra));
                            uint r = Discos.Desfragmentar(d.Letra);
                            log.Escrever(L.F("{0}: desfragmentação finalizada com código {1}.", d.Letra, r));
                            Discos.Mensagem(L.F("Desfragmentação do disco {0}: concluída.", d.Letra));
                        }
                        else log.Escrever(L.F("{0}: usuário optou por não desfragmentar agora.", d.Letra));
                    }
                    catch (Exception ex) { log.Escrever(L.F("{0}: falha - {1}", d.Letra, ex.Message)); }
                }
                log.Escrever(L.T("===== Fim ====="));
            }
        }
    }

    // ------------------------------------------------------------------ 5. Discos e desfragmentação
    // Num HD (disco rígido, com partes que giram), os pedaços de um arquivo podem ficar
    // espalhados, e a agulha de leitura perde tempo indo de um a outro: é a "fragmentação".
    // Desfragmentar é rearrumar os pedaços lado a lado. Num SSD (sem partes móveis) isso não
    // traz ganho e só gasta o disco, então o programa nunca desfragmenta um SSD.
    // A ficha de um disco: a letra (C, D...), o tipo e o espaço total e livre, em bytes.
    class Disco
    {
        public string Letra, Tipo;      // Tipo: SSD, HDD ou Desconhecido
        public long Total, Livre;
        public string Descricao
        {
            get
            {
                if (Tipo == "SSD") return L.T("SSD - desfragmentação não é necessária (o Windows já faz TRIM)");
                if (Tipo == "HDD") return L.T("HD - pode precisar de desfragmentação");
                return L.T("tipo de disco não identificado - desfragmentação ignorada por segurança");
            }
        }
    }

    // As ações sobre discos: listar, medir a fragmentação, desfragmentar e perguntar ao usuário.
    static class Discos
    {
        // Monta a lista dos discos do computador e descobre o tipo de cada um.
        // As perguntas ao Windows são feitas por um serviço chamado WMI, numa linguagem
        // parecida com a de bancos de dados ("SELECT ... FROM ..." = "traga ... da tabela ...").
        // São duas perguntas: (1) cada letra (C, D...) fica em qual disco físico?
        // (2) cada disco físico é de que tipo? O Windows responde 4 para SSD e 3 para HD.
        // Se não der para saber, o tipo fica "Desconhecido" e o disco não é desfragmentado.
        public static List<Disco> Listar()
        {
            Dictionary<char, int> letraParaDisco = new Dictionary<char, int>();
            Dictionary<string, int> midia = new Dictionary<string, int>();
            try
            {
                ManagementScope esc = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(esc, new ObjectQuery("SELECT DriveLetter, DiskNumber FROM MSFT_Partition")))
                    foreach (ManagementObject mo in s.Get())
                    {
                        char l = Convert.ToChar(mo["DriveLetter"]);
                        if (l != '\0') letraParaDisco[char.ToUpper(l)] = Convert.ToInt32(mo["DiskNumber"]);
                    }
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(esc, new ObjectQuery("SELECT DeviceId, MediaType FROM MSFT_PhysicalDisk")))
                    foreach (ManagementObject mo in s.Get())
                        midia[Convert.ToString(mo["DeviceId"])] = Convert.ToInt32(mo["MediaType"]);
            }
            catch { }

            List<Disco> lista = new List<Disco>();
            foreach (DriveInfo di in DriveInfo.GetDrives())
            {
                try
                {
                    // Só interessam discos fixos (não pendrives nem unidades de rede), prontos e em NTFS.
                    if (di.DriveType != DriveType.Fixed || !di.IsReady || di.DriveFormat != "NTFS") continue;
                    Disco d = new Disco { Letra = di.Name.Substring(0, 1), Tipo = "Desconhecido", Total = di.TotalSize, Livre = di.TotalFreeSpace };
                    int num, tipo;
                    if (letraParaDisco.TryGetValue(d.Letra[0], out num) && midia.TryGetValue(num.ToString(), out tipo))
                        d.Tipo = tipo == 4 ? "SSD" : tipo == 3 ? "HDD" : "Desconhecido";
                    lista.Add(d);
                }
                catch { }
            }
            return lista;
        }

        // Pede ao Windows a "ficha de controle" do volume com esta letra. É por ela que se mandam
        // os pedidos de analisar e de desfragmentar. Se a letra não existir, dá erro.
        static ManagementObject Volume(string letra)
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT * FROM Win32_Volume WHERE DriveLetter='" + letra + ":'"))
                foreach (ManagementObject mo in s.Get()) return mo;
            throw new InvalidOperationException("Volume " + letra + ":");
        }

        // Pede ao Windows para medir a fragmentação. Devolve true se o próprio Windows
        // recomenda desfragmentar, e informa o percentual. Quem decide é o Windows, não nós.
        public static bool Analisar(string letra, out int percentual)
        {
            using (ManagementObject v = Volume(letra))
            {
                ManagementBaseObject saida = v.InvokeMethod("DefragAnalysis", null, null);
                ManagementBaseObject an = saida["DefragAnalysis"] as ManagementBaseObject;
                percentual = an != null ? Convert.ToInt32(an["TotalPercentFragmentation"]) : 0;
                return Convert.ToBoolean(saida["DefragRecommended"]);
            }
        }

        // Manda o Windows desfragmentar e espera terminar, sem limite de tempo (pode levar horas).
        public static uint Desfragmentar(string letra)
        {
            using (ManagementObject v = Volume(letra))
            {
                ManagementBaseObject entrada = v.GetMethodParameters("Defrag");
                entrada["Force"] = false;
                InvokeMethodOptions op = new InvokeMethodOptions();
                op.Timeout = TimeSpan.MaxValue;
                ManagementBaseObject saida = v.InvokeMethod("Defrag", entrada, op);
                return Convert.ToUInt32(saida["ReturnValue"]);
            }
        }

        // Mostra a pergunta "Deseja desfragmentar agora?" por cima das outras janelas.
        // Devolve true só se o usuário clicar em "Sim".
        public static bool Perguntar(string letra, int pct)
        {
            using (Form topo = new Form { TopMost = true })
                return MessageBox.Show(topo,
                    L.F("O disco {0}: está {1}% fragmentado e o Windows recomenda desfragmentar.\n\nDeseja desfragmentar agora?\n\nO processo pode demorar de alguns minutos a algumas horas. Você pode continuar usando o computador, mas ele pode ficar mais lento durante a tarefa. Não desligue o PC durante o processo.", letra, pct),
                    Info.Nome + " - " + L.T("Desfragmentação"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        // Mostra um aviso simples, com botão OK, por cima das outras janelas.
        public static void Mensagem(string texto)
        {
            using (Form topo = new Form { TopMost = true })
                MessageBox.Show(topo, texto, Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ------------------------------------------------------------------ 6. Agendador de Tarefas
    // O programa NÃO fica aberto em segundo plano esperando a hora da limpeza. Quem guarda
    // o compromisso é o Agendador de Tarefas do Windows: na data marcada, ele abre o
    // programa com o aviso "/auto", o programa limpa e fecha. Por isso não pesa no dia a dia.
    static class Agenda
    {
        // O Agendador só entende os nomes dos meses em inglês, seja qual for o idioma do Windows.
        static readonly string[] Meses = { "January", "February", "March", "April", "May", "June", "July",
            "August", "September", "October", "November", "December" };

        // Abre a conversa com o Agendador de Tarefas e devolve a "pasta principal" dele.
        static dynamic PastaRaiz()
        {
            dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            svc.Connect();
            return svc.GetFolder("\\");
        }

        // Escreve uma data no formato que o Agendador exige: 2026-11-14T08:15:00.
        static string Fmt(DateTime d) { return d.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture); }

        // Escreve a regra "no dia X dos meses tais". O dia é limitado a 28 para existir em
        // todos os meses (fevereiro não tem dia 30).
        static string PorMes(Config c, IEnumerable<int> meses)
        {
            return "<ScheduleByMonth><DaysOfMonth><Day>" + Math.Max(1, Math.Min(28, c.DiaMes)) + "</Day></DaysOfMonth><Months>" +
                   string.Join("", meses.OrderBy(m => m).Select(m => "<" + Meses[m - 1] + " />")) + "</Months></ScheduleByMonth>";
        }

        // A montagem do XML pode ser testada sem registrar uma tarefa no Windows.
        // O Agendador recebe a tarefa descrita num texto em formato XML: informações entre
        // etiquetas, como <Arguments>/auto</Arguments>. Esta ação só MONTA esse texto a partir
        // das preferências; quem o entrega ao Windows é "Aplicar", mais abaixo.
        public static string CriarXml(Config c, DateTime agora, string usuario)
        {
            DateTime inicio = agora.Date + c.HoraTs;
            string unica = "";
            if (c.AdiadaPara.HasValue && c.AdiadaPara.Value > agora)
            {
                // Adiamento: um disparo único na nova data e a recorrência só volta a valer depois dele.
                inicio = c.AdiadaPara.Value.Date.AddDays(1) + c.HoraTs;
                unica = "<TimeTrigger><StartBoundary>" + Fmt(c.AdiadaPara.Value) + "</StartBoundary><Enabled>true</Enabled></TimeTrigger>";
            }

            // A regra de repetição, conforme a frequência escolhida:
            //   0 diária      todo dia.
            //   1 semanal     toda semana, no dia da semana escolhido.   2 quinzenal: a cada 2 semanas.
            //   4 trimestral  quatro meses do ano, de 3 em 3, a partir do mês escolhido.
            //                 A conta "(mes - 1 + 3 * i) % 12 + 1" faz a volta no calendário:
            //                 começando em novembro dá novembro, fevereiro, maio e agosto.
            //   5 anual       só no mês escolhido.
            //   3 mensal      (o "default", o padrão) os doze meses.
            int mes = Math.Max(1, Math.Min(12, c.Mes));
            string regra;
            switch (c.Frequencia)
            {
                case 0: regra = "<ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>"; break;
                case 1:
                case 2:
                    regra = "<ScheduleByWeek><DaysOfWeek><" + ((DayOfWeek)(c.DiaSemana % 7)) + " /></DaysOfWeek><WeeksInterval>" +
                            (c.Frequencia == 2 ? 2 : 1) + "</WeeksInterval></ScheduleByWeek>";
                    break;
                case 4: regra = PorMes(c, Enumerable.Range(0, 4).Select(i => (mes - 1 + 3 * i) % 12 + 1)); break;
                case 5: regra = PorMes(c, new[] { mes }); break;
                default: regra = PorMes(c, Enumerable.Range(1, 12)); break;
            }

            // O texto completo da tarefa. Partes principais:
            //   Triggers    os "gatilhos": quando disparar (a regra acima e, se houver, o adiamento).
            //   Principals  em nome de quem roda: o usuário atual, com permissão de administrador
            //               e só quando ele está com a sessão aberta (para poder ver a pergunta
            //               da desfragmentação).
            //   Settings    detalhes: não abrir duas vezes ao mesmo tempo; rodar mesmo na bateria;
            //               se o PC estava desligado na hora, rodar assim que possível;
            //               parar se passar de 12 horas (PT12H).
            //   Actions     o que fazer: abrir o programa instalado com o aviso "/auto".
            return
                "<?xml version=\"1.0\"?>" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><Author>" + Info.Autor + "</Author><Description>" +
                L.T("Remove arquivos temporários, logs e sobras antigas e verifica se o HD precisa de desfragmentação. Criado por engnata.eu.") +
                "</Description></RegistrationInfo>" +
                "<Triggers><CalendarTrigger><StartBoundary>" + Fmt(inicio) + "</StartBoundary><Enabled>true</Enabled>" + regra +
                "</CalendarTrigger>" + unica + "</Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + usuario + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<StartWhenAvailable>true</StartWhenAvailable><Enabled>" + (c.Ativo ? "true" : "false") + "</Enabled>" +
                "<ExecutionTimeLimit>PT12H</ExecutionTimeLimit></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + Info.ExeInstalado + "</Command><Arguments>/auto</Arguments></Exec></Actions>" +
                "</Task>";
        }

        // Entrega a tarefa ao Agendador, em nome do usuário atual. Se ela já existir, é atualizada.
        public static void Aplicar(Config c)
        {
            string xml;
            using (WindowsIdentity usuario = WindowsIdentity.GetCurrent())
                xml = CriarXml(c, DateTime.Now, usuario.User.Value);
            dynamic pasta = PastaRaiz();
            pasta.RegisterTask(Info.Tarefa, xml, 6 /* criar ou atualizar */, null, null, 3 /* token interativo */, null);
        }

        // Apaga a tarefa (na desinstalação). Se ela já não existir, tudo bem.
        public static void Remover()
        {
            try { dynamic pasta = PastaRaiz(); pasta.DeleteTask(Info.Tarefa, 0); } catch { }
        }

        // Devolve a próxima execução (ou null se não houver tarefa ativa).
        // "existe" informa, à parte, se a tarefa foi encontrada. Uma data anterior ao ano 2000
        // é o jeito de o Agendador dizer "sem data".
        public static DateTime? Proxima(out bool existe)
        {
            existe = false;
            try
            {
                dynamic pasta = PastaRaiz();
                dynamic t = pasta.GetTask(Info.Tarefa);
                existe = true;
                if (!(bool)t.Enabled) return null;
                DateTime d = (DateTime)t.NextRunTime;
                return d.Year < 2000 ? (DateTime?)null : d;
            }
            catch { return null; }
        }
    }

    // ------------------------------------------------------------------ 7. Instalação / desinstalação
    // "Instalar" um programa, no fundo, são quatro coisas simples, todas feitas aqui:
    //   1. copiar o .exe para a pasta Arquivos de Programas;
    //   2. criar um atalho no menu Iniciar;
    //   3. anotar no Registro que o programa existe (é o que o faz aparecer na lista de
    //      aplicativos instalados, com o botão Desinstalar);
    //   4. criar a tarefa agendada da limpeza automática.
    // "Desinstalar" é desfazer essas quatro coisas, sem deixar nada para trás.
    static class Instalador
    {
        // Tenta fazer uma ação e ignora o erro se falhar. Usado na desinstalação: se um item
        // já não existir, os outros ainda assim são removidos.
        static void Tentar(Action a) { try { a(); } catch { } }

        // Faz a instalação. "silencioso" = sem mostrar mensagens. Devolve true se deu certo.
        public static bool Instalar(bool silencioso, int idiomaEscolhido = 0)
        {
            try
            {
                // "origem" é onde este .exe está agora (por exemplo, a pasta Downloads).
                // Ele copia A SI MESMO para a pasta de instalação: instalador e programa são o mesmo arquivo.
                string origem = Application.ExecutablePath;
                Directory.CreateDirectory(Info.PastaInstalacao);
                if (!string.Equals(Path.GetFullPath(origem), Path.GetFullPath(Info.ExeInstalado), StringComparison.OrdinalIgnoreCase))
                    File.Copy(origem, Info.ExeInstalado, true);
                Directory.CreateDirectory(Info.PastaLogs);

                // Atalho no menu Iniciar (todos os usuários).
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic lnk = shell.CreateShortcut(Info.Atalho);
                lnk.TargetPath = Info.ExeInstalado;
                lnk.WorkingDirectory = Info.PastaInstalacao;
                lnk.Description = L.T("Limpeza de arquivos temporários do Windows - criado por engnata.eu");
                lnk.IconLocation = Info.ExeInstalado + ",0";
                lnk.Save();

                // Entrada em "Aplicativos instalados" / Painel de Controle.
                // Cada linha é um campo da "ficha" do programa: nome exibido, versão, autor, ícone...
                // O campo mais importante é UninstallString: o comando que o Windows executa
                // quando alguém clica em Desinstalar (este mesmo .exe, com o aviso "/uninstall").
                using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Info.ChaveDesinstalar))
                {
                    k.SetValue("DisplayName", Info.Nome);
                    k.SetValue("DisplayVersion", Info.Versao);
                    k.SetValue("Publisher", Info.Autor);
                    k.SetValue("URLInfoAbout", Info.Site);
                    k.SetValue("HelpLink", Info.Site);
                    k.SetValue("Contact", Info.Email);
                    k.SetValue("Comments", "Criado por engnata.eu - Engenharia NATA");
                    k.SetValue("InstallLocation", Info.PastaInstalacao);
                    k.SetValue("DisplayIcon", Info.ExeInstalado + ",0");
                    k.SetValue("UninstallString", "\"" + Info.ExeInstalado + "\" /uninstall");
                    k.SetValue("QuietUninstallString", "\"" + Info.ExeInstalado + "\" /uninstall /silent");
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    k.SetValue("EstimatedSize", (int)(new FileInfo(Info.ExeInstalado).Length / 1024), RegistryValueKind.DWord);
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }

                Config c = Config.Carregar();   // mantém as preferências se já existirem
                // O idioma escolhido na janela das bandeiras vira o idioma do programa instalado.
                if (idiomaEscolhido > 0) c.Idioma = idiomaEscolhido;
                c.Salvar();
                Agenda.Aplicar(c);

                if (!silencioso)
                    MessageBox.Show(L.F("{0} {1} foi instalado.\n\nVocê o encontra no menu Iniciar e pode desinstalá-lo pelo Painel de Controle.\n\nCriado por engnata.eu - Engenharia NATA", Info.Nome, Info.Versao),
                        Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            catch (Exception ex)
            {
                if (!silencioso)
                    MessageBox.Show(L.F("Não foi possível instalar:\n\n{0}", ex.Message), Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        // Desfaz a instalação, nesta ordem: a tarefa agendada, o atalho, a ficha em "Aplicativos
        // instalados", as preferências (e a chave EngNata do Registro, se ficou vazia), a pasta
        // dos diários e, por último, a pasta do programa.
        public static void Desinstalar(bool silencioso)
        {
            if (!silencioso && MessageBox.Show(L.F("Deseja remover o {0} e a limpeza automática agendada?", Info.Nome),
                    L.F("Desinstalar {0}", Info.Nome), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            Agenda.Remover();
            Tentar(() => File.Delete(Info.Atalho));
            Tentar(() => Registry.LocalMachine.DeleteSubKeyTree(Info.ChaveDesinstalar, false));
            Tentar(() =>
            {
                Registry.LocalMachine.DeleteSubKeyTree(Info.ChaveConfig, false);
                using (RegistryKey pai = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EngNata", true))
                    if (pai != null && pai.SubKeyCount == 0 && pai.ValueCount == 0)
                        Registry.LocalMachine.DeleteSubKey(@"SOFTWARE\EngNata", false);
            });
            Tentar(() => { if (Directory.Exists(Info.PastaDados)) Directory.Delete(Info.PastaDados, true); });

            if (!silencioso)
                MessageBox.Show(L.F("{0} foi removido deste computador.\n\nObrigado por usar - engnata.eu", Info.Nome),
                    Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);

            // O executável não pode apagar a si mesmo: um comando faz isso logo após o encerramento.
            // O truque: pedir ao Windows que espere uns 3 segundos (o "ping" serve só de
            // cronômetro) e então apague a pasta. Nesse tempo este programa já fechou.
            Tentar(() =>
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 4 >nul & rmdir /s /q \"" + Info.PastaInstalacao + "\"");
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            });
        }
    }

    // ------------------------------------------------------------------ 8. Tema claro / escuro
    // Esta parte não limpa nada: só cuida da aparência. Há duas "paletas" de cores (clara e
    // escura) e uma ação que pinta cada elemento da janela com a paleta escolhida.

    // As cores do menu "Adiar" no modo escuro.
    class TabelaEscura : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Tema.Superficie; } }
        public override Color MenuBorder { get { return Tema.Borda; } }
        public override Color MenuItemBorder { get { return Tema.Borda; } }
        public override Color MenuItemSelected { get { return Tema.Botao; } }
        public override Color ImageMarginGradientBegin { get { return Tema.Superficie; } }
        public override Color ImageMarginGradientMiddle { get { return Tema.Superficie; } }
        public override Color ImageMarginGradientEnd { get { return Tema.Superficie; } }
        public override Color SeparatorDark { get { return Tema.Borda; } }
        public override Color SeparatorLight { get { return Tema.Borda; } }
    }

    static class Tema
    {
        // "Escuro" diz qual paleta está valendo. Os nomes seguintes são os papéis das cores:
        // fundo da janela, superfície das listas, texto, texto secundário, cabeçalho, botão,
        // borda, link, "bom" (verde) e alerta (laranja).
        public static bool Escuro;
        public static Color Fundo, Superficie, Texto, Secundario, Cabecalho, Botao, Borda, Link, Bom, Alerta;

        // "DllImport" pega emprestadas duas funções internas do Windows que o C# não oferece
        // pronto: uma escurece a barra de título da janela, a outra escurece listas e caixas.
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string id);

        // Pergunta ao Windows se o usuário escolheu o modo escuro para os aplicativos
        // (Configurações > Personalização > Cores). A resposta fica anotada no Registro.
        public static bool SistemaEscuro()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k != null && Convert.ToInt32(k.GetValue("AppsUseLightTheme", 1)) == 0;
            }
            catch { return false; }
        }

        // preferencia: 0 segue o Windows, 1 claro, 2 escuro
        public static void Definir(int preferencia)
        {
            // Escuro se o usuário pediu escuro, ou se deixou em "Sistema" e o Windows está no modo
            // escuro. Depois a paleta é preenchida: cada cor são três números (vermelho, verde, azul).
            Escuro = preferencia == 2 || (preferencia != 1 && SistemaEscuro());
            if (Escuro)
            {
                Fundo = Color.FromArgb(28, 32, 30); Superficie = Color.FromArgb(38, 43, 41); Texto = Color.FromArgb(232, 236, 234);
                Secundario = Color.FromArgb(165, 173, 169); Cabecalho = Color.FromArgb(46, 70, 60); Botao = Color.FromArgb(56, 63, 60);
                Borda = Color.FromArgb(84, 92, 88); Link = Color.FromArgb(96, 204, 208); Bom = Color.FromArgb(132, 190, 163);
                Alerta = Color.FromArgb(232, 160, 104);
            }
            else
            {
                Fundo = Color.FromArgb(246, 248, 247); Superficie = Color.White; Texto = Color.FromArgb(30, 30, 30);
                Secundario = Color.FromArgb(90, 90, 90); Cabecalho = Info.Verde; Botao = SystemColors.Control;
                Borda = Color.FromArgb(200, 205, 202); Link = Info.Destaque; Bom = Info.Verde; Alerta = Color.FromArgb(170, 90, 40);
            }
        }

        // Pinta uma janela inteira. A primeira linha pede ao Windows a barra de título escura
        // (o "20" é o número desse pedido); o resto pinta o fundo e cada elemento da janela.
        public static void Aplicar(Form f)
        {
            try { int v = Escuro ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } catch { }
            f.BackColor = Fundo; f.ForeColor = Texto;
            Percorrer(f);
            f.Invalidate(true);
        }

        // Pinta o menu "Adiar próxima limpeza".
        public static void Aplicar(ContextMenuStrip m)
        {
            if (Escuro) m.Renderer = new ToolStripProfessionalRenderer(new TabelaEscura());
            else m.RenderMode = ToolStripRenderMode.ManagerRenderMode;
            m.BackColor = Escuro ? Superficie : SystemColors.Control;
            foreach (ToolStripItem i in m.Items) i.ForeColor = Escuro ? Texto : SystemColors.ControlText;
        }

        // Passa por todos os elementos da janela (rótulos, botões, lista, caixas...) e pinta
        // cada um conforme o seu tipo. A "marca" (Tag) é uma etiqueta que colocamos em alguns
        // elementos para tratá-los de modo especial: "topo" = cabeçalho verde, "sec" = texto
        // secundário (mais apagado), "acento" = botão verde, "alerta" = a opção não recomendada.
        static void Percorrer(Control pai)
        {
            foreach (Control c in pai.Controls)
            {
                string marca = c.Tag as string;
                if (marca == "topo") { c.BackColor = Cabecalho; continue; }     // o cabeçalho mantém o texto branco
                if (c is LinkLabel) { ((LinkLabel)c).LinkColor = Link; ((LinkLabel)c).ActiveLinkColor = Link; }
                else if (c is Label) { if (marca != "dinamico") c.ForeColor = marca == "sec" ? Secundario : Texto; }
                else if (c is Button)
                {
                    Button b = (Button)c;
                    if (marca != "acento")
                    {
                        if (Escuro)
                        {
                            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Borda; b.FlatAppearance.BorderSize = 1;
                            b.BackColor = Botao; b.ForeColor = Texto;
                        }
                        else { b.FlatStyle = FlatStyle.Standard; b.ForeColor = Texto; b.UseVisualStyleBackColor = true; }
                    }
                }
                else if (c is ListView)
                {
                    c.BackColor = Superficie; c.ForeColor = Texto;
                    try { SetWindowTheme(c.Handle, Escuro ? "DarkMode_Explorer" : "Explorer", null); } catch { }
                }
                else if (c is ComboBox)
                {
                    c.BackColor = Escuro ? Botao : SystemColors.Window; c.ForeColor = Texto;
                    try { SetWindowTheme(c.Handle, Escuro ? "DarkMode_CFD" : "CFD", null); } catch { }
                }
                else if (c is NumericUpDown) { c.BackColor = Escuro ? Botao : SystemColors.Window; c.ForeColor = Texto; }
                else if (c is CheckBox) { c.ForeColor = marca == "alerta" ? Alerta : Texto; }
                else if (c is GroupBox) { c.ForeColor = Texto; }
                if (c.HasChildren && !(c is NumericUpDown)) Percorrer(c);
            }
        }
    }

    // ------------------------------------------------------------------ 9a. Janela "Sobre"
    // A janelinha com o nome, a versão, quem criou e os contatos.
    // Uma janela é montada como um quadro de avisos: cria-se cada elemento, diz-se onde ele
    // fica (Location = distância em pontos a partir do canto de cima à esquerda) e de que
    // tamanho é (Size = largura e altura), e "prega-se" no quadro com Controls.Add(...).
    class SobreForm : Form
    {
        // Monta a janela: tamanho fixo, sem maximizar, centralizada sobre a janela principal.
        // As duas primeiras linhas fazem a janela acompanhar a ampliação da tela
        // (96 pontos por polegada = 100%).
        public SobreForm(Icon icone)
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = L.F("Sobre o {0}", Info.Nome);
            Font = new Font("Segoe UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(440, 336);
            if (icone != null) Icon = icone;

            Panel topo = new Panel { Location = new Point(0, 0), Size = new Size(440, 96), BackColor = Info.Verde, Tag = "topo" };
            if (icone != null)
                topo.Controls.Add(new PictureBox { Image = new Icon(icone, 48, 48).ToBitmap(), Location = new Point(20, 24), Size = new Size(48, 48), SizeMode = PictureBoxSizeMode.Zoom });
            topo.Controls.Add(new Label { Text = Info.Nome, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 16F), Location = new Point(82, 18), AutoSize = true });
            topo.Controls.Add(new Label { Text = L.F("Versão {0}", Info.Versao), ForeColor = Color.FromArgb(225, 238, 231), Location = new Point(85, 54), AutoSize = true });
            Controls.Add(topo);

            Controls.Add(new Label { Text = L.T("Criado por engnata.eu"), Font = new Font("Segoe UI Semibold", 12F), Location = new Point(20, 112), AutoSize = true });
            Controls.Add(new Label
            {
                Text = L.T("Engenheiro Nata - Engenharia NATA\nFerramentas práticas de engenharia, energia e finanças."),
                Location = new Point(21, 140), Size = new Size(400, 36), Tag = "sec"
            });
            Controls.Add(new Label
            {
                Text = L.T("Mantém o PC leve removendo arquivos temporários, logs e sobras antigas do Windows, e avisa quando um disco rígido precisa de desfragmentação."),
                Location = new Point(21, 182), Size = new Size(400, 56), Tag = "sec"
            });

            AdicionarLink("www.engnata.eu", Info.Site, 246);
            AdicionarLink(Info.Email, "mailto:" + Info.Email, 268);
            AdicionarLink("github.com/souonata/EngenhariaNata", Info.GitHub, 290);

            Button ok = new Button { Text = L.T("Fechar"), Location = new Point(336, 294), Size = new Size(88, 28), DialogResult = DialogResult.OK };
            Controls.Add(ok);
            AcceptButton = ok; CancelButton = ok;
            Tema.Aplicar(this);
        }

        // Cria um link clicável na altura "y" (distância do topo) que abre o destino informado.
        void AdicionarLink(string texto, string destino, int y)
        {
            LinkLabel l = new LinkLabel { Text = texto, Location = new Point(21, y), AutoSize = true };
            l.LinkClicked += delegate { Info.Abrir(destino); };
            Controls.Add(l);
        }
    }

    // ------------------------------------------------------------------ 9a-2. Janela de escolha do idioma
    // A primeira janela que o instalador mostra: três botões, cada um com uma bandeira.
    // Como ainda não se sabe que língua a pessoa fala, o convite aparece nas três de uma vez.
    // O idioma escolhido vale para as mensagens da instalação e fica gravado como o idioma
    // do programa instalado (pode ser trocado depois, no rodapé da janela principal).
    class SeletorIdioma : Form
    {
        public int Idioma;          // a resposta: 1 português, 2 italiano, 3 sueco; 0 = fechou sem escolher

        // Monta a janela das bandeiras. "capturaTela" é uso interno dos testes (salva uma
        // imagem da janela num arquivo).
        public SeletorIdioma(Icon icone, string capturaTela)
        {
            Tema.Definir(Config.Carregar().Tema);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = Info.Nome + " - engnata.eu";
            Font = new Font("Segoe UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(500, 262);
            if (icone != null) Icon = icone;

            Panel topo = new Panel { Location = new Point(0, 0), Size = new Size(500, 66), BackColor = Info.Verde, Tag = "topo" };
            if (icone != null)
                topo.Controls.Add(new PictureBox { Image = new Icon(icone, 48, 48).ToBitmap(), Location = new Point(16, 11), Size = new Size(44, 44), SizeMode = PictureBoxSizeMode.Zoom });
            topo.Controls.Add(new Label { Text = Info.Nome, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 16F), Location = new Point(70, 6), AutoSize = true });
            topo.Controls.Add(new Label { Text = "engnata.eu", ForeColor = Color.FromArgb(225, 238, 231), Location = new Point(73, 39), AutoSize = true });
            Controls.Add(topo);

            Controls.Add(new Label { Text = "Escolha o idioma   •   Scegli la lingua   •   Välj språk", Location = new Point(0, 80),
                Size = new Size(500, 22), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 10F) });

            // O tamanho da bandeira acompanha a ampliação da tela (100%, 125%, 150%...).
            float e;
            using (Graphics g = CreateGraphics()) e = g.DpiX / 96F;
            string[] nomes = { "Português", "Italiano", "Svenska" };
            for (int i = 0; i < 3; i++)
            {
                int qual = i + 1;
                Button b = new Button { Text = nomes[i], Location = new Point(22 + i * 158, 114), Size = new Size(140, 126),
                    Image = Bandeira(qual, (int)(96 * e), (int)(64 * e)), TextImageRelation = TextImageRelation.ImageAboveText,
                    Font = new Font("Segoe UI Semibold", 10F) };
                b.Click += delegate { Idioma = qual; DialogResult = DialogResult.OK; Close(); };
                Controls.Add(b);
                // Já deixa em destaque o idioma do Windows: basta apertar Enter.
                if (qual == L.Idioma) { ActiveControl = b; AcceptButton = b; }
            }
            Tema.Aplicar(this);

            if (capturaTela != null) Shown += delegate { Programa.Capturar(this, capturaTela); };
        }

        // Desenha a bandeira com retângulos e formas simples, em vez de guardar três imagens
        // dentro do programa. qual: 1 Brasil, 2 Itália, 3 Suécia. w e h são largura e altura.
        static Bitmap Bandeira(int qual, int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                if (qual == 2)
                {
                    // Itália: três faixas verticais iguais (verde, branca, vermelha).
                    float t = w / 3F;
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(0, 146, 70))) g.FillRectangle(p, 0, 0, t + 1, h);
                    g.FillRectangle(Brushes.White, t, 0, t + 1, h);
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(206, 43, 55))) g.FillRectangle(p, 2 * t, 0, t + 1, h);
                }
                else if (qual == 3)
                {
                    // Suécia: fundo azul e cruz amarela deslocada para a esquerda.
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(0, 106, 167))) g.FillRectangle(p, 0, 0, w, h);
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(254, 204, 0)))
                    {
                        g.FillRectangle(p, w * 5 / 16F, 0, w * 2 / 16F, h);
                        g.FillRectangle(p, 0, h * 4 / 10F, w, h * 2 / 10F);
                    }
                }
                else
                {
                    // Brasil: fundo verde, losango amarelo, círculo azul e a faixa branca.
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(0, 156, 59))) g.FillRectangle(p, 0, 0, w, h);
                    float mx = w * 0.085F, my = h * 0.12F;
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(255, 223, 0)))
                        g.FillPolygon(p, new[] { new PointF(mx, h / 2F), new PointF(w / 2F, my), new PointF(w - mx, h / 2F), new PointF(w / 2F, h - my) });
                    float r = h * 0.25F;
                    RectangleF circulo = new RectangleF(w / 2F - r, h / 2F - r, 2 * r, 2 * r);
                    using (SolidBrush p = new SolidBrush(Color.FromArgb(0, 39, 118))) g.FillEllipse(p, circulo);
                    // A faixa é um arco de um círculo maior, desenhado só dentro do círculo azul.
                    using (System.Drawing.Drawing2D.GraphicsPath recorte = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        recorte.AddEllipse(circulo);
                        g.SetClip(recorte);
                        using (Pen caneta = new Pen(Color.White, Math.Max(2F, h * 0.055F)))
                            g.DrawArc(caneta, w / 2F - r * 2.1F, h / 2F - r * 0.35F, r * 4.2F, r * 4.2F, 200, 140);
                        g.ResetClip();
                    }
                }
                // Contorno fino, para a faixa branca não sumir no fundo claro.
                using (Pen borda = new Pen(Color.FromArgb(90, 0, 0, 0))) g.DrawRectangle(borda, 0, 0, w - 1, h - 1);
            }
            return bmp;
        }
    }

    // ------------------------------------------------------------------ 9b. Janela principal
    // A janela que o usuário vê. Ela não apaga nada por conta própria: mostra as informações
    // e, quando um botão é clicado, pede o trabalho ao Motor, aos Discos ou à Agenda.
    //
    // Duas ideias aparecem muitas vezes aqui dentro:
    //
    //  * "delegate { ... }" depois de um ".Click +=" quer dizer: "quando clicarem aqui, faça
    //    isto". Ex.: btnLimpar.Click += delegate { LimparAgora(); };
    //
    //  * Trabalho demorado (analisar, limpar) é feito "por trás", num ajudante separado
    //    (ThreadPool.QueueUserWorkItem). Se fosse feito pela própria janela, ela ficaria
    //    travada, com "Não está respondendo", até acabar. Quando o ajudante quer mudar algo
    //    na tela, ele pede à janela com BeginInvoke/Invoke, porque só ela pode mexer na tela.
    class MainForm : Form
    {
        // Os elementos da janela. Os prefixos dizem o tipo: lbl = rótulo de texto,
        // btn = botão, chk = caixa de marcar, cbo = lista de escolha, num = campo de número.
        ListView lista;
        Label lblDisco, lblStatus, lblProxima, lblUltima, lblDia, lblMes;
        Button btnAnalisar, btnLimpar, btnSalvar, btnAdiar, btnDefrag, btnLogs, btnSobre;
        ProgressBar barra;
        CheckBox chkAtivo, chkTudo;
        ComboBox cboFreq, cboDia, cboMes, cboTema, cboIdioma;
        NumericUpDown numDia, numHora, numMin;
        ContextMenuStrip menuAdiar;

        Config cfg;                 // as preferências em uso
        // carregando = a janela está sendo preenchida pelo programa (não reagir como se fosse
        //              o usuário clicando);  ocupado = há uma análise ou limpeza em andamento.
        bool carregando, ocupado;
        string capturaTela;         // uso interno (testes)
        int temaForcado;            // uso interno (testes); -1 = usar a preferência
        Icon icone;

        // O que acontece quando a janela é criada: lê as preferências, define idioma e tema,
        // monta os elementos na tela e, assim que a janela aparece, já faz a primeira análise.
        public MainForm(string capturaTela, int temaForcado)
        {
            this.capturaTela = capturaTela;
            this.temaForcado = temaForcado;
            cfg = Config.Carregar();
            L.Definir(cfg.Idioma);
            try { icone = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Tema.Definir(temaForcado >= 0 ? temaForcado : cfg.Tema);
            Montar();
            CarregarAgendamento();
            AtualizarDiscos();
            AplicarTema();

            // Acompanha a troca de tema do Windows enquanto a opção "Sistema" estiver selecionada.
            UserPreferenceChangedEventHandler aoMudar = delegate
            {
                if (cfg.Tema != 0 || this.temaForcado >= 0 || !IsHandleCreated) return;
                BeginInvoke((MethodInvoker)delegate
                {
                    bool antes = Tema.Escuro;
                    Tema.Definir(0);
                    if (antes != Tema.Escuro) AplicarTema();
                });
            };
            SystemEvents.UserPreferenceChanged += aoMudar;
            FormClosed += delegate { SystemEvents.UserPreferenceChanged -= aoMudar; };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                // Fechar no meio de uma limpeza a interromperia pela metade.
                if (ocupado && e.CloseReason == CloseReason.UserClosing && capturaTela == null) e.Cancel = true;
            };
            Shown += delegate { Analisar(); };
        }

        // Em telas de alta resolução o Windows aumenta tudo (125%, 150%...). "Escala" é esse
        // fator (1 = 100%), usado para as colunas da lista crescerem junto.
        float Escala { get { using (Graphics g = CreateGraphics()) return g.DpiX / 96F; } }

        // Repinta a janela e o menu com o tema atual e acerta os textos e a largura da lista.
        void AplicarTema()
        {
            Tema.Aplicar(this);
            Tema.Aplicar(menuAdiar);
            AtualizarRotulosAgenda();
            AjustarUltimaColuna();
        }

        // A última coluna ("Pasta") ocupa a largura que sobrar das outras cinco, para a lista
        // não terminar num espaço vazio.
        void AjustarUltimaColuna()
        {
            if (lista == null || lista.Columns.Count < 6) return;
            int outras = 0;
            for (int i = 0; i < 5; i++) outras += lista.Columns[i].Width;
            lista.Columns[5].Width = Math.Max((int)(400 * Escala), lista.ClientSize.Width - outras);
        }

        // Três "moldes" para não repetir código: uma fileira onde os elementos se arrumam
        // sozinhos lado a lado (assim os botões cabem mesmo com textos mais longos em
        // italiano ou sueco), um rótulo de texto e um botão padrão.
        static FlowLayoutPanel Linha(int x, int y, int largura, int altura, AnchorStyles ancora)
        {
            return new FlowLayoutPanel { Location = new Point(x, y), Size = new Size(largura, altura), WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight, Anchor = ancora, Margin = Padding.Empty };
        }

        static Label Rotulo(string texto)
        {
            return new Label { Text = texto, AutoSize = true, Margin = new Padding(3, 7, 2, 0) };
        }

        static Button Botao(string texto)
        {
            return new Button { Text = texto, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowOnly, MinimumSize = new Size(96, 30),
                Padding = new Padding(8, 0, 8, 0), Margin = new Padding(3, 1, 5, 0) };
        }

        // Monta a janela, de cima para baixo: cabeçalho verde, linha dos discos, lista de
        // pastas, opção não recomendada, botões de ação, quadro da limpeza automática e rodapé.
        // É comprido, mas repetitivo: criar o elemento, configurar, dizer o que fazer ao clicar.
        // "Anchor" (âncora) define a que bordas o elemento fica preso quando a janela é esticada.
        void Montar()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = Info.Nome + " - engnata.eu";
            Font = new Font("Segoe UI", 9F);
            ClientSize = new Size(1010, 716);
            MinimumSize = new Size(980, 660);
            StartPosition = FormStartPosition.CenterScreen;
            if (icone != null) Icon = icone;

            AnchorStyles topoLargo = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            AnchorStyles baixoLargo = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            AnchorStyles baixoEsq = AnchorStyles.Bottom | AnchorStyles.Left;

            // Cabeçalho
            Panel topo = new Panel { Location = new Point(0, 0), Size = new Size(1010, 66), BackColor = Info.Verde, Tag = "topo", Anchor = topoLargo };
            if (icone != null)
                topo.Controls.Add(new PictureBox { Image = new Icon(icone, 48, 48).ToBitmap(), Location = new Point(16, 11), Size = new Size(44, 44), SizeMode = PictureBoxSizeMode.Zoom });
            topo.Controls.Add(new Label { Text = Info.Nome, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 16F), Location = new Point(70, 6), AutoSize = true });
            topo.Controls.Add(new Label { Text = L.T("Mantenha o PC leve  •  criado por engnata.eu"), ForeColor = Color.FromArgb(225, 238, 231), Location = new Point(73, 39), AutoSize = true });
            Controls.Add(topo);

            lblDisco = new Label { Location = new Point(16, 76), Size = new Size(978, 20), Anchor = topoLargo };
            Controls.Add(lblDisco);

            // Lista de pastas
            lista = new ListView { Location = new Point(16, 102), Size = new Size(978, 290), View = View.Details, CheckBoxes = true,
                FullRowSelect = true, HideSelection = true, ShowItemToolTips = true, BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            float e = Escala;
            lista.Columns.Add(L.T("Item a limpar"), (int)(255 * e));
            lista.Columns.Add(L.T("O que é removido"), (int)(205 * e));
            lista.Columns.Add(L.T("A limpar"), (int)(90 * e), HorizontalAlignment.Right);
            lista.Columns.Add(L.T("Arquivos"), (int)(75 * e), HorizontalAlignment.Right);
            lista.Columns.Add(L.T("Ocupado na pasta"), (int)(150 * e), HorizontalAlignment.Right);
            lista.Columns.Add(L.T("Pasta"), (int)(400 * e));
            // Uma linha na lista para cada alvo. A caixinha vem marcada, a não ser que o
            // usuário a tenha desmarcado numa vez anterior (isso fica guardado nas preferências).
            carregando = true;
            foreach (Alvo a in Motor.Alvos())
            {
                ListViewItem it = new ListViewItem(new[] { a.Nome, a.Criterio(cfg.IgnorarIdade), "...", "", "", a.Caminho });
                it.Tag = a;
                it.Checked = !cfg.EstaDesativado(a.Id);
                lista.Items.Add(it);
            }
            carregando = false;
            lista.ItemChecked += delegate { if (!carregando) { SalvarSelecao(); AtualizarTotal(); } };
            // Cabeçalho da lista desenhado à mão no tema escuro (o padrão do Windows é sempre claro).
            lista.OwnerDraw = true;
            lista.DrawItem += delegate(object s, DrawListViewItemEventArgs ev) { ev.DrawDefault = true; };
            lista.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs ev) { ev.DrawDefault = true; };
            lista.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs ev)
            {
                if (!Tema.Escuro) { ev.DrawDefault = true; return; }
                Rectangle r = ev.Bounds;
                using (SolidBrush b = new SolidBrush(Tema.Botao)) ev.Graphics.FillRectangle(b, r);
                using (Pen p = new Pen(Tema.Borda))
                {
                    ev.Graphics.DrawLine(p, r.Right - 1, r.Top + 4, r.Right - 1, r.Bottom - 5);
                    ev.Graphics.DrawLine(p, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
                }
                TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    (ev.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
                TextRenderer.DrawText(ev.Graphics, ev.Header.Text, lista.Font, Rectangle.Inflate(r, -6, 0), Tema.Texto, f);
            };
            lista.Resize += delegate { AjustarUltimaColuna(); };
            Controls.Add(lista);

            // Opção não recomendada: ignorar a idade dos arquivos
            chkTudo = new CheckBox { Text = L.T("Excluir todos os arquivos, independentemente da data do último uso (não recomendado)"),
                Location = new Point(18, 399), AutoSize = true, Anchor = baixoEsq, Tag = "alerta", Checked = cfg.IgnorarIdade };
            chkTudo.CheckedChanged += delegate { if (!carregando) AlternarIgnorarIdade(); };
            Controls.Add(chkTudo);

            // Ações
            FlowLayoutPanel acoes = Linha(13, 426, 984, 36, baixoLargo);
            btnAnalisar = Botao(L.T("Analisar"));
            btnAnalisar.Click += delegate { Analisar(); };
            btnLimpar = Botao(L.T("Limpar agora"));
            btnLimpar.BackColor = Info.Verde; btnLimpar.ForeColor = Color.White; btnLimpar.FlatStyle = FlatStyle.Flat;
            btnLimpar.Font = new Font("Segoe UI Semibold", 9F); btnLimpar.Tag = "acento"; btnLimpar.FlatAppearance.BorderSize = 0;
            btnLimpar.MinimumSize = new Size(130, 30);
            btnLimpar.Click += delegate { LimparAgora(); };
            barra = new ProgressBar { Size = new Size(140, 18), Style = ProgressBarStyle.Marquee, Visible = false, Margin = new Padding(8, 7, 4, 0) };
            lblStatus = Rotulo("");
            lblStatus.Margin = new Padding(8, 8, 0, 0);
            acoes.Controls.AddRange(new Control[] { btnAnalisar, btnLimpar, barra, lblStatus });
            Controls.Add(acoes);

            // Limpeza automática
            GroupBox grp = new GroupBox { Text = L.T("Limpeza automática"), Location = new Point(16, 468), Size = new Size(978, 194), Anchor = baixoLargo };
            chkAtivo = new CheckBox { Text = L.T("Ativar a limpeza automática recorrente"), Location = new Point(16, 26), AutoSize = true };
            chkAtivo.CheckedChanged += delegate { if (!carregando) SalvarAgendamento(false); };

            FlowLayoutPanel campos = Linha(11, 56, 956, 32, topoLargo);
            cboFreq = new ComboBox { Size = new Size(150, 23), DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 3, 12, 0) };
            cboFreq.Items.AddRange(new object[] { L.T("Diária"), L.T("Semanal"), L.T("Quinzenal"), L.T("Mensal"), L.T("Trimestral"), L.T("Anual") });
            cboFreq.SelectedIndexChanged += delegate { AjustarCamposDia(); };
            lblDia = Rotulo(L.T("Dia:"));
            cboDia = new ComboBox { Size = new Size(130, 23), DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 3, 12, 0) };
            numDia = new NumericUpDown { Size = new Size(52, 23), Minimum = 1, Maximum = 28, Margin = new Padding(3, 3, 12, 0), TextAlign = HorizontalAlignment.Center };
            lblMes = Rotulo(L.T("Mês:"));
            cboMes = new ComboBox { Size = new Size(120, 23), DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 3, 12, 0) };
            TextInfo ti = L.Cultura.TextInfo;
            for (int i = 0; i < 7; i++) cboDia.Items.Add(ti.ToTitleCase(L.Cultura.DateTimeFormat.DayNames[i]));
            for (int i = 0; i < 12; i++) cboMes.Items.Add(ti.ToTitleCase(L.Cultura.DateTimeFormat.MonthNames[i]));
            numHora = new NumericUpDown { Size = new Size(46, 23), Minimum = 0, Maximum = 23, TextAlign = HorizontalAlignment.Center, Margin = new Padding(3, 3, 0, 0) };
            Label doisPontos = Rotulo(":");
            doisPontos.Margin = new Padding(1, 6, 0, 0);
            numMin = new NumericUpDown { Size = new Size(46, 23), Minimum = 0, Maximum = 59, TextAlign = HorizontalAlignment.Center, Margin = new Padding(1, 3, 0, 0) };
            campos.Controls.AddRange(new Control[] { Rotulo(L.T("Frequência:")), cboFreq, lblDia, cboDia, numDia, lblMes, cboMes,
                Rotulo(L.T("Hora:")), numHora, doisPontos, numMin });

            FlowLayoutPanel botoesAgenda = Linha(11, 92, 956, 34, topoLargo);
            btnSalvar = Botao(L.T("Salvar agendamento"));
            btnSalvar.Click += delegate { SalvarAgendamento(true); };
            menuAdiar = new ContextMenuStrip();
            menuAdiar.Items.Add(L.T("Adiar 1 dia"), null, delegate { Adiar(1); });
            menuAdiar.Items.Add(L.T("Adiar 3 dias"), null, delegate { Adiar(3); });
            menuAdiar.Items.Add(L.T("Adiar 1 semana"), null, delegate { Adiar(7); });
            menuAdiar.Items.Add(L.T("Adiar 1 mês"), null, delegate { Adiar(30); });
            menuAdiar.Items.Add(new ToolStripSeparator());
            menuAdiar.Items.Add(L.T("Cancelar adiamento"), null, delegate { Adiar(0); });
            btnAdiar = Botao(L.T("Adiar próxima limpeza  ▾"));
            btnAdiar.Click += delegate { menuAdiar.Show(btnAdiar, new Point(0, btnAdiar.Height)); };
            botoesAgenda.Controls.AddRange(new Control[] { btnSalvar, btnAdiar });

            lblProxima = new Label { Location = new Point(16, 136), Size = new Size(946, 20), Font = new Font("Segoe UI Semibold", 9F), Tag = "dinamico", Anchor = topoLargo };
            lblUltima = new Label { Location = new Point(16, 162), Size = new Size(946, 20), Tag = "sec", Anchor = topoLargo };
            grp.Controls.AddRange(new Control[] { chkAtivo, campos, botoesAgenda, lblProxima, lblUltima });
            Controls.Add(grp);

            // Rodapé
            FlowLayoutPanel rodape = Linha(13, 672, 840, 36, baixoLargo);
            btnDefrag = Botao(L.T("Verificar desfragmentação"));
            btnDefrag.Click += delegate { VerificarDesfragmentacao(); };
            btnLogs = Botao(L.T("Abrir registros"));
            btnLogs.Click += delegate { try { Directory.CreateDirectory(Info.PastaLogs); } catch { } Info.Abrir(Info.PastaLogs); };
            btnSobre = Botao(L.T("Sobre"));
            btnSobre.MinimumSize = new Size(70, 30);
            btnSobre.Click += delegate { using (SobreForm s = new SobreForm(icone)) s.ShowDialog(this); };

            cboTema = new ComboBox { Size = new Size(92, 23), DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 4, 8, 0) };
            cboTema.Items.AddRange(new object[] { L.T("Sistema"), L.T("Claro"), L.T("Escuro") });
            cboTema.SelectedIndex = Math.Max(0, Math.Min(2, temaForcado >= 0 ? temaForcado : cfg.Tema));
            // Ao trocar o tema: guarda a escolha e repinta a janela na hora.
            cboTema.SelectedIndexChanged += delegate
            {
                temaForcado = -1;
                cfg.Tema = cboTema.SelectedIndex;
                cfg.Salvar();
                Tema.Definir(cfg.Tema);
                AplicarTema();
            };

            cboIdioma = new ComboBox { Size = new Size(104, 23), DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 4, 0, 0) };
            cboIdioma.Items.AddRange(new object[] { L.T("Sistema"), "Português", "Italiano", "Svenska" });
            cboIdioma.SelectedIndex = Math.Max(0, Math.Min(3, L.Forcado > 0 ? L.Forcado : cfg.Idioma));
            // Ao trocar o idioma: guarda a escolha e reinicia o programa.
            cboIdioma.SelectedIndexChanged += delegate
            {
                if (ocupado) return;
                cfg.Idioma = cboIdioma.SelectedIndex;
                cfg.Salvar();
                // A janela é remontada no novo idioma.
                Application.Restart();
            };
            Label lblTema = Rotulo("Tema:");
            lblTema.Margin = new Padding(8, 8, 2, 0);
            Label lblIdioma = Rotulo(L.T("Idioma:"));
            lblIdioma.Margin = new Padding(3, 8, 2, 0);
            rodape.Controls.AddRange(new Control[] { btnDefrag, btnLogs, btnSobre, lblTema, cboTema, lblIdioma, cboIdioma });
            Controls.Add(rodape);

            LinkLabel link = new LinkLabel { Text = L.T("criado por engnata.eu"), AutoSize = false, TextAlign = ContentAlignment.MiddleRight,
                Location = new Point(844, 678), Size = new Size(150, 22), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            link.LinkClicked += delegate { Info.Abrir(Info.Site); };
            Controls.Add(link);

            ResumeLayout(false);
            PerformLayout();
        }

        // ---------------------------------------------------------------- Discos
        // Escreve a linha logo abaixo do cabeçalho: espaço livre e tipo de cada disco.
        void AtualizarDiscos()
        {
            List<string> partes = new List<string>();
            foreach (Disco d in Discos.Listar())
                partes.Add(L.F("Disco {0}: {1} livres de {2}  —  {3}", d.Letra, Info.Tamanho(d.Livre), Info.Tamanho(d.Total), d.Descricao));
            lblDisco.Text = partes.Count > 0 ? string.Join("     |     ", partes) : L.T("Nenhum disco fixo NTFS encontrado.");
        }

        // O botão "Verificar desfragmentação". Só olha os HDs: se não houver nenhum, explica por
        // que um SSD não precisa. Para cada HD, mede a fragmentação e, se o Windows recomendar,
        // PERGUNTA antes de desfragmentar. No fim mostra um resumo com uma linha por disco.
        void VerificarDesfragmentacao()
        {
            if (ocupado) return;
            List<Disco> hds = Discos.Listar().Where(d => d.Tipo == "HDD").ToList();
            if (hds.Count == 0)
            {
                MessageBox.Show(this, L.T("Este computador não tem disco rígido (HD) para desfragmentar.\n\nDiscos SSD não precisam de desfragmentação: o Windows já faz a otimização (TRIM) automaticamente, e desfragmentar só causaria desgaste desnecessário."),
                    Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Ocupar(true, L.T("Analisando fragmentação..."));
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> resumo = new List<string>();
                foreach (Disco d in hds)
                {
                    try
                    {
                        int pct; bool rec = Discos.Analisar(d.Letra, out pct);
                        if (!rec) { resumo.Add(L.F("{0}: {1}% fragmentado - não precisa desfragmentar.", d.Letra, pct)); continue; }
                        bool sim = (bool)Invoke((Func<bool>)delegate { return Discos.Perguntar(d.Letra, pct); });
                        if (!sim) { resumo.Add(L.F("{0}: {1}% fragmentado - desfragmentação adiada por você.", d.Letra, pct)); continue; }
                        Invoke((MethodInvoker)delegate { lblStatus.Text = L.F("Desfragmentando {0}: (pode demorar)...", d.Letra); });
                        uint r = Discos.Desfragmentar(d.Letra);
                        resumo.Add(r == 0 ? L.F("{0}: desfragmentação concluída.", d.Letra) : L.F("{0}: desfragmentação finalizada com código {1}.", d.Letra, r));
                    }
                    catch (Exception ex) { resumo.Add(L.F("{0}: falha - {1}", d.Letra, ex.Message)); }
                }
                BeginInvoke((MethodInvoker)delegate
                {
                    Ocupar(false, "");
                    MessageBox.Show(this, string.Join("\n", resumo), Info.Nome + " - " + L.T("Desfragmentação"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            });
        }

        // ---------------------------------------------------------------- Análise e limpeza
        // Liga ou desliga o "modo ocupado": mostra a barra de progresso e desativa os botões,
        // para ninguém iniciar duas limpezas ao mesmo tempo.
        void Ocupar(bool sim, string texto)
        {
            ocupado = sim;
            barra.Visible = sim;
            btnAnalisar.Enabled = btnLimpar.Enabled = btnDefrag.Enabled = cboIdioma.Enabled = !sim;
            // A opção não recomendada não é "desativada" (Enabled) como os botões: o Windows
            // desenha o texto de uma caixa desativada num cinza em relevo que fica ilegível no
            // tema escuro. Em vez disso ela continua com a cor de alerta e só deixa de reagir
            // ao clique (AutoCheck) enquanto houver uma limpeza em andamento.
            chkTudo.AutoCheck = !sim;
            lblStatus.Text = texto;
        }

        // Quando a opção "Excluir todos os arquivos..." é marcada: mostra um aviso em que o
        // botão já selecionado é o "Não" (Button2). Se a resposta não for "Sim", desmarca de novo.
        void AlternarIgnorarIdade()
        {
            if (chkTudo.Checked && MessageBox.Show(this,
                    L.T("Com esta opção, a limpeza apaga também os arquivos recentes dessas pastas, inclusive os que programas abertos ou instalações em andamento podem precisar.\n\nIsso pode fazer um programa falhar ou deixar o Windows mais lento nos primeiros dias (o Prefetch é recriado do zero).\n\nA opção vale também para a limpeza automática. Ativar mesmo assim?"),
                    Info.Nome, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                carregando = true; chkTudo.Checked = false; carregando = false;
                return;
            }
            cfg.IgnorarIdade = chkTudo.Checked;
            cfg.Salvar();
            foreach (ListViewItem it in lista.Items) it.SubItems[1].Text = ((Alvo)it.Tag).Criterio(cfg.IgnorarIdade);
            Analisar();
        }

        // ANALISAR: mede cada item da lista (sem apagar nada) e preenche as colunas
        // "A limpar", "Arquivos" e "Ocupado na pasta". Roda no ajudante, para não travar a janela.
        void Analisar()
        {
            if (ocupado) return;
            Ocupar(true, L.T("Analisando pastas..."));
            Motor motor = new Motor(cfg.IgnorarIdade);
            // Ler a lista na janela antes de iniciar o trabalho em segundo plano.
            var itens = lista.Items.Cast<ListViewItem>()
                .Select(it => new { Linha = it, Alvo = (Alvo)it.Tag }).ToArray();
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (var item in itens)
                {
                    Medida m = motor.Medir(item.Alvo);
                    BeginInvoke((MethodInvoker)delegate
                    {
                        ListViewItem it = item.Linha;
                        it.SubItems[2].Text = !m.Disponivel ? "—" : Info.Tamanho(m.RemBytes);
                        it.SubItems[3].Text = !m.Disponivel || m.RemBytes < 0 ? "" : m.RemArqs.ToString("N0", L.Cultura);
                        it.SubItems[4].Text = !m.Disponivel ? L.T("indisponível") : Info.Tamanho(m.TotalBytes);
                        it.SubItems[2].Tag = m;
                        it.ToolTipText = item.Alvo.Caminho;
                    });
                }
                BeginInvoke((MethodInvoker)delegate
                {
                    Ocupar(false, "");
                    AtualizarTotal();
                    AtualizarDiscos();
                    if (capturaTela != null)
                    {
                        // Uso interno (testes): captura a janela como ela fica durante uma limpeza.
                        if (Environment.GetCommandLineArgs().Contains("/ocupado")) Ocupar(true, "...");
                        Programa.Capturar(this, capturaTela);
                    }
                });
            });
        }

        // Soma somente os itens marcados.
        void AtualizarTotal()
        {
            if (ocupado) return;
            long total = 0; int arqs = 0;
            foreach (ListViewItem it in lista.CheckedItems)
            {
                Medida m = it.SubItems[2].Tag as Medida;
                if (m != null && m.Disponivel && m.RemBytes > 0) { total += m.RemBytes; arqs += m.RemArqs; }
            }
            lblStatus.Text = L.F("Selecionado para limpeza: {0} em {1:N0} arquivos", Info.Tamanho(total), arqs);
        }

        // Guarda nas preferências os apelidos dos itens que estão desmarcados.
        void SalvarSelecao()
        {
            cfg.Desativados = string.Join(",", lista.Items.Cast<ListViewItem>().Where(i => !i.Checked).Select(i => ((Alvo)i.Tag).Id));
            cfg.Salvar();
        }

        // LIMPAR AGORA (o botão verde). Passos:
        //   1. junta os itens marcados; se não houver nenhum, avisa e para;
        //   2. pede confirmação, com o aviso de que pode demorar e de não desligar o PC;
        //   3. entrega a lista ao Motor, no ajudante, mostrando em qual item está;
        //   4. no fim, guarda o resultado, mostra o resumo e analisa de novo.
        void LimparAgora()
        {
            if (ocupado) return;
            List<Alvo> escolhidos = lista.CheckedItems.Cast<ListViewItem>().Select(i => (Alvo)i.Tag).ToList();
            if (escolhidos.Count == 0)
            {
                MessageBox.Show(this, L.T("Marque pelo menos um item da lista para limpar."), Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string aviso = L.F("Limpar agora os {0} itens marcados?", escolhidos.Count) + "\n\n" +
                (cfg.IgnorarIdade
                    ? L.T("ATENÇÃO: a opção de excluir todos os arquivos está ativa. Arquivos recentes também serão apagados; só os que estiverem em uso são ignorados.")
                    : L.T("Só são removidos arquivos antigos, conforme a coluna \"O que é removido\". Arquivos em uso são ignorados.")) + "\n\n" +
                L.T("Dependendo do tamanho, a remoção pode levar vários minutos ou até horas. Não desligue o PC durante o processo.");
            if (MessageBox.Show(this, aviso, Info.Nome, MessageBoxButtons.YesNo,
                    cfg.IgnorarIdade ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            Motor motor = new Motor(cfg.IgnorarIdade);
            Ocupar(true, L.F("Limpando: {0}...   Pode levar de minutos a horas. Não desligue o PC.", ""));
            ThreadPool.QueueUserWorkItem(delegate
            {
                Medida total;
                long livreAntes = EspacoLivre();
                using (Registro log = new Registro())
                {
                    log.Escrever(L.F("===== Limpeza manual - {0} {1} (engnata.eu) =====", Info.Nome, Info.Versao));
                    total = motor.LimparTudo(escolhidos, log.Escrever, delegate(string nome)
                    {
                        BeginInvoke((MethodInvoker)delegate { lblStatus.Text = L.F("Limpando: {0}...   Pode levar de minutos a horas. Não desligue o PC.", nome); });
                    });
                    log.Escrever(L.T("===== Fim ====="));
                }
                // Espaço liberado: o maior entre a soma dos arquivos apagados e a diferença de
                // espaço livre no disco antes e depois. A segunda conta pega também o que o
                // Windows limpou por conta própria (DISM), que não sabemos somar arquivo a arquivo.
                long ganho = Math.Max(total.RemBytes, EspacoLivre() - livreAntes);
                BeginInvoke((MethodInvoker)delegate
                {
                    cfg.RegistrarLimpeza(ganho, total.RemArqs, false);
                    Ocupar(false, "");
                    AtualizarRotulosAgenda();
                    MessageBox.Show(this, L.F("Limpeza concluída.\n\nEspaço liberado: {0}\nArquivos removidos: {1:N0}", Info.Tamanho(ganho), total.RemArqs) +
                        (total.Falhas > 0 ? L.F("\nIgnorados (em uso ou protegidos): {0:N0}", total.Falhas) : ""),
                        Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Analisar();
                });
            });
        }

        // Quantos bytes livres há no disco do Windows. Se não der para saber, devolve 0.
        static long EspacoLivre()
        {
            try { return new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).TotalFreeSpace; } catch { return 0; }
        }

        // ---------------------------------------------------------------- Agendamento
        // Põe na tela as preferências guardadas (frequência, dia, hora...).
        // Math.Max/Math.Min juntos "prendem" um número numa faixa, caso o valor guardado esteja estragado.
        void CarregarAgendamento()
        {
            carregando = true;
            chkAtivo.Checked = cfg.Ativo;
            cboFreq.SelectedIndex = Math.Max(0, Math.Min(5, cfg.Frequencia));
            cboDia.SelectedIndex = Math.Max(0, Math.Min(6, cfg.DiaSemana));
            cboMes.SelectedIndex = Math.Max(0, Math.Min(11, cfg.Mes - 1));
            numDia.Value = Math.Max(1, Math.Min(28, cfg.DiaMes));
            numHora.Value = cfg.HoraTs.Hours;
            numMin.Value = cfg.HoraTs.Minutes;
            carregando = false;
            AjustarCamposDia();
            AtualizarRotulosAgenda();
        }

        // Mostra só os campos que fazem sentido para a frequência escolhida: dia da semana
        // para semanal/quinzenal; dia do mês de mensal em diante; mês para trimestral e anual.
        void AjustarCamposDia()
        {
            int f = cboFreq.SelectedIndex;
            lblDia.Visible = f != 0;
            cboDia.Visible = f == 1 || f == 2;
            numDia.Visible = f >= 3;
            lblMes.Visible = cboMes.Visible = f >= 4;
            lblMes.Text = f == 4 ? L.T("A partir de:") : L.T("Mês:");
        }

        // Atualiza as duas linhas do quadro da limpeza automática: quando será a próxima (ou o
        // aviso de que está desativada, ou de que a tarefa sumiu) e como foi a última.
        void AtualizarRotulosAgenda()
        {
            bool existe;
            DateTime? prox = Agenda.Proxima(out existe);
            if (!cfg.Ativo) lblProxima.Text = L.T("Limpeza automática desativada.");
            else if (prox.HasValue)
                lblProxima.Text = L.F("Próxima limpeza automática: {0:dddd, d 'de' MMMM 'de' yyyy} às {0:HH:mm}", prox.Value) +
                    (cfg.AdiadaPara.HasValue && cfg.AdiadaPara.Value > DateTime.Now ? L.T("  (adiada)") : "");
            else lblProxima.Text = existe ? L.T("Próxima limpeza automática: sem data definida.") : L.T("A tarefa agendada não foi encontrada - clique em \"Salvar agendamento\".");
            lblProxima.ForeColor = cfg.Ativo ? Tema.Bom : Tema.Alerta;
            lblUltima.Text = !cfg.UltimaExecucao.HasValue
                ? L.T("Última limpeza: ainda não foi executada.")
                : L.F("Última limpeza: {0:dd/MM/yyyy HH:mm}  —  {1} liberados ({2:N0} arquivos) - {3}", cfg.UltimaExecucao.Value,
                    Info.Tamanho(cfg.UltimoBytes), cfg.UltimoArqs, cfg.UltimoAutomatico ? L.T("automática") : L.T("manual"));
            btnAdiar.Enabled = cfg.Ativo;
        }

        // Copia para as preferências o que está nos campos da tela e manda aplicar. "avisar" é
        // true quando veio do botão "Salvar agendamento" e false quando só a caixa "Ativar" mudou.
        void SalvarAgendamento(bool avisar)
        {
            cfg.Ativo = chkAtivo.Checked;
            cfg.Frequencia = cboFreq.SelectedIndex;
            cfg.DiaSemana = cboDia.SelectedIndex;
            cfg.DiaMes = (int)numDia.Value;
            cfg.Mes = cboMes.SelectedIndex + 1;
            cfg.Hora = ((int)numHora.Value).ToString("00") + ":" + ((int)numMin.Value).ToString("00");
            if (avisar) cfg.AdiadaPara = null;      // mudar o agendamento cancela um adiamento pendente
            AplicarAgenda(avisar ? L.T("Agendamento salvo.") : null);
        }

        // Adia a próxima limpeza em N dias, contados a partir da data em que ela aconteceria.
        // N = 0 cancela o adiamento.
        void Adiar(int dias)
        {
            if (dias == 0) cfg.AdiadaPara = null;
            else
            {
                bool existe;
                DateTime? prox = Agenda.Proxima(out existe);
                DateTime baseData = prox.HasValue && prox.Value > DateTime.Now ? prox.Value : DateTime.Today + cfg.HoraTs;
                cfg.AdiadaPara = baseData.AddDays(dias);
            }
            AplicarAgenda(null);
        }

        // Grava as preferências e recria a tarefa no Agendador. Se algo falhar, mostra o motivo.
        void AplicarAgenda(string mensagem)
        {
            try
            {
                if (!cfg.Salvar()) throw new InvalidOperationException(L.T("Não foi possível gravar as preferências."));
                Agenda.Aplicar(cfg);
                AtualizarRotulosAgenda();
                if (mensagem != null) lblStatus.Text = mensagem;
            }
            catch (Exception ex)
            {
                AtualizarRotulosAgenda();
                MessageBox.Show(this, L.F("Não foi possível atualizar o agendamento:\n\n{0}", ex.Message), Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    // ------------------------------------------------------------------ 10. Entrada
    // Todo programa começa pela ação chamada "Main". Aqui ela funciona como uma portaria:
    // olha os "avisos" (argumentos) recebidos junto com o comando e decide para onde ir.
    //   /auto        veio do Agendador: limpa sem abrir janela e fecha.
    //   /uninstall   veio do botão Desinstalar do Windows: remove o programa.
    //   /install     instala sem perguntar (com /silent, sem mostrar mensagens).
    //   sem aviso    se o .exe ainda não está na pasta de instalação, oferece instalar;
    //                se já está instalado, abre a janela principal.
    // O número devolvido no fim (0 ou 1) diz ao Windows se deu certo (0) ou não (1).
    static class Programa
    {
        // Uso interno dos testes de interface.
        // Traz a janela para a frente, espera 0,7 segundo para ela terminar de se desenhar,
        // salva uma foto dela num arquivo PNG e a fecha.
        public static void Capturar(Form janela, string capturaTela)
        {
            try
            {
                janela.TopMost = true; janela.Activate(); janela.Refresh(); Application.DoEvents();
                Thread.Sleep(700); Application.DoEvents();
                using (Bitmap b = new Bitmap(janela.Width, janela.Height))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(janela.Location, Point.Empty, janela.Size);
                    b.Save(capturaTela, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch { }
            janela.Close();
        }

        // "[STAThread]" é uma exigência técnica do Windows para programas com janelas.
        [STAThread]
        static int Main(string[] args)
        {
            // "tem" é uma pequena ação de apoio: responde se um certo aviso foi recebido.
            Func<string, bool> tem = delegate(string a) { return args.Any(x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase)); };
            bool silencioso = tem("/silent");

            if (tem("/auto")) { Motor.ExecucaoAutomatica(); return 0; }

            // Uso interno (testes): força idioma e tema sem gravar preferências.
            L.Forcado = tem("/pt") ? 1 : tem("/it") ? 2 : tem("/sv") ? 3 : 0;
            L.Definir(Config.Carregar().Idioma);

            // Liga a aparência moderna de botões e listas, antes de criar qualquer janela.
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (tem("/uninstall")) { Instalador.Desinstalar(silencioso); return 0; }
            if (tem("/install")) return Instalador.Instalar(silencioso) ? 0 : 1;

            string captura = null;
            int i = Array.FindIndex(args, x => string.Equals(x, "/screenshot", StringComparison.OrdinalIgnoreCase));
            if (i >= 0 && i + 1 < args.Length) captura = args[i + 1];

            // "instalado" = este .exe está rodando de dentro da pasta de instalação?
            bool instalado = string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(Info.ExeInstalado), StringComparison.OrdinalIgnoreCase);
            // Uso interno (testes): mostra só a janela de idioma e salva uma imagem dela.
            if (tem("/seletor") && captura != null)
            {
                Icon ic = null;
                try { ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                using (SeletorIdioma s = new SeletorIdioma(ic, captura)) s.ShowDialog();
                return 0;
            }

            if (!instalado && captura == null && !tem("/gui"))
            {
                // Executado fora da pasta de instalação: funciona como instalador.
                // Primeiro passo: a janela das bandeiras. Fechar a janela sem escolher cancela
                // a instalação. O idioma escolhido passa a valer já na pergunta seguinte.
                int idiomaEscolhido = 0;
                if (L.Forcado == 0)
                {
                    Icon ic = null;
                    try { ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                    using (SeletorIdioma s = new SeletorIdioma(ic, null))
                    {
                        if (s.ShowDialog() != DialogResult.OK || s.Idioma == 0) return 0;
                        L.Definir(s.Idioma);
                        idiomaEscolhido = s.Idioma;
                    }
                }
                DialogResult r = MessageBox.Show(
                    L.F("Instalar o {0} {1} neste computador?\n\n• Atalho no menu Iniciar\n• Limpeza automática mensal (pode ser alterada no aplicativo)\n• Desinstalação pelo Painel de Controle\n\nCriado por engnata.eu - Engenharia NATA", Info.Nome, Info.Versao),
                    L.F("Instalar {0}", Info.Nome), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return 0;
                if (!Instalador.Instalar(false, idiomaEscolhido)) return 1;
                // Instalou: abre o programa já instalado e encerra esta cópia (o instalador).
                try { Process.Start(Info.ExeInstalado); } catch { }
                return 0;
            }

            // Uma janela por vez; ao reiniciar (troca de idioma) espera a anterior fechar.
            // O "Mutex" funciona como a chave de um banheiro: só quem está com ela entra.
            // Se outra cópia do programa já está aberta com a chave, esta espera até 5 segundos
            // e, se a chave não for devolvida, simplesmente fecha.
            using (Mutex unico = new Mutex(false, "EngNata.LimpezaWindows.Janela"))
            {
                bool meu = false;
                try { meu = captura != null || unico.WaitOne(5000); }
                catch (AbandonedMutexException) { meu = true; }
                if (!meu) return 0;
                Application.Run(new MainForm(captura, tem("/escuro") ? 2 : tem("/claro") ? 1 : -1));
            }
            return 0;
        }
    }
}
