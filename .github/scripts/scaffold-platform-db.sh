#!/usr/bin/env bash
# Scaffold the platform DbContext from the real /db/platform scripts (Guidelines §9.1) and fail
# if the committed files in Persistence/Scaffolded differ. Prints every generated file between
# markers, so a schema change can be committed exactly as dotnet-ef produced it.
# Run from the repository root. Needs Docker and the .NET SDK.
set -euo pipefail

password="$(openssl rand -hex 12)"
echo "::add-mask::$password"
docker run -d --name platform-db -e POSTGRES_PASSWORD="$password" -e POSTGRES_DB=platform -p 55432:5432 postgres:17-alpine > /dev/null
trap 'docker rm -f platform-db > /dev/null 2>&1 || true' EXIT

for _ in $(seq 1 60); do
  docker exec platform-db pg_isready -U postgres -d platform > /dev/null 2>&1 && break
  sleep 1
done
# pg_isready can answer during the image's first-start restart; wait for a real query.
for _ in $(seq 1 60); do
  docker exec platform-db psql -U postgres -d platform -c 'SELECT 1' > /dev/null 2>&1 && break
  sleep 1
done

for script in db/platform/0*.sql; do
  echo "Applying $script"
  docker exec -i platform-db psql -v ON_ERROR_STOP=1 -q -U postgres -d platform < "$script"
done

cd backend
dotnet tool restore
# Microsoft.EntityFrameworkCore.Design is needed only while scaffolding (Guidelines §5): added here, never committed.
dotnet add src/PathLens.Infrastructure package Microsoft.EntityFrameworkCore.Design --version 10.0.15
dotnet ef dbcontext scaffold \
  "Host=localhost;Port=55432;Database=platform;Username=postgres;Password=$password" \
  Npgsql.EntityFrameworkCore.PostgreSQL \
  --project src/PathLens.Infrastructure \
  --startup-project src/PathLens.Infrastructure \
  --context PlatformDbContext \
  --output-dir Persistence/Scaffolded \
  --namespace PathLens.Infrastructure.Persistence.Scaffolded \
  --no-onconfiguring \
  --no-pluralize \
  --force
git checkout -- src/PathLens.Infrastructure/PathLens.Infrastructure.csproj

dir=src/PathLens.Infrastructure/Persistence/Scaffolded
# dotnet-ef writes CRLF; the repository stores LF (.gitattributes). Compare content, not line endings.
sed -i 's/\r$//' "$dir"/*.cs
for file in "$dir"/*.cs; do
  echo "===== BEGIN $(basename "$file") ====="
  cat "$file"
  echo "===== END $(basename "$file") ====="
done

untracked="$(git ls-files --others --exclude-standard -- "$dir")"
if ! git diff --quiet -- "$dir" || [ -n "$untracked" ]; then
  git --no-pager diff -- "$dir" || true
  [ -n "$untracked" ] && echo "New files: $untracked"
  echo "::error::Persistence/Scaffolded is not what dotnet-ef generates from /db/platform. Commit the files printed above."
  exit 1
fi
echo "Persistence/Scaffolded is up to date."
