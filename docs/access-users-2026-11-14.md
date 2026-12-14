# Gestão de acesso — 14/11/2026

Consulta: menu e rotas limitados a busca, detalhes do instrumento e matriz. Rotas administrativas não renderizam seu conteúdo para esse perfil. A API preserva a autorização das operações de escrita.

Administrador: edição de nome, perfil e status, e exclusão com confirmação na interface. POST /api/users/update e POST /api/users/{id}/delete exigem administrador e CSRF. Alterações revogam sessões do usuário. Exclusão remove a conta, preserva auditoria e registros de engenharia. Bloqueadas exclusão da própria conta e perda do próprio acesso administrativo.

Primeiro acesso: o layout renderiza somente a janela modal de troca obrigatória de senha e Sair. Escape e URL direta não liberam navegação. A API continua bloqueando dados antes da troca. Nova senha deve ser diferente da atual e atender à política existente. Após a troca, todas as sessões são encerradas e o usuário deve entrar novamente.

Validação: 179 verificações com Neo4j isolado. Conferência visual da navegação Consulta, bloqueio por URL, janela obrigatória em /account e /matrix, e diálogo administrativo de edição. Nenhuma senha ou conta de produção foi alterada durante a verificação. Resultados em artifacts/access-users-results.txt e capturas em artifacts/access-users/.
