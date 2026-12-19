// =====================================================================================
//  TESTES DO LIMPEZA WINDOWS (para quem nunca programou)
// =====================================================================================
//  Um programa que apaga arquivos precisa de prova de que só apaga o que deve. Este
//  arquivo é essa prova: ele cria arquivos de mentira numa pasta descartável, manda o
//  Motor (o mesmo código do programa de verdade, em LimpezaWindows.cs) analisar e limpar,
//  e confere o que sobrou. Cada conferência é uma linha Exigir(condição, "regra"):
//  se a condição for falsa, o teste para e mostra o nome da regra que foi quebrada.
//
//  Nada do computador é limpo de verdade e nenhuma tarefa é agendada.
//  Quem prepara a pasta, compila e roda este arquivo é o script test.ps1.
//  As palavras básicas de C# (class, static, void, if...) estão explicadas no começo
//  do LimpezaWindows.cs.
//
//  Sinais que aparecem muito aqui:  ==  "é igual a"     !=  "é diferente de"
//                                   &&  "e"             ||  "ou"             !  "não"
// =====================================================================================

using System;
using System.IO;
using System.Linq;
using System.Xml;

namespace EngNata.LimpezaWindows
{
    // test.ps1 compila este executável numa pasta exclusiva e prepara a junção alvo\link.
    static class Testes
    {
        // A pasta descartável: é onde o próprio executável de testes está (test.ps1 o grava lá).
        static readonly string Area = AppDomain.CurrentDomain.BaseDirectory;
        // Dois motores: o normal respeita a idade mínima dos arquivos; o "sem prazo" é a opção
        // não recomendada "excluir todos os arquivos".
        static readonly Motor Normal = new Motor(false);
        static readonly Motor SemPrazo = new Motor(true);
        // Quantas conferências já passaram (o número aparece no fim).
        static int verificacoes;

        // A conferência: se "ok" for falso, interrompe tudo com o nome da regra; senão, conta mais uma.
        static void Exigir(bool ok, string regra)
        {
            if (!ok) throw new Exception(regra);
            verificacoes++;
        }

        // Cria um arquivo de mentira com 10 bytes e "envelhece" a data dele em tantos dias.
        // Como todo arquivo tem 10 bytes, as contas ficam fáceis: 4 arquivos = 40 bytes.
        static string Criar(string nome, int dias)
        {
            string caminho = Path.Combine(Area, nome);
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            File.WriteAllBytes(caminho, new byte[10]);
            File.SetLastWriteTime(caminho, DateTime.Now.AddDays(-dias));
            return caminho;
        }

