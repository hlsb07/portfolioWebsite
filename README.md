# Portfolio mit selbst betriebenem Backend

Statisches Portfolio auf dem Homeserver mit ASP.NET Core 10, PostgreSQL, Nginx und Docker. Optionale Analytik benötigt eine Einwilligung. Das Admin-Dashboard verwendet Passwort und TOTP. Kontakt und optionale Wochenberichte werden über Google SMTP zugestellt.

## Umsetzung und Betrieb

- [Umsetzungsplan und Prüfstatus](docs/IMPLEMENTATION_PLAN.md)
- [Einrichtung Migration Backup und Rollout](deployment/RUNBOOK.md)
- [API und Kennzahlen](docs/API.md)
- [Datenschutzhinweise](frontend/public/privacy.html)

Der Quellcode ist überarbeitet. Vor einem produktiven Rollout müssen insbesondere Nginx-Routing, Secrets, Datenbankrollen, Backups, Altbestände und die Vertrags-/Übermittlungsgrundlage des verwendeten Google-Kontos geprüft werden. Der Code allein bestätigt keine vollständige rechtliche Konformität.

## Lokale Prüfungen

```powershell
dotnet restore JobApplication.sln --locked-mode
dotnet tool restore
dotnet build JobApplication.sln --no-restore
docker run -d --name portfolio-modern-test -p 127.0.0.1:55439:5432 -e POSTGRES_DB=portfolio_test -e POSTGRES_USER=portfolio_test -e POSTGRES_PASSWORD=local_test_only postgres:16-alpine
$env:PORTFOLIO_TEST_DATABASE='Host=localhost;Port=55439;Database=portfolio_test;Username=portfolio_test;Password=local_test_only'
dotnet test JobApplication.sln --no-restore
npm ci
npx playwright install chromium
npm run test:browser
# Optional: lokale Assets aus Originalen bzw. öffentlichen Projektmetadaten erneuern
npm run assets:images
npm run assets:projects
```

Die Integrationstests setzen ausschließlich das eigene `portfolio_v2`-Testschema in einer lokalen Datenbank mit Namen `portfolio_test...` zurück. Mailtests verwenden einen Ersatztransport; Browsertests fangen API-Anfragen ab. Die Entwicklungs- und Produktionsdatenbank wird nicht als Testdatenbank verwendet.

Die GitHub-Actions-Konfiguration in `.github/workflows/ci.yml` führt dieselben isolierten Tests und beide Container-Builds bei Pushes und Pull Requests aus. Der Workflow ist vorbereitet; ein entfernter CI-Lauf erfolgt erst nach dem Push.

## Container und Konfiguration

`docker build -t portfolio-backend:local -f backend/Dockerfile .` baut das Backend aus dem Quellcode. Das Frontend-Referenzimage wird mit `docker build -t portfolio-frontend:local -f frontend/Dockerfile .` gebaut. Auf dem vorhandenen Homeserver werden die statischen Dateien weiterhin vom bestehenden Nginx ausgeliefert.

`.env.example` enthält die benötigten Variablen. Reale `.env`-Dateien, Data-Protection-Schlüssel, TOTP-Schlüssel und Datenbankbackups gehören nicht ins Repository. Mail und Wochenberichte sind standardmäßig deaktiviert. Produktive HTTPS-Nutzung ist Voraussetzung für die sicheren Cookies.

Alte Migrationen bleiben zur Nachvollziehbarkeit erhalten. Das neue Backend arbeitet ausschließlich im Schema `portfolio_v2` mit eigenem Migrationsverlauf. Die Anwendung startet keine Migration mit ihren normalen Datenbankrechten.

## License

This project is for portfolio purposes.

## Autor

Jan Hülsbrink
