# Catálogo local do Casa Suíça

O catálogo guarda os anúncios num banco SQLite e conserva os arquivos originais das fotos numa
pasta de dados do computador. A seleção pessoal do painel continua no navegador. A base local
usa `$XDG_DATA_HOME/casa-suica` ou `~/.local/share/casa-suica`. Use `--data-dir` antes de cada
subcomando para usar a mesma pasta alternativa.

## Importar anúncios

```sh
python3 casasuica/local/catalog.py import casasuica/current-listings.json
```

O manifesto JSON contém uma lista `rows`. Cada registro traz `id`, `title`, `town`,
`address`, `source`, `propertyType`, `rent` em CHF/mês e a URL HTTPS individual do anúncio.
Use `linkStatus: "verified"` após abrir e conferir a página, inclusive o destino de um eventual
redirecionamento. O importador aceita até CHF 3.500. Preserve `totalConfirmed: false` se o valor
publicado ainda depender da confirmação de encargos. Importações repetidas da mesma URL
mantêm o identificador anterior e a análise das imagens que continuam no catálogo.

## Guardar e analisar as fotos

```sh
python3 casasuica/local/catalog.py photos ID_IMOVEL ./foto-1.jpg ./foto-2.jpg
python3 casasuica/local/catalog.py analyze --id ID_IMOVEL
```

O subcomando `photos` acrescenta arquivos ou recebe URLs HTTPS com `--download`. Passe
`--replace` para substituir o conjunto inteiro. No manifesto, `photos` aceita itens com
`path` relativo ao manifesto ou `url` HTTPS. Para buscar URLs do manifesto, use
`import … --download-photos` com acesso autorizado na origem. O importador ignora itens
marcados como `illustrative: true`, verifica as regras de acesso automatizado do domínio e
relata as fotos indisponíveis separadamente. Somente arquivos JPEG, PNG e WebP são aceitos.

A análise usa Pillow 10.1 ou posterior para montar painéis de imagens numeradas e Ollama
em `127.0.0.1:11434` com o modelo `qwen2.5vl:3b`. Configure `--endpoint` ou `--model`
para usar outra instalação local. Os originais ficam na pasta de dados. Sem `--id`, o comando
analisa os imóveis com fotos disponíveis. Uma nova execução aproveita observações e comparações
que já terminaram para o mesmo modelo e as mesmas imagens, inclusive após uma interrupção.

O resultado guarda as descrições de cada foto e ambiente, as fotos que sustentam cada grupo e
a classificação entre ducha independente, banheira, ducha sobre a banheira, ambos separados
ou indeterminado. Um banheiro que
aparece de dois ângulos deve contar uma vez. As contagens são mínimos observados nas fotos e
as correspondências incertas ficam fora da contagem. Os valores informados pelo anunciante
ficam em campos próprios.

O painel indica quando a análise passou por conferência visual. O modelo pode confundir tipos
de ambiente e separar ângulos diferentes de um mesmo cômodo. Uma conferência registrada é
preservada enquanto a galeria permanecer igual.

## Abrir o painel e exportar

```sh
npm --prefix local run build
python3 casasuica/local/catalog.py serve
python3 casasuica/local/catalog.py export ./catalogo.json
```

O servidor local imprime a URL do painel e lê o build em `local/dist`. A página carrega os
registros do banco e as fotos nesse endereço local. O JSON exportado inclui as descrições e
as referências das fotos. Para levar originais, dados e análises a outro computador, copie a
pasta de dados com o servidor e as importações encerrados.

Quando a pasta de dados contém `coverage.json`, o painel mostra o resumo em **Fontes e
cobertura da pesquisa** e oferece o relatório para baixar pelo servidor local. A contagem
de sites consultados descreve a triagem das fontes. Os anúncios entram no catálogo após
a conferência da ficha individual. O importador aguarda pelo menos cinco segundos entre
pedidos à mesma origem e respeita intervalos maiores publicados no `robots.txt`.

Este comando verifica o banco, importações repetidas e o agrupamento com respostas controladas.

```sh
python3 -B -m unittest discover -s casasuica/local
```
