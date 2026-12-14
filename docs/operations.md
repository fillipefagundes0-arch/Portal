# Operação e implantação

> Documento histórico da implantação Neo4j. Desde 14/12/2026, a implantação padrão é o [executável Windows com SQLite](executavel-windows.md). Docker, IIS e Neo4j não são requisitos da versão portátil. As instruções abaixo são mantidas para operar a origem antiga e consultar seus backups.

## Desenvolvimento Windows

Requer Git, SDK .NET 10 e Docker Desktop com contêineres Linux. O SDK usado nesta máquina está em `%LOCALAPPDATA%\Microsoft\dotnet`.

1. Execute `./scripts/setup-development.ps1`. O script cria `.env.local` apenas se ausente, com senhas aleatórias, restaura pacotes e inicia Neo4j Community 5.26.32.
2. Execute `./scripts/start-engineering.ps1` e abra http://127.0.0.1:5080/.
3. Entre com `admin` e o valor `PORTAL_ADMIN_PASSWORD` do arquivo local. A senha só inicializa um banco sem usuários; editar o arquivo não redefine uma conta existente.
4. A carga fictícia é uma ação explícita no painel. Ela não fornece setpoints nem comprova lógica operacional.

O banco principal usa volume `instrumentportal_graph-data`, Bolt local 7687. O banco descartável de testes usa 17687 e tmpfs. `scripts/test-engineering.ps1` apaga **somente o banco de testes**. Não reutilize essa instância para dados reais.

`/health/live` indica processo ativo; `/health/ready` verifica Neo4j. A API e o WASM compartilham origem. `/swagger` consulta o documento autenticado `/openapi/v1.json`.

## Produção em Windows Server / IIS

Instale o Hosting Bundle ASP.NET Core 10 oficial e o módulo ASP.NET Core para IIS. Configure Neo4j Community 5.26 LTS como serviço separado ou em VM Linux suportada, com disco persistente. A conta do serviço da API precisa de leitura da publicação e modificação apenas no diretório de dados. Não exponha Bolt nem Neo4j Browser à Internet.

Publique com `dotnet publish InstrumentPortal.Api -c Release -o artifacts/publish`. A publicação gera `web.config`. Crie um site IIS com pool sem código gerenciado, identidade dedicada e HTTPS com certificado válido. Configure no processo: `Neo4j__Uri`, `Neo4j__User`, `Neo4j__Password`, `Neo4j__Database=neo4j`, `DataPath` absoluto fora da pasta pública e `ASPNETCORE_ENVIRONMENT=Production`. Na primeira inicialização apenas, forneça `Bootstrap__Login` e `Bootstrap__Password`; depois remova esses dois valores da configuração de implantação.

A autenticação é local na aplicação, com cookie Secure/HttpOnly/SameSite Strict, CSRF, sessões no Neo4j e senhas PBKDF2. Não habilite autenticação Windows no IIS para substituir esse fluxo. Em Windows as chaves de cookies são protegidas com DPAPI; preserve a identidade do serviço e o diretório `keys`. A troca de identidade pode exigir novo login de todos os usuários. OIDC e múltiplos servidores com chave compartilhada não foram implementados.

O Dockerfile permite publicar API e WASM juntos. O perfil local `docker compose --env-file .env.local --profile hosted up -d --build` disponibiliza a API em http://127.0.0.1:5081/ e usa cookies de desenvolvimento, limitado à interface local. Para produção, substitua Development por Production e configure HTTPS. Esse perfil usa seu próprio volume de arquivos; não alterne entre ele e a execução no host para gravação sem configurar um armazenamento de binários comum. Em Linux, monte `/data` com permissão de escrita para o UID do aplicativo e proteja as chaves com permissões e criptografia do volume. Em produção o acesso externo deve ser HTTPS, mesmo quando o proxy encaminha HTTP para a porta interna 8080.

## Backup consistente

Interrompa a API para impedir alterações durante a cópia. Pare Neo4j antes do dump offline Community: `neo4j-admin database dump neo4j --to-path=/backups`. Copie o dump, `DataPath/files` e `DataPath/keys` no mesmo ponto de manutenção; registre versão Neo4j, contagens e data. Proteja as cópias com criptografia e controle de acesso. Não copie apenas o dump: os arquivos binários ficam fora do grafo.

Para restaurar, mantenha a API parada, preserve uma cópia do estado atual, pare o banco e use `neo4j-admin database load neo4j --from-path=/backups --overwrite-destination=true` **somente no destino de restauração confirmado**. Restaure os arquivos e as chaves correspondentes, ajuste permissões, inicie Neo4j e API, verifique readiness, login, contagens, uma fotografia e um snapshot aprovado. A restauração sobrescreve o banco de destino. Faça ensaio periódico em ambiente separado.

Não execute `docker compose down -v` no ambiente com dados que precisam ser preservados. Reiniciar contêineres sem remover volumes preserva o banco principal. Fotos excluídas são ocultadas da consulta e os originais são retidos; não existe rotina automática de purga.

## Limites e manutenção

Consultas têm paginação, timeout e cancelamento. Grafo: profundidade até 8 e até 500 nós; matriz: até 200 causas, 200 efeitos e 500 nós no recorte. Reduza o escopo quando um limite for atingido. Escritas utilizam bloqueio transacional global para garantir validação consistente; dimensionamento de alta concorrência exige medição e evolução desse mecanismo.

Uploads: 20 MB por arquivo, tipos permitidos e imagens até 36 megapixels. Configure antivírus e política de retenção no servidor de arquivos conforme a operação. Dependências e runtime precisam de atualização regular. Alterações no esquema ficam em `InstrumentPortal.Infrastructure/Schema`, executadas de forma idempotente no início. Não há migração automática dos bancos SQL do projeto original.

O procedimento IIS, o dump/load de produção, a configuração de TLS e o comportamento em alta carga precisam ser homologados no servidor de destino; não foram certificados nesta estação.
