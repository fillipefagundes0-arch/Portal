# Histórico de versões

## 1.0.1 — 14/12/2026

- Criação do administrador inicial no navegador para a base limpa do executável Windows.
- Cadastro inicial limitado ao loopback, protegido por link temporário e CSRF, fechado após a primeira conta.
- Verificação de porta ocupada e identidade da instância para impedir abertura de outra instalação no navegador.
- 195 checks API/SQLite aprovados, incluindo regressões de primeiro acesso, concorrência, login e reinício.

## 1.0.0 — 14/12/2026

- Distribuição Windows x64 em executável com .NET/ASP.NET Core 10.0.16 e SQLite incluídos.
- Pacote com base limpa, sem contas anteriores, demonstrações, anexos ou bancos existentes.
- Criação interativa da senha do administrador no primeiro uso; senhas persistidas como hash com salt.
- Busca e cadastro de instrumentos, alarmes, ações, unidades, equipamentos e documentos.
- Matriz de causa e efeito derivada dos alarmes habilitados e suas ações persistidas.
- Gestão de usuários e perfis, controle de versão nas gravações e auditoria.
- Documentos, fotografias e dados de apoio ao planejamento.
- Migração opcional do Neo4j para SQLite, preservando a origem. Dados migrados não fazem parte do pacote publicado.

Verificação: 184 checks em SQLite isolado; teste do executável em produção, primeiro acesso, autenticação, gravação e persistência após reinício.

Limites conhecidos: configuração padrão restrita ao próprio computador; acesso pela rede exige HTTPS. Integração AD/LDAPS não implementada. Executável sem assinatura digital de publicador. Homologação no Windows Server 2019 de destino pendente.
