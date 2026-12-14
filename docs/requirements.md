# DESENVOLVIMENTO COMPLETO — PORTAL DE ENGENHARIA DE INSTRUMENTAÇÃO E CAUSA E EFEITO

## 1. OBJETIVO

Desenvolva uma aplicação web corporativa, moderna e funcional para gerenciamento de instrumentação industrial, equipamentos, alarmes, intertravamentos e matrizes de causa e efeito.

O principal diferencial será a utilização de um banco de dados orientado a grafos para representar e explorar os relacionamentos entre instrumentos, condições, funções lógicas, equipamentos e efeitos.

O portal deverá permitir responder perguntas como:

- Quais instrumentos estão associados ao compressor C-21101?
- Quais alarmes existem para determinado instrumento?
- Qual ação ocorre quando um alarme atua?
- Quais causas podem provocar o desligamento de um compressor?
- Quais equipamentos são afetados por uma condição?
- Quais funções dependem de um determinado instrumento?
- Quais causas participam de uma lógica 2oo3?
- Quais instrumentos fazem parte de uma determinada função instrumentada de segurança?
- Onde está localizado fisicamente determinado instrumento?
- Quais matrizes de causa e efeito possuem relações com determinado equipamento?

A aplicação deverá funcionar como uma plataforma de documentação técnica e engenharia.

Não implementar integração de escrita em PLCs, sistemas SIS ou SCADAs.

Não entregar apenas um protótipo. Desenvolver a solução completa, incluindo backend, frontend, banco, testes e documentação.

---

# 2. STACK TECNOLÓGICA OBRIGATÓRIA

Utilizar:

### Frontend
- .NET 10.
- Blazor WebAssembly.
- C#.
- Microsoft Fluent UI Blazor.
- CSS customizado apenas quando necessário.
- JavaScript Interop somente para bibliotecas sem equivalente Blazor adequado.

### Backend
- ASP.NET Core Web API.
- C#.
- Arquitetura modular.
- Injeção de dependências.
- Controllers ou Minimal APIs organizadas por domínio.
- DTOs tipados.
- Validação de entrada.
- OpenAPI/Swagger.

### Banco de dados
- Neo4j como banco principal e única base persistente de dados estruturados do portal.
- Driver oficial Neo4j.Driver para .NET.
- Cypher para consultas e relacionamentos.
- Transações para operações de escrita.
- Constraints e índices.
- Consultas parametrizadas.

Não utilizar Entity Framework, PostgreSQL, SQLite ou SQL Server como banco auxiliar para cadastros, usuários ou relacionamentos.

### Arquivos
- Fotografias e documentos armazenados fora do Neo4j.
- Metadados e relacionamentos armazenados no Neo4j.
- Implementar interface IFileStorageService.
- Primeira implementação com armazenamento local.
- Preparar arquitetura para futura migração ao MinIO/S3.

### Visualização de grafos
Escolher uma biblioteca de visualização compatível com Blazor WebAssembly, preferencialmente Cytoscape.js ou equivalente, integrada por JS Interop.

A visualização deve funcionar com os dados reais recuperados da API.

### Dependências
Utilizar versões estáveis, suportadas e compatíveis.

Consultar a documentação atual do Fluent UI Blazor antes de implementar os componentes. Não misturar APIs incompatíveis das versões 4 e 5.

---

# 3. ESTRUTURA DA SOLUÇÃO

Organizar o projeto em:

- InstrumentPortal.Client — Blazor WebAssembly.
- InstrumentPortal.Api — ASP.NET Core API.
- InstrumentPortal.Domain — modelos e regras de negócio.
- InstrumentPortal.Application — serviços e casos de uso.
- InstrumentPortal.Infrastructure — Neo4j, armazenamento e infraestrutura.
- InstrumentPortal.Shared — DTOs e contratos compartilhados.
- InstrumentPortal.Tests — testes automatizados.

Aplicar separação de responsabilidades.

