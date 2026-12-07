# Fontes de imóveis de Lucerna

O registro `sources.json` reúne diretórios de pesquisa e imobiliárias consultáveis. Os diretórios cobrem conjuntos diferentes de empresas e podem incluir agências que só atuam com vendas. O arquivo geográfico abrange os 79 municípios oficiais do cantão. Os dados postais de dezembro de 2026 são do Bundesamt für Landestopografie swisstopo. Quando um código postal abrange mais de um município, o importador usa o município com a maior proporção de endereços no cantão. Casos cujo código postal tem a maior parte dos endereços fora do cantão entram apenas quando a origem confirma o cantão. [Municípios oficiais](https://www.lu.ch/gemeinden) · [Dados postais](https://www.swisstopo.admin.ch/de/amtliches-ortschaftenverzeichnis)

## Importar anúncios

Obtenha um arquivo OpenImmo XML da imobiliária ou prepare um manifesto JSON com a chave `rows`. Para cada anúncio JSON, informe `id`, `title`, `town`, `address`, `source`, `url` e `propertyType`, além de `rent` (total mensal em francos suíços) ou `net` e `charges`. `postalCode` e `canton` resolvem nomes ambíguos. `rooms`, `bedrooms`, `bathrooms` e `area` são opcionais. Informe `currency` para valores em outra moeda e `rentalPeriod` para períodos diferentes de mensalidade. Se só houver o valor líquido, o manifesto registra que o total precisa de confirmação. A origem do link direto fica registrada no manifesto.

Mantenha os arquivos extraídos do OpenImmo e o manifesto de saída na mesma pasta quando houver fotos anexas locais. `photos` também aceita URLs HTTPS. Use exportações e fotos disponibilizadas pela imobiliária para este fim. O catálogo pode baixar as fotos autorizadas na etapa de importação. O importador de feeds roda localmente e mostra quantos anúncios foram descartados e por quê.

Abra os links individuais e confirme que continuam ativos e que eventuais redirecionamentos levam ao mesmo imóvel. Liste os URLs conferidos em `links-conferidos.txt`, um por linha. Na primeira preparação, omita `--verified-links` para reunir os links a conferir. A etapa de importação no catálogo aceita os anúncios com link conferido.

```bash
python3 casasuica/source-tools/import_listings.py /caminho/ofertas.xml \
  --verified-links /caminho/links-conferidos.txt \
  --output /caminho/casa-suica-import.json
python3 casasuica/local/catalog.py import /caminho/casa-suica-import.json --download-photos
```

Use `--source` quando o arquivo não identificar a imobiliária. Para uma agência que fornece o endereço de cada anúncio a partir da referência externa, use `--url-template 'https://exemplo.ch/imoveis/{id}'` com o padrão fornecido por ela. O XML pode conter links em `objekt_url` ou anexos com o grupo `LINKS`. Uma integração contínua depende do formato e das credenciais fornecidas pela imobiliária. [OpenImmo XML](https://openimmo.org/go.php/p/24/download.htm) · [Casasoft CASAGATEWAY](https://help.casasoft.ch/hc/de/articles/22037480338845-CASAGATEWAY-API)
