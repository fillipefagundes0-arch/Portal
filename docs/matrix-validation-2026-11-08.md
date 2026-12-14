# Validação da matriz — 08/11/2026

## Execução

- Build de Portal.slnx: passou, 0 avisos e 0 erros. Build do cliente repetido após a implementação: passou.
- scripts/test-engineering.ps1: 54 checks aprovados, com Neo4j isolado em 17687. Inclui filtros combinados, exigência de escopo, metadados e projeções sem mutação.
- Fixture local isolada em 5083, executando o módulo de produção e dados sintéticos apenas em memória. Checks repetíveis: InstrumentPortal.Tests/Ui/matrix/checks.mjs via CUA. Preparação: scripts/test-matrix-ui.ps1.

| Matriz | Células possíveis | Células no DOM inicial | Criação observada |
| --- | ---: | ---: | ---: |
| 20 × 10 | 200 | 190 | 9,2 ms |
| 100 × 50 | 5.000 | 209 | 7,2 ms |
| 300 × 150 | 45.000 | 209 | 6,9 ms |
| 500 × 300 | 150.000 | 209 | 7,1 ms |

Tempos são observações locais do navegador, incluindo montagem inicial síncrona; não representam benchmark de rede, paint ou garantia para outros dispositivos. Os quatro tamanhos passaram Ctrl+End/Ctrl+Home, limites do documento e alinhamento. Em 500 × 300, zoom 50/100/150% manteve diferença de posição entre cabeçalhos e célula em 0 px, com 720/209/104 células no DOM. Densidades Compacta/Normal/Detalhada passaram navegação por setas e alinhamento. Resultados brutos locais: artifacts/matrix-ui-harness/results.json.

## Portal integrado

Consulta real U-301: 200 causas, 30 efeitos, 400 relações. Seleção por teclado abriu detalhes de instrumento, unidade, equipamento, causa e ação. Fechar painel conservou scrollTop=6797 e scrollLeft=3447. Expandir ocupou viewport e ocultou navegação; Esc restaurou layout. Console sem erros durante os cenários observados.

| Viewport | Documento | Altura da grade | Rodapé inferior |
| --- | --- | ---: | ---: |
| 1366 × 768 | 1366 × 768 | 413,2 px | 752 px |
| 1920 × 1080 | 1920 × 1080 | 725,2 px | 1064 px |
| 760 × 700 | 760 × 700 | 281 px | 690 px |

Não houve overflow do documento nesses tamanhos. Refinamento abre sobre a área de trabalho para preservar altura útil. Não foi realizada auditoria completa com leitor de tela, nem teste de carga concorrente da API.

## Integridade e arquivos

Consulta Cypher somente de leitura confirmou 1.002 PortalInstrument, 2.002 PortalCause, 302 PortalEffect, 11 PortalUnit e 4.002 CAUSES, compatíveis com a base existente. Nenhuma operação de cadastro, seed ou migração foi executada na base principal nesta implementação. Testes de gravação usaram apenas o banco isolado.

Arquivos principais: Client/Pages/Matrix.razor (fluxo e comandos), Client/Components/VirtualMatrix.razor (interop e ciclo de vida), Client/wwwroot/matrix-grid.js (janela virtual), matrix.css e app.css (viewport e aparência); Shared/SimplePortalModels.cs (contratos), Application/MatrixProjection.cs e SimplePortalService.cs (filtros), Infrastructure/SimplePortalStore.cs (metadados e limites), Api/PortalEndpoints.cs (parâmetros), Tests/Program.cs (8 checks adicionais), Tests/Ui/matrix e scripts/test-matrix-ui.ps1 (fixture reproduzível).

Limitações: limites explícitos de consulta e zoom descritos no ADR 003; minimapa não incluído. Nenhum resultado de teste não executado foi considerado aprovado.
