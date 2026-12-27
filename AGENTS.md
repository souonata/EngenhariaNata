# AGENTS.md — Referência de agente e handoff (Engenharia NATA)

> Arquivo **canônico de contexto** para agentes de IA (Claude Code e Codex) trabalhando
> neste repositório, em **qualquer PC**. Codex lê `AGENTS.md` nativamente; o `CLAUDE.md`
> na raiz importa este arquivo para o Claude Code. Mantenha **um** arquivo (este) como
> fonte da verdade. Atualize a seção **Estado atual / handoff** ao terminar uma sessão.

---

## 1. O que é o projeto

Portfólio **estático** de apps web educativos (engenharia, energia, utilidades, finanças).

- **Stack:** HTML + CSS + JavaScript modular (ESM). Sem framework. `Chart.js` local em `assets/js/vendor/`.
- **Trilíngue:** `pt-BR` (padrão), `it-IT` e `sv-SE`. Textos em `src/i18n/<app>.json`.
  O sueco não é só tradução: vários apps mudam de método (ver a seção da iniciativa sv-SE).
- **Build/dev:** Vite (config e toolchain ficam em `local/`).
- **Site no ar:** `https://engnata.eu/` (custom domain nativo do GitHub Pages; `www` e
  `https://souonata.github.io/EngenhariaNata/` redirecionam pra cá). Ver seção 4 (Deploy).
- **Domínios de app são subdomínios diretos**, ex.: `https://sites.engnata.eu` (sem `www.`; `www.<app>...` **não resolve** no DNS).
- **Sites Vendas** (construtor de lojas) é outro site standalone: `https://sites.engnata.eu`, só em
  pt-BR, código no repo `SiteVendaTemplate`. Aqui ficam o ícone e os cards da home e do Sobre.

## 2. Estrutura

```
EngenhariaNata/
├── index.html / index-script.js / index-styles.css   # landing + catálogo
├── assets/                 # CSS/JS compartilhado e vendor (Chart.js)
├── config/versions.json    # versão por app (buscado em runtime via fetch)
├── src/{core,components,utils,i18n}/   # base de app, i18n, tema
├── patentenautica/          # app ESM bilíngue IT/PT para patente náutica italiana
├── <app>/                  # cada app: <app>.html + <app>-script.js + <app>-styles.css
│   ├── <app>-calc.js       # núcleo numérico puro (migrados: salario, mutuo)
│   └── <app>-calc.test.js  # Vitest (apps migrados)
├── br12c/                  # app STANDALONE (HP-12C); excluído do bundle Vite
├── calha/                  # app STANDALONE (NBR 10844, calhas); copiado pro dist pelo plugin copiarStandalone
├── .github/workflows/      # deploy.yml (Pages) + test.yml (CI)
└── local/                  # toolchain: Vite, Vitest, ESLint, Prettier, Stylelint
```

Apps migrados (cálculo extraído + testes): **`salario`, `mutuo`**. O `patentenautica` também
tem núcleo puro coberto por testes (`exercise-answers-calc.js`), fora do padrão
`<app>/<app>-calc.js` por cobrir a correção de exercícios, não um cálculo do app. Os demais
ainda têm o cálculo dentro da classe da app (migração em ondas — ver `ROADMAP.md`).

## 3. Comandos (sempre a partir de `local/`)

```bash
cd local
npm ci                 # instalar (use ci, não install, p/ reproduzir o lockfile)
npm run dev            # Vite na porta 5173
npm test               # suíte Vitest (1x)
npm run test:watch     # Vitest em watch
npm run validate       # lint + format + style + tests  ← rodar ANTES de commitar
npm run build          # build de produção (gera local/dist)
```

- ESLint/Prettier/Stylelint **só rodam de dentro de `local/`** (config lá).
- Checklist de release: `PRE_COMMIT.md`.

## 4. Deploy — COMO O SITE VAI PRO AR (crítico)

- Fonte do Pages = **GitHub Actions** (`.github/workflows/deploy.yml`).
- Dispara em **push no `main`** (ou `workflow_dispatch` manual).
- O workflow faz `npm run build` (Vite) e publica `local/dist`. **O site no ar é o BUILD, não os arquivos crus do repo.** O JS vai bundlado/hasheado (`assets/js/main-*.js`).
- ⇒ **Mudança em branch de feature NÃO aparece no site até ser mergeada no `main`.**
- Arquivos buscados em **runtime via `fetch()`** (i18n, `config/versions.json`) e scripts
  clássicos (não-module) **não entram no bundle automaticamente** — o `deploy.yml` os copia
  manualmente. **Se um app novo buscar um arquivo em runtime, adicione a cópia no `deploy.yml`**,
  senão a página dá 404 e **congela** (tela viva, JS morto). Ver `GUIA_FALHA_CONGELAMENTO.md`.
- **Domínio (custom domain nativo do GitHub Pages):** `engnata.eu` serve o site **direto**
  (URL limpa, sem redirect pro github.io). Na Cloudflare (que gere o DNS), o apex tem **4 A +
  4 AAAA** para os IPs do GitHub Pages (`185.199.108–111.153` / `2606:50c0:8000–8003::153`) e
  `www` é **CNAME → `souonata.github.io`**, **todos DNS only (cinza)** — proxied (laranja) trava
  a emissão do certificado do GitHub. `www` → 301 → apex (feito pelo próprio GitHub).
- **Base relativa + CNAME:** o build usa `base: './'` (`local/vite.config.js`) p/ os assets
  resolverem na raiz do domínio. O custom domain é fixado por **`public/CNAME`** (o Vite copia
  para `dist/`); **sem ele o deploy via Actions reseta o domínio** (e o token não tem escopo
  `workflow` p/ gravar o CNAME no `deploy.yml`). Se o domínio cair, cheque nesta ordem:
  (1) custom domain em Settings→Pages, (2) `public/CNAME`, (3) registros A/AAAA + `www` no DNS.

## 5. Convenções ao mexer num app

1. Atualize `index.html` (catálogo) se o conjunto de apps mudar.
2. Sincronize `src/i18n/index.json`, `src/i18n/sobre.json` e `sobre/sobre.html`.
3. Registre versão/mudança em `config/versions.json`.
4. Para apps com núcleo extraído (`salario`, `mutuo`, `patentenautica`): mexeu no cálculo → atualize/adicione testes **antes** do commit.
5. Texto sempre nos três idiomas (`pt-BR`, `it-IT` e `sv-SE`) — o validador de paridade exige.
6. Rode `npm run validate` antes de commitar.
7. **Cada app é independente.** Todos fazem parte do Engenharia Nata e podem usar seus recursos e
   padrões comuns (`assets/css/`, `src/core/`, `src/i18n/`, `favicon.svg`, o catálogo da home), mas
   **nenhum app usa arquivos que estão na pasta de outro** (ex.: `calha/` não importa nada de
   `solar/`, nem o contrário). Se dois apps precisarem do mesmo recurso, ele sobe para um local comum.
   Use uma branch/worktree por app para não misturar commits e alterações de apps diferentes.

