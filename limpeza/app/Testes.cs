using System;
using System.IO;
using System.Linq;
using System.Xml;

namespace EngNata.LimpezaWindows
{
    // test.ps1 compila este executável numa pasta exclusiva e prepara a junção alvo\link.
    static class Testes
    {
        static readonly string Area = AppDomain.CurrentDomain.BaseDirectory;
        static readonly Motor Normal = new Motor(false);
        static readonly Motor SemPrazo = new Motor(true);
        static int verificacoes;

        static void Exigir(bool ok, string regra)
        {
            if (!ok) throw new Exception(regra);
            verificacoes++;
        }

        static string Criar(string nome, int dias)
        {
            string caminho = Path.Combine(Area, nome);
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            File.WriteAllBytes(caminho, new byte[10]);
            File.SetLastWriteTime(caminho, DateTime.Now.AddDays(-dias));
            return caminho;
        }

        static Medida Limpar(Motor motor, params Alvo[] alvos)
        {
            // Nunca executar ferramentas do Windows ou limpar fora das amostras.
            foreach (Alvo a in alvos)
                if ((a.Tipo != TipoAlvo.Pasta && a.Tipo != TipoAlvo.Arquivo) ||
                    !Path.GetFullPath(a.Caminho).StartsWith(Area, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Alvo de teste inválido");
            return motor.LimparTudo(alvos, delegate { });
        }

        static void Pastas()
        {
            var a = new Alvo { Caminho = Path.Combine(Area, "logs"), Dias = 7, Filtro = "*.log", Recursivo = false };
            string antigo = Criar(@"logs\um.LOG", 10);
            string recente = Criar(@"logs\dois.log", 1);
            string outro = Criar(@"logs\tres.txt", 10);
            string interno = Criar(@"logs\sub\quatro.log", 10);
            Medida previa = Normal.Medir(a);
            Exigir(previa.TotalArqs == 4 && previa.TotalBytes == 40, "Ocupação inclui subpastas");
            Exigir(previa.RemArqs == 1 && previa.RemBytes == 10 && File.Exists(antigo), "Prévia sem exclusão");
            Exigir(SemPrazo.Medir(a).RemArqs == 2 && Normal.Medir(a).RemArqs == 1, "Opções de idade independentes");
            Medida resultado = Limpar(Normal, a);
            Exigir(resultado.RemArqs == previa.RemArqs && resultado.RemBytes == previa.RemBytes, "Prévia e limpeza concordam");
            Exigir(!File.Exists(antigo) && File.Exists(recente) && File.Exists(outro) && File.Exists(interno), "Idade, extensão e profundidade");
            Exigir(Limpar(Normal, a).RemArqs == 0, "Repetir a limpeza não remove outros arquivos");
            Exigir(Limpar(SemPrazo, a).RemArqs == 1 && !File.Exists(recente) && File.Exists(outro) && File.Exists(interno),
                "Ignorar a idade mantém o filtro e a profundidade");
            a.Recursivo = true;
            Directory.SetLastWriteTime(Path.GetDirectoryName(interno), DateTime.Now.AddDays(-10));
            Exigir(Limpar(Normal, a).RemArqs == 1 && !Directory.Exists(Path.GetDirectoryName(interno)), "Subpasta antiga vazia");
            Exigir(Directory.Exists(a.Caminho) && File.Exists(outro), "Preserva a pasta principal e outros formatos");
        }

        static void Arquivos()
        {
            var a = new Alvo { Caminho = Criar("unico.dmp", 40), Tipo = TipoAlvo.Arquivo, Dias = 30 };
            Exigir(Normal.Medir(a).RemBytes == 10, "Arquivo individual elegível");
            File.SetAttributes(a.Caminho, FileAttributes.ReadOnly);
            Exigir(Limpar(Normal, a).Falhas == 1 && File.Exists(a.Caminho), "Arquivo individual somente leitura protegido");
            File.SetAttributes(a.Caminho, FileAttributes.Normal);
            using (File.Open(a.Caminho, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Medida ocupado = Limpar(Normal, a);
                Exigir(ocupado.Falhas == 1 && ocupado.RemArqs == 0 && ocupado.RemBytes == 0, "Arquivo em uso não libera espaço");
            }
            Exigir(Limpar(Normal, a).RemArqs == 1 && !File.Exists(a.Caminho), "Exclusão de arquivo individual");
            Exigir(!Normal.Medir(a).Disponivel && Limpar(Normal, a).RemArqs == 0, "Arquivo inexistente");
            a.Caminho = Criar("novo.dmp", 1);
            Exigir(Limpar(Normal, a).RemArqs == 0 && File.Exists(a.Caminho), "Arquivo individual recente");
            string protegido = Criar(@"cache\arquivo.bin", 1);
            File.SetAttributes(protegido, FileAttributes.ReadOnly);
            var pasta = new Alvo { Caminho = Path.GetDirectoryName(protegido), Dias = 7 };
            Exigir(Limpar(SemPrazo, pasta, a).RemBytes == 20 && !File.Exists(protegido) && !File.Exists(a.Caminho),
                "Soma dos alvos e tratamento de somente leitura dentro de pasta");
        }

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

        static void Preferencias()
        {
            var c = new Config { Desativados = "cbs_log,entrega" };
            Exigir(c.EstaDesativado("cbs_log") && c.EstaDesativado("entrega") && !c.EstaDesativado("log"), "Seleção por identificador completo");
            Exigir(c.Ativo && c.Frequencia == 3 && !c.IgnorarIdade && c.HoraTs == TimeSpan.FromHours(11), "Padrões de instalação");
            var alvos = Motor.Alvos();
            Exigir(alvos.Count == 17 && alvos.Select(a => a.Id).Distinct().Count() == alvos.Count, "Identificadores únicos");
            Exigir(alvos.Single(a => a.Id == "temp_usuario").Caminho == Path.GetTempPath(), "Caminho temporário preservado");
            Exigir(alvos.Single(a => a.Id == "cbs_log").Filtro == "CbsPersist*.log", "Filtro do CBS preserva o log ativo");
            Exigir(Normal.Medir(alvos.Single(a => a.Tipo == TipoAlvo.Dism)).RemBytes == -1, "Estimativa desconhecida do DISM");
            Criar(@"entrega\hoje", 0);
            var cache = new Alvo { Tipo = TipoAlvo.CacheEntrega, Caminho = Path.Combine(Area, "entrega"), Dias = 10 };
            Exigir(Normal.Medir(cache).RemBytes == 10, "Prévia do cache completo");
            string[] termos = { "Arquivos", "File", "Filer" };
            for (int i = 0; i < termos.Length; i++)
            {
                L.Definir(i + 1);
                Exigir(L.T("Arquivos") == termos[i], "Idioma " + L.Cultura.Name);
                Exigir(alvos[0].Criterio(false) != alvos[0].Criterio(true), "Critério no idioma " + L.Cultura.Name);
            }
        }

        static void AgendaSemRegistro()
        {
            var agora = new DateTime(2026, 11, 12, 9, 0, 0);
            var c = new Config { DiaSemana = 1, DiaMes = 31, Mes = 11, Hora = "08:15" };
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
                if (i == 1 || i == 2) Exigir(xml.Contains("<Monday />"), "Dia da semana");
                if (i >= 3) Exigir(xml.Contains("<Day>28</Day>"), "Dia válido em todos os meses");
            }
            c.AdiadaPara = agora.AddDays(1);
            c.Ativo = false;
            doc.LoadXml(Agenda.CriarXml(c, agora, "S-1-5-18"));
            Exigir(doc.GetElementsByTagName("Settings")[0]["Enabled"].InnerText == "false", "Tarefa desativada");
            Exigir(doc.GetElementsByTagName("TimeTrigger")[0]["StartBoundary"].InnerText == "2026-11-13T09:00:00", "Adiamento único");
            Exigir(doc.GetElementsByTagName("CalendarTrigger")[0]["StartBoundary"].InnerText == "2026-11-14T08:15:00", "Retomada da recorrência");
            Exigir(!Agenda.CriarXml(c, agora.AddDays(2), "S-1-5-18").Contains("<TimeTrigger>"), "Adiamento vencido");
        }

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