Não colocar consultas Cypher diretamente nos componentes Razor.

A comunicação com o banco deve ocorrer exclusivamente pelo backend.

---

# 4. MODELAGEM DO BANCO DE GRAFOS

Modelar as entidades como nós do Neo4j.

Criar os seguintes tipos principais:

### Nós de organização
- Plant
- Unit
- System
- Equipment
- Subsystem

### Nós de instrumentação
- Instrument
- InstrumentType
- Signal
- AlarmCondition
- LogicCondition
- LogicGate
- Effect
- Interlock
- SafetyFunction

### Nós documentais
- Photo
- Document
- Revision
- Approval
- ChangeRequest

### Nós administrativos
- User
- Role
- AuditEvent

Criar relacionamentos explícitos como:

- (Plant)-[:CONTAINS_UNIT]->(Unit)
- (Unit)-[:CONTAINS_EQUIPMENT]->(Equipment)
- (Equipment)-[:HAS_CHILD]->(Equipment)
- (Equipment)-[:HAS_INSTRUMENT]->(Instrument)
- (Instrument)-[:HAS_SIGNAL]->(Signal)
- (Instrument)-[:HAS_CONDITION]->(AlarmCondition)
- (AlarmCondition)-[:INPUT_TO]->(LogicGate)
- (LogicGate)-[:OUTPUT_TO]->(Effect)
- (AlarmCondition)-[:CAUSES]->(Effect)
- (Effect)-[:ACTS_ON]->(Equipment)
- (Instrument)-[:HAS_PHOTO]->(Photo)
- (Instrument)-[:REFERENCED_BY]->(Document)
- (SafetyFunction)-[:USES_CONDITION]->(LogicCondition)
- (Revision)-[:REVISES]->(Document)

Esses nomes são um ponto de partida. Ajustar a modelagem para evitar duplicidade ou ambiguidade semântica.

### Regras fundamentais

- Todos os nós de negócio deverão possuir UUID.
- Preservar identificadores técnicos, como TAG.
- Implementar índices e constraints.
- Impedir relacionamento de um equipamento consigo mesmo.
- Impedir ciclos na hierarquia de equipamentos.
- Permitir que um instrumento tenha vários alarmes.
- Permitir que uma causa esteja relacionada a vários efeitos.
- Permitir que um efeito dependa de várias causas.
- Permitir relações entre equipamentos de unidades diferentes.
- Validar integridade dos relacionamentos antes das operações.

Os relacionamentos devem possuir propriedades quando necessário, incluindo descrição funcional, condições de atuação, prioridade, referência documental e estado de revisão.

Definir explicitamente as cardinalidades de cada relacionamento.

Criar scripts Cypher versionados, idempotentes e executáveis para inicialização, constraints, índices e evolução do esquema.

Não depender de recursos exclusivos da edição Enterprise sem necessidade.

---

# 5. CADASTRO DE UNIDADES

Criar uma página para gerenciar unidades industriais.

Campos:

- Código da unidade.
- Nome.
- Planta.
- Área.
- Descrição.
- Status.
- Observações.

Exemplo:

Unidade: U-211.

Ao abrir a unidade, apresentar:

- Equipamentos cadastrados.
- Instrumentos associados.
- Alarmes e condições.
- Matrizes disponíveis.
- Documentação.

Permitir visualização em tabela e hierarquia.

---

# 6. CADASTRO DE EQUIPAMENTOS

Criar cadastro de equipamentos.

Campos:

- TAG.
- Descrição.
- Unidade.
- Equipamento pai.
- Tipo de equipamento.
- Sistema.
- Localização.
- Fabricante.
- Modelo.
- Observações.

Exemplo:

Unidade: U-211.

Equipamento: C-21101.

Descrição: Compressor.

Um equipamento poderá possuir equipamentos filhos e múltiplos instrumentos.

Ao abrir um equipamento, apresentar todos os instrumentos, alarmes e efeitos relacionados.

---

# 7. CADASTRO DE INSTRUMENTOS

