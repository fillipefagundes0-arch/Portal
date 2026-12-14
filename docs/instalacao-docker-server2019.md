# Instalação offline do Docker para o Portal — Windows Server 2019

Preparado em 14/12/2026. Destino: Windows Server 2019 x64, fora do domínio, sem internet.

## O que será instalado

O Windows Server hospedará uma VM Ubuntu Server 24.04 LTS x64 no Hyper-V. O Docker Engine e o plugin Docker Compose serão instalados **dentro da VM Linux**. O portal atual utiliza imagens Linux, inclusive para o Neo4j.

Docker Desktop não é suportado no Windows Server 2019. Instalar apenas um runtime de contêineres Windows não executa as imagens Linux deste projeto. Não é necessário ingressar o host ou a VM no domínio para instalar esse ambiente.

Este pacote instala a infraestrutura Docker. **As imagens da aplicação, o banco atual e suas credenciais não estão incluídos.** A implantação do portal será uma etapa posterior: carregar as imagens, definir configurações, publicar o acesso e restaurar o banco se necessário.

## Arquivos para levar ao servidor

Copie a pasta inteira `Portal-Docker-Server2019-Offline` para um disco local do servidor, por exemplo `D:\Instaladores\Portal-Docker-Server2019-Offline`. Use pendrive ou disco em NTFS/exFAT; a ISO do Ubuntu pode superar o limite de 4 GB por arquivo do FAT32.

| Arquivo ou pasta | Uso |
| --- | --- |
| `LEIA-ME.md` | Este procedimento. |
| `LEIA-ME.html` | Versão para leitura no navegador, sem internet. |
| `Verificar-Host.ps1` | Consulta Windows, memória, virtualização, discos e switches. Não altera o servidor. |
| `Verificar-Arquivos.ps1` | Confere os hashes de todos os arquivos após a cópia. |
| `Criar-VM.ps1` | Cria somente uma VM nova, desligada, usando um switch já existente. |
| `midias/ubuntu-24.04.5-live-server-amd64.iso` | Instalação offline do Ubuntu Server. O nome exato consta no inventário. |
| `midias/SHA256SUMS.ubuntu.txt` | Manifesto SHA256 obtido no site oficial do Ubuntu. |
| `docker/Docker-Offline-Ubuntu2404-amd64.iso` | Segunda mídia: Docker, Compose, dependências, instalador e teste offline. |
| `docker/versoes-pacotes.tsv` | Inventário dos pacotes e suas versões. |
| `docker/payload/` | Os mesmos arquivos da ISO Docker, em pasta, para inspeção ou cópia alternativa. |
| `SHA256SUMS.txt` | Integridade de todos os arquivos do pacote. |
| `VALIDACAO.txt` | Verificações realizadas na preparação e limites do ensaio. |

Não é preciso copiar o código-fonte do projeto para instalar o Docker. Não use os scripts antigos `installer/Install-Portal.ps1` e `installer/Build-Package.ps1`: pertencem à implantação anterior.

## 1. Verificar o servidor

Abra **Windows PowerShell como administrador**, acesse a pasta copiada e execute:

```powershell
.\Verificar-Host.ps1
.\Verificar-Arquivos.ps1
```

Caso a política local bloqueie scripts e a política da companhia permita execução local, use apenas para o processo atual:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned
```

Requisitos de planejamento:

- Host Windows Server 2019 x64 atualizado, com virtualização habilitada no firmware e suporte a Hyper-V.
- Conta com administração local. A instalação não exige ser administrador de domínio.
- Reserve inicialmente 2 CPUs, 4 GB de RAM e disco virtual de 80 GB para a VM. Para o portal e crescimento do banco, prefira 8 GB de RAM se o host comportar; ajuste disco conforme os dados.
- Espaço adicional para ISOs, imagens Docker, backups e o próprio Windows. O disco de 80 GB é dinâmico, mas pode crescer até esse limite.
- Se o Server 2019 for uma VM, a virtualização aninhada precisa estar habilitada no hypervisor de origem. Se não estiver disponível, crie a VM Linux diretamente nesse hypervisor, sem instalar Hyper-V dentro do Windows.
- Se o host já executa outro hypervisor, confirme a compatibilidade antes de habilitar Hyper-V.

`HypervisorDetectado: True` não comprova, sozinho, que a virtualização aninhada está disponível. Não foi feita inspeção do servidor de destino nesta preparação.

## 2. Habilitar o Hyper-V

Se `Get-WindowsFeature Hyper-V` já indicar `Installed`, pule a instalação.

```powershell
Install-WindowsFeature -Name Hyper-V -IncludeManagementTools
```

Esse comando não solicita reinicialização automática. Se a instalação solicitar reinício, salve os trabalhos e reinicie o servidor em uma janela de manutenção. Depois confirme:

```powershell
Get-WindowsFeature Hyper-V
Get-Service vmms
```

Normalmente o recurso é instalado com os componentes do próprio Windows. Se faltar a origem dos componentes no servidor offline, será necessária a mídia oficial do **Windows Server 2019 compatível com a instalação**. Essa mídia licenciada não está incluída no pacote. Use o Gerenciador do Servidor ou `Install-WindowsFeature -Source` com a origem adequada; não use a ISO do Ubuntu como origem de componentes Windows.

## 3. Definir a rede da VM

Liste os switches existentes:

```powershell
Get-VMSwitch | Format-Table Name, SwitchType
Get-NetAdapter | Format-Table Name, Status
```

Escolha um switch **External** conectado à rede dos clientes. A VM terá seu próprio endereço IP nessa rede, mesmo sem acesso à internet.

Se não houver switch, crie um no Gerenciador do Hyper-V → Gerenciador de Comutador Virtual → Externo, escolhendo a placa correta e mantendo o compartilhamento com o sistema operacional de gerenciamento quando aplicável. Criar ou alterar esse switch pode interromper momentaneamente a rede do host; faça isso por console ou em manutenção, considerando a conectividade de acesso remoto.

O script `Criar-VM.ps1` não modifica switches, placa de rede, firewall ou IP do Windows.

## 4. Criar a VM Linux

Substitua os caminhos e o nome do switch pelos valores reais:

```powershell
.\Criar-VM.ps1 `
  -IsoPath 'D:\Instaladores\Portal-Docker-Server2019-Offline\midias\ubuntu-24.04.5-live-server-amd64.iso' `
  -SwitchName 'NomeDoSwitchExterno' `
  -VmRoot 'D:\MaquinasVirtuais' `
  -Name 'Portal-Linux' `
  -MemoryGB 4 `
  -CpuCount 2 `
  -DiskGB 80
```

