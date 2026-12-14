# Modernização do cadastro de instrumentos — validação de 08/11/2026

Implementado diretamente em Blazor WebAssembly + Fluent UI Blazor, mantendo os projetos e o Neo4j existentes. Não foi executado reset, limpeza de dados ou migração destrutiva.

## Interface entregue

- Quatro abas com estado preservado: Dados gerais, Alarmes e ações, Documentação, Apoio ao planejamento.
- Cabeçalho com TAG, descrição, unidade, equipamento pai, contadores e estado de salvamento; ações Salvar alterações, Ver na matriz e Ferramentas. Cabeçalho fixo no desktop.
- Alarmes inicialmente recolhidos. Resumo com código, descrição, SP, status e número de ações. Editores carregados na primeira expansão; recolher não destrói estado nem o editor de ação aberto.
- Tabela de ações por alarme com rolagem própria, editor em linha, detalhes e remoção confirmada. Habilitar/desabilitar e remover alarme têm confirmação e informam vínculos afetados. Tipo Alarme continua sem Comando e Descrição.
- Cadastro rápido de unidade, equipamento, tipo, comando e tipo de documento em FluentDialog. Equipamento pai é selecionado após criação; nenhuma ação recebe esse equipamento automaticamente.
- Set-point numérico e unidade separados, preservando a representação antiga e valores textuais históricos. Não há conversão de unidades. Alerta textual de possíveis comandos opostos, sem alteração automática.
- Vários documentos com número, tipo, revisão, descrição, atualização e anexo opcional. Fotos com miniatura e visualização. Tipos usam catálogo existente.
- Planejamento com localização, acesso, andaime/plataforma, parada, liberação, especialidade, estimativa de tempo e manutenção. Avaliações são Não avaliado / Sim / Não.
- Indicador de alterações, confirmação de saída, bloqueio de duplo envio, preservação do formulário após erro e da aba após salvar. Novo cadastro passa para URL permanente de edição.
- Matriz recebe TAG por query string e consulta automaticamente; oferece retorno ao cadastro.
- Em celular, navegação compacta no topo; sidebar mantida no desktop. Tabelas e abas têm rolagem local, sem alargar a página.

## Arquivos de implementação

- `InstrumentPortal.Client/Pages/Register.razor`: composição das abas, cabeçalho, estado, salvamento, confirmação de saída, diálogo e cadastro rápido.
- `InstrumentPortal.Client/Components/RegistrationAlarm.razor`: accordion e tabela/editor de ações.
- `InstrumentPortal.Client/Components/RegistrationCatalogDialog.razor`: cadastro rápido com FluentDialog.
- `InstrumentPortal.Client/Components/RegistrationDocuments.razor`: documentação múltipla e anexos.
- `InstrumentPortal.Client/Components/RegistrationPlanning.razor`: planejamento e fotografias.
- `InstrumentPortal.Client/Pages/Matrix.razor`: filtro inicial e retorno.
- `InstrumentPortal.Client/Pages/InstrumentDetails.razor`: leitura dos novos documentos e dados de planejamento.
- `InstrumentPortal.Client/wwwroot/app.css`, `wwwroot/index.html`: estilos, responsividade e versão do CSS.
- `InstrumentPortal.Shared/SimplePortalModels.cs`: modelos adicionais e compatibilidade.
- `InstrumentPortal.Application/SimplePortalService.cs`: validações e compatibilidade de documentos anteriores incompletos.
- `InstrumentPortal.Infrastructure/SimplePortalStore.cs`: atualização incremental dos vínculos.
- `InstrumentPortal.Infrastructure/RegistrationFiles.cs`: armazenamento e metadados de anexos.
- `InstrumentPortal.Api/Program.cs`, `PortalEndpoints.cs`: injeção e endpoints autenticados de arquivos.
- `InstrumentPortal.Tests/Program.cs`: testes de integração ampliados.
- `InstrumentPortal.Tests/Ui/registration-checks.mjs`: helpers de verificações executadas via cua_repl.

## Modelagem e compatibilidade

