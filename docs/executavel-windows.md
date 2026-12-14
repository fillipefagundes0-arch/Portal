# Portal de Instrumentação — executável Windows

## Abrir

1. Extraia a pasta do pacote em um diretório gravável, por exemplo `C:\Portal`.
2. Dê dois cliques em **Portal.exe**.
3. Na base vazia, o navegador abrirá **Criar administrador**. Defina e confirme a senha de `admin` e depois entre no portal. Nas próximas execuções, abrirá **http://127.0.0.1:5080/**. Mantenha a janela do portal aberta enquanto usa o sistema.

O pacote contém o .NET, a interface e o SQLite. Não precisa de Docker, Java, IIS, internet ou SDK .NET na máquina de destino. Destino da publicação: Windows x64; o ensaio local não substitui a homologação no Windows Server 2019 da companhia.

**O pacote de distribuição padrão tem base limpa.** Ele não inclui pasta `Dados`, banco, usuários anteriores, instrumentos de demonstração, anexos ou snapshots da migração. O banco vazio é criado na primeira execução. Extraia em uma pasta nova e não copie a pasta `Dados` de outra instalação se quiser começar do zero.

Somente em uma cópia explicitamente preparada com dados migrados: se a pasta `Dados` veio no pacote, os cadastros e contas já estão nela. Use o login e a senha que utilizava no portal anterior. As sessões antigas não foram importadas: será necessário entrar novamente.

Sem usuários no banco, a primeira execução padrão abre a página **Criar administrador** no navegador deste computador. Informe e confirme a senha do usuário **admin**, usando de 12 a 128 caracteres, com letras e números. A senha é armazenada somente como hash com salt, e não em texto simples. Clique em **Ir para o login** e entre com `admin` e a senha escolhida. O cadastro inicial é desabilitado quando a conta é criada e não permite substituir usuários existentes.

Se a aba fechar antes de concluir, abra novamente o link de primeiro acesso mostrado na janela do executável. Esse link vale apenas para a execução atual e para o próprio computador. No modo `--no-browser`, abra esse link manualmente. Configurações HTTPS e execução direta da API continuam oferecendo a criação pela janela interativa ou por `Bootstrap:Password`.

## Encerrar e abrir novamente

Pressione **Ctrl+C** na janela do portal e aguarde o encerramento. Depois pode abrir `Portal.exe` novamente. Fechar apenas a aba do navegador não encerra o sistema.

## Onde ficam os dados

| Local | Conteúdo |
| --- | --- |
| `Portal.exe` | Aplicação e dependências, incluindo o conteúdo da interface. |
| `Dados/portal.db` | Banco SQLite: instrumentos, catálogos, usuários, auditoria e metadados. |
| `Dados/files/` | Documentos e fotografias carregados pelo portal. |
| `Dados/keys/` | Chaves das sessões. No Windows são protegidas com DPAPI. |
| `Dados/migracao.json` | Relatório da migração, quando o pacote contém os dados anteriores. |
| `Dados/origem-neo4j.json` | Snapshot histórico dos payloads de origem, quando migrados. |
| `%LOCALAPPDATA%/InstrumentPortal/runtime/` | Cache privado dos componentes extraídos do executável. Não é o banco. |

Na primeira abertura o executável extrai seus componentes para o cache do usuário. São iniciados o lançador e o servidor local; não é instalado serviço do Windows. As atualizações usam um novo cache identificado pelo conteúdo do pacote.

O banco permanece fora do executável para preservar as alterações. Não distribua apenas um executável atualizado e apague a pasta `Dados` por engano. O mesmo diretório de dados não pode ser aberto simultaneamente por dois lançadores. Não coloque o SQLite em compartilhamento de rede ou pasta sincronizada enquanto estiver em uso; no servidor use disco local. Um único servidor atende os navegadores dos usuários.

## Backup e transferência

1. Encerre o portal com Ctrl+C e aguarde o fechamento do servidor.
2. Copie **toda a pasta `Dados`**, incluindo anexos.
3. Guarde a cópia em local protegido, pois contém as informações e hashes de acesso do portal.