Use `-WhatIf` para visualizar a criação antes de executá-la. O script recusa VM ou diretório já existente e cria um disco virtual novo; não reutiliza discos de outras VMs. Ele configura geração 2 e Secure Boot com o modelo Microsoft UEFI Certificate Authority, adequado ao Ubuntu.

Abra o console no Gerenciador do Hyper-V e inicie a VM. Em um host Server Core, use o Gerenciador do Hyper-V de outra estação. Se preferir, a criação pode ser feita inteiramente pelo assistente gráfico com esses mesmos parâmetros.

## 5. Instalar o Ubuntu sem internet

No instalador da VM:

1. Escolha a instalação normal **Ubuntu Server**, não a variante mínima.
2. Prossiga sem atualizar o instalador quando a internet não estiver disponível.
3. Configure DHCP ou um IP fixo livre, máscara/prefixo, gateway e DNS da rede interna conforme o ambiente. A ausência de internet não impede o uso da rede local.
4. Deixe proxy em branco se não houver um proxy aplicável. Se a verificação do mirror falhar, escolha continuar sem acesso ao mirror/instalação offline.
5. Use exclusivamente o **disco virtual novo da VM**, criado na etapa anterior. A instalação formata esse disco virtual.
6. Crie um usuário administrativo e uma senha próprios do Linux, e use `portal-linux` como nome do servidor se desejar.
7. Se houver opção, marque OpenSSH Server para administração pela rede; se o instalador não conseguir obter esse componente da mídia, siga sem SSH e use o console Hyper-V. Docker pode ser instalado pela ISO sem SSH.
8. Não selecione snaps adicionais que dependam de download. Não é necessário instalar interface gráfica.
9. Conclua e reinicie **a VM**, retirando a ISO Ubuntu quando solicitado. Não reinstale o sistema ao reiniciar.

Após entrar no Ubuntu, confirme:

```bash
cat /etc/os-release
uname -m
ip -br address
```

O esperado é Ubuntu 24.04 LTS e arquitetura `x86_64`. Anote o IP da VM.

## 6. Montar a mídia offline do Docker

No Gerenciador do Hyper-V, em Configurações da VM → Unidade de DVD, substitua a ISO Ubuntu por:

```text
D:\Instaladores\Portal-Docker-Server2019-Offline\docker\Docker-Offline-Ubuntu2404-amd64.iso
```

Na VM, localize a unidade:

```bash
lsblk -f
sudo mkdir -p /mnt/docker-offline
sudo mount -o ro /dev/sr0 /mnt/docker-offline
ls /mnt/docker-offline
```

O rótulo da mídia é `PORTAL_DOCKER`. Se houver duas unidades de DVD, o dispositivo pode ser `/dev/sr1`; use o dispositivo exibido por `lsblk`.

## 7. Instalar o Docker e o Compose

Dentro do Ubuntu:

```bash
cd /mnt/docker-offline
sudo bash instalar-docker-offline.sh
```

O script verifica os hashes, exige Ubuntu 24.04 amd64 com systemd, instala pacotes de um repositório exclusivamente local e inicia o serviço Docker. Os índices e a lista de fontes dessa operação ficam isolados dos repositórios normais do Ubuntu. Ele não remove pacotes conflitantes, não adiciona usuários ao grupo `docker` e não altera a rede do Windows.

