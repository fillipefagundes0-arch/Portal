#!/usr/bin/env bash
set -euo pipefail
if [[ $(id -u) -ne 0 ]]; then echo 'Execute com sudo bash instalar-docker-offline.sh.' >&2; exit 1; fi
source /etc/os-release
if [[ ${ID:-} != ubuntu || ${VERSION_ID:-} != 24.04 || $(dpkg --print-architecture) != amd64 ]]; then
  echo 'Esta midia exige Ubuntu Server 24.04 LTS amd64.' >&2; exit 1
fi
if [[ ! -d /run/systemd/system ]]; then echo 'Execute na VM Ubuntu instalada, com systemd; nao em um container/chroot.' >&2; exit 1; fi
base=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
cd "$base"
sha256sum --check SHA256SUMS
for package in docker.io docker-compose docker-compose-v2 docker-doc podman-docker containerd runc; do
  if dpkg-query -W -f='${Status}' "$package" 2>/dev/null | grep -q '^install ok installed$'; then
    echo "Pacote conflitante encontrado: $package. Use uma VM limpa; nada foi removido." >&2; exit 1
  fi
done
# Indice APT exclusivo da midia: nao consulta fontes externas nem forca atualizar
# bibliotecas do sistema que ja satisfazem as dependencias do Docker.
bash "$base/pacotes-offline.sh" instalar
systemctl enable --now docker
docker info --format 'Docker Engine: {{.ServerVersion}} / {{.OSType}} / {{.Architecture}}'
docker compose version
if [[ -f "$base/testes/hello-world.tar" ]]; then
  docker load --input "$base/testes/hello-world.tar"
  docker run --pull=never --rm --network none hello-world:linux
fi
echo 'Docker instalado. Use sudo docker; nenhum usuario foi adicionado ao grupo docker.'