        // Manda o motor limpar, mas só depois de uma trava de segurança: o alvo tem de ser uma
        // pasta ou um arquivo comum e estar DENTRO da pasta descartável. Um erro de digitação
        // num teste não pode apagar nada de verdade.
        static Medida Limpar(Motor motor, params Alvo[] alvos)
        {
            // Nunca executar ferramentas do Windows ou limpar fora das amostras.
            foreach (Alvo a in alvos)
                if ((a.Tipo != TipoAlvo.Pasta && a.Tipo != TipoAlvo.Arquivo) ||
                    !Path.GetFullPath(a.Caminho).StartsWith(Area, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Alvo de teste inválido");
            return motor.LimparTudo(alvos, delegate { });
        }

        // GRUPO 1 - limpeza de uma pasta.
        // Cenário: uma pasta "logs" com quatro arquivos, e um alvo que pede "arquivos .log com
        // mais de 7 dias, sem entrar nas subpastas":
        //   um.LOG          10 dias   é o único que deve sair (maiúsculas não importam)
        //   dois.log         1 dia    recente demais
        //   tres.txt        10 dias   não é .log
        //   sub\quatro.log  10 dias   está numa subpasta
        static void Pastas()
        {
            var a = new Alvo { Caminho = Path.Combine(Area, "logs"), Dias = 7, Filtro = "*.log", Recursivo = false };
            string antigo = Criar(@"logs\um.LOG", 10);
            string recente = Criar(@"logs\dois.log", 1);
            string outro = Criar(@"logs\tres.txt", 10);
            string interno = Criar(@"logs\sub\quatro.log", 10);
            // A prévia enxerga os quatro arquivos (40 bytes), aponta só um para sair e não apaga nada.
            Medida previa = Normal.Medir(a);
            Exigir(previa.TotalArqs == 4 && previa.TotalBytes == 40, "Ocupação inclui subpastas");
            Exigir(previa.RemArqs == 1 && previa.RemBytes == 10 && File.Exists(antigo), "Prévia sem exclusão");
            Exigir(SemPrazo.Medir(a).RemArqs == 2 && Normal.Medir(a).RemArqs == 1, "Opções de idade independentes");
            // A limpeza de verdade remove exatamente o que a prévia prometeu, e repetir não remove mais nada.
            Medida resultado = Limpar(Normal, a);
            Exigir(resultado.RemArqs == previa.RemArqs && resultado.RemBytes == previa.RemBytes, "Prévia e limpeza concordam");
            Exigir(!File.Exists(antigo) && File.Exists(recente) && File.Exists(outro) && File.Exists(interno), "Idade, extensão e profundidade");
            Exigir(Limpar(Normal, a).RemArqs == 0, "Repetir a limpeza não remove outros arquivos");
            // Com "excluir todos", o arquivo recente também sai; o tipo de arquivo e a regra de não
            // entrar em subpastas continuam valendo.
            Exigir(Limpar(SemPrazo, a).RemArqs == 1 && !File.Exists(recente) && File.Exists(outro) && File.Exists(interno),
                "Ignorar a idade mantém o filtro e a profundidade");
            // Agora entrando nas subpastas: sai o quatro.log e, como a subpasta ficou vazia e era
            // antiga, ela também é removida. A pasta principal e o .txt ficam.
            a.Recursivo = true;
            Directory.SetLastWriteTime(Path.GetDirectoryName(interno), DateTime.Now.AddDays(-10));
            Exigir(Limpar(Normal, a).RemArqs == 1 && !Directory.Exists(Path.GetDirectoryName(interno)), "Subpasta antiga vazia");
            Exigir(Directory.Exists(a.Caminho) && File.Exists(outro), "Preserva a pasta principal e outros formatos");
        }

        // GRUPO 2 - um arquivo individual (como o MEMORY.DMP) e os casos difíceis:
        // somente leitura, em uso por outro programa, inexistente e recente.
        static void Arquivos()
        {
            var a = new Alvo { Caminho = Criar("unico.dmp", 40), Tipo = TipoAlvo.Arquivo, Dias = 30 };
            Exigir(Normal.Medir(a).RemBytes == 10, "Arquivo individual elegível");
            // Marcado como "somente leitura": o programa não força, conta uma falha e o arquivo fica.
            File.SetAttributes(a.Caminho, FileAttributes.ReadOnly);
            Exigir(Limpar(Normal, a).Falhas == 1 && File.Exists(a.Caminho), "Arquivo individual somente leitura protegido");
            File.SetAttributes(a.Caminho, FileAttributes.Normal);
            // Aberto por outro programa (aqui, pelo próprio teste): também não sai e nada é contado como liberado.
            using (File.Open(a.Caminho, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Medida ocupado = Limpar(Normal, a);
                Exigir(ocupado.Falhas == 1 && ocupado.RemArqs == 0 && ocupado.RemBytes == 0, "Arquivo em uso não libera espaço");
            }
            // Livre de novo: agora sai. Depois disso o arquivo não existe mais, e isso não pode dar erro.
            Exigir(Limpar(Normal, a).RemArqs == 1 && !File.Exists(a.Caminho), "Exclusão de arquivo individual");
            Exigir(!Normal.Medir(a).Disponivel && Limpar(Normal, a).RemArqs == 0, "Arquivo inexistente");
            a.Caminho = Criar("novo.dmp", 1);
            Exigir(Limpar(Normal, a).RemArqs == 0 && File.Exists(a.Caminho), "Arquivo individual recente");
            // Dentro de uma PASTA a regra é outra: a marca "somente leitura" é retirada e o arquivo sai.
            // Dois alvos limpos juntos (10 + 10 bytes) têm de somar 20.
            string protegido = Criar(@"cache\arquivo.bin", 1);
            File.SetAttributes(protegido, FileAttributes.ReadOnly);
            var pasta = new Alvo { Caminho = Path.GetDirectoryName(protegido), Dias = 7 };
            Exigir(Limpar(SemPrazo, pasta, a).RemBytes == 20 && !File.Exists(protegido) && !File.Exists(a.Caminho),
                "Soma dos alvos e tratamento de somente leitura dentro de pasta");
        }

        // GRUPO 3 - a trava das junções.
        // O test.ps1 criou "alvo\link", uma junção que leva à pasta "vizinha", fora do alvo.
        // Seja qual for o endereço pedido (a pasta do alvo, a junção ou algo depois dela), nem a
        // análise nem a limpeza podem atravessar: o arquivo "fora.txt" tem de continuar lá.
        static void Limites()
        {
            string externo = Criar(@"vizinha\sub\fora.txt", 10);
            string raiz = Path.Combine(Area, "alvo");
            string link = Path.Combine(raiz, "link");
            Exigir((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0, "Junção criada");
            foreach (string caminho in new[] { raiz, link, link + Path.DirectorySeparatorChar, Path.Combine(link, "sub"), Path.Combine(link, @"sub\fora.txt") })
            {
                var a = new Alvo { Caminho = caminho, Tipo = File.Exists(caminho) ? TipoAlvo.Arquivo : TipoAlvo.Pasta };
                Exigir(SemPrazo.Medir(a).TotalArqs == 0, "Análise não atravessa junção em " + caminho);
                Exigir(Limpar(SemPrazo, a).RemArqs == 0 && File.Exists(externo), "Limpeza não atravessa junção em " + caminho);
            }
            Exigir(!Normal.Medir(new Alvo { Caminho = Path.Combine(Area, "ausente") }).Disponivel, "Pasta inexistente");
        }

        // GRUPO 4 - preferências, lista de alvos e idiomas.
        static void Preferencias()
        {
            // Itens desmarcados são reconhecidos pelo apelido inteiro ("log" não se confunde com
            // "cbs_log"), e uma instalação nova começa ativa, mensal, às 11:00, respeitando a idade.
            var c = new Config { Desativados = "cbs_log,entrega" };
            Exigir(c.EstaDesativado("cbs_log") && c.EstaDesativado("entrega") && !c.EstaDesativado("log"), "Seleção por identificador completo");
            Exigir(c.Ativo && c.Frequencia == 3 && !c.IgnorarIdade && c.HoraTs == TimeSpan.FromHours(11), "Padrões de instalação");
            // A lista do programa tem 17 itens, sem apelido repetido. O filtro do CBS pega só os
            // arquivos antigos (CbsPersist), nunca o registro em uso. O DISM não sabe prever quanto
            // vai liberar (-1 = desconhecido).
            var alvos = Motor.Alvos();
            Exigir(alvos.Count == 17 && alvos.Select(a => a.Id).Distinct().Count() == alvos.Count, "Identificadores únicos");
            Exigir(alvos.Single(a => a.Id == "temp_usuario").Caminho == Path.GetTempPath(), "Caminho temporário preservado");
            Exigir(alvos.Single(a => a.Id == "cbs_log").Filtro == "CbsPersist*.log", "Filtro do CBS preserva o log ativo");
            Exigir(Normal.Medir(alvos.Single(a => a.Tipo == TipoAlvo.Dism)).RemBytes == -1, "Estimativa desconhecida do DISM");
            // O cache de entrega é limpo por inteiro: até um arquivo criado hoje entra na prévia.
            Criar(@"entrega\hoje", 0);
            var cache = new Alvo { Tipo = TipoAlvo.CacheEntrega, Caminho = Path.Combine(Area, "entrega"), Dias = 10 };
            Exigir(Normal.Medir(cache).RemBytes == 10, "Prévia do cache completo");
            // A mesma palavra nos três idiomas, e o texto do critério muda com a opção "excluir todos".
            string[] termos = { "Arquivos", "File", "Filer" };
            for (int i = 0; i < termos.Length; i++)
            {
                L.Definir(i + 1);
                Exigir(L.T("Arquivos") == termos[i], "Idioma " + L.Cultura.Name);
                Exigir(alvos[0].Criterio(false) != alvos[0].Criterio(true), "Critério no idioma " + L.Cultura.Name);
            }
        }

        // GRUPO 5 - o agendamento, sem registrar nada no Windows.
        // Só o texto (XML) que seria entregue ao Agendador é montado e conferido. A data "agora"
        // é fixa (12/11/2026, 9h) para o resultado não depender do dia em que o teste roda.
        // "S-1-5-18" é um identificador de usuário qualquer, só para preencher o campo.
        static void AgendaSemRegistro()
        {
            var agora = new DateTime(2026, 11, 12, 9, 0, 0);
            var c = new Config { DiaSemana = 1, DiaMes = 31, Mes = 11, Hora = "08:15" };
            // O que o texto tem de conter para cada frequência, na ordem: diária, semanal, quinzenal,
            // mensal (começa em janeiro...), trimestral a partir de novembro (fevereiro, maio,
            // agosto e novembro) e anual (só novembro).
            string[] regras = {
                "<DaysInterval>1</DaysInterval>", "<WeeksInterval>1</WeeksInterval>", "<WeeksInterval>2</WeeksInterval>",
                "<January /><February /><March />", "<February /><May /><August /><November />", "<Months><November /></Months>"
            };
            var doc = new XmlDocument();
            for (int i = 0; i < regras.Length; i++)
            {
                c.Frequencia = i;
                string xml = Agenda.CriarXml(c, agora, "S-1-5-18");
                doc.LoadXml(xml);
                Exigir(xml.Contains(regras[i]) && xml.Contains("<Arguments>/auto</Arguments>"), "Agendamento " + i);
                // O dia da semana 1 é segunda-feira; o dia 31 pedido vira 28, que existe em todos os meses.
                if (i == 1 || i == 2) Exigir(xml.Contains("<Monday />"), "Dia da semana");
                if (i >= 3) Exigir(xml.Contains("<Day>28</Day>"), "Dia válido em todos os meses");
            }
            // Adiamento de um dia com a limpeza desativada: a tarefa sai desligada, o disparo único
            // fica para o dia 13 às 9h, a repetição só recomeça no dia 14 e, passado o prazo, o
            // adiamento desaparece.
            c.AdiadaPara = agora.AddDays(1);
            c.Ativo = false;
            doc.LoadXml(Agenda.CriarXml(c, agora, "S-1-5-18"));
            Exigir(doc.GetElementsByTagName("Settings")[0]["Enabled"].InnerText == "false", "Tarefa desativada");
            Exigir(doc.GetElementsByTagName("TimeTrigger")[0]["StartBoundary"].InnerText == "2026-11-13T09:00:00", "Adiamento único");
            Exigir(doc.GetElementsByTagName("CalendarTrigger")[0]["StartBoundary"].InnerText == "2026-11-14T08:15:00", "Retomada da recorrência");
            Exigir(!Agenda.CriarXml(c, agora.AddDays(2), "S-1-5-18").Contains("<TimeTrigger>"), "Adiamento vencido");
        }

        // O ponto de partida: roda os cinco grupos em ordem. Se todos passarem, mostra quantas
        // conferências foram feitas e devolve 0 (sucesso); na primeira falha, mostra o erro e devolve 1.
        static int Main()
        {
            try
            {
                Pastas();
                Arquivos();
                Limites();
                Preferencias();
                AgendaSemRegistro();
                Console.WriteLine("{0} verificações aprovadas.", verificacoes);
                return 0;
            }
            catch (Exception erro)
            {
                Console.Error.WriteLine(erro);
                return 1;
            }
        }
    }
}