Se houver conflito com outra instalação Docker/containerd, o script para para preservar o ambiente. Este pacote foi preparado para uma VM limpa. Não execute instruções de remoção ou limpeza de volumes para contornar o erro.

## 8. Validar sem internet

```bash
cd /mnt/docker-offline
sudo bash verificar-docker.sh
```

Resultados esperados:

- Serviço Docker habilitado e ativo (`enabled` / `active`).
- Docker Engine em Linux e plugin Compose com versão exibida.
- Mensagem `Hello from Docker!`, usando a imagem de teste incluída, com download proibido e contêiner sem rede.

Se quiser confirmar a inicialização após reinício, reinicie somente a VM Ubuntu e execute novamente o verificador após remontar a ISO. Não use `docker run hello-world` sem `--pull=never` no ambiente offline, pois sem imagem local ele tentaria baixar da internet.

## 9. Próxima etapa: levar o portal

Quando o Docker estiver validado, a implantação do portal precisará de:

1. Imagens já construídas da API/interface e do Neo4j, exportadas com `docker save` em uma máquina com internet e carregadas com `docker load` na VM.
2. Compose de implantação sem etapa de build/download, com volumes persistentes e credenciais próprias.
3. Backup consistente e restauração do Neo4j, caso queira levar os dados atuais; `docker save` não inclui volumes ou dados.
4. Publicação de HTTPS e endereço da rede para os clientes. O Compose de desenvolvimento atual usa portas em `127.0.0.1`; essas portas não disponibilizam o portal diretamente à LAN e precisarão de uma configuração de publicação adequada.

Os clientes acessarão o endereço publicado para a VM. Usar o IP do host Windows não encaminha automaticamente as requisições para ela. O Neo4j não deve ser publicado para os clientes comuns.

Nenhuma imagem do portal, senha local de desenvolvimento ou cópia do banco foi incluída neste pacote de instalação do Docker.

## Problemas comuns

| Sintoma | Verificação |
| --- | --- |
| Hyper-V não instala ou VM não inicia | Firmware/virtualização, requisitos do host e virtualização aninhada se o Windows for uma VM. |
| VM não aparece na rede | Switch External, DHCP/IP fixo, VLAN e rede do host/hypervisor. |
| Ubuntu não inicia com Secure Boot | Modelo `MicrosoftUEFICertificateAuthority` e ISO amd64 oficial. |
| ISO não aparece no Linux | Associação da unidade DVD e dispositivo listado por `lsblk -f`. |
| Dependências de pacote ausentes | Use Ubuntu Server 24.04 amd64 normal e a mídia Docker completa. A instalação não tentará resolver pela internet. |
| Hash incorreto | Recopie o arquivo da origem verificada; não desative a verificação. |
| `permission denied` ao executar Docker | Use `sudo docker`, como neste procedimento. |
| Docker instalado, mas portal indisponível | Este pacote ainda não implanta a aplicação. Execute a etapa de implantação posterior. |

## Origem e manutenção

A ISO Ubuntu e os pacotes Docker foram obtidos por HTTPS de fontes oficiais. Os pacotes Ubuntu foram obtidos pelo APT dos repositórios oficiais. O APT verificou as assinaturas dos repositórios durante a coleta; o SHA256 da ISO Ubuntu foi comparado ao manifesto oficial baixado por HTTPS. O manifesto local serve para detectar alterações/corrupção após a preparação; não substitui uma assinatura digital própria do pacote.

As versões exatas estão em `docker/versoes-pacotes.tsv`. O servidor offline não receberá atualizações automaticamente: prepare novas mídias quando for necessário atualizar, mantendo backup e compatibilidade da aplicação.

Os scripts de preparação estão no repositório em `installer/windows-server/`. Em uma máquina Windows com **PowerShell 7**, internet e Docker em modo Linux, o pacote pode ser recriado com:

```powershell
.\installer\windows-server\Preparar-Pacote.ps1
```

Para recriar após já ter gerado um pacote, use `-Output` com uma pasta nova. A preparação recusa misturar versões de pacotes num destino já utilizado. No servidor de destino, os scripts de verificação e criação da VM podem ser executados no Windows PowerShell 5.1.

Isso exige internet e Docker apenas na máquina que prepara a mídia. Não execute esse coletor no servidor isolado. O pacote final deve ser transferido já completo.

## Fontes oficiais

- Docker Desktop e sistemas suportados: https://docs.docker.com/desktop/setup/install/windows-install/
- Docker Engine no Ubuntu, inclusive instalação por pacotes: https://docs.docker.com/engine/install/ubuntu/
- Ubuntu 24.04 LTS e hashes: https://releases.ubuntu.com/24.04/
- Hyper-V no Windows Server: https://learn.microsoft.com/en-us/windows-server/virtualization/hyper-v/get-started/install-hyper-v

## Limites da verificação

A sintaxe dos scripts, integridade das mídias e resolução dos pacotes sem rede são verificadas na máquina de preparação. A instalação completa em uma VM Hyper-V do seu Windows Server 2019 ainda deve ser validada no destino. Os dados do portal e a configuração do AD não são alterados por esta preparação.
