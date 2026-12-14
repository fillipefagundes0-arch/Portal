# ADR 002 — Grafo persistente e revisões documentais

Status: implementado.

O portal usa Blazor WebAssembly e Fluent UI Blazor 5, com uma API ASP.NET Core 10 na mesma origem. Domain contém invariantes, Application orquestra casos de uso e Infrastructure implementa Neo4j, armazenamento e relatórios. Shared contém contratos sem credenciais. A solução ativa possui sete projetos InstrumentPortal.

Neo4j é o único armazenamento estruturado. Campos técnicos tipados são serializados no payload do nó; identificadores, escopo, tipo, código e versão são também propriedades indexadas. As relações são arestas reais, com UUID e metadados. Os usuários, perfis, sessões, eventos e revisões também ficam no grafo. Binários e chaves criptográficas ficam fora da pasta pública.

Uma transação de escrita valida referências, cardinalidades, ausência de ciclos e versão otimista; salva dados, relações derivadas e auditoria atomicamente. Um bloqueio global serializa escritas para impedir corrida entre validação e atualização. Isso privilegia integridade sobre throughput e deve ser reavaliado com medidas reais de concorrência.

Instrumento pertence a uma unidade e a um equipamento; equipamento pode ter um pai da mesma unidade sem ciclos. Condição referencia instrumento; efeito referencia equipamento alvo. Portas lógicas têm entradas distintas e cardinalidade compatível com o operador. INPUT_TO, OUTPUT_TO e CAUSES formam as dependências; ENABLED_BY é interpretada no sentido da condição habilitadora para a lógica. RESET_BY é documentação de reset e não implica consequência causal. Relações de associação e hierarquia são geradas pelo serviço e não editadas manualmente.

Uma revisão congela os dados e relações da matriz ao ser criada. Ela segue Draft → InReview → Approved → Obsolete. Autor, revisor e aprovador precisam ser pessoas distintas, inclusive para administradores. Uma alteração no grafo atual não muda o snapshot. Aprovação é documental: o portal não executa lógica, não simula segurança e não envia comandos a PLC/SIS/SCADA.

Autenticação local usa PBKDF2 SHA-256 com sal aleatório, bloqueio por tentativas, recuperação com token de uso único e sessões revogáveis. O navegador recebe apenas cookie HttpOnly e token CSRF. Nenhuma senha de Neo4j é incluída no WASM. OIDC e execução de lógica de processo estão fora desta implementação.
