# ADR 004 — Equipamento afetado, tipo e ação

Status: implementado.

Cada ação de alarme passa a conter equipamento afetado (PortalAction.Code, propriedade mantida por compatibilidade), descrição, ActionType e Operation. As listas iniciais são Intertravamento/Impedimento e Abrir/Fechar/Partir/Parar. Opções adicionais ficam em PortalActionOption no Neo4j, com categoria type/action e chave sem distinção de maiúsculas. As opções iniciais são combinadas na leitura, sem seed ou alteração dos instrumentos existentes.

GET /api/action-catalog retorna as listas. POST exige autenticação, CSRF e permissão Engineer, valida categoria/nome, impede duplicidades sob o bloqueio transacional existente e limita o catálogo a 1.000 opções personalizadas. O fluxo está em /cadastro/acoes?tipo=type ou action, acessível no menu Cadastrar / editar e em atalhos do formulário. Outra aba e Atualizar listas preservam o formulário em andamento. Esta entrega acrescenta opções; não oferece exclusão ou renomeação de opções já utilizadas.

Uma identidade baseada na tupla serializada [equipamento, tipo, ação], codificada em Base64 com prefixo action:, distingue Abrir/Fechar ou tipos diferentes para o mesmo equipamento. O identificador é interno e não substitui o nome apresentado. Neo4j guarda os três campos no efeito, além da descrição; a matriz expõe esses metadados e usa a identidade para relacionar células, exibindo equipamento/tipo/ação legíveis. Busca por efeito inclui os novos campos. Mesma tupla exige descrição consistente, preservando o comportamento de efeitos compartilhados.

Cadastros antigos sem tipo/ação permanecem com sua identidade original, legíveis e sem classificação presumida. A API mantém compatibilidade com ações legadas quando os dois campos estão vazios. Ao classificar, ambos devem estar preenchidos com opções do catálogo; os seletores do formulário exigem preenchimento. A conversão para o novo identificador ocorre apenas quando o usuário salva a classificação. Nenhum registro principal foi atualizado automaticamente.

Validação: build completo sem avisos/erros e 77 checks no Neo4j isolado. Incluem opções iniciais/customizadas, duplicidade por caixa, categorias inválidas, persistência dos novos campos, três ações distintas sobre o mesmo equipamento, metadados e filtro da matriz, rejeição de opção não cadastrada, campos incompletos e duplicidade da tupla sem modificar a versão salva. Dez cenários de UI da matriz repetidos com metadados: quatro tamanhos até 500 × 300, três zooms e três densidades, sem erros de console.

### Verificação do fluxo de catálogo na mesma aba

O navegador integrado pode abrir o destino target=_blank na aba atual. RegistrationDraft conserva o formulário somente em memória durante a ida ao catálogo, associa-o ao usuário e à rota do instrumento, e o consome ao retornar. A tela de catálogo oferece Voltar ao instrumento quando há rascunho. Logout limpa esse estado. Recarregar a página descarta o rascunho; não há gravação automática no banco ou armazenamento persistente do navegador.

Teste visual executado: preencher Impedimento com uma marca temporária, abrir Cadastrar ação, conferir quatro opções iniciais e Voltar ao instrumento, retornar e confirmar o mesmo valor. Recarregar descartou a marca, sem salvar o instrumento. Seletores de Tipo de ação e Ação mostraram as opções iniciais pedidas. Houve falha de cache de um arquivo WASM durante recompilações; após regenerar os arquivos com novos identificadores, o portal carregou normalmente. Não foi desabilitada a verificação de integridade.
