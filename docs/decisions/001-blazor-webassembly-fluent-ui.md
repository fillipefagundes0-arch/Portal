# ADR-001: Blazor WebAssembly com Fluent UI Blazor

## Status
Aceita.

## Data
2026-11-06

## Contexto
O portal usava Blazor Server e componentes HTML. A interface deve usar Blazor WebAssembly e Fluent UI Blazor, mantendo o acesso Windows, os perfis, a auditoria, os anexos e o banco existente.

## Decisão
- `Portal.Client`: aplicação WebAssembly com Fluent UI Blazor 5.0.1. Inicializa com `blazor.webassembly.js`; não há circuitos Blazor Server.
- `Portal`: host ASP.NET Core da aplicação estática e da API HTTP na mesma origem. Mantém EF Core, SQL Server/SQLite, armazenamento e regras de autorização.
- `Portal.Shared`: modelos e contratos HTTP sem dependência de EF Core. A separação dos tipos não altera tabelas nem requer migração do banco.
- A API usa a identidade da requisição HTTP fornecida pelo IIS. A identidade local continua limitada ao loopback em Development. Ocultar controles no cliente não concede nem revoga permissões.
- Toda operação POST exige token antifalsificação obtido em `GET /api/session`, enviado em `X-CSRF-TOKEN`, além do cookie vinculado à sessão. Isso protege as gravações com credenciais Windows enviadas automaticamente pelo navegador. Não há CORS entre origens.
- Anexos continuam fora de `wwwroot`, com download autorizado. Upload usa multipart com limite de 20 MB por arquivo; o servidor aceita até 21 MB para incluir o envelope multipart.

## Alternativas
- Manter Blazor Server: não atende ao modelo de execução solicitado.
- Usar Auto: manteria dois modos de execução e circuitos no servidor sem necessidade deste portal.
- Publicar cliente e API em origens diferentes: exigiria CORS e configuração adicional de credenciais Windows. A mesma origem preserva o modelo de instalação IIS.

## Consequências
O primeiro acesso baixa o runtime WebAssembly e os assemblies. Consultas e gravações dependem da API; não há modo offline. A publicação continua pelo projeto `Portal`, que inclui os arquivos do cliente. SQL e arquivos permanecem no servidor. A homologação em IIS/AD e SQL Server corporativo continua necessária.

## Referências
- [Hospedagem de Blazor WebAssembly](https://learn.microsoft.com/aspnet/core/blazor/host-and-deploy/webassembly/?view=aspnetcore-10.0)
- [Fluent UI Blazor](https://github.com/microsoft/fluentui-blazor/tree/v5.0.1)
