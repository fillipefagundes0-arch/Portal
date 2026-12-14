# Portal de Instrumentação 1.0.0

Primeira distribuição Windows com executável autossuficiente e banco SQLite local.

## Download e primeiro acesso

1. Baixe `Portal-Windows-v1.0.0-Base-Limpa.zip` nos arquivos desta Release.
2. Extraia o ZIP em uma pasta nova e gravável.
3. Execute `Portal.exe` e crie a senha do usuário `admin` na janela do programa.
4. Acesse o portal no navegador em `http://127.0.0.1:5080/`.

O pacote contém .NET/ASP.NET Core 10.0.16, interface e SQLite. Não exige instalação separada de Docker, Java, IIS ou .NET, nem internet para funcionar. O destino da publicação é Windows x64.

**Base limpa:** o pacote não contém banco existente, usuários anteriores, instrumentos, demonstrações, anexos ou snapshots de migração. A pasta `Dados` e o banco são criados no primeiro uso. Os tipos e ações padrão são opções do sistema.

## Funções

- Busca e cadastro de instrumentos, alarmes, ações, unidades e equipamentos.
- Consulta de matriz de causa e efeito.
- Documentos, fotografias e apoio ao planejamento.
- Usuários, perfis, auditoria e controle de versão das gravações.

## Verificação e limites

184 checks de API/SQLite aprovados. Executável ensaiado com banco vazio, criação do administrador, login, gravação e persistência após reinício. Os runtimes estão incluídos no pacote.

A configuração padrão atende somente o próprio computador. Acesso pela rede exige HTTPS, certificado e liberação de porta. AD/LDAPS ainda não está integrado. O executável não possui assinatura digital de publicador. Falta homologar a instalação no Windows Server 2019 de destino.

Guarde backups de toda a pasta `Dados` com o portal encerrado. Não sobrescreva essa pasta ao atualizar. Os arquivos SHA256 fornecidos permitem conferir a integridade do download.
