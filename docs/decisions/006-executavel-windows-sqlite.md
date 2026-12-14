# ADR 006 — Executável Windows com SQLite

Status: implementado; homologação no Windows Server 2019 de destino pendente.

Data: 14/12/2026.

O usuário substituiu o requisito de implantação Docker por abrir o sistema no Windows sem instalar dependências separadas. Esta decisão substitui o procedimento Docker da ADR 005 como implantação padrão e a dependência operacional do Neo4j descrita na ADR 002. A exigência histórica de não usar SQLite no documento original de requisitos é substituída pelo novo escopo de distribuição Windows.

SQLite passa a armazenar instrumentos, catálogos, usuários, sessões, auditoria e metadados de anexos em `Dados/portal.db`. Os contratos e regras de aplicação existentes são preservados. Escritas usam BEGIN IMMEDIATE antes das verificações de versão/duplicidade; leituras são transações query_only. Uma tabela de objetos JSON com chaves únicas mantém o formato dos contratos atuais. Busca e projeção de matriz carregam os instrumentos; o volume atual de 1002 registros foi validado, mas bases muito maiores poderão exigir consultas/indexação adicionais.

O acesso de segurança foi separado do contrato legado de grafo. Neo4j permanece como provedor opcional para migração e testes históricos, sem precisar de servidor Neo4j no executável. Os metadados de ações legadas são preservados separadamente para manter as matrizes exatamente iguais, inclusive campos de equipamento originalmente vazios. Os relacionamentos ativos da matriz são derivados dos alarmes habilitados dos registros.

`Portal.Windows` gera um lançador autossuficiente que incorpora o pacote do servidor também autossuficiente, com seus arquivos Blazor e bibliotecas nativas. Ele extrai os componentes para cache privado do usuário, mantém um bloqueio do diretório de dados e executa a API como processo filho. Esse arranjo evita depender de conteúdo estático externo ou de .NET instalado. O banco permanece fora do executável para sobreviver a atualizações. O destino de dados padrão é `Dados` ao lado do executável, independente do diretório de trabalho.

Na versão 1.0.1, o primeiro uso sem usuários abre a criação de `admin` no navegador. O lançador fornece um token aleatório por execução, passado ao servidor por ambiente e ao navegador no fragmento do link, sem enviá-lo na URL das requisições. O cadastro exige loopback, antiforgery e esse token; a contagem de usuários e a criação ocorrem na mesma transação e o token é invalidado após o sucesso. O fragmento permanece até a conclusão para suportar atualizar a página. A senha não é persistida em texto simples. Execução direta da API e configurações HTTPS preservam a criação interativa/configurada anterior. O lançador recusa porta ocupada e só abre o navegador se a resposta de readiness contém o identificador aleatório da própria instância.

A configuração padrão usa HTTP apenas no loopback. Tanto URLs quanto endpoints Kestrel são verificados; para rede em produção exige-se HTTPS. Nenhum firewall, serviço Windows, configuração do AD ou rede do host é alterado automaticamente. A integração AD continua fora desta entrega.

A migração lê o Neo4j e grava em diretório novo, sem modificar ou excluir a origem. Preserva cadastros, contas, hashes de senha, auditoria, anexos existentes e metadados de matriz. Sessões antigas não são copiadas. A base migrada possui 1002 instrumentos, 4 usuários, 11 unidades, 1 equipamento, 307 metadados de ação e 3 opções personalizadas. As 11 matrizes de unidade foram comparadas com a origem e conferem. Payloads históricos e relatório são guardados na pasta de dados.

Verificação: 184 checks no SQLite isolado, incluindo usuários/perfis, uploads, matriz, rollback, leituras sem escrita, concorrência, persistência por reabertura e rejeição de endpoint HTTP externo. Revisão independente sem achados Required/Critical pendentes. Publicação confere .NET e ASP.NET Core 10.0.16 no pacote; atualização necessária devido ao aviso de segurança do runtime anterior. O executável foi iniciado com DOTNET_ROOT apontando a caminho inexistente e serviu a interface em Production com SQLite. A instalação em Windows limpo/Server 2019 de destino ainda deve ser ensaiada.

Backups e atualizações usam o procedimento em `docs/executavel-windows.md`. O pacote Docker anterior fica como histórico; não é apagado nem necessário para a nova versão.
