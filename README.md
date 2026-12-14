# Portal de Instrumentação

Portal em Blazor WebAssembly, Fluent UI Blazor 5 e ASP.NET Core 10, com banco SQLite local. A versão Windows abre por `Portal.exe`, com .NET e interface incluídos, sem Docker, Java ou IIS. Procedimento: [executável Windows](docs/executavel-windows.md).

## Versão 1.0.1

Baixe o [pacote Windows com base limpa](https://github.com/fillipefagundes0-arch/Portal/releases/tag/v1.0.1), extraia em uma pasta nova e execute `Portal.exe`. No primeiro uso, defina a senha de `admin` na página **Criar administrador** aberta no navegador. Não copie a pasta `Dados` de outra instalação se quiser começar sem cadastros. O banco e os usuários anteriores não acompanham a distribuição.

O código-fonte fica neste repositório; os executáveis ficam nas Releases. [Histórico de versões](CHANGELOG.md).

## Três telas

- **Buscar**: pesquisa instrumentos por TAG, descrição, unidade ou equipamento.
- **Cadastrar**: salva os dados do instrumento e suas relações de causa e efeito em uma única tela. Abra um resultado da busca para editar.
- **Causa e efeito**: monta a tabela consultando as relações reais no banco. Cada ponto representa uma relação cadastrada. A tela só consulta após preencher unidade, equipamento ou TAG e clicar em Consultar. Filtros adicionais são combinados; a API também recusa consultas sem filtro.

No cadastro, os quatro níveis HH/H/L/LL são sugeridos a partir da variável e dos modificadores da TAG: PI → PAHH, LI → LAHH, TI → TAHH, FIT → FAHH, PZI → PZAHH, PDI → PDAHH, e assim por diante, com checkbox. Código e descrição são editáveis. Cada alarme tem sua própria lista de ações. Alarmes desabilitados preservam o preenchimento, mas não entram na matriz; alarmes habilitados também podem ser salvos sem ações.

A distribuição Windows padrão tem base limpa, sem pasta `Dados` nem cadastros existentes. Os 1002 instrumentos migrados permanecem somente na cópia de desenvolvimento, separada da distribuição limpa.

## TAGs e unidades

A TAG salva usa letras, um sublinhado e de 4 a 12 dígitos (ex.: PI_211001). Entrada com hífen ou sem separador é normalizada; formatos inválidos são recusados pela API. Alarmes também usam sublinhado. Códigos de ações continuam livres.

Cadastre primeiro as unidades em **Unidades** (código U-211 e nome). O instrumento seleciona uma unidade já existente. Os três primeiros dígitos da TAG sugerem U-211; o usuário pode escolher outra, e essa escolha é preservada ao editar. Se a unidade sugerida não existir, a tela avisa e permite cadastrar em outra aba e atualizar a lista sem perder o formulário. A API exige unidade cadastrada e preserva o vínculo no banco.

A geração usa a primeira letra e modificadores iniciais D/F/Q/K/X/Y/Z, seguida de A e HH/H/L/LL. Para variáveis definidas pelo usuário, a descrição é editável. É a convenção do projeto e não uma certificação de interpretação de qualquer TAG industrial. Referência de identificação de variáveis/modificadores: [documentação de instrumentação publicada pela ISA](https://www.isa.org/getmedia/e122051e-8c8c-48be-97ef-5d344c585771/Chapter7_ControlLoop-1.pdf).

## Executar

No pacote Windows, dê dois cliques em `Portal.exe`. Os dados ficam em `Dados` ao lado do executável. Sem banco existente, a janela solicita a criação da senha do usuário `admin`. Com dados migrados, use as contas anteriores.

Para desenvolvimento, requer apenas SDK .NET 10:

```powershell
./scripts/start-windows-local.ps1
```

Acesse http://127.0.0.1:5080/. O padrão atende somente o próprio computador; publicação para outros clientes usa HTTPS, conforme o procedimento. O login continua local; AD/LDAPS não foi implementado.

Para gerar o executável: `./scripts/publicar-windows.ps1 -Output artifacts/Portal-Windows-Novo`. Para incluir uma cópia consistente do banco, acrescente `-DataSource Dados` com o portal encerrado.

## Armazenamento da nova versão

SQLite: `Dados/portal.db`; anexos: `Dados/files`; chaves: `Dados/keys`. Gravações são transacionais, com validação de duplicidade e versão. Ações com a mesma identidade podem ser compartilhadas entre causas; descrições conflitantes são rejeitadas. A matriz usa os alarmes habilitados e as ações persistidas.

O Neo4j original, volume `instrumentportal_graph-data-v2`, e os arquivos de `InstrumentPortal.Api/App_Data_v2` foram preservados. A migração para SQLite só lê a origem. O relatório fica em `Dados/migracao.json`; as sessões não são migradas.

## Verificar

`dotnet run --project InstrumentPortal.Tests -- --sqlite` executa os testes de API em uma base SQLite temporária isolada, sem Docker. Inclui permissões, usuários, uploads, concorrência, rollback e matriz. O script `test-engineering.ps1` e os procedimentos Docker permanecem como fluxo histórico Neo4j, não como requisito da versão Windows.

A tabela documenta relações cadastradas; não representa estado real nem envia comandos a controladores.

## Carga de 1000 instrumentos de demonstração

Registro histórico da carga Neo4j, já incluída na cópia migrada. O utilitário abaixo não grava no SQLite.

Carga solicitada pelo usuário em 08/11/2026: `dotnet run --project tools/Portal.Seed/Portal.Seed.csproj`. Usa o Neo4j local em 7687 e as credenciais de `.env.local`. Cria 1000 instrumentos, 10 unidades livres a partir de U-301, 100 equipamentos, quatro alarmes sugeridos por instrumento (dois habilitados) e múltiplas ações por causa. Os nomes identificam os dados como DEMONSTRAÇÃO. Não modifica cadastros existentes. A gravação é uma transação única, com controle de conflitos; repetir a execução do mesmo lote não duplica instrumentos.

Após gravar, a ferramenta valida os 1000 registros pela paginação e pelas regras do cadastro e consulta as dez matrizes de unidade. O relatório fica em `artifacts/seed/demo-1000-report.json`. A carga inicial adicionou 1000 aos 2 instrumentos existentes, totalizando 1002. Consulte U-301, o equipamento C-30101 ou a TAG PI_301001 para explorar os exemplos.
