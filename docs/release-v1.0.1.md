# Portal de Instrumentação 1.0.1

Correção do primeiro acesso da distribuição Windows com base limpa.

## O que mudou

- A base vazia agora abre **Criar administrador** no navegador, com senha e confirmação para o usuário `admin`.
- O cadastro inicial só funciona no computador que executa o portal, com o link temporário aberto pelo executável, e é fechado após a criação da conta.
- O executável avisa se a porta está ocupada e verifica a identidade da própria instância antes de abrir o navegador. Isso evita abrir a tela de login de outro portal que já estava rodando.
- Instalações com usuários existentes continuam utilizando suas contas; a correção não apaga ou redefine o banco.

## Como usar

1. Baixe `Portal-Windows-v1.0.1-Base-Limpa.zip` e extraia em uma pasta nova e gravável.
2. Encerre a outra janela do portal, se houver uma usando a porta 5080.
3. Execute `Portal.exe`.
4. No navegador, crie e confirme a senha de `admin` e clique em **Ir para o login**.

Use de 12 a 128 caracteres, com letras e números. Não é necessário instalar Docker, Java, IIS ou .NET. O pacote inclui .NET/ASP.NET Core 10.0.16 e SQLite; Windows x64, funcionamento offline.

**Base limpa:** nenhum banco, usuário anterior, instrumento, demonstração ou anexo incluído. A pasta `Dados` é criada no primeiro uso. Para atualizar uma instalação em uso, preserve toda a pasta `Dados` e faça backup com o portal encerrado.

## Validação e limites

195 checks API/SQLite aprovados, incluindo primeiro acesso sem senha pré-configurada, proteção do cadastro inicial, concorrência, login e reinício. Executável verificado com porta ocupada e banco vazio.

Acesso padrão somente local; acesso pela rede exige HTTPS e configuração. AD/LDAPS não integrado. Executável sem assinatura digital. Windows Server 2019 de destino ainda requer homologação.