## 6. Gotchas (já mordidos)

- **Service worker (`sw.js`) é um kill-switch:** apaga caches e se desregistra, não intercepta fetch. Não é cache de JS antigo — se algo "não atualiza", suspeite de **deploy/branch**, não do SW.
- **Site no ar ≠ repo cru:** é build Vite. Para validar o que o usuário realmente vê, cheque o bundle publicado, não só os arquivos locais.
- **`public/404.html` é o atalho das lojas** do construtor (repo `SiteVendaTemplate`, `sites.engnata.eu`):
  caminho de um nível que não existe no site (ex.: `engnata.eu/minhaloja`) vai para
  `sites.engnata.eu/ir/minhaloja`, que leva à loja publicada ou mostra "não encontramos".
  Antes disso ele tenta `/<nome>/<nome>.html`: apps sem `index.html` na pasta (solar, bitola,
  salario, mutuo...) abrem por `engnata.eu/<app>`.
  **Nome de app novo = endereço que nenhuma loja pode usar:** acrescente-o também à lista de
  reservados do construtor (`backend/src/tenancy/slugs.js` no SiteVendaTemplate).
- **DNS:** subdomínios de app (`sites.engnata.eu`) não têm `www.`. `www.` é só para o apex (`www.engnata.eu`).
- **br12c** é standalone — copiado inteiro no deploy, fora do bundle.
- **br12c tem service worker PRÓPRIO e versionado** (`br12c/sw.js`, cache `br12c-guide-vN`) —
  **NÃO** é o kill-switch do site principal. Ele cacheia de verdade: HTML/JS/CSS = network-first
  (atualizam online), mas estáticos (pdf/fontes/imagens) = cache-first. Ao mexer em **qualquer
  asset do br12c**, **bumpe a versão** do `CACHE` (`-vN` → `-vN+1`): o `activate` apaga os caches
  antigos e força o re-precache. Sem isso, dá o clássico "mudei mas não atualizou" pros usuários
  que já visitaram (especialmente em estáticos cache-first).

## 7. App "Rotta 12 — Patente Náutica" (`patentenautica/`)

> Notas privadas de manutenção ficam em `AGENTS.local.md` (não versionado; copie entre PCs).
> Leia-o também, se existir neste PC.

- App de estudo para a patente náutica italiana entro 12 miglia, a motore, publicado na rota limpa
  `/patentenautica/`. O italiano ministerial é a camada canônica; português é tradução auxiliar.
- Modos persistentes e instantâneos: **IT**, **PT** e **IT + PT**. Busca, banco de 1.472 questões,
  50 exercícios de carteggio, soluções, fontes e glossário funcionam nos dois idiomas.
- O banco disponibiliza todos os resultados filtrados por texto, matéria, assunto e progresso,
  renderizando 40 por vez com ações para mostrar mais ou todos. O perfil local em `localStorage`
  continua disponível offline e pode ser exportado/importado. Uma conta opcional sincroniza o
  mesmo progresso entre dispositivos pelo backend autohospedado.
- A Carta 5/D usa o PDF monocromático completo com borda graduada e exibe o JPEG original
  `carta nautica 5D originale.jpg` (7501 × 4844, 4,66 MB) sobre um plano lógico 4612 × 2978.
  O raster só é baixado quando o usuário abre **Carteggio**.
  `Carta 5D 340dpi migliorata.pdf` oferece o mesmo conteúdo em 15002 × 9688/340 DPI, sem
  transformação generativa. `data/chart-points.json` relaciona partida/chegada dos 50 exercícios
  e interpola os 28 pontos diretamente entre 24 referências medidas nas quatro bordas graduadas.
  A homografia verificada em 3.382 correspondências permanece como controle do alinhamento dos
  rasters. Cada alvo mostra a área semitransparente definida pelos limites de latitude/longitude
  (±0,3′) e guias tracejadas da régua mais próxima até o valor médio.
  O validador bloqueia rotas incompletas, pontos ou limites fora da imagem, guias que não alcancem
  a borda, dimensões divergentes e qualquer rótulo que intercepte a rota.
- `data/question-authority.json` mantém internamente a conferência das 1.472 questões contra a
  página da banca MIT e regras institucionais. `data/authoritative-sources.json` cataloga URL oficial
  e, para os atos públicos arquivados, tamanho e SHA-256. A interface apresenta essas referências
  uma única vez em **Fonti e criteri**, sem painel repetido em cada questão; materiais didáticos
  privados não fazem parte do app.
- Dados oficiais ficam em `data/quiz-base.js`, `data/content.js` e `data/carteggio.js`. Traduções
  paralelas ficam nos JSON `*-pt.json` e nunca contêm o campo `correct`.
- `scripts/build_translations.py` regenera saídas a partir do cache estático e aplica overrides
  náuticos; `scripts/validate_integrity.mjs` bloqueia mudança de id/code/figura/gabarito, números,
  negações e traduções terminológicas proibidas.
- O app importa JSON, PDFs e figuras como módulos/URLs Vite. A única dependência remota opcional é
  a API de conta `accounts.engnata.eu`; falhas nela não impedem o estudo local. O cliente usa o SDK
  PocketBase e o backend versionado fica em `patentenautica/backend/`. As 103 figuras são incluídas
  via `import.meta.glob` e os quatro PDFs saem hasheados em `local/dist/assets/pdf/`.

## 8. Modelo de branches

- `main` = o que está/vai pro ar (deploy automático).
- Trabalho em `feat/*` e `chore/*`; merge no `main` só quando pronto p/ publicar.
- A branch tem que estar **mergeada no `main` para a mudança existir no site**.

---

## 9. Estado atual / handoff  ⟵ ATUALIZE AO FIM DE CADA SESSÃO

- **Contador do homelab (branch `cursor/contador-homelab-ca6d`, 2026-12-27):** o site deixa o
  GoatCounter e passa a contar em `https://contador.engnata.eu`. As páginas que tinham o script
  antigo fazem `POST /hit`; a home lê `GET /publico` e mostra visitantes únicos e visitas totais.
  País, cidade e reset não entram no site público. Se o contador falhar, a home mostra travessão
  e o restante da página segue. O script clássico `assets/js/contador-hit.js` precisa da cópia no
  `deploy.yml`. Portal 2.1.7. No navegador, `https://contador.engnata.eu` respondeu sem
  `Access-Control-Allow-Origin`, então a home local mostrou travessão e o restante da página
  seguiu. Sem merge e sem deploy nesta fatia.

