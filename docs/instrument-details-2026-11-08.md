# Ficha técnica do instrumento — implementação e validação

Data: 08/11/2026. Rota: `/instrumentos/{id}`.

## Entrega

A página de detalhes foi transformada em ficha somente para consulta, com quatro abas: Visão geral, Alarmes e ações, Documentação e Apoio ao planejamento. Cabeçalho e abas ficam acessíveis durante a rolagem. TAG, descrição, unidade, equipamento pai, total de alarmes, habilitados e relações ativas vêm do cadastro recebido pela API existente. O botão Editar respeita `Api.CanEdit`; Ver na matriz envia a TAG ao filtro já existente.

A visão geral mostra identificação e configuração em grupos compactos e um resumo das relações salvas. O resumo limita a apresentação a 12 grupos e oferece acesso à consulta completa. Não deduz equipamentos a partir de códigos de ação nem cria relações novas.

Alarmes usam FluentAccordion/FluentAccordionItem, com código, descrição, set-point original, status textual e quantidade de ações. Há filtros Todos, Habilitados, Desabilitados e Com ações vinculadas. Ações desabilitadas continuam disponíveis como configuração, com aviso de que não participam da matriz. Tabelas têm rolagem própria e seus conteúdos são montados apenas quando expandidos. Filtro e expansão são preservados entre abas. Enter opera o accordion; setas, Home e End operam as abas.

A documentação mostra número/descrição, tipo, revisão, data e anexos. Abrir usa FluentDialog com prévia de texto, imagem ou visualizador PDF do navegador; Baixar mantém o arquivo original. Texto tem prévia limitada a 100 mil caracteres. O diálogo reabre após Escape e tem fechamento explícito. Office e outros formatos sem visualizador seguem por download. Endpoints e autenticação de arquivos existentes foram reutilizados.

Planejamento é apresentado em Localização, Preparação e Execução, com fotografias e estados explícitos Sim / Não / Não avaliado. Valores vazios nunca se tornam Não. Possíveis comandos opostos à descrição recebem aviso para revisão, inclusive em ações Alarme antigas que ainda contenham um comando. Nenhum texto ou comando é modificado automaticamente.

## Compatibilidade e preservação

A página usa apenas GET e estado local. Não houve mudança nas regras, consultas ou serviços da matriz, nas permissões nem nas relações Neo4j. Não há migração, reset ou exclusão de dados.

O único ajuste no contrato de dados foi tornar `InstrumentDocument.UpdatedAt` anulável, sem preencher a ausência com a data atual. Datas omitidas, nulas e o sentinela antigo de ano 1 são exibidos como **Não informado**. Datas já existentes são preservadas. O cadastro mantém a data atual na criação/edição explícita de um documento, e seu rótulo também passou a usar a formatação segura.

O layout mantém a identidade visual do cadastro, usa tokens Fluent com fallbacks e não adiciona seletor de tema. Navegação móvel compacta foi estendida somente à ficha; demais páginas permanecem com seu comportamento existente.

## Arquivos alterados/adicionados

- `InstrumentPortal.Client/Pages/InstrumentDetails.razor`: página e navegação.
- `InstrumentPortal.Client/InstrumentDetailsPresentation.cs`: filtros e formatação somente para consulta.
- `InstrumentPortal.Client/Components/InstrumentAlarmDetails.razor`: accordion e tabela de ações.
- `InstrumentPortal.Client/Components/InstrumentDocumentDetails.razor`: lista documental e comandos.
- `InstrumentPortal.Client/Components/InstrumentDocumentPreview.razor`: prévia autenticada em diálogo.
- `InstrumentPortal.Client/Components/InstrumentPlanningDetails.razor`: agrupamento do planejamento e fotos.
- `InstrumentPortal.Client/Components/RegistrationDocuments.razor`: compatibilidade com data opcional e criação com timestamp explícito.
- `InstrumentPortal.Shared/SimplePortalModels.cs`: data de atualização opcional.
- `InstrumentPortal.Client/wwwroot/app.css`, `wwwroot/index.html`: estilos locais, responsividade e atualização do CSS.
- `InstrumentPortal.Tests/Program.cs`: cenários de apresentação e fixtures isoladas.
- `InstrumentPortal.Tests/Ui/instrument-details-checks.mjs`: verificações repetíveis pelo navegador integrado.
- `DESIGN.md` e este relatório: documentação da superfície.

## Testes executados

- `dotnet build Portal.slnx --no-restore`: sucesso, **zero erros e zero avisos**. Log: `artifacts/details-build-results.txt`.
- `scripts/test-engineering.ps1`: **144 verificações aprovadas**, usando Neo4j isolado em 17687. Log: `artifacts/details-backend-results.txt`. Inclui regressões anteriores, ausência de data, JSON omitido/nulo, preservação dos estados de avaliação, filtros, configuração desabilitada, documentos legados e ausência de mutações pelos helpers.
- Fixtures persistidas para instrumento sem alarmes/documentos; instrumento com alarmes habilitados, desabilitados, com e sem ações; documentos com data conhecida, nula e ano 1; fotografia; divergência comando/descrição.
- **62 verificações de interface aprovadas** via cua_repl no navegador integrado, com banco isolado. Resultado: `artifacts/instrument-details/ui-results.json`.
- UI: quatro abas, estados vazios, filtros, consulta de ações inativas, alerta de divergência, Enter nos accordions, Home/End nas abas, estado preservado, Editar, matriz com TAG e relações ativas, prévia textual, Escape e reabertura, download byte a byte, fotografia carregada, erro 404 com nova tentativa e versão do instrumento inalterada após consulta.
- Instrumentos com **1 alarme/1 ação, 5/20 e 15/60**: contagem exata de fichas e tabelas, expandir/recolher sem perda de configuração.
- Resoluções **1920×1080, 1366×768, 760×700 e 390×844**: todas as abas sem overflow horizontal da página. Os mesmos tamanhos foram conferidos com 60 ações expandidas; rolagem fica nas tabelas. Cabeçalho e abas permaneceram fixos a 68 px após rolar a página. Revisão visual adicional em 1366×900.
- Dados reais da ficha AI_301016 conferidos no portal principal apenas por consulta. Capturas em `artifacts/instrument-details`.

## Limitações e não testado

- O alerta compara palavras opostas e auxilia revisão humana; não certifica a lógica de intertravamento.
- Prévia e download de TXT e fotografia PNG foram verificados. PDF depende do visualizador nativo; PDF, Office e arquivos muito grandes não foram testados manualmente nesta rodada. Sempre há download do original.
- Testes feitos no navegador integrado; não houve teste em aparelhos físicos, leitor de tela, navegadores adicionais ou uma variante escura configurada. Foram usados os tokens de tema existentes, sem modificar o tema do portal.
- Não foram induzidas falhas de rede nem carga concorrente. Estado de erro por recurso inexistente e nova tentativa foram testados.
