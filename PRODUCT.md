# Portal de Instrumentação — escopo atual

Em 08/11/2026 o usuário pediu recomeçar com apenas três telas: busca inicial, cadastro e tabelas de causa e efeito montadas pelo banco. Manter Blazor WASM e Fluent UI. A complexidade anterior foi removida da navegação e das rotas de produto.

Cadastro reúne TAG, descrição, unidade, equipamento e linhas de causa → ação. A busca abre o mesmo cadastro para edição. A matriz é derivada dos alarmes e ações persistidos no SQLite.

Em 14/12/2026 o usuário substituiu a implantação Docker/Neo4j por um executável Windows com dependências incluídas. SQLite é o armazenamento padrão. A base existente foi migrada sem apagar a origem, incluindo os dados de demonstração já cadastrados. A aplicação continua web e abre no navegador; o executável hospeda o servidor local. Perfis e login local permanecem; AD ainda não integrado.