- **Portal 2.1.4 (2026-12-09)** mantém Casa Suíça, Livecost Swiss e Solution Atlas ocultos
  na grade, inclusive após os toques no dock. Troque `hidden` por `data-app-secreto` para reativar um atalho.

_Última atualização: 2026-12-20_

- **Portal 2.1.6 e Sobre 2.2.1** (branch `codex/revisao-cards-publicos`) revisam os
  demais cards públicos em PT, IT e SV. O teste em `src/catalogo.test.js` confere a mesma
  descrição na home e no card expansível em cada idioma, o resumo da visão geral e o
  texto inicial em português nas duas páginas. A Fazenda usa PT e IT. O bolån pode ser
  selecionado nos três idiomas. Para conferir a publicação, compare os textos renderizados
  das duas páginas com os JSON em `src/i18n/` nos três idiomas.

- **Portal 2.1.5 e Sobre 2.2.0** incluem Calhas, AudioLab, Limpeza Windows e Sites Vendas
  nos cards expansíveis do Sobre. A home já tinha os quatro cards e ganhou descrições
  revisadas. `src/catalogo.test.js` compara os atalhos públicos com os cards e a visão geral.

- **FAVICON POR APP (branch `feat/favicon-por-app`, 2026-12-18):** cada pasta de app tem o
  próprio `<app>/favicon.svg`, cópia do ícone do catálogo (`index.html`); as páginas apontam para
  `href="favicon.svg"` em vez do escudo `../favicon.svg` (que continua na home). A Previsão não
  tinha favicon e ganhou. O Pintor, cujo ícone do catálogo é CSS, ganhou um SVG equivalente.
  Cache do SW do br12c subiu para `br12c-guide-v7`. **App novo:** copie o SVG do card para
  `<app>/favicon.svg`. **Pendente:** `npm run build` não rodado (sem Node neste PC); conferir
  no build que o Vite emite os `favicon.svg` dos apps do bundle.

- **Limpeza Windows** (`limpeza/`, branch `chore/limpeza-refatoracao`). O programa em
  `limpeza/app/LimpezaWindows.cs` usa C# 5 e WinForms. O mesmo executável instala, desinstala,
  abre a interface e executa a tarefa agendada com `/auto`. A instalação gerencia somente os
  recursos do Limpeza Windows. A tabela `L` contém os três idiomas. As preferências ficam
  em `HKLM\SOFTWARE\EngNata\LimpezaWindows`.
  - Defina a versão em `config/versions.json` antes de executar `limpeza/app/build.ps1` no Windows.
    O script usa o compilador do .NET Framework e incorpora a versão no executável e no manifesto.
    O Vite copia `public/limpeza/LimpezaWindows-Setup.exe` para o site. O instalador não é assinado.
    Confira o SHA-256, a versão e o tamanho em `limpeza/limpeza.html` e nos campos `baixar.versao`
    e `baixar.intro` de `src/i18n/limpeza.json`. Use `-Teste` para compilar a interface sem elevação.
  - Em `local/`, `npm test` confere o download e, no Windows, executa `limpeza/app/test.ps1`.
    A suíte usa arquivos descartáveis e verifica o XML da agenda sem registrar tarefas.
    Validados localmente o motor, a interface nos três idiomas, o download, `npm run validate`
    e `npm run build`. Instalação, desinstalação e execução agendada com elevação ainda
    precisam de teste em ambiente isolado. A publicação depende de integração na `main`.
  - Pendente no `SiteVendaTemplate` acrescentar `limpeza` aos nomes reservados do construtor.

- **Casa Suíça 1.8.1 (2026-12-07)** amplia a pesquisa residencial no cantão de Lucerna para
  131 links individuais conferidos em 45 municípios, com limite de CHF 3.500. A lista
  identifica os valores que ainda precisam de confirmação e conserva o arquivo histórico.
  O catálogo privado usa SQLite e Ollama para agrupar fotos por ambiente e distinguir
  ducha independente, banheira e ducha sobre a banheira. O relatório de cobertura local
  acompanha a triagem dos sites e a verificação de fichas individuais.
  A [rotina local](casasuica/local/README.md) e a [importação de feeds](casasuica/source-tools/README.md)
  descrevem como ampliar a pesquisa e incluir galerias com permissão de uso.
- **Casa Suíça 1.9.0 (2026-12-07)** limita a busca ativa e seus arquivos exportados a imóveis
  com trajeto de até 60 minutos a pé da Lam Research, Langsägestrasse 2, Kriens. A rota usa
  o endereço oficial da entrada, o cadastro suíço de endereços e a rede pedonal do
  OpenStreetMap. O SQLite, as galerias e a seleção pessoal preservam seus dados.
- **Casa Suíça 1.9.1 (2026-12-07)** calcula a caminhada desde o centro da localidade para
  os anúncios sem rota pelo endereço. O símbolo ≈ identifica a estimativa no painel.
  Rotas pelo endereço têm prioridade e o limite de 60 minutos se aplica às duas origens.
- **Casa Suíça 1.10.0 (2026-12-07)** registra a conferência de ambientes e banho dos
  37 imóveis no limite de caminhada. A ficha mostra a classificação, as fontes e, quando
  há fotos da unidade, a contagem mínima observada. Fotos de unidades semelhantes não
  confirmam os equipamentos do imóvel anunciado.
- **Casa Suíça 1.10.1 (2026-12-07)** acrescenta links de galerias verificadas, confirma a
  banheira de Schützenrain 22 e a ducha e banheira de Matthöhering 17 nas respectivas plantas.
  O catálogo privado inclui a foto oficial da unidade I13-7602, conferida visualmente.
- **Casa Suíça 1.10.2 (2026-12-07)** prioriza as fichas alternativas verificadas no link direto
  dos imóveis sem fotos locais. A unidade Mattenhof 2a foi retirada da busca ativa após a
  confirmação de que a Wincasa encerrou o anúncio da referência 08583.01.0604.
- **Casa Suíça 1.10.3 (2026-12-08)** amplia a área de pesquisa no desktop. A tabela tem
  rolagem horizontal acima das linhas e ajuste de largura por arraste ou por setas do teclado.
  As larguras são salvas neste navegador e podem ser restauradas.
- **Casa Suíça 1.10.4 (2026-12-08)** mantém a coluna Imóvel / cidade visível durante toda
  a rolagem horizontal. Em áreas estreitas, a coluna fixa ocupa até metade da largura visível.
