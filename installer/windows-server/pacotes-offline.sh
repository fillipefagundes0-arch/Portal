#!/usr/bin/env bash
# Repositorio exclusivamente local, isolado dos indices/sources normais do APT.
set -euo pipefail
if [[ $(id -u) -ne 0 ]]; then echo 'Execute com sudo.' >&2; exit 1; fi
operation=${1:-}
if [[ $operation != simular && $operation != instalar ]]; then echo 'Use simular ou instalar.' >&2; exit 1; fi
base=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
if [[ $base =~ [[:space:]] ]]; then echo 'Monte a midia num caminho sem espacos, como /mnt/docker-offline.' >&2; exit 1; fi
state=/var/lib/portal-docker-offline-apt
mkdir -p "$state/lists/partial" "$state/archives/partial"
printf 'deb [trusted=yes] file:%s/pacotes ./\n' "$base" > "$state/sources.list"
options=(-o "Dir::Etc::sourcelist=$state/sources.list" -o Dir::Etc::sourceparts=- -o "Dir::State::lists=$state/lists" -o "Dir::Cache::archives=$state/archives" -o APT::Get::List-Cleanup=0)
apt-get "${options[@]}" update
roots=(docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin iptables ca-certificates)
if [[ $operation == simular ]]; then
  apt-get "${options[@]}" --simulate --no-install-recommends --no-remove install "${roots[@]}"
else
  apt-get "${options[@]}" -y --no-install-recommends --no-remove install "${roots[@]}"
fi
