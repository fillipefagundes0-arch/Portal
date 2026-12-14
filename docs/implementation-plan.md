# Plano de implementação e validação

Requisitos de referência: [requirements.md](requirements.md).

- [x] Sete projetos, contratos tipados e regras de domínio.
- [x] Neo4j real, esquema idempotente, transações, integridade e limites.
- [x] Autenticação, sessões revogáveis, perfis, CSRF e auditoria.
- [x] Unidades, equipamentos, instrumentos, condições, efeitos e lógica.
- [x] Matriz automática, revisões imutáveis, comparação e aprovação.
- [x] Grafo interativo e consultas de impacto.
- [x] Fotografias, documentos, anotações e armazenamento externo.
- [x] Importação CSV/Excel com prévia e erros; exportação PDF/Excel.
- [x] Dashboard e interface Fluent completa.
- [x] Demonstração explicitamente fictícia.
- [x] Testes de domínio, integração Neo4j isolada e interface.
- [x] Docker Compose, Dockerfile e procedimentos documentados para Windows/IIS e backup/restauração.
- [ ] Homologar implantação IIS, TLS e restauração no servidor de destino.
- [x] Build, publicação, revisão e relatório de validação.

A versão anterior permanece disponível durante a implementação. Seu banco local não será convertido ou descartado silenciosamente. A nova aplicação utilizará apenas Neo4j para dados estruturados.

Limites e diferenças em relação ao escopo integral estão registrados em [validation.md](validation.md), incluindo workflow independente de documentos, gestão genérica de mudanças e runner de UI em CI.
