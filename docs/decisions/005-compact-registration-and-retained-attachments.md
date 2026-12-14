# ADR 005 — Cadastro compacto com compatibilidade e vínculos incrementais

Data: 08/11/2026. Estado: implementado.

O cadastro passou a ter quatro abas e componentes por domínio (alarmes/ações, documentos, planejamento, cadastro rápido). Manter os painéis montados conserva o estado; os corpos dos alarmes são carregados na primeira expansão e preservados depois. O editor de ação usa cópia local com Aplicar/Cancelar para não escrever alterações parciais no alarme.

Preservamos o payload JSON existente no PortalInstrument e acrescentamos Documents/Planning e IDs estáveis. SetPoint textual e campos antigos continuam compatíveis. Documentos históricos incompletos não recebem obrigatoriedades retroativas sem oportunidade de complementação. Sua origem é validada no servidor. Novos documentos exigem número e tipo.

O grafo deixou de apagar e recriar todos os alarmes a cada save. GraphId é atribuído pelo servidor a partir do registro anterior, preservando causas e relações mantidas, inclusive ao renomear alarme persistido. Removemos apenas causas/arestas que saíram do cadastro e efeitos anteriores que ficaram órfãos. Mantemos transação, bloqueio e controle de versão.

Anexos reutilizam IFileStorageService e IImageInspector. Metadados ficam em PortalAttachment no banco configurado; arquivos fora da pasta pública, endpoints autenticados e CSRF nos uploads. Remover referências nunca exclui bytes. Não foi implementada política automática de coleta de uploads órfãos; ela exige decisão futura de retenção e recuperação.

Validação, resultados e limitações: ../registration-modernization-2026-11-08.md.
