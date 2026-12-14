# ADR 003 — Navegação da matriz com virtualização em dois eixos

Status: implementado.

A tabela anterior criava causas × efeitos em elementos Blazor e procurava relações para cada célula. Consultas grandes aumentavam o DOM, o custo de renderização e a página inteira. Mantemos Blazor WebAssembly e Fluent UI para filtros, comandos, estado e detalhes. Um componente isolado importa um módulo JavaScript sem dependências para janela visível, eventos de scroll, ResizeObserver, foco e posicionamento dos elementos nativos da grade. Blazor recebe somente seleção; não recebe cada movimento do ponteiro ou scroll. O componente limpa eventos e observadores ao sair da página.

A API continua retornando listas esparsas de causas, efeitos e relações reais. Identificadores de causa e código de efeito determinam a seleção; um Set indexa relações. As células visíveis são reutilizadas, com pequena margem de pré-renderização. Cabeçalhos opacos usam a mesma geometria calculada da grade. Zoom muda dimensões reais, sem transformações CSS. Abrir ou fechar detalhes não reenvia dados ao componente e mantém scroll. O modo expandido é estado Blazor, com saída por Esc, sem permissão de fullscreen do navegador.

GET /api/matrix aceita filtros opcionais cause, effect, relatedCauses, relatedEffects e relatedCells, além de unit/equipment/tag. Pelo menos um filtro de escopo original continua obrigatório. A projeção é aplicada no servidor antes da resposta, sem modificar a entrada. Os filtros de escopo permanecem na consulta Cypher; filtros textuais adicionais são projeção em memória. Metadados de unidade e equipamento acompanham a causa para evitar uma nova consulta ao selecionar.

Limites explícitos: até 1.000 causas, 1.000 efeitos e 20.000 linhas de relações por consulta. Ao exceder, a API pede escopo mais específico; não trunca silenciosamente. Zoom entre 50 e 150%, com fonte mínima de 10 px. Ajustar à largura respeita esses limites. Não incluímos minimapa: os dois eixos nativos, atalhos e indicadores atendem à navegação sem adicionar outra superfície de interação. Um minimapa futuro deve ser um componente separado, consumindo os mesmos dados esparsos.

A consulta não executa comandos, não grava cadastros nem atribui significado de segurança a células vazias. Nenhuma migração ou alteração de schema é necessária. Tests/Ui/matrix usa dados exclusivamente em memória e o mesmo módulo/CSS da produção; a fixture não é publicada em wwwroot do portal.
