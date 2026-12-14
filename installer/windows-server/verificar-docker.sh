#!/usr/bin/env bash
set -euo pipefail
if [[ $(id -u) -ne 0 ]]; then echo 'Execute com sudo bash verificar-docker.sh.' >&2; exit 1; fi
systemctl is-enabled docker
systemctl is-active docker
docker info --format 'Engine {{.ServerVersion}} | {{.OSType}} | {{.Architecture}}'
docker compose version
docker run --pull=never --rm --network none hello-world:linux
docker ps --format 'table {{.Names}}\t{{.Status}}\t{{.Ports}}'
