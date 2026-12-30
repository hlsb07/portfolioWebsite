# Einrichtung und Rollout auf dem Homeserver

Dieses Runbook betrifft den vorhandenen Homeserver mit Nginx, Docker und Google SMTP. Die lokale Codeumsetzung verändert den produktiven Server nicht. Alle Befehle im Repositoryverzeichnis ausführen; bestehende Container-, Projekt- und Volumennamen vor dem ersten Wechsel prüfen.

## Voraussetzungen und Sicherung

1. Wartungsfenster vorsehen. Vorhandenes Compose-Projekt und das tatsächlich genutzte PostgreSQL-Volume identifizieren. Den bisherigen Compose-Projektnamen beibehalten, damit kein scheinbar leeres neues Volume entsteht. Niemals `docker compose down -v` für eine Migration verwenden.
2. Laufendes altes Backendimage unter einem Rückfalltag erhalten. Bestehende Compose-, Nginx- und Frontendversion sichern. Eine Datenbanksicherung mit `pg_dump -Fc` außerhalb des Git-Verzeichnisses erstellen und in einer separaten Testdatenbank mit `pg_restore` wiederherstellen.
3. Sicherungen einschließlich Data-Protection-Schlüsseln und Authenticator-Schlüsseln verschlüsseln, zugriffsbeschränken und mit einer Aufbewahrungsfrist versehen. Für diese Installation ist ein rollierendes Sieben-Tage-Backupfenster der Ausgangspunkt. Längere Archivierung personenbezogener Altbestände gesondert begründen. Schlüssel und Datenbanksicherung gehören zusammen zum Wiederherstellungsverfahren.
4. `.env.example` als Referenz für die vorhandene `.env` verwenden, ohne bestehende Secrets zu überschreiben. Datei nur für den Betreiber lesbar halten. Lange alphanumerische DB-Passwörter vermeiden Sonderzeichenprobleme in Verbindungsstrings. Ein echtes Gmail-App-Passwort nur lokal in der geschützten Konfiguration hinterlegen.
5. Rechtliche Grundlage des privaten Google-Kontos, Rollen des Anbieters, etwaige notwendige Vereinbarungen und Drittlandübermittlungen vor Aktivierung des Kontaktformulars festlegen. Die öffentlichen Datenschutzhinweise mit diesem tatsächlichen Setup und den wirklichen Log-/Postfachfristen abgleichen. `MAIL_ENABLED=false` lässt den Versand bis dahin aus.

## Image Datenbankrollen und Migration

Das neue Image wird aus dem Quellcode gebaut:

```bash
docker build -t portfolio-backend:local -f backend/Dockerfile .
```

`NGINX_PROXY_IP` muss die echte, vorzugsweise fest zugewiesene IP des vorgeschalteten Nginx im gemeinsamen Proxy-Netz enthalten. Backend und Proxy benötigen Zugriff auf dasselbe `proxy-network`. PostgreSQL gehört ausschließlich in das private `database`-Netz; es gibt kein Host-Portmapping. Das Backend nutzt ebenfalls keinen veröffentlichten Host-Port.

Wenn Sicherung, Rückfallimage und `.env` bereitstehen:

```bash
docker compose --env-file .env config --quiet
docker compose up -d portfolio-postgres
docker compose --profile maintenance run --rm db-provision
docker compose --profile maintenance run --rm maintenance --migrate
```

`db-provision` ist für die erstmalige Einrichtung bestimmt. Es legt `portfolio_app` und `portfolio_migrator` sowie das Schema `portfolio_v2` an. Bei bereits vorhandenen Rollen nicht blind erneut ausführen, sondern deren Herkunft und Rechte prüfen. Nur der Migrator besitzt die neue Struktur. Die App bekommt DML-Rechte, keine administrativen oder schemaändernden Rechte und keinen Zugriff auf die alten Analytics-Tabellen.

Die alten EF-Migrationen und Tabellen bleiben erhalten. Die neue Anwendung importiert ihre fehlerhaft berechneten Kennzahlen nicht. Vor Freischaltung den Umgang mit alten personenbezogenen Daten festlegen: nur begründet und befristet gesichert behalten oder gezielt löschen. Das neue Bereinigungsprogramm bearbeitet ausschließlich das neue Schema; Altbestände werden damit nicht automatisch datenschutzkonform.

## Administrator einrichten

```bash
docker run --rm -it portfolio-backend:local --admin-setup
```

Das interaktive Werkzeug liest ein neues Passwort ohne Echo ein und erzeugt Passwort-Hash und TOTP-Schlüssel. Die Ausgabe wie ein Passwort behandeln, nicht in Tickets oder allgemeine Logs kopieren. Hash und Schlüssel lokal in `.env` als `ADMIN_PASSWORD_HASH` und `ADMIN_AUTHENTICATOR_KEY` eintragen. Den Hash in einfache Anführungszeichen setzen, damit Compose Dollarzeichen unverändert übernimmt. Den Schlüssel als zeitbasierten sechsstelligen Authenticator mit 30 Sekunden Intervall einrichten und sicher hinterlegen.