- **Custo de Vida suíço 1.1.1 (2026-12-07):** ação na aba Premissas para aplicar
  CHF 2.500 de aluguel base a um orçamento salvo, com recálculo de totais e projeções.
  Os CHF 250 de encargos continuam em campo próprio. Coberto pelo teste do painel.
- **Custo de Vida suíço 1.1.2 (2026-12-20):** o painel parte de um cenário genérico e
  ajustável: dois adultos com ou sem um filho, comparação salarial em CHF 70k, 100k e 130k e
  meta de economia de €1.000/mês. Os testes do painel conferem esse cenário e exigem que
  `src/i18n/livecostswiss-dashboard.json` tenha só os textos do template e os rótulos gerados
  pelo script. Valores salvos em `livecost-swiss-v1` para linhas de despesa que saíram do
  template deixam de ser lidos; o restante do orçamento salvo continua valendo.

- **Diário Lichia Bonsai (2026-12-02):** registro em PT e IT da mudança da muda para Turate em
  27/10/2026 e da instalação dentro de casa sob a lâmpada de cultivo. A galeria usa três WebP das
  fotos de 02/12/2026. Os JPGs originais ficam na pasta local `lichiabonsai/fotos/RAW/`.
- **Câmeras (2026-12-02)** aparece na grade oculta após nove toques no dock e
  abre o visualizador privado do Engenharia Nata, protegido pelo próprio servidor.
- **Atlas VP (2026-12-02)** aparece na grade oculta após nove toques no dock e abre
  `https://atlas-vp.engnata.eu/` em outra aba, ao lado do Solution Atlas.
- **SITES VENDAS NO CATÁLOGO (branch `feat/app-sites-vendas`, 2026-09-27):** ícone e card
  "Sites Vendas" abrem o construtor de lojas em `https://sites.engnata.eu/` na mesma aba. É site
  standalone, só em pt-BR, com código no repo `SiteVendaTemplate`: aqui não há pasta, página
  interna, sitemap nem versão (sem etiqueta `V.` no ícone). O
  card tem texto nos três idiomas porque o validador de paridade exige; em IT/SV ele avisa que é
  para vender no Brasil e que o site é em português. Ícone: vitrine de toldo listrado nas cores da
  plataforma.

- **CALHA 3.9.1 — LEGENDAS DO ÁBACO (LOCAL, branch `feat/calha-legendas-abaco`, 2026-09-14):**
  nomes H/L em faixas fora da grade, com espaçamento mínimo e chamadas pontilhadas para as
  extremidades reais; H100 do ábaco (b) fica na lateral. Leituras H/L/D e aviso de D < 50 mm
  em quadro abaixo dos eixos. Mesma geometria e cálculo, aplicado à tela e ao relatório.
  Conferência independente em 256 cenários e 68 testes do Calha aprovados. Detalhes em
  `calha/HANDOFF.md`. Ainda não publicado.

- **CATÁLOGO — ÍCONES DOS CARDS (PUBLICADO EM 2026-09-14, branch `fix/catalogo-icones-cards`):**
  na lista de cards cada ícone tinha um tamanho (60 px com título curto, 34–39 px com título
  longo): o `svg { max-width: 100% }` do `shared-styles.css` encolhia o ícone quando a linha
  flexível espremia o link. `.app-card-header > a` passou a `flex: 0 0 auto` e quem se ajusta é o
  título. O SVG do card das Calhas não tinha a classe `app-icon-large` e media 0 × 0 (ícone
  sumido). Medido: 19/19 ícones com 60 × 60 em 1650 e 390 px, sem rolagem lateral. `?v=` do CSS
  1.0.9.

- **CALHA 3.9.0 (PUBLICADA EM 2026-09-14, branch `feat/calha-assinatura-pdf`):** o PDF do relatório
  ganha campos de assinatura em dois passos: salvo pelo "Imprimir", o PDF é escolhido no app e
  `calha/calha-assinatura.js` (pdf-lib do cdnjs, sob demanda, com SRI) acrescenta uma página com
  campos de nome, registro profissional e data e um campo de assinatura digital (`/FT /Sig`).
  Inclui também a 3.8.1: a seção econômica
  retangular (b = 2y) fica proporcional também quando o ábaco decide: a seção cresce inteira
  (b = 2·lâmina limite), não só a altura (o exemplo passa de 90 × 75 para 100 × 75 mm). Vale para o
  botão do avançado e para o modo simples. Largura fixa de 120 mm foi recusada pelo usuário
  ("nenhum viés"). O desenho do passo 2 virou perspectiva (corte na frente, calha correndo para o
  fundo) com os valores digitados nas cotas, inclusive o comprimento da calha. Detalhes em
  `calha/HANDOFF.md`.

- **CALHA 3.8.0 — MODO SIMPLES NA ENTRADA (PUBLICADA EM 2026-09-13, branch `feat/calha-modo-simples`):**
  `calha/index.html` virou um assistente de três passos (cidade e posição da calha → medidas do
  telhado → resultado) sem jargão nem citação de norma na tela; o rodapé diz que a base é a NBR
  10844. A página completa foi para `calha/avancado.html` (`git mv`, histórico preservado) e
  continua mantida. O modo simples não calcula nada próprio: `calha-simples.js` monta o mesmo
  estado do avançado, dimensiona pelo caminho do botão da 3.7.2 e lê `calcularProjeto`;
  `calha-simples-app.js` é a tela, com chave própria `calha10844:simples:v1` (não apaga projeto do
  avançado). "Abrir no modo avançado" usa o formato `#s=` do link do cálculo e pede confirmação
  se houver projeto salvo lá; links antigos `calha/#s=…` redirecionam para o avançado. Detalhes
  em `calha/HANDOFF.md`. `npm run validate` 46/425.

- **CALHA 3.7.2 (PUBLICADA EM 2026-09-13):** o botão de dimensionar escolhe a menor medida
  comercial que escoa a vazão **e** deixa a lâmina limite em pelo menos 50 mm (início do ábaco
  da Figura 3), para o condutor vertical ter leitura com os mesmos dados: semicircular só da
  Tabela 3 (⅔ → D ≥ 150; ½ → D = 200; cheia → D ≥ 100), retangular/trapezoidal com h em múltiplos
  de 5 mm (⅔ → h ≥ 75). O aviso diz quando foi o ábaco que decidiu. Detalhes em `calha/HANDOFF.md`.

- **CALHA 3.7.1 (PUBLICADA EM 2026-09-13):** no passo B.4 saíram as opções "Lâmina calculada"
  e "Digitar" (pedido do usuário): H é sempre a lâmina máxima admitida do passo B.3; abaixo de
  50 mm a pendência leva à altura da calha. O botão "Escolher o menor diâmetro" (semicircular)
  usa só os diâmetros da Tabela 3 (100–200 mm) e não inventa medida fora dela; a conferência com a
  Tabela 3 interpola entre os nós (`N.qTabela3`). Detalhes em `calha/HANDOFF.md`.