`PortalRecord` ganha Documents e Planning. Alarmes e ações possuem GUIDs estáveis no payload; alarme ganha GraphId controlado pelo servidor, SetPointValue e EngineeringUnit. O SetPoint textual e os campos antigos de documento/localização continuam disponíveis. Documento histórico sem número ou tipo continua editável e salvável; a exceção é conferida contra o cadastro anterior, não aceita livremente para documentos novos. A data histórica desconhecida é exibida como não informada.

Dados de documentos e planejamento ficam no payload do instrumento, seguindo o padrão de persistência existente. Novo label PortalAttachment guarda chave, nome, MIME, tamanho, autor e data do upload; bytes permanecem no serviço local de arquivos, fora da pasta pública. Downloads exigem sessão. Imagens são verificadas pelo ImageInspector existente; limite de 20 MB por arquivo e formatos permitidos explicitamente.

As relações HAS_CAUSE, CAUSES e BELONGS_TO são mantidas com MERGE, removendo apenas vínculos obsoletos do instrumento. GraphId preserva nós inclusive ao renomear um alarme já persistido. Limpeza de efeitos órfãos restringe-se aos efeitos anteriormente ligados ao registro, sem varredura destrutiva global. Equipamento pai continua separado do equipamento afetado. Versão otimista e bloqueio transacional existentes foram mantidos.

A remoção de documento/foto remove a referência somente ao salvar. Não apaga bytes ou metadados do arquivo; versões anteriores constam na auditoria do instrumento. Upload que não chega a ser associado também permanece retido. Não foi criada tela de restauração/limpeza desses arquivos.

## Testes executados

- Build da solução .NET 10: sucesso, sem avisos ou erros.
- `scripts/test-engineering.ps1`: **127 verificações aprovadas**, em Neo4j isolado na porta 17687. Log em `artifacts/registration-tests/backend-results.txt`.
- Inclui regressões anteriores; documentos legados completos/incompletos; SP numérico, textual e unidades; avaliações; anexos; download byte a byte; retenção após remover referências; reabertura; versão/conflito; relações reais da matriz; equipamentos distintos.
- Cenários 1 alarme/1 ação, 5/20 e 15/60: criados via API, salvos, reabertos e consultados na matriz. Salvamentos repetidos verificam elementId de nós e relações; renomear alarme também conserva os elementos.
- **28 verificações de UI aprovadas**, usando navegador integrado via cua_repl e banco isolado. Resultados em `artifacts/registration-modernization/ui-results.json`.
- UI: criar, editar, trocar abas, habilitar/desabilitar, adicionar alarme com várias ações, editar comando, alerta de conflito textual, confirmação de remoção, equipamento em diálogo/seleção, upload de documento e foto, revisão, planejamento, recarga, matriz filtrada e retorno, proteção de alterações.
- Resoluções: 1920×1080, 1366×768, 760×700, 390×844; sem overflow horizontal da página. Revisão visual adicional em 1366×900. Corrigida altura da navegação móvel e verificada novamente em screenshot.
- Escalas no navegador: 1/1 → 185 elementos internos antes da expansão; 5/20 → 243; 15/60 → 323. Expandir todos mostrou exatamente 1, 20 e 60 linhas de ações. Operações completas com snapshots levaram aproximadamente 0,43 s, 0,74 s e 1,24 s nesta máquina; incluem automação/observação, não são benchmark de renderização.

## Limites e não testado

- Alerta de comando é uma heurística textual para revisão humana; não valida lógica de segurança ou intertravamento.
- Não foram executados ensaios com leitor de tela, aparelhos físicos, falha de rede induzida, uploads no limite de 20 MB ou teste de carga concorrente. Tratamento de erro mantém o objeto do formulário; conflitos e rollback foram verificados nos testes de API.
- PDFs, imagens e texto podem ser visualizados; DOCX/XLSX usam download. Não foi implementado visualizador Office.
- Não há rascunho persistente entre fechamento e reabertura do navegador; há confirmação de saída e estado preservado durante edição.
- Não há limpeza automática de uploads sem vínculo nem exclusão física de anexos.