```bash
docker compose --profile maintenance run --rm maintenance --initialize-admin
docker compose up -d backend
```

Es gibt keine öffentliche Registrierung und kein Standardkennwort. Das normale Backend liest diese Bootstrap-Geheimnisse nicht aus Compose. Eine bereits vorhandene Adminidentität wird nicht still überschrieben. Bei Verlust des Zweitfaktors ist eine bewusste Wiederherstellung durch den Betreiber mit geschütztem Datenbankzugang erforderlich. Nginx muss den Adminbereich währenddessen gesperrt halten; keine Wiederherstellung über einen öffentlichen Testendpunkt einbauen.

## Tatsächlichen Nginx anpassen

`deployment/portfolio.locations.conf` und `deployment/portfolio.security.conf` bilden zusammen die Vorlage für den tatsächlichen HTTPS-Server. Die Dateien enthalten Schutz der Dashboard-HTML-Seite über `auth_request`, die API-Zuordnung, lokale Assets und Sicherheitsheader. Beide Dateien auf dem Homeserver-Nginx unter `/etc/nginx/conf.d/portfolio/` ablegen (Unterordner, damit `conf.d/*.conf` sie nicht auf http-Ebene lädt), den Webroot unter `/var/www/portfolio` bereitstellen und im Server-Block `include /etc/nginx/conf.d/portfolio/portfolio.locations.conf;` setzen. Der VPS terminiert TLS und muss `/portfolio/` in Weiterleitungen per `proxy_redirect` auf seinen öffentlichen Pfad abbilden. Eine Änderung von `frontend/nginx.conf` allein ändert den vorhandenen Homeserver-Proxy nicht.

- Die Sicherheitsregeln werden nur in Portfolio-Locations eingebunden, damit andere Apps desselben Hosts ihre Richtlinien und Uploadgrenzen behalten. Beide Include-Dateien am tatsächlichen Proxy bereitstellen; deren Include-Pfade entsprechend anpassen.
- TLS-Zertifikat und HTTP-zu-HTTPS-Weiterleitung am öffentlichen Eingang prüfen. HSTS erst nach Prüfung der betroffenen Domains auf dem HTTPS-Server aktivieren; `includeSubDomains` nicht ungeprüft einschalten. Eine bereits validierte HSTS-Regel auch in den Portfolio-Sicherheitsinclude übernehmen, weil lokale `add_header`-Regeln die Serververerbung ersetzen.
- Das Nginx-Modul `http_auth_request_module` muss verfügbar sein. Dashboard liefert anonym eine Umleitung auf `/portfolio/login.html`; die API liefert anonym 401.
- `X-Forwarded-For` und `X-Forwarded-Proto` ausschließlich vom konfigurierten tatsächlichen Proxy akzeptieren. Bei mehreren Proxys die Vertrauenskette ausdrücklich anpassen; nicht pauschal alle Netzwerke freigeben.
- Die Vorlage deaktiviert reguläre Access-Logs für den Portfolio-Server. Fehlerlogs auf dem echten Proxy mit beschränkten Rechten und kurzer Rotation versehen; als Ausgangspunkt sieben Tage. Hostweite Logs und Routerdienste ebenfalls berücksichtigen.
- VPN-Zugriff zum Statistikbereich zusätzlich empfehlen; TOTP ist in der Anwendung unabhängig davon verpflichtend.
- `nginx -t` ausführen und erst anschließend die überprüfte Konfiguration neu laden.

Frontend und Backend gemeinsam umstellen. Den vorbereiteten vollständigen Frontendstand in den geprüften Webroot übernehmen; vorherigen Stand für den Rückfall erhalten. HTML erhält keine langfristige Cachefreigabe, Assets werden zunächst höchstens eine Stunde gecacht. Das neue Frontend ersetzt die alten Tracker und Passwort-URLs. `deploy.sh` baut lediglich das Image; es führt bewusst keinen unkontrollierten Sync, Pull oder produktiven Migrationslauf aus.

## Mail und Wochenbericht einschalten

Das Google-Konto benötigt einen für das Konto zulässigen SMTP-Zugang. Unterstützt wird hier Gmail SMTP mit App-Passwort, verpflichtendem TLS und Port 587/STARTTLS oder 465/implizitem TLS. OAuth ist eine mögliche spätere Alternative, in diesem Stand aber nicht implementiert. Das normale Google-Kontopasswort wird nicht verwendet.