- **CATÁLOGO — ÍCONE DO AUDIOLAB E ESCUDO DO DOCK (2026-09-13):** o fundo do ícone do AudioLab
  ocupa o quadro 60 × 60 como os demais (antes 50 × 50, sobrava borda) e o emoji ficou branco com
  sombra; AudioLab e Calhas entraram no mapa `hrefParaApp` do `index-script.js` e ganharam a
  etiqueta de versão. O escudo do logo do dock descia até y = 29 num `viewBox` de 24 (ponta
  cortada): trocado pelo contorno que cabe (y 1–23). O `.dock-marquee-viewport` ganhou folga
  (padding com margem negativa) para o brilho e a pulsação não serem recortados; parado, também
  nas laterais. `?v=` do CSS 1.0.7 e do script 1.1.1.
  **Correção (branch `fix/dock-nata-cortado`, 2026-09-13):** essa folga lateral cortava 12 px
  do fim de "NATA" — com `box-sizing: border-box` o padding conta dentro do `max-width: 100%`.
  No estado parado o `max-width` passou a `calc(100% + 24px)`; medido em 375 e 1024 px: 12 px
  livres dos dois lados, sem rolagem lateral. `?v=` do CSS 1.0.8.

- **CALHA 3.7.0 — ONDA 2 E PASSOS A–C (PUBLICADA EM 2026-09-13, branch `feat/calha-onda2-catalogo`):**
  D4 = Tigre e Amanco Wavin (fichas levantadas em `calha/referencias/catalogo-tubos-tigre-amanco.md`,
  local). Catálogo com Di = DE − 2e por linha (PVC Série Normal/Reforçada NBR 5688, condutores
  Aquapluv 88 e Calha Pluvial Amanco, coletor NBR 7362); coletor escolhido pelo Di real
  (Manning 2/3), valor impresso da Tabela 4 só em condições idênticas, material sem catálogo com
  ressalva ou "meus tubos"; folga/uso/margem. Títulos do site trocados de "Item 5.x" por passos
  A, B.1–B.4, C; "Como usar" virou painel com a situação de cada passo (clique leva ao campo); guias
  "como escolher" em cada opção. Detalhes em `calha/HANDOFF.md`. `npm run validate` 45/411.

- **CALHA — PLANO DA AUDITORIA E ONDA 1 (3.6.0, 2026-09-13):** o plano de correções para
  nota 9–10 está em `calha/referencias/plano-implementacao-auditoria.md` (artefato local, não
  versionado, como o resto de `calha/referencias/`; os PDFs de norma e o texto extraído dela
  estão no `.gitignore`). Decisões tomadas: **D1** — coluna da Tabela 5 com período menor e
  coerente vira "atende com ressalva"; ausente ou incoerente (São Carlos T25 < T5) vira "sem
  dado válido"; **D5** — lâmina padrão continua ⅔ da altura. A 3.6.0 entrega Onda 0 + Onda 1a:
  um contrato único de estados (`invalida > incompleta > sem_suporte > fora_do_dominio >
  nao_atende > ressalva > atende`) lido por selo, coach, resumo, quadro, memorial, materiais e
  PDF (com faixa de situação); nenhuma entrada vazia/negativa/fora de faixa é mais ajustada em
  silêncio; ábaco fora de D/Q não mostra mais diâmetro; campo "Fonte do dado de chuva" para
  valor local/IDF. Testes novos em `calha/tests/onda1-estados.test.js` e referência
  independente em `calha/tests/referencia/`. Scripts com `?v=3.6.0` (cache-bust). **Pendente:**
  Ondas 2–7 do plano (catálogo de tubos com Di real — decisão D4 sobre a fonte dos dados —,
  acoplamento A1, rede por saída A4, redigitalização da Figura 3, relatório/a11y, reauditoria)
  e as decisões D2, D3, D4, D6 e D7.

- **CALHAS NBR 10844 (`calha/`, versão 3.6.0 PUBLICADA EM 2026-09-13 (nenhum falso "atende": estados únicos em todos os canais, Onda 1 da auditoria); PDFs das normas em `calha/` e `calha/referencias/` ficam no .gitignore):**
  app standalone que dimensiona calhas, condutores verticais e coletores de águas
  pluviais pela ABNT NBR 10844:1989; a norma é a única base (sem complementos de fora). Scripts
  clássicos UMD (núcleo `nbr10844-*.js` + módulos `calha-*.js`), interface só em pt-BR porque a
  norma é brasileira; o card do catálogo tem nome e descrição em pt/it/sv avisando isso (IT/SV
  com a EN 12056-3 é a versão 4.0 planejada). Várias calhas, coletores por trechos, próximo
  passo guiado, lista de materiais e **relatório em PDF** de todas as calhas (pré-visualização +
  `window.print`). Celular/tablet: barra de resultados fixa embaixo até 820 px, toques ≥ 44 px,
  área segura; conferido em 390 × 844 e 820 × 1180 sem rolagem lateral. **Build:** fora do
  bundle (`IGNORAR` no `vite.config.js`) e o plugin `copiarStandalone('calha')` copia
  html/css/js para `dist/calha/` — sem mexer no `deploy.yml`. Testes Vitest em `calha/tests/`.
  `npm run validate` passou (44 arquivos/401 testes, paridade i18n OK). O
  `npm run build` local gera `dist/calha/`, mas o `postbuild` acusa
  artefatos privados locais deste PC
  (ignorados no git, inexistentes no CI) — não é do calha. Bancada local não versionada em
  `calha2/` com os PDFs das normas (**não commitar**). Desde a 3.5.4, a Figura 2(e) é vetorial
  no estilo das demais (duas superfícies iguais paralelas + a maior em cima e a lateral); a
  fórmula escrita pelo app usa módulo, sem área negativa. Detalhes em `calha/HANDOFF.md`.

