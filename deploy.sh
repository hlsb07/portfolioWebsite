#!/usr/bin/env bash
set -euo pipefail
# Build from the reviewed checkout. Follow RUNBOOK.md for the coordinated rollout.
REPO_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
docker build -t portfolio-backend:local -f "$REPO_DIR/backend/Dockerfile" "$REPO_DIR"
echo "Image built. Apply deployment/RUNBOOK.md for backup, roles, migrations and coordinated switch."
echo "No production migration, container replacement or static-file sync was performed."