Não copie apenas `portal.db` enquanto o portal estiver aberto: as gravações recentes podem estar no arquivo `portal.db-wal`. Na transferência entre computadores/contas Windows, as chaves protegidas por DPAPI não são portáveis. Preserve o backup original e, na cópia transferida, renomeie a pasta `keys` para `keys-anteriores`; o portal gerará novas chaves e todos entrarão novamente. Os cadastros e os hashes de senha continuam no banco.

## Porta ou pasta diferentes

Opcionalmente crie um arquivo `portal.config.json` ao lado do executável:

```json
{
  "Address": "http://127.0.0.1:5080",
  "DataPath": "Dados",
  "OpenBrowser": true
}
```

Ou use o PowerShell:

```powershell
.\Portal.exe --port 5082 --data 'C:\Portal\Dados' --no-browser
```

Sem o arquivo de configuração, são usados os padrões acima. Os caminhos relativos de dados são resolvidos a partir da pasta de `Portal.exe`, mesmo se ele for iniciado a partir de outro diretório.

## Acesso pela rede interna

O padrão `127.0.0.1` atende somente o próprio computador. Para clientes na rede, configure um endereço HTTPS em `Address`, um certificado do servidor nos parâmetros Kestrel/variáveis de ambiente e a liberação da porta no firewall. O executável recusa publicar HTTP fora do loopback, para não transmitir login e senha pela LAN sem criptografia. Um nome DNS interno e certificado confiável pelos clientes evitam avisos do navegador. O acesso pela rede não exige instalar o portal em cada cliente, apenas um navegador.

A integração com AD/LDAPS não foi implementada por esta alteração. Os perfis e o login local existentes continuam funcionando.

## Se não abrir

- **Porta ocupada:** encerre outra instância ou use `--port 5082`. A versão 1.0.1 avisa antes de iniciar e confere a identidade do servidor antes de abrir o navegador. Uma aba antiga na porta 5080 pode pertencer a outra instalação; não apague dados para resolver esse conflito.
- **Pasta sem permissão:** extraia para uma pasta gravável pelo usuário que executará o portal.
- **Outra instância usando os dados:** encerre-a antes de abrir novamente.
- **SmartScreen ou bloqueio de execução corporativo:** o binário gerado não possui certificado de assinatura de código. Siga a política de execução da companhia; a publicação não muda essas políticas.
- **Cache incompleto após interrupção:** siga o caminho mostrado na mensagem e renomeie apenas a pasta de cache indicada. A pasta `Dados` deve ser preservada.

## Desenvolvimento e geração do pacote

Na máquina de desenvolvimento, com SDK .NET 10 e internet para restaurar os pacotes:

```powershell
.\scripts\publicar-windows.ps1
```

O resultado padrão fica em `artifacts/Portal-Windows/Portal.exe`. Se o destino existir, escolha outro com `-Output`; ele não será sobrescrito. Para incluir dados existentes, encerre o portal e informe `-DataSource` com uma cópia consistente da pasta que contém `portal.db`:

```powershell
.\scripts\publicar-windows.ps1 -Output 'artifacts\Portal-Windows-Novo' -DataSource 'C:\Portal\Dados'
```

O servidor é publicado com .NET incluído; seu pacote é incorporado como recurso em um lançador também autossuficiente. Os runtimes da publicação são fixados na versão 10.0.16. Uma atualização do .NET instalado na máquina não atualiza o runtime dentro do executável: gere e distribua uma nova versão do pacote.

Para desenvolvimento com SQLite:

```powershell
.\scripts\start-windows-local.ps1
```

Para testes isolados, sem Docker:

```powershell
dotnet run --project InstrumentPortal.Tests -- --sqlite
```

O modo Neo4j foi preservado para comparar/migrar a versão anterior; ele não é exigido pelo executável. O roteiro e as mídias Docker anteriores permanecem como históricos e não são necessários para esta versão.