- **SITE TRILÍNGUE — SUECO (`sv-SE`) + DOCK GLOBAL (branch `feat/i18n-sueco`):** iniciativa em
  andamento; plano completo e fases na seção própria do `ROADMAP.md`. **Decisões travadas:** idioma
  acoplado ao país (`sv-SE` ⇒ Suécia); Salário/Mutuo terão o **modelo sueco completo**; `br12c`
  entra; **`patentenautica` fica FORA e não exibe a bandeira sueca** (o exame é
  italiano e o app usa `data-study-mode`, não seletor de idioma). **Vento do app meteo em m/s em
  TODOS os idiomas.**
  - **FEITO (Fases 0, 1 e 3):** núcleo i18n com 3 idiomas, moeda por mapa (BRL/EUR/SEK), cadeia de
    fallback `sv-SE → it-IT → pt-BR` e helpers `porIdioma()`/`formatarMoeda()` (substitutos dos ~90
    ternários de jurisdição, ainda a converter). **Dock global flutuante** (`src/components/dock-global.js`
    + `assets/css/dock-global.css`): bandeiras BR/IT/SV + sol/lua, **só ícones**, fixo no topo-direito,
    criado por `App.inicializar()` — vale para todos os apps que estendem o core. Exibe **apenas as
    bandeiras dos idiomas que o app tem**, então a sueca aparece sozinha conforme cada app é traduzido;
    `data-dock="off"` e `data-dock-idiomas` dão opt-out por página. **App meteo migrado** para a
    estrutura padrão (era 1518 linhas inline; agora HTML 73 linhas + `previsao-styles.css` +
    `previsao-script.js` ESM + `src/i18n/previsao.json`), com vento em m/s via `wind_speed_unit=ms`
    e sueco completo. **Catálogo (`index.json`) em sueco** e **validador de paridade**
    (`scripts/validate_i18n_parity.mjs`, no `npm run validate`).
  - **FEITO (Fase 2, parcial):** sueco + normas suecas + ternários convertidos em `bugs`, `helice`,
    `bombaagua`, `bitola` (SS 436 40 00), `ventilacao` (BBR), `chuva` (SMHI) e `iluminacao`
    (SS-EN 12464-1). Publicado e conferido no ar.
  - **FEITO (Fase 5, parcial + institucional):** `sobre` (243 chaves, normas suecas) e `br12c`
    (33 chaves, bandeira sueca no seletor próprio, `chrome-boot.js` de 3 vias, **SW bumpado para
    `br12c-guide-v6`**). Publicado e conferido no ar.
  - **FEITO (base da Fase 4):** `src/data/parametros-suecia.js` com os parâmetros fiscais e de
    bolån de 2026 **pesquisados na fonte, com URL e data em cada constante**. ⚠️ **Duas regras
    mudaram em 1/4/2026:** o `skärpt amorteringskrav` foi revogado e o `bolånetak` subiu de 85%
    para 90%. Não atualize esses números de memória.
  - **FEITO (Fase 2 completa):** `solar`, `arcondicionado` e `aquecimento`, com adaptação de modelo
    e não só de texto — latitude 55–69° e coletor plano no aquecimento; BTU/m² de 250–340 no
    arcondicionado; e no solar o **HSP por país** (5,0 BR / 4,0 IT / **2,8 SV**), que muda o
    resultado: o mesmo consumo sai de 5 painéis no Brasil para 8 na Suécia.
  - **FEITO (Fase 4 — núcleo numérico):** `calcularSE()` em `salario-calc.js` e `calcularBolan()`
    em `mutuo-calc.js`, com **26 testes**. As fórmulas do `grundavdrag` e do `jobbskatteavdrag`
    foram pesquisadas na fonte e conferidas contra valores oficiais independentes (ver
    `src/data/parametros-suecia.js`). ⚠️ Não atualize esses números de memória: **duas regras
    mudaram em 1/4/2026** (skärpt amorteringskrav revogado, bolånetak 85%→90%) e a **avtrappning do
    jobbskatteavdrag foi eliminada** em 2026.
  - **FEITO (Fase 4 na tela + solar):** `salario`, `mutuo` e `solar` ganharam **tela própria** no
    modo sueco, a pedido explícito do usuário — *"não quero simples tradução onde a forma de
    calcular muda"*. Padrão usado: classes `.se-only` (mostra só em sueco) e `.se-hide` (esconde
    em sueco), com `body.lang-se` aplicado pelo app.
    - `salario`: campo de kommunalskatt ajustável; linhas próprias; 13ª/FGTS/rescisão OCULTAS.
    - `mutuo`: visão **bolån** — sem SAC/Price/tabela de parcelas; amortização vem da
      belåningsgrad; aviso quando a entrada não atinge o bolånetak de 90%. O **gráfico da
      projeção** (`.bolan-grafico-bloco`, chaves `bolan.graficoTitulo`/`bolan.graficoIntro`)
      fica **junto aos sliders**, antes do aviso do bolånetak e dos cartões de resultado, para
      o efeito de cada slider sobre a dívida e o custo anual ser imediato: barras de custo do
      ano (amortização × juros após ränteavdrag) e linha da belåningsgrad com os dois níveis
      que regem o amorteringskrav. Mudança só de ordem visual em `mutuo/mutuo.html`.
    - `solar`: visão **conectada à rede** — era o único app dando conselho ATIVAMENTE ERRADO
      (off-grid dimensionado pelo inverno sueco pedia banco de baterias irreal).
  - **AUDITORIA (2026-08-18) — quais apps mudam de MÉTODO:** grupo A (só parâmetros, tradução
    basta): `helice`, `bombaagua`, `bitola`, `iluminacao`, `previsao`, `bugs`. Grupo B (tela
    própria): `salario`, `mutuo`, `solar`. Grupo C (enquadramento errado): `ventilacao`,
    `aquecimento`, `chuva`, `arcondicionado`. **Grupos B e C, AMBOS FEITOS e no ar.**
  - **FEITO (Grupo C — 2026-08-18):** os quatro apps cuja PERGUNTA a Suécia não formula assim
    ganharam tela própria. Padrão idêntico ao grupo B (`.se-only`/`.se-hide` + `body.lang-se`),
    com prefixo de chave i18n por app (`vense`, `acse`, `aqse`, `chse`) presente nos TRÊS idiomas
    (o validador de paridade exige, mesmo que a seção só apareça em sueco).
    - `ventilacao`: a exigência é **vazão** — 0,35 l/s·m² e 4,0 l/s/pessoa. ⚠️ Não é mais o BBR:
      é o **BFS 2024:8, 3 kap. Luft, 5 §**. O BBR foi substituído e o período de transição
      terminou em **1/7/2026**; o piso de 0,35 sobreviveu como *föreskrift* vinculante. A tela
      calcula perda de calor por graus-dia SMHI e recuperação por sistema (självdrag/F/FVP/FTX).
      Cross-check que valida o modelo: 120 m² dá **0,50 oms/h**, a regra prática sueca.
    - `arcondicionado`: lá é **luftvärmepump comprada para aquecer**. Poupança = aquecimento ×
      cobertura × (1 − 1/SCOP). ROT-avdrag de 2026: 30% da mão de obra, e o schablon do
      Skatteverket põe a mão de obra em 30% do preço → **9% do total**, teto 50.000 kr/pessoa/ano.
    - `aquecimento`: solar térmica é **complemento**. O teto da fração solar (65%) é do
      CALENDÁRIO, não do equipamento — de 5 para 14 m² a fração não sobe, só cresce a
      estagnação. É esse o ponto que a tela ensina. Glicol em circuito fechado é obrigatório.
    - `chuva`: o limite é o **congelamento**, não a chuva. Temporada = `vegetationsperiod` do
      SMHI (média diária > +5 °C). Perde-se **48% no centro e 58% no norte**. A entrada de
      precipitação MENSAL some em sueco: o que decide é o anual × duração da temporada.
  - **FALTA (geral):** integrar o dock ao `patentenautica` (só BR/IT), que não passa pelo
    `src/core/app.js`.
  - **Gotcha de formatação:** o `format:check` roda de dentro de `local/`, então o glob NÃO alcança
    os apps da raiz — eles nunca passaram pelo Prettier e usam 4 espaços. Não rode
    `prettier --write` neles: reformata tudo para 2 espaços e infla o diff (aconteceu: 1.788
    inserções onde o real eram 451).
  - **Fora do sueco por decisão:** `fazenda` (base agronômica regional) — ver ROADMAP.
  - **Line endings resolvido:** `.gitattributes` agora tem `* text=auto eol=lf`. Os 275 arquivos já
    estavam em LF no index, então não houve mudança de conteúdo — só parou de quebrar o
    `format:check` depois de cada merge no Windows.
  - **Gotcha novo:** `querySelector('.a, .b')` devolve o primeiro nó em ordem de **documento**, não
    na ordem dos seletores — o dock é anexado ao fim do `body`, então consultas de host precisam ser
    separadas e em ordem de prioridade explícita (mordido em `theme.js`).

