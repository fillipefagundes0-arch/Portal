# Interface atual

Modo Operate. Navegação: Buscar, Cadastrar / editar, Causa e efeito. Barra lateral esquerda fixa com as opções; sem dashboard, mapa, revisão ou cadastros auxiliares.

Segoe UI, fundo claro, controles Fluent UI Blazor 5. Formulários curtos e rótulos em português. Alarmes sugeridos para variáveis de processo e seus modificadores, incluindo Z, cada um com checkbox, código e descrição editáveis e lista de ações independente. Habilitar sem apagar o preenchimento quando desabilitado. Tabela de causa e efeito em superfície escura com causas nas linhas e ações nas colunas, ponto para relação e traço para ausência. Toda tabela vem do Neo4j; não mostrar dados fictícios.

Estados de carregamento, erro, vazio, confirmação de salvamento, foco visível e adaptação móvel obrigatórios. TAGs usam sublinhado; unidades são selecionadas em lista cadastrada, com sugestão pelos três primeiros dígitos e substituição manual permitida.

A área Cadastrar / editar reúne dropdowns Fluent de Instrumentos e Unidades, com Cadastrar e Editar. Localização física é somente um campo de texto opcional no instrumento, sem cadastro separado. A busca principal abre Detalhes, com dados completos, alarmes habilitados/desabilitados e todas as ações configuradas. A busca de edição continua no menu de cadastros. Campos opcionais vazios aparecem como Não informado.


O campo Impedimento do instrumento foi retirado do formulário. Cada alarme habilitado exige SET-POINT com valor e unidade de medida; campo desabilitado acompanha alarme não utilizado. Valores também aparecem nos detalhes. Nenhum valor real é presumido para cadastros antigos.

Cada ação de alarme possui Equipamento afetado, Tipo de ação, Ação e Descrição da ação, organizados em duas colunas e empilhados em telas pequenas. Tipos e ações são listas de catálogo, ampliáveis em Cadastrar / editar; atalhos em outra aba e Atualizar listas preservam o formulário. Detalhes e matriz mostram os três campos sem expor identificadores internos.

Equipamentos é um dropdown de Cadastrar / editar com Cadastrar e Editar. Cadastro: TAG/código, descrição e unidade. Instrumento mantém seletor opcional filtrado por unidade; ações selecionam equipamentos afetados do catálogo. Atalhos Cadastrar equipamento, Atualizar equipamentos e retorno com rascunho preservado. Valores legados aparecem sem criar equipamentos automaticamente.

Apoio ao Planejamento agrupa Documento (número), Tipo de documento e Localização física. Tipos de documento são cadastráveis pelo menu e por atalho no formulário, com atualização da lista e retorno preservando o rascunho. A seção também aparece em Detalhes. O tipo de ação Impedimento nos alarmes permanece independente.


## Cadastro moderno (08/11/2026)
Quatro abas, cabeçalho fixo no desktop, alarmes recolhíveis e ações em tabela por alarme. Operação conserva estado entre abas e expansões. Documentação múltipla e planejamento com avaliações explícitas. Ferramentas e cadastro rápido em diálogo. Em celular, navegação horizontal compacta apenas no cadastro; cores, Fluent UI e demais páginas preservados. Evidências e limitações em docs/registration-modernization-2026-11-08.md.

## Ficha técnica de consulta (08/11/2026)
Detalhes em quatro abas, cabeçalho e navegação fixos, FluentAccordion para alarmes, filtros locais e tabelas compactas. Documentação com datas ausentes explícitas e prévia em diálogo. Planejamento em Localização, Preparação e Execução. Consulta não escreve no grafo e não altera regras da matriz. Layout usa tokens Fluent e amplia a navegação compacta móvel somente para esta superfície. Testes e limites: docs/instrument-details-2026-11-08.md.

Identidade visual: inspiração Petrobras, modo Operate. Verde #006B3F em cabeçalho e ações, amarelo #FFCC00 apenas como assinatura no cabeçalho; superfícies claras e texto verde escuro. Sem logotipo ou alegação de vínculo institucional. Tokens Fluent centralizados em brand.css. Navegação móvel horizontal com quebra de linha; cores semânticas da matriz preservadas.

Troca obrigatória de senha: diálogo central com título único, conta identificada, três campos empilhados, política junto à nova senha, opção Mostrar senhas, ação primária Salvar senha e ir para o login e saída secundária. Mantém bloqueio de navegação e encerramento de sessões. Validação local antecipa regras existentes da API.