Criar página completa de gerenciamento de instrumentos.

### Identificação
- TAG.
- Nome.
- Descrição.
- Unidade.
- Equipamento pai.
- Sistema.
- Subsistema.
- Tipo de instrumento.
- Estado operacional.

### Características técnicas
- Fabricante.
- Modelo.
- Número de série.
- Variável medida.
- Range mínimo.
- Range máximo.
- Unidade de engenharia.
- Tipo de sinal.
- Estado normal.
- Condição de falha.

### Automação
- Sistema BPCS, SIS ou F&G.
- Controlador.
- Rack.
- Slot.
- Canal.
- Endereço de comunicação.
- TAG no PLC.
- TAG na IHM.

### Documentação
- Referência P&ID.
- Diagrama de malha.
- Folha de dados.
- Procedimentos.
- Observações.

Criar validações, busca por TAG, filtros e paginação.

Não preencher automaticamente informações técnicas desconhecidas com dados fictícios.

---

# 8. CADASTRO DE ALARMES E CONDIÇÕES

Cada instrumento poderá possuir múltiplas condições.

Exemplo ilustrativo:

Instrumento PIT-211101:

- PAH — Pressão alta.
- PAHH — Pressão muito alta.
- PAL — Pressão baixa.
- PALL — Pressão muito baixa.

Campos de cada condição:

- TAG.
- Descrição.
- Tipo.
- Classificação.
- Setpoint.
- Unidade de engenharia.
- Histerese.
- Temporização.
- Prioridade.
- Condição de ativação.
- Condição de normalização.
- Reset.
- Latch.
- Referência da lógica.
- Descrição funcional.
- Documentação.

Distinguir:

- Alarme operacional.
- Permissivo.
- Intertravamento.
- Trip.
- Condição de uma função instrumentada de segurança.

Não presumir que todo alarme produz um trip.

---

# 9. CADASTRO DE EFEITOS

Criar entidade Effect.

Campos:

- Código.
- Descrição.
- Equipamento alvo.
- Unidade.
- Tipo de efeito.
- Estado esperado.
- Condição de retorno.
- Reset.
- Temporização.
- Referência de lógica.
- Documentação.

Exemplos:

- Parar compressor.
- Fechar válvula.
- Bloquear partida.
- Abrir válvula.
- Gerar alarme.
- Executar shutdown.

Uma causa pode gerar múltiplos efeitos.

Um efeito pode estar associado a múltiplas causas.

Os efeitos deverão ser pesquisáveis independentemente de seus equipamentos.

---

# 10. MODELAGEM DAS CONDIÇÕES LÓGICAS

Implementar suporte a expressões lógicas estruturadas:

- AND.
- OR.
- NOT.
- 1oo2.
- 2oo3.
- NooM parametrizável.
- Temporizações.
- Condições de habilitação.
- Permissivos.
- Reset.
- Latch.

Representar a lógica com nós e relacionamentos adequados, incluindo ordem das entradas quando relevante.

Validar:

- Quantidade de entradas.
- Compatibilidade de operadores.
- Ciclos inválidos.
- Referências inexistentes.
- Dependências ambíguas.

A expressão deve ter representação visual e descrição textual.

Não implementar execução real ou controle do processo.

A documentação de condições não deve ser confundida com uma simulação ou validação da lógica real do controlador.

---

# 11. MATRIZ DE CAUSA E EFEITO

Desenvolver módulo principal do portal.

Permitir selecionar:

- Planta.
- Unidade.
- Equipamento.
- Sistema.
- Tipo de causa.
- Tipo de efeito.

Construir automaticamente a matriz a partir dos relacionamentos cadastrados no Neo4j.

### Estrutura visual

Linhas: causas.

Colunas: efeitos.

Células: relacionamentos entre causas e efeitos.

Utilizar uma legenda configurável e indicar relações condicionais ou compostas.

### Funcionalidades