- **ROTTA 12 / PATENTE NÁUTICA (branch `feat/patente-nautica`):** app integrado em
  `patentenautica/`, registrado no catálogo, home/sobre bilíngues, README, ROADMAP, versões,
  sitemap e workflow. Tradução estática IT→PT-BR com modos IT/PT/IT+PT, busca bilíngue e glossário
  sempre acessível. Versão 3.2 removeu a antiga guia por capítulos e os vínculos quiz→teoria. O
  carteggio agora integra a Carta 5/D em alta resolução, com zoom/rolagem, partida, chegada,
  coordenadas e rota para os 50 exercícios, cobrindo 28 pontos georreferenciados. QA de integridade:
  1.472 questões, 50/50 exercícios localizados, Carta 4454 × 3045, 103 figuras e gabarito só na camada
  italiana. `npm run validate` passou com 284 testes e a validação náutica; `npm run build` e o
  smoke HTTP passaram com página, JS, CSS e Carta 5/D retornando 200. Repetir esses checks após
  alterações futuras na carta ou na navegação.
  A pasta de origem local foi removida após verificação de 116/116 arquivos e SHA-256 dos
  103 PNGs, quatro PDFs e dados canônicos. A publicação é feita pelo workflow do GitHub Pages
  após integração em `main`.

- **REFERÊNCIAS OFICIAIS E CONTAS (base integrada):** o vínculo histórico à Dispensa foi substituído
  por resposta ministerial, explicação original, página exata da banca MIT e fontes públicas ou
  institucionais para as 1.472 questões, com gerador reproduzível e validação de cobertura. Inclui
  banco completo com filtros combináveis, quiz aleatório/selecionado, perfil local exportável e
  conta opcional para sincronizar progresso, inclusive simulado só de inéditas. O backend PocketBase
  0.39.8 está ativo numa VM própria, publicado somente por
  Cloudflare Tunnel em `accounts.engnata.eu`; porta LAN restrita, painel público bloqueado, rate
  limiting e backups diário interno + VM configurados. O teste público confirmou criação/login por
  usuário ou e-mail, isolamento, sincronização, troca de e-mail/senha e exclusão em cascata. Versão
  3.5.0 foi integrado pelo PR #7 e publicado em 2026-07-21; `npm run validate` passou com 284
  testes, 1.472/1.472 referências e contrato de conta. SMTP permanece pendente apenas para
  verificação de e-mail e recuperação de senha.

- **CARTA 5/D E REFERÊNCIAS (versão 3.6.2):** as versões 3.5.1–3.6.0 publicadas pelo PR #8
  entregaram zoom/pan/pinch, respostas estruturadas, fontes oficiais, alvos precisos e cobertura
  de 1.472/1.472 páginas MIT. A 3.6.1 impede que o tracejado cubra os centros e troca o raster
  colorido pela Carta 5/D monocromática completa com bordo graduado, mantendo os 28 pontos
  recalibrados. A 3.6.2 eleva o raster web à resolução nativa 7501 × 4844 e acrescenta um PDF
  340 DPI/15002 × 9688, criado por ampliação Lanczos e nitidez controlada. Original e derivado
  mantêm a mesma página e geometria; similaridade medida em 0,9995 e erro mediano de projeção
  de 0,88 px. `npm run validate` passou com 35 arquivos/288 testes, a integridade confirmou os
  50 exercícios e `npm run build` incluiu corretamente o JPEG e o PDF hasheados.
  A versão 3.6.3 reduz a rota e os aros sobrepostos e aplica 50% de opacidade à rota, aos
  marcadores e aos rótulos, preservando a leitura dos topônimos e símbolos impressos na carta.
  A versão 3.7.0 torna o login exclusivamente por e-mail, aceita qualquer senha não vazia e
  acrescenta a página `Il mio account`: progresso dos 1.472 quesitos, histórico das provas,
  acompanhamento dos 50 exercícios/soluções de carteggio e reset individual, por seção ou total.
  A migração `1721600300_email_and_activity_progress.js` cria `study_exercises` e
  `quiz_attempts`; ela foi aplicada numa cópia isolada do banco e o smoke da API confirmou senha
  de um caractere, rejeição de login por username, gravação dos três tipos e exclusão total.
  `npm run validate` passou com 288 testes e `npm run build` concluiu. O backend público foi
  migrado após backup frio e validado externamente; frontend e backend 3.7.0 foram integrados
  pelo PR #10 (`6834135`) e publicados com sucesso em 2026-07-25.
  A versão 3.7.1 remove da banca e dos resultados o antigo botão/modal de referência por questão,
  mantendo as fontes oficiais concentradas na seção geral. Na Carta 5/D, cada alvo passa a ser
  verificado como interseção das guias de latitude/longitude vindas da borda mais próxima; essas
  guias são apenas geométricas e não aparecem. Os rótulos grandes com nomes foram substituídos por
  **Partenza/Arrivo**, e o topônimo já impresso na carta recebe realce amarelo translúcido. O
  validador cobre os 28 realces, os 50 pares de rótulos e a passagem das guias pelo centro.

