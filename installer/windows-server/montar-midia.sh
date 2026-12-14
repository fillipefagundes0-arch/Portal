#!/usr/bin/env bash
set -euo pipefail
cd /out/payload/pacotes
for archive in ./*.deb; do dpkg-deb --show --showformat='${Package}\t${Version}\t${Architecture}\n' "$archive"; done | sort > /out/versoes-pacotes.tsv
dpkg-scanpackages . /dev/null > Packages
cp /src/instalar-docker-offline.sh /src/pacotes-offline.sh /src/verificar-docker.sh /src/LEIA-ME-MIDIA.txt /out/payload/
cp /out/versoes-pacotes.tsv /out/payload/
cd /out/payload
find . -type f ! -name SHA256SUMS -print0 | sort -z | xargs -0 sha256sum > SHA256SUMS
xorriso -as mkisofs -quiet -V PORTAL_DOCKER -J -r -o /out/Docker-Offline-Ubuntu2404-amd64.iso /out/payload
printf '\nMidia offline gerada.\n'
