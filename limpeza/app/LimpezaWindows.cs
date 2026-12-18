// Limpeza Windows - criado por engnata.eu (Engenharia NATA)
// Aplicativo único: interface gráfica, execução agendada (/auto), instalador e desinstalador.
// Trilíngue (português, italiano e sueco). Compila com o csc.exe do .NET Framework 4.x (C# 5).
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

[assembly: AssemblyTitle("Limpeza Windows")]
[assembly: AssemblyDescription("Limpeza de arquivos temporários, logs e sobras do Windows - criado por engnata.eu")]
[assembly: AssemblyCompany("Engenharia NATA (engnata.eu)")]
[assembly: AssemblyProduct("Limpeza Windows")]
[assembly: AssemblyCopyright("© 2026 Engenharia NATA - engnata.eu")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

namespace EngNata.LimpezaWindows
{
    static class Info
    {
        public const string Nome = "Limpeza Windows";
        public const string Versao = "3.0.0";
        public const string Tarefa = "Limpeza Windows";
        public const string Autor = "Engenharia NATA (engnata.eu)";
        public const string Site = "https://www.engnata.eu";
        public const string Email = "nata@engnata.eu";
        public const string GitHub = "https://github.com/souonata/EngenhariaNata";
        public const string ChaveConfig = @"SOFTWARE\EngNata\LimpezaWindows";
        public const string ChaveDesinstalar = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LimpezaWindowsEngNata";

        public static readonly Color Verde = Color.FromArgb(78, 114, 98);
        public static readonly Color Destaque = Color.FromArgb(45, 159, 163);

        static string Pf { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); } }
        static string Pd { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); } }
        static string Menu { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms); } }

        public static string PastaInstalacao { get { return Path.Combine(Pf, "LimpezaWindows"); } }
        public static string ExeInstalado { get { return Path.Combine(PastaInstalacao, "LimpezaWindows.exe"); } }
        public static string PastaDados { get { return Path.Combine(Pd, "LimpezaWindows"); } }
        public static string PastaLogs { get { return Path.Combine(PastaDados, "logs"); } }
        public static string Atalho { get { return Path.Combine(Menu, "Limpeza Windows.lnk"); } }

        // Nomes usados até a versão 2.x ("Limpeza Semanal"), removidos na instalação.
        public const string TarefaAntiga = "Limpeza Semanal do PC";
        public const string ChaveConfigAntiga = @"SOFTWARE\EngNata\LimpezaSemanal";
        public const string ChaveDesinstalarAntiga = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LimpezaSemanalEngNata";
        public static string PastaInstalacaoAntiga { get { return Path.Combine(Pf, "LimpezaSemanal"); } }
        public static string PastaDadosAntiga { get { return Path.Combine(Pd, "LimpezaSemanal"); } }
        public static string AtalhoAntigo { get { return Path.Combine(Menu, "Limpeza Semanal.lnk"); } }

        public static string Tamanho(long bytes)
        {
            if (bytes < 0) return "—";
            if (bytes >= 1L << 30) return (bytes / (double)(1L << 30)).ToString("N2", L.Cultura) + " GB";
            if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("N1", L.Cultura) + " MB";
            return (bytes / 1024.0).ToString("N0", L.Cultura) + " KB";
        }

        public static void Abrir(string alvo)
        {
            // Via Explorer, para o navegador não abrir com privilégios de administrador.
            try { Process.Start("explorer.exe", "\"" + alvo + "\""); } catch { }
        }
    }

    // ------------------------------------------------------------------ Idiomas
    // As chaves são os textos em português; a tabela traz italiano e sueco.
    static class L
    {
        public static int Idioma = 1;                       // 1 português, 2 italiano, 3 sueco
        public static int Forcado = 0;                      // uso interno (testes)
        public static CultureInfo Cultura = new CultureInfo("pt-BR");
        static readonly Dictionary<string, string[]> tabela = new Dictionary<string, string[]>();

        // preferencia: 0 segue o Windows, 1 português, 2 italiano, 3 sueco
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

        public static string T(string pt)
        {
            string[] v;
            if (Idioma > 1 && tabela.TryGetValue(pt, out v)) return v[Idioma - 2];
            return pt;
        }

        public static string F(string pt, params object[] args) { return string.Format(Cultura, T(pt), args); }

        static void A(string pt, string it, string sv) { tabela[pt] = new[] { it, sv }; }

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
            A("não existe", "non esiste", "finns inte");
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

    // ------------------------------------------------------------------ Configuração (registro)
    class Config
    {
        public bool Ativo = true;
        public int Frequencia = 3;          // 0 diária, 1 semanal, 2 quinzenal, 3 mensal, 4 trimestral, 5 anual
        public int DiaSemana = 0;           // 0 = domingo
        public int DiaMes = 1;
        public int Mes = DateTime.Now.Month;
        public string Hora = "11:00";
        public DateTime? AdiadaPara;
        public string Desativados = "";
        public bool IgnorarIdade = false;   // excluir tudo, independentemente da data (não recomendado)
        public DateTime? UltimaExecucao;
        public long UltimoBytes;
        public int UltimoArqs;
        public bool UltimoAutomatico;
        public int Tema = 0;                // 0 segue o Windows, 1 claro, 2 escuro
        public int Idioma = 0;              // 0 segue o Windows, 1 português, 2 italiano, 3 sueco

        const string Iso = "yyyy-MM-ddTHH:mm:ss";

        public TimeSpan HoraTs
        {
            get
            {
                TimeSpan t;
                return TimeSpan.TryParse(Hora, CultureInfo.InvariantCulture, out t) ? t : new TimeSpan(11, 0, 0);
            }
        }

        public bool EstaDesativado(string id) { return ("," + Desativados + ",").Contains("," + id + ","); }

        static DateTime? LerData(RegistryKey k, string nome)
        {
            DateTime d;
            return DateTime.TryParseExact(Convert.ToString(k.GetValue(nome, "")), Iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? d : (DateTime?)null;
        }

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

    // ------------------------------------------------------------------ Motor de limpeza
    enum TipoAlvo { Pasta, Arquivo, CacheEntrega, Dism }

    class Alvo
    {
        public string Id, Nome, Caminho, Filtro = "*";
        public int Dias;
        public bool Recursivo = true;
        public TipoAlvo Tipo = TipoAlvo.Pasta;

        public string Criterio
        {
            get
            {
                if (Tipo == TipoAlvo.CacheEntrega) return L.T("Todo o cache");
                if (Tipo == TipoAlvo.Dism) return L.T("Componentes substituídos");
                string f = Filtro == "*" || Tipo == TipoAlvo.Arquivo ? L.T("Arquivos") : Filtro;
                return Motor.IgnorarIdade ? L.F("{0} (todos)", f) : L.F("{0} com mais de {1} dias", f, Dias);
            }
        }
    }

    class Medida
    {
        public long TotalBytes, RemBytes;
        public int TotalArqs, RemArqs, Falhas;
        public bool Existe = true;
    }

    class Registro : IDisposable
    {
        StreamWriter w;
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
        public void Escrever(string msg)
        {
            if (w == null) return;
            try { w.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg); } catch { }
        }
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

    static class Motor
    {
        // Quando ligado, a idade dos arquivos deixa de ser considerada (opção não recomendada).
        public static bool IgnorarIdade;

        static DateTime Limite(Alvo a) { return IgnorarIdade ? DateTime.MaxValue : DateTime.Now.AddDays(-a.Dias); }

        public static List<Alvo> Alvos()
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string dados = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            List<Alvo> l = new List<Alvo>();
            l.Add(new Alvo { Id = "temp_usuario", Nome = L.T("Temporários do usuário (%TEMP%)"), Caminho = Path.GetTempPath().TrimEnd('\\'), Dias = 2 });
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

        static Regex CriarFiltro(string padrao)
        {
            return new Regex("^" + Regex.Escape(padrao).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase);
        }

        // Percorre a pasta sem seguir junções/links simbólicos.
        static void Percorrer(string dir, int prof, Alvo a, DateTime limite, Regex filtro, bool apagar, bool tudo, Medida m)
        {
            FileSystemInfo[] itens;
            try { itens = new DirectoryInfo(dir).GetFileSystemInfos(); }
            catch { return; }

            foreach (FileSystemInfo it in itens)
            {
                try
                {
                    if ((it.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    DirectoryInfo d = it as DirectoryInfo;
                    if (d != null)
                    {
                        DateTime modif = d.LastWriteTime;
                        Percorrer(d.FullName, prof + 1, a, limite, filtro, apagar, tudo, m);
                        if (apagar && a.Recursivo && modif < limite)
                        {
                            try { if (!Directory.EnumerateFileSystemEntries(d.FullName).Any()) d.Delete(); }
                            catch { }
                        }
                        continue;
                    }
                    FileInfo f = (FileInfo)it;
                    long tam = f.Length;
                    m.TotalBytes += tam; m.TotalArqs++;
                    bool candidato = tudo || ((a.Recursivo || prof == 0) && f.LastWriteTime < limite && filtro.IsMatch(f.Name));
                    if (!candidato) continue;
                    if (apagar)
                    {
                        try
                        {
                            if ((f.Attributes & FileAttributes.ReadOnly) != 0) f.Attributes = FileAttributes.Normal;
                            f.Delete();
                            m.RemBytes += tam; m.RemArqs++;
                        }
                        catch { m.Falhas++; }   // em uso ou protegido: ignora
                    }
                    else { m.RemBytes += tam; m.RemArqs++; }
                }
                catch { }
            }
        }

        public static Medida Medir(Alvo a)
        {
            Medida m = new Medida();
            DateTime limite = Limite(a);
            switch (a.Tipo)
            {
                case TipoAlvo.Arquivo:
                    try
                    {
                        FileInfo f = new FileInfo(a.Caminho);
                        if (!f.Exists) { m.Existe = false; break; }
                        m.TotalBytes = f.Length; m.TotalArqs = 1;
                        if (f.LastWriteTime < limite) { m.RemBytes = f.Length; m.RemArqs = 1; }
                    }
                    catch { m.Existe = false; }
                    break;
                case TipoAlvo.Dism:
                    m.TotalBytes = -1; m.RemBytes = -1;
                    break;
                case TipoAlvo.CacheEntrega:
                    if (!Directory.Exists(a.Caminho)) { m.Existe = false; break; }
                    Percorrer(a.Caminho, 0, a, limite, CriarFiltro("*"), false, true, m);
                    break;
                default:
                    if (!Directory.Exists(a.Caminho)) { m.Existe = false; break; }
                    Percorrer(a.Caminho, 0, a, limite, CriarFiltro(a.Filtro), false, false, m);
                    break;
            }
            return m;
        }

        public static int Executar(string exe, string args, int minutos)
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

        public static Medida Limpar(Alvo a, Registro log)
        {
            Medida m = new Medida();
            DateTime limite = Limite(a);
            string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
            switch (a.Tipo)
            {
                case TipoAlvo.Arquivo:
                    try
                    {
                        FileInfo f = new FileInfo(a.Caminho);
                        if (f.Exists && f.LastWriteTime < limite) { long t = f.Length; f.Delete(); m.RemBytes = t; m.RemArqs = 1; }
                    }
                    catch { m.Falhas++; }
                    break;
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
                    log.Escrever(L.F("{0}: DISM finalizado (código {1}).", a.Nome, cod));
                    return m;
                default:
                    if (Directory.Exists(a.Caminho))
                        Percorrer(a.Caminho, 0, a, limite, CriarFiltro(a.Filtro), true, false, m);
                    break;
            }
            log.Escrever(L.F("{0,-40} {1,7} arquivos  {2,10}{3}", a.Nome, m.RemArqs, Info.Tamanho(m.RemBytes),
                m.Falhas > 0 ? L.F("  ({0} em uso/protegidos, ignorados)", m.Falhas) : ""));
            return m;
        }

        // Limpa a lista informada; devolve o total liberado.
        public static Medida LimparTudo(IEnumerable<Alvo> alvos, Registro log, Action<string> progresso)
        {
            Medida total = new Medida();
            if (IgnorarIdade) log.Escrever(L.T("Opção ativa: excluir todos os arquivos, independentemente da data."));
            foreach (Alvo a in alvos)
            {
                if (progresso != null) progresso(a.Nome);
                Medida m = Limpar(a, log);
                total.RemBytes += m.RemBytes; total.RemArqs += m.RemArqs; total.Falhas += m.Falhas;
            }
            log.Escrever(L.F("TOTAL removido: {0} arquivos, {1}", total.RemArqs, Info.Tamanho(total.RemBytes)));
            return total;
        }

        // Execução agendada (sem janela). Pergunta ao usuário somente se um HD precisar de desfragmentação.
        public static void ExecucaoAutomatica()
        {
            Config c = Config.Carregar();
            L.Definir(c.Idioma);
            IgnorarIdade = c.IgnorarIdade;
            using (Registro log = new Registro())
            {
                log.Escrever(L.F("===== Limpeza automática - {0} {1} (engnata.eu) =====", Info.Nome, Info.Versao));
                Medida total = LimparTudo(Alvos().Where(a => !c.EstaDesativado(a.Id)), log, null);
                c = Config.Carregar();
                c.UltimaExecucao = DateTime.Now;
                c.UltimoBytes = total.RemBytes; c.UltimoArqs = total.RemArqs; c.UltimoAutomatico = true;
                c.Salvar();

                log.Escrever(L.T("--- Verificação de desfragmentação ---"));
                foreach (Disco d in Discos.Listar())
                {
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

    // ------------------------------------------------------------------ Discos e desfragmentação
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

    static class Discos
    {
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

        static ManagementObject Volume(string letra)
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT * FROM Win32_Volume WHERE DriveLetter='" + letra + ":'"))
                foreach (ManagementObject mo in s.Get()) return mo;
            throw new InvalidOperationException("Volume " + letra + ":");
        }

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

        public static bool Perguntar(string letra, int pct)
        {
            using (Form topo = new Form { TopMost = true })
                return MessageBox.Show(topo,
                    L.F("O disco {0}: está {1}% fragmentado e o Windows recomenda desfragmentar.\n\nDeseja desfragmentar agora?\n\nO processo pode demorar de alguns minutos a algumas horas. Você pode continuar usando o computador, mas ele pode ficar mais lento durante a tarefa. Não desligue o PC durante o processo.", letra, pct),
                    Info.Nome + " - " + L.T("Desfragmentação"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        public static void Mensagem(string texto)
        {
            using (Form topo = new Form { TopMost = true })
                MessageBox.Show(topo, texto, Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ------------------------------------------------------------------ Agendador de Tarefas
    static class Agenda
    {
        static readonly string[] Meses = { "January", "February", "March", "April", "May", "June", "July",
            "August", "September", "October", "November", "December" };

        static dynamic PastaRaiz()
        {
            dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            svc.Connect();
            return svc.GetFolder("\\");
        }

        static string Fmt(DateTime d) { return d.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture); }

        static string PorMes(Config c, IEnumerable<int> meses)
        {
            return "<ScheduleByMonth><DaysOfMonth><Day>" + Math.Max(1, Math.Min(28, c.DiaMes)) + "</Day></DaysOfMonth><Months>" +
                   string.Join("", meses.OrderBy(m => m).Select(m => "<" + Meses[m - 1] + " />")) + "</Months></ScheduleByMonth>";
        }

        public static void Aplicar(Config c)
        {
            DateTime agora = DateTime.Now;
            DateTime inicio = agora.Date + c.HoraTs;
            string unica = "";
            if (c.AdiadaPara.HasValue && c.AdiadaPara.Value > agora)
            {
                // Adiamento: um disparo único na nova data e a recorrência só volta a valer depois dele.
                inicio = c.AdiadaPara.Value.Date.AddDays(1) + c.HoraTs;
                unica = "<TimeTrigger><StartBoundary>" + Fmt(c.AdiadaPara.Value) + "</StartBoundary><Enabled>true</Enabled></TimeTrigger>";
            }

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

            string xml =
                "<?xml version=\"1.0\"?>" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><Author>" + Info.Autor + "</Author><Description>" +
                L.T("Remove arquivos temporários, logs e sobras antigas e verifica se o HD precisa de desfragmentação. Criado por engnata.eu.") +
                "</Description></RegistrationInfo>" +
                "<Triggers><CalendarTrigger><StartBoundary>" + Fmt(inicio) + "</StartBoundary><Enabled>true</Enabled>" + regra +
                "</CalendarTrigger>" + unica + "</Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + WindowsIdentity.GetCurrent().User.Value + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<StartWhenAvailable>true</StartWhenAvailable><Enabled>" + (c.Ativo ? "true" : "false") + "</Enabled>" +
                "<ExecutionTimeLimit>PT12H</ExecutionTimeLimit></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + Info.ExeInstalado + "</Command><Arguments>/auto</Arguments></Exec></Actions>" +
                "</Task>";

            dynamic pasta = PastaRaiz();
            pasta.RegisterTask(Info.Tarefa, xml, 6 /* criar ou atualizar */, null, null, 3 /* token interativo */, null);
        }

        public static void Remover(string nome)
        {
            try { dynamic pasta = PastaRaiz(); pasta.DeleteTask(nome, 0); } catch { }
        }

        // Devolve a próxima execução (ou null se não houver tarefa ativa).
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

    // ------------------------------------------------------------------ Instalação / desinstalação
    static class Instalador
    {
        static void Tentar(Action a) { try { a(); } catch { } }

        // Remove a instalação antiga, de quando o aplicativo se chamava "Limpeza Semanal".
        static void RemoverVersaoAntiga()
        {
            Agenda.Remover(Info.TarefaAntiga);
            Tentar(() => File.Delete(Info.AtalhoAntigo));
            Tentar(() => Registry.LocalMachine.DeleteSubKeyTree(Info.ChaveDesinstalarAntiga, false));
            Tentar(() => Registry.LocalMachine.DeleteSubKeyTree(Info.ChaveConfigAntiga, false));
            Tentar(() => { if (Directory.Exists(Info.PastaDadosAntiga)) Directory.Delete(Info.PastaDadosAntiga, true); });
            Tentar(() => { if (Directory.Exists(Info.PastaInstalacaoAntiga)) Directory.Delete(Info.PastaInstalacaoAntiga, true); });
        }

        public static bool Instalar(bool silencioso)
        {
            try
            {
                string origem = Application.ExecutablePath;
                Directory.CreateDirectory(Info.PastaInstalacao);
                if (!string.Equals(Path.GetFullPath(origem), Path.GetFullPath(Info.ExeInstalado), StringComparison.OrdinalIgnoreCase))
                    File.Copy(origem, Info.ExeInstalado, true);
                Directory.CreateDirectory(Info.PastaLogs);
                RemoverVersaoAntiga();

                // Atalho no menu Iniciar (todos os usuários).
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic lnk = shell.CreateShortcut(Info.Atalho);
                lnk.TargetPath = Info.ExeInstalado;
                lnk.WorkingDirectory = Info.PastaInstalacao;
                lnk.Description = L.T("Limpeza de arquivos temporários do Windows - criado por engnata.eu");
                lnk.IconLocation = Info.ExeInstalado + ",0";
                lnk.Save();

                // Entrada em "Aplicativos instalados" / Painel de Controle.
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

        public static void Desinstalar(bool silencioso)
        {
            if (!silencioso && MessageBox.Show(L.F("Deseja remover o {0} e a limpeza automática agendada?", Info.Nome),
                    L.F("Desinstalar {0}", Info.Nome), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            Agenda.Remover(Info.Tarefa);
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

    // ------------------------------------------------------------------ Tema claro / escuro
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
        public static bool Escuro;
        public static Color Fundo, Superficie, Texto, Secundario, Cabecalho, Botao, Borda, Link, Bom, Alerta;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string id);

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

        public static void Aplicar(Form f)
        {
            try { int v = Escuro ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } catch { }
            f.BackColor = Fundo; f.ForeColor = Texto;
            Percorrer(f);
            f.Invalidate(true);
        }

        public static void Aplicar(ContextMenuStrip m)
        {
            if (Escuro) m.Renderer = new ToolStripProfessionalRenderer(new TabelaEscura());
            else m.RenderMode = ToolStripRenderMode.ManagerRenderMode;
            m.BackColor = Escuro ? Superficie : SystemColors.Control;
            foreach (ToolStripItem i in m.Items) i.ForeColor = Escuro ? Texto : SystemColors.ControlText;
        }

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

    // ------------------------------------------------------------------ Janela "Sobre"
    class SobreForm : Form
    {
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

        void AdicionarLink(string texto, string destino, int y)
        {
            LinkLabel l = new LinkLabel { Text = texto, Location = new Point(21, y), AutoSize = true };
            l.LinkClicked += delegate { Info.Abrir(destino); };
            Controls.Add(l);
        }
    }

    // ------------------------------------------------------------------ Janela principal
    class MainForm : Form
    {
        ListView lista;
        Label lblDisco, lblStatus, lblProxima, lblUltima, lblDia, lblMes;
        Button btnAnalisar, btnLimpar, btnSalvar, btnAdiar, btnDefrag, btnLogs, btnSobre;
        ProgressBar barra;
        CheckBox chkAtivo, chkTudo;
        ComboBox cboFreq, cboDia, cboMes, cboTema, cboIdioma;
        NumericUpDown numDia, numHora, numMin;
        ContextMenuStrip menuAdiar;

        Config cfg;
        List<Alvo> alvos;
        bool carregando, ocupado;
        string capturaTela;
        int temaForcado;
        Icon icone;

        public MainForm(string capturaTela, int temaForcado)
        {
            this.capturaTela = capturaTela;
            this.temaForcado = temaForcado;
            cfg = Config.Carregar();
            L.Definir(cfg.Idioma);
            Motor.IgnorarIdade = cfg.IgnorarIdade;
            alvos = Motor.Alvos();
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

        float Escala { get { using (Graphics g = CreateGraphics()) return g.DpiX / 96F; } }

        void AplicarTema()
        {
            Tema.Aplicar(this);
            Tema.Aplicar(menuAdiar);
            AtualizarRotulosAgenda();
            AjustarUltimaColuna();
        }

        void AjustarUltimaColuna()
        {
            if (lista == null || lista.Columns.Count < 6) return;
            int outras = 0;
            for (int i = 0; i < 5; i++) outras += lista.Columns[i].Width;
            lista.Columns[5].Width = Math.Max((int)(400 * Escala), lista.ClientSize.Width - outras);
        }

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
            carregando = true;
            foreach (Alvo a in alvos)
            {
                ListViewItem it = new ListViewItem(new[] { a.Nome, a.Criterio, "...", "", "", a.Caminho });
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
        void AtualizarDiscos()
        {
            List<string> partes = new List<string>();
            foreach (Disco d in Discos.Listar())
                partes.Add(L.F("Disco {0}: {1} livres de {2}  —  {3}", d.Letra, Info.Tamanho(d.Livre), Info.Tamanho(d.Total), d.Descricao));
            lblDisco.Text = partes.Count > 0 ? string.Join("     |     ", partes) : L.T("Nenhum disco fixo NTFS encontrado.");
        }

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
        void Ocupar(bool sim, string texto)
        {
            ocupado = sim;
            barra.Visible = sim;
            btnAnalisar.Enabled = btnLimpar.Enabled = btnDefrag.Enabled = chkTudo.Enabled = cboIdioma.Enabled = !sim;
            lblStatus.Text = texto;
        }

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
            Motor.IgnorarIdade = cfg.IgnorarIdade;
            foreach (ListViewItem it in lista.Items) it.SubItems[1].Text = ((Alvo)it.Tag).Criterio;
            Analisar();
        }

        void Analisar()
        {
            if (ocupado) return;
            Ocupar(true, L.T("Analisando pastas..."));
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (ListViewItem item in ItensSeguros())
                {
                    Alvo a = (Alvo)item.Tag;
                    Medida m = Motor.Medir(a);
                    ListViewItem it = item;
                    BeginInvoke((MethodInvoker)delegate
                    {
                        it.SubItems[2].Text = !m.Existe ? "—" : Info.Tamanho(m.RemBytes);
                        it.SubItems[3].Text = !m.Existe || m.RemBytes < 0 ? "" : m.RemArqs.ToString("N0", L.Cultura);
                        it.SubItems[4].Text = !m.Existe ? L.T("não existe") : Info.Tamanho(m.TotalBytes);
                        it.SubItems[2].Tag = m;
                        it.ToolTipText = a.Caminho;
                    });
                }
                BeginInvoke((MethodInvoker)delegate
                {
                    Ocupar(false, "");
                    AtualizarTotal();
                    AtualizarDiscos();
                    if (capturaTela != null) Capturar();
                });
            });
        }

        List<ListViewItem> ItensSeguros()
        {
            return (List<ListViewItem>)Invoke((Func<List<ListViewItem>>)delegate { return lista.Items.Cast<ListViewItem>().ToList(); });
        }

        void AtualizarTotal()
        {
            if (ocupado) return;
            long total = 0; int arqs = 0;
            foreach (ListViewItem it in lista.CheckedItems)
            {
                Medida m = it.SubItems[2].Tag as Medida;
                if (m != null && m.Existe && m.RemBytes > 0) { total += m.RemBytes; arqs += m.RemArqs; }
            }
            lblStatus.Text = L.F("Selecionado para limpeza: {0} em {1:N0} arquivos", Info.Tamanho(total), arqs);
        }

        void SalvarSelecao()
        {
            cfg.Desativados = string.Join(",", lista.Items.Cast<ListViewItem>().Where(i => !i.Checked).Select(i => ((Alvo)i.Tag).Id));
            cfg.Salvar();
        }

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

            Ocupar(true, L.F("Limpando: {0}...   Pode levar de minutos a horas. Não desligue o PC.", ""));
            ThreadPool.QueueUserWorkItem(delegate
            {
                Medida total;
                long livreAntes = EspacoLivre();
                using (Registro log = new Registro())
                {
                    log.Escrever(L.F("===== Limpeza manual - {0} {1} (engnata.eu) =====", Info.Nome, Info.Versao));
                    total = Motor.LimparTudo(escolhidos, log, delegate(string nome)
                    {
                        BeginInvoke((MethodInvoker)delegate { lblStatus.Text = L.F("Limpando: {0}...   Pode levar de minutos a horas. Não desligue o PC.", nome); });
                    });
                    log.Escrever(L.T("===== Fim ====="));
                }
                long ganho = Math.Max(total.RemBytes, EspacoLivre() - livreAntes);
                BeginInvoke((MethodInvoker)delegate
                {
                    cfg.UltimaExecucao = DateTime.Now;
                    cfg.UltimoBytes = ganho; cfg.UltimoArqs = total.RemArqs; cfg.UltimoAutomatico = false;
                    cfg.Salvar();
                    Ocupar(false, "");
                    AtualizarRotulosAgenda();
                    MessageBox.Show(this, L.F("Limpeza concluída.\n\nEspaço liberado: {0}\nArquivos removidos: {1:N0}", Info.Tamanho(ganho), total.RemArqs) +
                        (total.Falhas > 0 ? L.F("\nIgnorados (em uso ou protegidos): {0:N0}", total.Falhas) : ""),
                        Info.Nome, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Analisar();
                });
            });
        }

        static long EspacoLivre()
        {
            try { return new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).TotalFreeSpace; } catch { return 0; }
        }

        // ---------------------------------------------------------------- Agendamento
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

        void AjustarCamposDia()
        {
            int f = cboFreq.SelectedIndex;
            lblDia.Visible = f != 0;
            cboDia.Visible = f == 1 || f == 2;
            numDia.Visible = f >= 3;
            lblMes.Visible = cboMes.Visible = f >= 4;
            lblMes.Text = f == 4 ? L.T("A partir de:") : L.T("Mês:");
        }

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

        // Uso interno (testes): salva uma imagem da janela e fecha.
        void Capturar()
        {
            try
            {
                TopMost = true; Activate(); Refresh(); Application.DoEvents();
                Thread.Sleep(700); Application.DoEvents();
                using (Bitmap b = new Bitmap(Width, Height))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(Location, Point.Empty, Size);
                    b.Save(capturaTela, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch { }
            Close();
        }
    }

    // ------------------------------------------------------------------ Entrada
    static class Programa
    {
        [STAThread]
        static int Main(string[] args)
        {
            Func<string, bool> tem = delegate(string a) { return args.Any(x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase)); };
            bool silencioso = tem("/silent");

            if (tem("/auto")) { Motor.ExecucaoAutomatica(); return 0; }

            // Uso interno (testes): força idioma e tema sem gravar preferências.
            L.Forcado = tem("/pt") ? 1 : tem("/it") ? 2 : tem("/sv") ? 3 : 0;
            L.Definir(Config.Carregar().Idioma);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (tem("/uninstall")) { Instalador.Desinstalar(silencioso); return 0; }
            if (tem("/install")) return Instalador.Instalar(silencioso) ? 0 : 1;

            string captura = null;
            int i = Array.FindIndex(args, x => string.Equals(x, "/screenshot", StringComparison.OrdinalIgnoreCase));
            if (i >= 0 && i + 1 < args.Length) captura = args[i + 1];

            bool instalado = string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(Info.ExeInstalado), StringComparison.OrdinalIgnoreCase);
            if (!instalado && captura == null && !tem("/gui"))
            {
                // Executado fora da pasta de instalação: funciona como instalador.
                DialogResult r = MessageBox.Show(
                    L.F("Instalar o {0} {1} neste computador?\n\n• Atalho no menu Iniciar\n• Limpeza automática mensal (pode ser alterada no aplicativo)\n• Desinstalação pelo Painel de Controle\n\nCriado por engnata.eu - Engenharia NATA", Info.Nome, Info.Versao),
                    L.F("Instalar {0}", Info.Nome), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return 0;
                if (!Instalador.Instalar(false)) return 1;
                try { Process.Start(Info.ExeInstalado); } catch { }
                return 0;
            }

            // Uma janela por vez; ao reiniciar (troca de idioma) espera a anterior fechar.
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