- **UX MOBILE/TABLET (versão 3.8.0, branch `feat/rotta12-mobile-ux`):** navegação inferior
  persistente nas cinco áreas principais e no glossário para larguras até 820 px, cabeçalho móvel
  reorganizado, alvos de toque de pelo menos 44 px e respeito à safe area. A banca passa a
  renderizar 40 questões por vez, com “mostrar mais” e “mostrar todas”, preservando filtros,
  seleção e os 1.472 resultados acessíveis; isso reduz a rolagem inicial do quiz móvel de cerca de
  235 mil para 9 mil px. Durante prova/treino, banca, glossário e navegação inferior ficam ocultos
  para evitar sobreposição e distração. Interface validada em 390 × 844 e 820 × 1180, nos modos
  IT/PT, tema claro/escuro e sem overflow horizontal. `npm run validate` passou com 288 testes,
  a integridade náutica confirmou as 1.472 questões e `npm run build` concluiu.

- **CARTA ORIGINAL MAIS LEVE (versão 3.8.1, branch `feat/rotta12-mobile-ux`):** o visualizador
  passa a usar o JPEG original extraído sem recompressão de
  `Carta 5D_5_Immagine unica Adobe alleggerita.pdf`. Mantém 7501 × 4844 e geometria idêntica,
  mas reduz o download da carta de 6,86 para 4,66 MB (-32,1%). A carta agora só é solicitada ao
  abrir **Carteggio**; o PDF opcional de 340 DPI permanece disponível. `npm run validate` passou
  com 288 testes, a integridade confirmou os 28 pontos/50 rotas e `npm run build` incluiu o JPEG
  original hasheado. O build foi verificado em 390 × 844: sem download na home, carga ao abrir a
  carta, zoom 24% → 32% e sobreposições alinhadas.

- **LEITURA REAL PELA BORDA (versão 3.9.0, branch `feat/rotta12-chart-reading-guides`):** cada
  Partenza/Arrivo passa a mostrar um quadrilátero semitransparente calculado pelos quatro limites
  aceitos de latitude e longitude (centro ±0,3′). Duas guias tracejadas saem das escalas graduadas
  mais próximas e terminam exatamente no valor médio; pequenos pontos marcam a origem na régua.
  A legenda e os cartões exibem a área aceita e os intervalos completos. `npm run validate` passou
  com 36 arquivos/292 testes e a integridade confirmou 28 áreas, 50/50 rotas e todas as guias; o
  build de produção concluiu. A interface foi verificada em 390 × 844 e 820 × 1180, inclusive com
  uma segunda rota em outra região da carta, sem overflow horizontal.

- **ALVOS LIMPOS (versão 3.9.1, branch `codex/rotta12-clean-tolerance`):** remove o aro amarelo,
  o contorno escuro da área de tolerância, o ponto colorido central e os pontos nas origens das
  guias. Permanecem apenas o preenchimento semitransparente, a cruz magenta de 1 px no centro e
  as linhas tracejadas vindas das bordas graduadas. `npm run validate` passou com 36 arquivos/292
  testes, a integridade confirmou os 28 pontos e 50/50 rotas, e o build concluiu. Verificação visual
  em 390 × 844 e 820 × 1180 confirmou a carta legível, a legenda sem contorno e ausência de overflow.

- **ESCALA REAL DAS BORDAS (versão 3.9.2, branch
  `codex/rotta12-border-scale-calibration`):** substitui a projeção ativa baseada na transformação
  histórica pela interpolação por trechos entre 24 referências medidas nas escalas superior,
  inferior, esquerda e direita. Assim, por exemplo, 11° 9,2′ E fica exatamente 20% depois da marca
  de 9′. A homografia permanece apenas como registro e controle de alinhamento dos rasters.
  `npm run validate` passou com 36 arquivos/295 testes, 28 pontos, 50/50 rotas e erro máximo
  desprezível nas 24 marcas; build e checkup passaram. A inspeção visual a 97% confirmou 11° 9,2′
  entre 9′ e 10′, e os layouts 390 × 844 e 820 × 1180 permaneceram sem overflow horizontal.

- **`main` (antes desta branch):** em dia, deployado e verificado no ar. Branch `feat/auditoria-padronizacao-apps` == `main`, sincronizadas no remoto.
- **Domínio migrado para custom domain NATIVO** do GitHub Pages: `engnata.eu` serve **direto** (URL
  limpa, HTTPS forçado), fixado por `public/CNAME`; `www` → 301 → apex; DNS na Cloudflare (apex com
  A/AAAA → IPs do Pages, **DNS only**). Build com `base: './'` (relativo). Detalhes na seção 4.
  (Antes era forwarding GoDaddy/Redirect Rule; histórico na memória de roteamento.)
- **SEO unificado:** `canonical`/`og`/`twitter`/JSON-LD/`sitemap.xml`/`robots.txt` → `https://engnata.eu/...`.
- **br12c:** máscaras das teclas no retrato realinhadas (`transform: scaleY` por tema no `@media`
  retrato); cache do SW bumpado p/ `br12c-guide-v3`.
- **Gotcha do dev (cache de `?v=`):** ao mexer em script/CSS de um app (`index-script.js`,
  `*-script.js`, `*-styles.css`…), **bumpe o `?v=`** no HTML correspondente — o navegador
  segura módulos `?v=` antigos (em produção o Vite re-hasheia, então é só p/ o dev). Mudança **só de
  dados** num módulo importado também pede bump do `?v` do **script** (cascateia o módulo fresco no
  Vite dev). Apps com imagens via `import.meta.glob` exigem preview via **Vite** (porta 5173); rota de
  pasta com query pode cair na raiz no Vite dev — navegue p/ `/<app>/index.html`.
- **Sincronização entre PCs:** o sintoma "funciona num PC, noutro não" costuma ser **branch
  diferente** entre máquinas. Antes de começar: `git fetch && git status` e confirme em qual
  branch está. Ao trocar de máquina, faça `git pull` da branch correta e `cd local && npm ci`.

### Protocolo de handoff (multi-PC, Claude Code ⇄ Codex)
1. Ao **começar:** `git fetch`, confirme branch (seção acima), `cd local && npm ci` se o lockfile mudou.
2. Ao **terminar:** rode `npm run validate`, commite, faça `push`, e **atualize a seção 9** com o que mudou e o que ficou pendente.
3. Não confie só nos arquivos locais para "o que está no ar" — o site é o build do `main`.