- Rolagem horizontal.
- Cabeçalhos fixos.
- Pesquisa.
- Filtros.
- Agrupamento.
- Clique na célula.
- Detalhamento de causa.
- Detalhamento de efeito.
- Navegação para instrumento.
- Navegação para equipamento.
- Visualização de fotografias.
- Consulta da revisão documental.

Permitir editar os relacionamentos através de formulários específicos, respeitando as permissões.

Não permitir alteração silenciosa de matrizes já aprovadas.

### Exportação

- PDF.
- Excel.
- Impressão.
- Identificação da revisão.
- Data.
- Unidade.
- Equipamento.
- Legenda.

Implementar geração de arquivo pelo backend.

---

# 12. VISUALIZAÇÃO INTERATIVA DO GRAFO

Criar uma página chamada "Mapa de Dependências".

Esta será uma das principais funcionalidades do sistema.

O usuário poderá pesquisar um instrumento, alarme, equipamento ou efeito.

A interface deverá mostrar o grafo de relacionamentos.

### Nós visuais

Utilizar formas e cores diferentes para:

- Unidade.
- Equipamento.
- Instrumento.
- Condição.
- Operador lógico.
- Efeito.
- Função de segurança.

### Interações

- Zoom.
- Pan.
- Arrastar nós.
- Expandir conexões.
- Recolher conexões.
- Selecionar nó.
- Selecionar relacionamento.
- Mostrar propriedades.
- Abrir detalhes.
- Filtrar por tipo.
- Centralizar no elemento.
- Destacar caminho.
- Exportar imagem do grafo.

### Consulta de impacto

Criar dois modos principais:

**Causas:** mostrar todas as condições relacionadas a um determinado efeito.

**Consequências:** mostrar todos os possíveis efeitos relacionados a determinado instrumento ou condição.

O sistema deverá permitir navegar em vários níveis do grafo.

Implementar limites configuráveis de profundidade, quantidade de nós e paginação para evitar consultas excessivamente pesadas.

Não carregar o grafo completo da planta por padrão.

---

# 13. LOCALIZAÇÃO FÍSICA E FOTOGRAFIAS

Cada instrumento deverá possuir uma galeria de imagens.

Permitir:

- Upload múltiplo.
- Foto principal.
- Descrição.
- Data.
- Usuário responsável.
- Localização física.
- Identificação do painel.
- Visualização ampliada.
- Exclusão controlada.
- Histórico.

Criar recurso para marcar o instrumento sobre uma fotografia.

Exemplo:

O usuário abre uma fotografia da área e marca a posição do transmissor PIT-211101.

A anotação deverá permanecer vinculada ao instrumento.

Preservar o arquivo original e armazenar as anotações separadamente.

Permitir anexar também desenhos e documentos de localização.

Implementar validação de arquivos, controle de acesso e armazenamento seguro.

---

# 14. TELA DE DETALHES DO INSTRUMENTO

Criar páginas com layout Fluent UI Blazor.

Ao selecionar um instrumento, apresentar abas:

1. Visão Geral.
2. Alarmes.
3. Efeitos.
4. Mapa de Dependências.
5. Fotografias.
6. Documentos.
7. Histórico.

A visão geral deverá ter cartões com as informações principais.

Exibir links de navegação para unidade, equipamento e sistemas relacionados.

---

# 15. DASHBOARD

Criar uma página inicial moderna.

Indicadores:

- Total de unidades.
- Total de equipamentos.
- Total de instrumentos.
- Total de alarmes.
- Total de efeitos.
- Matrizes cadastradas.
- Instrumentos sem fotografia.
- Instrumentos sem documentação.
- Alterações pendentes de aprovação.

Adicionar filtros por unidade e sistema.

Criar visão resumida das últimas alterações documentais.

---

# 16. DESIGN E FLUENT UI BLAZOR

A identidade visual deverá seguir o padrão Microsoft Fluent Design.

Utilizar os componentes oficiais do Fluent UI Blazor para:

- Navegação.
- Botões.
- Formulários.
- Tabelas.
- Diálogos.
- Notificações.
- Abas.
- Seletores.
- Campos de pesquisa.
- Layout.

### Aparência

- Sidebar fixa e recolhível.
- Menu superior.
- Breadcrumbs.
- Layout limpo.
- Modo claro e escuro.
- Cores discretas.
- Ícones consistentes.
- Espaçamento confortável.
- Responsividade.

A interface deve transmitir a aparência de uma ferramenta de engenharia profissional.

A tabela de causa e efeito e o mapa de dependências deverão ter especial atenção à usabilidade.

Não substituir componentes Fluent por HTML básico quando houver componente oficial adequado.

---

# 17. AUTENTICAÇÃO E AUTORIZAÇÃO

Implementar autenticação segura, utilizando ASP.NET Core.

O backend deverá validar a autorização em todas as operações.

Perfis:

- Administrador.
- Engenheiro.
- Revisor.
- Aprovador.
- Consulta.

Persistir usuários, perfis e vínculos necessários no Neo4j.

Como não será utilizado banco relacional auxiliar, implementar autenticação própria segura sobre o Neo4j ou integrar um provedor OIDC compatível, documentando a escolha.

Para autenticação local:

- Armazenar somente hashes de senha seguros e salteados.
- Implementar proteção contra tentativas repetidas.
- Recuperação e alteração segura de senha.
- Gestão de sessões.
- Logout e revogação.
- Cookies seguros quando adotada autenticação por sessão.
- Proteção CSRF quando aplicável.
- Não armazenar segredos no WebAssembly.

Não expor credenciais Neo4j ao navegador.

---

# 18. CONTROLE DE REVISÕES E AUDITORIA

Todas as alterações técnicas deverão registrar:

- Usuário.
- Data e hora.
- Entidade afetada.
- Alteração efetuada.
- Valor anterior.
- Valor novo.
- Justificativa.

Criar fluxo de aprovação:

Rascunho → Em revisão → Aprovado → Obsoleto.

Manter versões imutáveis de matrizes publicadas, incluindo os relacionamentos e dados técnicos efetivamente utilizados na publicação.

A estrutura deverá evitar que mudanças no grafo atual alterem a interpretação histórica de uma revisão aprovada.

Implementar comparação de revisões.

Utilizar nós de revisão, snapshots versionados ou outra abordagem de versionamento de grafo tecnicamente consistente.

---

# 19. IMPORTAÇÃO E EXPORTAÇÃO

Criar funcionalidade de importação Excel e CSV.

Importar:

- Unidades.
- Equipamentos.
- Instrumentos.
- Alarmes.
- Efeitos.
- Relacionamentos de causa e efeito.

Validar referências antes de criar relacionamentos.

Identificar duplicidades.

Permitir pré-visualizar a importação.

Registrar erros por linha.

Evitar criação de nós órfãos ou relacionamentos inválidos.

---

# 20. PERFORMANCE E QUALIDADE

Implementar:

- Índices Neo4j.
- Constraints.
- Consultas Cypher parametrizadas.
- Transações.
- Paginação.
- Cache quando justificável.
- Cancelamento de consultas.
- Limites de expansão do grafo.
- Logs estruturados.
- Health checks.
- Tratamento global de erros.

Usar driver Neo4j com ciclo de vida adequado no ASP.NET Core e sessões gerenciadas por operação.

Evitar consultas que retornem indiscriminadamente todos os nós e relacionamentos.

---

# 21. INSTALAÇÃO NO WINDOWS SERVER

A primeira implantação deverá funcionar em Windows Server.

Criar:

- Configuração da API.
- Configuração do Blazor WebAssembly.
- Procedimento de instalação do Neo4j.
- Configuração do armazenamento de arquivos.
- Scripts PowerShell de inicialização.
- Scripts de verificação de dependências.
- Documentação de publicação em IIS ou alternativa adequada.