Nach rechtlicher und technischer Klärung `MAIL_ENABLED=true`, SMTP-Zugang und `SMTP_RECIPIENT_EMAIL` setzen und das Backend neu erstellen. Anschließend eine bewusst ausgefüllte eigene Kontaktanfrage prüfen. Es gibt keinen öffentlichen SMTP-Testendpunkt. Der Absender ist das konfigurierte Konto, die validierte Kontaktadresse steht im Reply-To.

`REPORTS_ENABLED=true` aktiviert den internen Wochenbericht an denselben fest konfigurierten Empfänger. Versand erfolgt ab Montag 08:00 Uhr Europe/Berlin für die Vorwoche; bei Ausfall wird nur die zuletzt abgeschlossene Woche nachgeholt. Der Bericht weist ausdrücklich zustimmende Besuche aus. Gesamtaufrufe ohne Zustimmung werden nicht gezählt. Ein normal versandter Zeitraum wird nicht erneut versendet. Ein unklarer SMTP-Ausgang wird als `uncertain` festgehalten und nicht automatisch wiederholt; den tatsächlichen Eingang vor einem manuellen Neuversand prüfen.

Die Anwendung speichert Kontaktinhalte nur verschlüsselt in der Warteschlange und entfernt sie nach erfolgreicher Übergabe. Das Google-Postfach benötigt daneben eine echte Löschroutine; als Ausgangspunkt erledigte Anfragen nach 90 Tagen prüfen und löschen, soweit keine weitere Notwendigkeit oder gesetzliche Pflicht besteht. Diese Frist vor Veröffentlichung in den Datenschutzhinweisen konkretisieren. Ein fehlgeschlagener oder unklarer Versand darf betrieblich nicht unbemerkt bleiben; Status von Warteschlange und Healthcheck überwachen.

## Wiederherstellung und Rückfall

Ein Anwendungstausch allein macht eine inkompatible Migration nicht rückgängig. Die neue Struktur liegt separat von den alten Tabellen. Für den Rückfall die zusammengehörige alte Anwendung, Nginx-Konfiguration und Frontendversion verwenden; auch das bekannte alte Sicherheitsrisiko berücksichtigen und Analytik/Adminzugriff gegebenenfalls bis zur Korrektur sperren.

Für eine vollständige Wiederherstellung Mail und Berichte zuerst deaktivieren (`MAIL_ENABLED=false`, `REPORTS_ENABLED=false`). Versandmarker und offene Nachrichten nach dem Restore mit dem tatsächlichen Postfach abgleichen, bevor der Versand erneut aktiviert wird. Andernfalls kann eine Sicherung bereits versandte Vorgänge wieder als offen enthalten.

Für eine vollständige Wiederherstellung DB-Dump und passendes Schlüsselvolume in einer isolierten Umgebung einspielen. Rohdatenbereinigung vor erneuter öffentlicher Freigabe prüfen, damit bereits abgelaufene Daten aus Sicherungen nicht wieder dauerhaft verarbeitet werden. Secrets und MFA-Zugang bei Verdacht auf Offenlegung rotieren. Rückfall und Wiederherstellung zuerst an einer separaten Kopie testen.

## Produktive Abnahme

- Keine von außen erreichbaren PostgreSQL-/Backend-Hostports; nur die vorgesehenen HTTPS-Eingänge.
- Bereitschaftsprüfung bestätigt Datenbankverbindung und angewandte Migrationen; Neustart mit persistenten Schlüsseln funktioniert.
- Keine optionalen Analyseaufrufe vor Zustimmung, nach Ablehnung oder nach Widerruf, auch in weiteren Tabs.
- Keine automatisch geladenen CDN-/GitHub-Ressourcen; fehlende Assets liefern 404 statt Portfolio-HTML.
- Dashboard und API sind geschützt; Passwort und OTP stehen nicht in URLs, Logs oder Browserspeicher.
- Kontakt funktioniert mit einer bewusst ausgelösten eigenen Testnachricht; danach ggf. den Wochenbericht aktivieren.
- TLS, Header, Fehler-/Access-Logs, Datenbankrechte, Sicherungsfrist und tatsächliche Löschung kontrollieren.
- Umgang mit Altbeständen und Google-Konto dokumentieren und Datenschutzhinweise abschließend anpassen.

Erst diese Prüfungen bestätigen den produktiven Rollout. Lokale Tests ersetzen sie nicht.

## Laufende Wartung

SDK, Runtime, NuGet-Pakete, Node-Werkzeuge und Basisimages regelmäßig auf Sicherheitsupdates prüfen. Paket-/Imageversionen und die festgelegten Actions-Commits bewusst aktualisieren und die vorhandenen Prüfungen ausführen. Die vorbereitete CI führt keine automatische produktive Bereitstellung aus. Rotations- und Aufbewahrungsregeln auf dem tatsächlichen Homeserver kontrollieren; normale Containerlogs sind zusätzlich größenbegrenzt.
