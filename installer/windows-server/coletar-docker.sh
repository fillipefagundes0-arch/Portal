#!/usr/bin/env bash
# Executado apenas na maquina de preparacao com internet, em ubuntu:24.04.
set -euo pipefail
if compgen -G '/out/payload/pacotes/*.deb' >/dev/null; then
  echo 'O destino ja contem pacotes. Use uma pasta de saida nova para nao misturar versoes.' >&2; exit 1
fi
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y --no-install-recommends ca-certificates curl gnupg xorriso dpkg-dev
install -m 0755 -d /etc/apt/keyrings /out/payload/pacotes /out/payload/testes
curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
chmod a+r /etc/apt/keyrings/docker.asc
printf '%s\n' 'deb [arch=amd64 signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu noble stable' > /etc/apt/sources.list.d/docker.list
apt-get update
roots=(docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin iptables ca-certificates)
# Inclui dependencias ja instaladas no coletor: a VM offline pode ter outra base.
mapfile -t candidates < <(apt-cache depends --recurse --no-recommends --no-suggests --no-conflicts --no-breaks --no-replaces --no-enhances "${roots[@]}" | grep -E '^[a-z0-9][a-z0-9+.:_-]*$' | sort -u)
mapfile -t packages < <(apt-cache policy "${candidates[@]}" | awk '/^[^[:space:]].*:$/ {name=$0; sub(/:$/,"",name)} /Candidate: [^ (]/ {print name}')
printf 'Pacotes candidatos: %s; selecionados: %s\n' "${#candidates[@]}" "${#packages[@]}"
if [[ ${#packages[@]} -eq 0 ]]; then echo 'Nao foi possivel resolver os pacotes.' >&2; exit 1; fi
cd /out/payload/pacotes
apt-get download "${packages[@]}"
bash /src/montar-midia.sh
