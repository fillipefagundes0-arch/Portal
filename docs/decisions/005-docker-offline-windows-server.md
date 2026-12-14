# ADR 005 — Docker offline no Windows Server 2019

Status: procedimento e mídias preparados; homologação no servidor de destino pendente.

Data: 14/12/2026.

O destino informado é Windows Server 2019 fora do domínio e sem internet. O portal atual usa contêineres Linux, incluindo Neo4j. Docker Desktop não é suportado no Windows Server; um runtime de contêineres Windows não executa diretamente essas imagens.

O procedimento de instalação usa uma VM Ubuntu Server 24.04 LTS amd64 no Hyper-V e Docker Engine/Compose dentro dela. Foram separados a ISO oficial Ubuntu, a mídia Docker com pacotes/dependências e teste hello-world, scripts de consulta/criação da VM e roteiro de instalação offline. A coleta usa repositórios oficiais assinados. A mídia Docker funciona como repositório APT local, com fontes e índices isolados; instalar apenas os pacotes raiz evita forçar atualizações de bibliotecas do sistema que já satisfazem as dependências. A preparação recusa reutilizar um diretório com pacotes de outra geração.

Se o Windows Server já for uma VM sem virtualização aninhada, a VM Linux deverá ser criada diretamente no hypervisor de origem. O script não altera switches de rede nem instala Hyper-V automaticamente. Habilitar o recurso e definir o switch são etapas explícitas do procedimento.

Este pacote instala Docker; não inclui imagens da aplicação, credenciais ou banco existente. A implantação da aplicação e a configuração do AD continuam separadas. A rede de desenvolvimento ligada a 127.0.0.1 não é presumida adequada para acesso pela LAN.

A alternativa de adaptar tudo para contêineres Windows exigiria mudar a implantação do banco e as imagens da aplicação. Ela não faz parte deste pedido. A opção de instalar Docker Desktop no Windows Server foi descartada por falta de suporte oficial.

Verificações: hash oficial da ISO Ubuntu, sintaxe PowerShell/Bash, hashes do payload e instalação dos pacotes Docker/Compose em Ubuntu 24.04 amd64 descartável sem rede. Não houve instalação de recursos no host de desenvolvimento nem teste completo Hyper-V no Server 2019 de destino. Detalhes em `docs/instalacao-docker-server2019.md` e `VALIDACAO.txt` do pacote.
