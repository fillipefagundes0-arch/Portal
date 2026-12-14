# Registro de validação — 6 de novembro de 2026

## Executado nesta estação

- SDK .NET 10.0.403; aplicação ASP.NET Core 10 / Blazor WASM; Fluent UI Blazor 5.0.1.
- Neo4j Community 5.26.32 real em Docker. Banco de integração separado, acessível somente por localhost:17687, com guarda que impede a limpeza de outro destino.
- 58 verificações de domínio e integração HTTP, com zero falhas. Abrangem hierarquia, ciclos, concorrência, referências, múltiplos alarmes, causas/efeitos, votação 2oo3, caminhos paralelos, habilitação, limites, snapshots, aprovação por três atores, auditoria, fotos, preservação de bytes, PDF/Excel, importação e permissões.
- Mutação deliberada da condição `count == 3` para `count != 3`: o teste de cardinalidade 2oo3 falhou. Regra restaurada; as dez verificações unitárias voltaram a passar.
- Publicação Release com otimização de assemblies concluída. A versão publicada foi servida localmente e aberta no navegador integrado, incluindo formulário técnico baseado em reflexão.
- Consulta NuGet de vulnerabilidades, incluindo dependências transitivas: nenhum pacote vulnerável apontado nas fontes consultadas.
- Detector Impeccable sem achados; a ferramenta não conseguiu inspecionar o stylesheet gerado da biblioteca Fluent, portanto seu resultado não substitui a verificação visual.

## Verificação programática da interface no navegador integrado

Login com a conta local; painel com filtros vazios; carga fictícia explícita; navegação de catálogo para instrumento; campos técnicos na publicação; consulta assíncrona das condições associadas; geração de matriz 3 × 3; detalhe da célula de pressão → parada com expressão `2oo3(PAHH-211101, TAHH-211102, LALL-211103)`; mapa com 15 nós e 29 relações; inspeção de layout desktop e viewport 390 × 844.

Problemas encontrados e corrigidos: parâmetros opcionais vazios enviados pela interface, acentuação corrompida em três componentes, argumentos de confirmação em ordem incorreta, seletores fragmentados causando sobreposição no layout e baixo contraste do link de conta no cabeçalho. A legenda de matriz cadastrada é agora carregada no servidor; agrupamentos mostram a TAG do instrumento.

Cinco verificações adicionais de regressão passaram pelo módulo `InstrumentPortal.Tests/Ui/portal-smoke.mjs`, executado no navegador integrado através de cua_repl com uma aba autenticada. Para repetir nesse ambiente, importe o módulo e execute `runPortalSmoke(tab)` com a demonstração carregada. O módulo não lê credenciais e não modifica dados. Ainda não há runner de navegador autônomo para CI. A suíte console pode ser repetida por `scripts/test-engineering.ps1`.

A API e o contêiner Neo4j principal foram reiniciados sem remoção de volumes; o instrumento fictício, as relações e a sessão permaneceram disponíveis. O teste de interface foi repetido depois desse reinício.

## Limitações e homologação pendente

Não foi realizada implantação em Windows Server/IIS, homologação TLS, carga concorrente, ensaio de recuperação de desastre, auditoria completa WCAG ou validação por engenheiro responsável. O Dockerfile é fornecido para construção; sua disponibilidade não comprova execução em todo ambiente de destino.

O fluxo de revisão congela matrizes. ChangeRequest é registrado como solicitação vinculada a essa revisão; não há módulo genérico separado de gestão de mudanças. A revisão de documentos anexados é um metadado, sem workflow independente de aprovação de arquivo. Exclusões de arquivo retêm original e histórico, mas a recuperação ainda é administrativa. Não há OIDC, antivírus integrado ou editor visual de circuitos lógicos; as entradas são editadas em formulário tipado.

Os dados TECAB são fictícios. Este software não comprova SIL, não certifica intertravamentos e não executa lógica de segurança.

## Simplificação da matriz — 06/11/2026

Interface revista a partir da imagem enviada pelo usuário: carregamento automático, matriz escura com linhas numeradas, cabeçalhos A/B/C, indicadores por tipo de relação, filtros e revisões recolhidos. Detalhes abrem ao selecionar uma célula. Build do cliente sem avisos ou erros; cinco verificações de interface repetidas com sucesso. Nenhuma regra de domínio ou dado técnico foi alterado nesta revisão visual.