Criar também Docker Compose para desenvolvimento e futura implantação em containers.

Definir versões explícitas e compatíveis dos serviços.

Usar variáveis de ambiente para senhas e parâmetros sensíveis.

Garantir persistência dos volumes do Neo4j.

Documentar backup e restauração do grafo, fotografias e documentos.

---

# 22. TESTES AUTOMATIZADOS

Implementar testes unitários, de integração e de interface.

Testar:

1. Cadastro de unidade.
2. Cadastro de equipamento.
3. Hierarquia de equipamento pai.
4. Cadastro de instrumento.
5. Instrumento com vários alarmes.
6. Uma causa com vários efeitos.
7. Um efeito com várias causas.
8. Expressões AND/OR.
9. Votação 2oo3.
10. Geração da matriz.
11. Visualização de dependências.
12. Consulta de impacto.
13. Upload de fotografias.
14. Anotação de localização.
15. Exportação de PDF.
16. Exportação de Excel.
17. Controle de permissões.
18. Auditoria.
19. Aprovação e versionamento.
20. Persistência após reinicialização.

Executar testes reais de integração contra uma instância Neo4j isolada.

Não considerar mocks como substitutos de testes de integração.

---

# 23. DADOS PARA DEMONSTRAÇÃO

Criar dados fictícios de demonstração:

Planta: TECAB.

Unidade: U-211.

Equipamento: C-21101.

Instrumentos fictícios:

- PIT-211101.
- TIT-211102.
- LIT-211103.

Condições ilustrativas:

- PAHH-211101.
- TAHH-211102.
- LALL-211103.

Efeitos fictícios:

- Parar compressor.
- Fechar válvula de bloqueio.
- Gerar alarme na IHM.

Criar os relacionamentos necessários para testar a matriz de causa e efeito.

Identificar todos os dados de demonstração como fictícios, sem validade operacional.

---

# 24. CRITÉRIOS DE ACEITE

O sistema somente estará funcional quando permitir:

- Cadastrar uma unidade.
- Cadastrar um equipamento pai.
- Cadastrar instrumentos.
- Associar instrumentos a equipamentos.
- Cadastrar alarmes.
- Descrever as condições de atuação.
- Relacionar causas a efeitos.
- Representar lógicas compostas.
- Gerar uma matriz automaticamente.
- Navegar pelo grafo.
- Descobrir causas de um efeito.
- Descobrir consequências de uma condição.
- Adicionar fotografias.
- Marcar a posição de um instrumento na fotografia.
- Exportar relatórios.
- Gerenciar revisões.
- Autenticar usuários.
- Reiniciar os serviços sem perda de dados.

---

# 25. INSTRUÇÕES FINAIS AO CODEX

1. Primeiro, verifique o ambiente e as versões disponíveis do .NET, Neo4j e Fluent UI Blazor.
2. Planeje a arquitetura e o modelo de grafo.
3. Crie a solution e os projetos C#.
4. Implemente a infraestrutura Neo4j e os scripts de inicialização.
5. Desenvolva a API.
6. Desenvolva a interface Blazor WebAssembly usando Fluent UI Blazor.
7. Implemente os cadastros e relacionamentos.
8. Implemente a matriz de causa e efeito.
9. Implemente a visualização interativa do grafo.
10. Implemente fotografias, documentos, auditoria e revisões.
11. Implemente testes e documentação.
12. Execute build, testes e validações no ambiente disponível.
13. Corrija todos os erros encontrados.
14. Documente claramente o que foi validado e eventuais limitações.

Não realizar alterações desnecessárias em projetos existentes.

Não afirmar que a aplicação está pronta sem validar suas principais funcionalidades.

Priorizar código organizado, tipado, seguro e de fácil manutenção.

**Resultado esperado: uma aplicação web funcional, com Neo4j, Blazor WebAssembly e Fluent UI Blazor, capaz de gerenciar instrumentação industrial e produzir matrizes de causa e efeito a partir de relacionamentos em grafo.**