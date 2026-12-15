# Umsetzungsplan für Backend Datenschutz und Sicherheit

Stand: 10. Dezember 2026. Aktueller Stand: **Code umgesetzt und lokal geprüft; Produktivabnahme auf dem Homeserver offen**.

Das Portfolio erhält ein überarbeitetes Backend mit verlässlichen Statistiken, klarer Einwilligungssteuerung und einem abgesicherten Statistikbereich. Homeserver, bestehender Nginx-Proxy, Docker, PostgreSQL und das Google-Konto für Kontakt-E-Mails bleiben die Grundlage. Dieser Plan dient zugleich als dauerhafter Arbeitsstand für die schrittweise Codeumsetzung.

## Fortschritt und Wiederaufnahme

| Etappe | Inhalt | Status | Abhängigkeit |
| --- | --- | --- | --- |
| P00 | Bestandsaufnahme und Umsetzungsplan | Abgeschlossen | Keine |
| P01 | Akute Sicherheitslücken und unnötige Übertragungen schließen | Abgeschlossen | P00 |
| P02 | Laufzeit Abhängigkeiten und reproduzierbaren Build erneuern | Abgeschlossen | P01 |
| P03 | Backendmodule Konfiguration und API-Verträge aufbauen | Abgeschlossen | P02 |
| P04 | Einwilligung und Widerruf vollständig implementieren | Abgeschlossen | P03 |
| P05 | Datensparsame und zuverlässige Analytik implementieren | Abgeschlossen | P04 |
| P06 | Kennzahlen Aggregation und Löschung korrigieren | Abgeschlossen | P05 |
| P07 | Anmeldung und Statistikbereich erneuern | Abgeschlossen | P03 und P06 |
| P08 | Kontaktversand Feedback und Wochenbericht überarbeiten | Lokal geprüft; echter Mailzugang offen | P03 und P06 |
| P09 | Docker Nginx und Betrieb auf dem Homeserver absichern | Lokal geprüft; Homeserver offen | P02 bis P08 |
| P10 | Frontend Datenschutztexte und Zugänglichkeit abschließen | Technik umgesetzt; Fachprüfung offen | P04 bis P09 |
| P11 | Migration und Gesamtabnahme vorbereiten | Lokal geprüft; Produktivabnahme offen | P01 bis P10 |

Bei der Wiederaufnahme zuerst diesen Plan und den aktuellen Git-Diff lesen. Mit der ersten offenen Etappe fortfahren. Vorhandene Änderungen des Nutzers erhalten. Alle Arbeiten allein durchführen; keine Unteragenten einsetzen.

Pro Etappe:

1. Status auf `In Arbeit` setzen und die betroffenen Dateien prüfen.
2. Einen zusammenhängenden, überprüfbaren Änderungsschritt implementieren.
3. Die aufgeführten Abnahmekriterien prüfen und Ergebnisse unten eintragen.
4. Status erst nach erfüllter Abnahme auf `Abgeschlossen` setzen. Nicht ausführbare Prüfungen ausdrücklich offen lassen.
5. Nächste Etappe und verbleibende Voraussetzungen aktualisieren.

Codeänderungen und lokale Prüfungen sind der nächste Arbeitsumfang. Der produktive Homeserver wird durch das Speichern dieses Plans nicht verändert. Produktive Migrationen, E-Mail-Versand und Netzwerktests werden nicht aus lokalen Tests heraus ausgelöst.

## Abschluss der lokalen Umsetzung

Die neue Anwendung liegt unter `backend/PortfolioAnalytics/Modern/`. Sie verwendet ein eigenes Schema und einen eigenen Migrationsverlauf `portfolio_v2`; die alten Tabellen bleiben erhalten. Die bestehenden Dienste und öffentlichen Tracking-/SMTP-Testcontroller wurden ersetzt. Das Backend nutzt .NET 10, EF Core 10, Npgsql 10 und MailKit 5. Paketdateien, SDK und das lokale EF-Werkzeug sind festgelegt.

Abgehakte Punkte beschreiben den implementierten und lokal geprüften Umfang. Sie bestätigen keine Änderung am produktiven Homeserver. Die noch offenen Punkte betreffen echte Serverkonfiguration, Google-Kontoverwendung, konkrete betriebliche Fristen, die vollständige fachliche Prüfung der Datenschutztexte und die produktive Abnahme.

Die optionale serverseitige Gesamtzählung ohne Zustimmung bleibt offen und ist nicht aktiviert. Der Wochenbericht ist implementiert, zählt zustimmende Besuche und bleibt standardmäßig deaktiviert. Er kann erst nach Einrichtung des echten Mailzugangs eingeschaltet werden.

### Lokale Prüfergebnisse

- Backend: fünf Tests erfolgreich, darunter echte HTTP-Aufrufe, getrennte PostgreSQL-Sitzungen, parallele Aggregation, alte/neue Migrationen, Widerruf, TOTP, CSRF, Entwertung alter Anmeldetickets und Mailersatz.
- Browser: sieben Chromiumtests erfolgreich, darunter Ablehnung/Neuladen, mehrere Tabs, Widerruf, sichere Textausgabe, datensparsames Kontaktformular ohne URL-Übermittlung, Hintergrundzeit sowie Tastaturbedienung auf dem Mobilviewport mit blockiertem Browserspeicher.
- Backend- und Frontendimage aus Quellcode gebaut; beide laufen mit unprivilegierten Benutzern. Read-only-Backend, Capabilities-Begrenzung, echtes Schema-Upgrade mit Migratorrolle und DB-Verbindung mit Approlle lokal geprüft. Eine Tabellenerstellung durch die Approlle wurde erwartungsgemäß verweigert.
- Compose mit ausschließlich künstlichen Konfigurationswerten validiert. Nginx-Syntax, API-Mapping, geschütztes Dashboard und Sicherheitsheader im isolierten Containernetz geprüft.
- PostgreSQL-Dump der neuen Struktur in eine separate Testdatenbank wiederhergestellt. Produktive Backups und reale Daten wurden nicht angefasst.
- NuGet-Sicherheitsprüfung für direkte und transitive Pakete meldete keine bekannten anfälligen Pakete; npm meldete keine bekannten Schwachstellen. GitHub-CI ist vorbereitet und wurde nicht auf GitHub ausgeführt.
- Responsive WebP-Varianten der sieben aktiven Bilder: größte Varianten zusammen 1.30 MB statt 13.53 MB Originaldateien, rund 90 Prozent weniger. Originaldateien erhalten. GitHub-Projektmetadaten werden lokal ausgeliefert.

### Wiederaufnahme auf dem Homeserver

Als Nächstes `deployment/RUNBOOK.md` abarbeiten: bestehendes Projekt/Volume und Backup sichern, echte Proxyadresse und Webroot prüfen, Rollen einrichten, neue Migration anwenden, Adminzugang mit TOTP einrichten und Frontend/Backend gemeinsam umstellen. Anschließend produktive Netzwerk-/TLS-/Logprüfung und eine bewusst ausgelöste eigene Kontaktanfrage durchführen. Mail und Wochenbericht erst nach Klärung des Google-Kontos und der konkreten Datenschutzhinweise aktivieren.

## Feste Entscheidungen

- Ein ASP.NET-Core-Backend mit getrennten Modulen für Analytik, Datenschutzentscheidungen, Administration, Kontakt, Feedback und Berichte. Keine zusätzlichen Microservices oder separaten Queue-Server.
- Zielplattform .NET 10 LTS mit dazu kompatiblen, unterstützten EF-Core- und Npgsql-Versionen. Konkrete Paket- und Imageversionen vor der Aktualisierung prüfen und dokumentieren.
- PostgreSQL bleibt bestehen. Schemaänderungen erfolgen durch versionierte Migrationen; die Anwendung arbeitet mit eingeschränkten Datenbankrechten.
- Frontend und öffentliche API werden über denselben Ursprung bereitgestellt. Den bestehenden Pfad `/portfolio` und das Proxy-Mapping ausdrücklich berücksichtigen.
- Optionale Browseranalytik beginnt ausschließlich nach Zustimmung. Bei Ablehnung entfällt auch der bisherige Browseraufruf an `/analytics/basic`.
- Keine Wiedererkennung über Tage, kein Fingerprinting, keine vollständigen Referrer-URLs und keine Formularinhalte in Analytik oder Traces.
- Analysesitzungen werden als pseudonyme Daten behandelt. Eine UUID oder ein Hash begründet keine pauschale Anonymitätsaussage.
- Datenschutzfreundliche Voreinstellungen gelten auch bei Fehlern: fehlender oder ungültiger Einwilligungsstatus, abgelaufene Kennung und nicht verfügbare API aktivieren kein Tracking.
- Der Statistikbereich erhält eine echte Anmeldung. Zusätzlich wird VPN-Zugriff empfohlen; öffentliche Erreichbarkeit erfordert einen Zugang mit MFA. Ein VPN ist noch nicht als vorhanden vorausgesetzt.
- Google bleibt für den Mailversand vorgesehen. TLS ist verpflichtend; das normale Google-Kontopasswort wird nicht als Anwendungsgeheimnis verwendet.
- Der Wochenbericht wird implementiert, bleibt bis zur bewussten Konfiguration deaktiviert und enthält nur aggregierte Werte.
- Keine pauschale Zusicherung wie `100% GDPR-Compliant`. Dokumentation und Datenschutztexte beschreiben das tatsächliche Verhalten.

## P01 Akute Sicherheitslücken schließen

**Ziel:** Die bereits belegten Missbrauchswege schnell beseitigen, bevor neue Funktionen hinzukommen.

Betroffen: `Controllers/ContactController.cs`, `Controllers/AnalyticsController.cs`, `frontend/public/dashboard.html`, `consent-banner.js`, `contact-form.js`, `analytics.js` und zugehörige Dokumentation.

- [x] Öffentlichen Endpunkt `POST /api/contact/test` entfernen. Keine alternative öffentliche SMTP-Testfunktion anlegen.
- [x] Unvertrauenswürdige Werte im Dashboard über DOM-Elemente und `textContent` ausgeben. Auch andere `innerHTML`-Verwendungen auf Datenherkunft prüfen.
- [x] Passwortübertragung über Queryparameter ablösen. Bis P07 Statistikzugriff bei fehlender sicherer Konfiguration geschlossen halten; keine eingebauten Ersatzpasswörter.
- [x] Den Browseraufruf an `/analytics/basic` bei Ablehnung entfernen und den bisherigen öffentlichen Schreibpfad deaktivieren.
- [x] Browser-, Bildschirm-, Sprach- und Referrerinformationen aus dem Feedbackversand entfernen. Das ausdrücklich abgegebene Feedback allein übermitteln.
- [x] Kontaktinhalte, Namen, E-Mail-Adressen, Sessionkennungen und Zugangsdaten aus normalen Logmeldungen entfernen. Fehlertexte und SMTP-Ausnahmen ebenfalls auf sensible Inhalte prüfen.
- [x] Doppelte Trackerinitialisierung verhindern; irreführende Zusicherungen in den unmittelbar betroffenen Texten korrigieren.

**Abnahme:** SMTP-Test ist nicht erreichbar; die bisherige Passwort-URL gewährt keinen Zugriff; eingespeiste HTML-Werte werden als Text dargestellt; Ablehnung erzeugt keinen Analyseaufruf; Feedback enthält keine Geräteinformationen. Backend-Build und JavaScript-Syntaxprüfungen bestehen. Für Sicherheitsgrenzen und Consent-Verhalten gezielte Regressionstests ergänzen.

## P02 Laufzeit und Build erneuern

Betroffen: `PortfolioAnalytics.csproj`, Solution, `backend/Dockerfile`, `.gitignore`, `.dockerignore`, neue SDK-Konfiguration und Testprojekte.

- [x] Auf .NET 10 LTS umstellen; kompatible EF-Core-/Npgsql-Versionen und aktuelle Sicherheitsupdates wählen. MailKit aktualisieren und die bekannte Sicherheitswarnung beheben.
- [x] Unbenutzte Altbestandteile wie UA-Hashing, Visitor-/Device-Modelle und UAParser auf tatsächliche Verwendung prüfen und gegebenenfalls entfernen. Alte Migrationen nicht unkontrolliert löschen.
- [x] SDK-Version und Wiederherstellung reproduzierbar festhalten. Paketprüfung einschließlich transitiver Abhängigkeiten in die Prüfungen aufnehmen.
- [x] Docker-Image im mehrstufigen Build aus dem Quellcode erzeugen. Das eingecheckte `publish/` darf nicht mehr die Quelle der ausführbaren Anwendung sein.
- [x] Generierte Publish-Dateien aus der Versionsverwaltung nehmen und ignorieren; notwendige Konfigurationsvorlagen erhalten. Keine produktiven Secrets übernehmen.
- [x] Tests für sicherheitsrelevante HTTP-Verträge und fachliche Berechnungen einrichten. PostgreSQL-Integrationstests verwenden eine eigene Testdatenbank.
- [x] Healthcheck mit einem im Runtime-Image tatsächlich verfügbaren Mechanismus ausführen.

**Abnahme:** Ein frischer Checkout lässt sich wiederherstellen, bauen, testen und als Container erstellen. Das Image enthält den aktuellen Quellcodestand. Keine unbehandelte Paket-Sicherheitswarnung. Testkonfiguration kann weder produktive Datenbank noch Google SMTP verwenden.

## P03 Backendmodule und API-Verträge aufbauen

Betroffen: `Program.cs`, Controller, DTOs, Services, Konfiguration und neue Modulordner innerhalb der bestehenden Anwendung.

- [x] HTTP-Schicht, fachliche Berechnungen und Datenzugriff nachvollziehbar trennen. Die Anwendung bleibt ein einzelner Prozess.
- [x] Typisierte Konfiguration mit Startvalidierung einführen: Datenbank, erlaubte Hosts, bekannte Proxys, Authentifizierung, Datenschutzfristen und Mail.
- [x] Neue API-Verträge für Datenschutzstatus, Sitzungsbeginn, Seitenansichten, Ereignis-Batches, Kontakt, Feedback und Adminstatistik dokumentieren. Browser und API gemeinsam umstellen.
- [x] IDs, Seitenschlüssel und Abschnittsschlüssel strikt prüfen; Dauerwerte, Batchgröße, Ereigniszahl und Requestgröße begrenzen. Unbekannte Ereignisse ablehnen.
- [x] Einheitliche Fehlerantworten ohne interne Details verwenden; CancellationToken und Zeitlimits berücksichtigen.
- [x] Ratenbegrenzung für Login, Analytik, Kontakt und Feedback vorsehen. Produktions-CORS bei gleichem Ursprung entfallen lassen; Entwicklungsausnahmen eng begrenzen.
- [x] Vertrauenswürdige Proxyadressen konfigurieren, bevor weitergeleitete Clientadressen für HTTPS-Erkennung oder Ratenbegrenzung verwendet werden.
- [x] Technisches Tracing von Besucheranalytik trennen. Traces enthalten Route, Status, Laufzeit und unabhängige Request-ID; keine Bodies, Cookies, Querygeheimnisse oder Analysesitzungen.

**Abnahme:** Ungültige Eingaben und zu große Anfragen werden kontrolliert abgewiesen. Fehlerantworten und Logs geben keine sensiblen Inhalte preis. Gefälschte Forwarded-Header verleihen kein Vertrauen. Fehlende Pflichtkonfiguration führt zu einem nachvollziehbaren Startfehler.

## P04 Einwilligung und Widerruf implementieren

Betroffen: `consent-banner.js`, `analytics.js`, `index.html`, neue Datenschutzendpunkte und Sitzungsverwaltung.

- [x] Explizite Zustände `unentschieden`, `zugestimmt` und `abgelehnt` modellieren. Zustimmung erhält Zweck- und Textversion sowie Zeitpunkt.
- [x] Notwendige Entscheidungsspeicherung von der optionalen Analysesitzung trennen. Ablehnungen erzeugen kein dauerhaftes Besucherprofil.
- [x] Nachweis und API-Prüfung serverseitig unterstützen; ein beliebiges `consent: true` im Ereignis-Body genügt nicht als Sitzungsschutz. Eine böswillige Direktanfrage ist dennoch kein Nachweis echter menschlicher Nutzung.
- [x] Kurzlebige, nicht erratbare Analyseberechtigung erst nach Zustimmung ausstellen. Cookie-Eigenschaften, Pfad, Ablauf und Schutz serverseitig festlegen; Kennungen nicht in URLs ablegen.
- [x] Dauerhaft erreichbare Datenschutzeinstellungen und einen ebenso einfachen Widerruf anbieten.
- [x] Bei Widerruf Listener, Timer und Warteschlangen stoppen, Kennung löschen und serverseitige Analyseberechtigung entziehen. Andere offene Tabs informieren; Server prüft jede weitere Ereignisannahme.
- [x] Wiederholten Start, erneute Zustimmung, abgelaufene Einwilligungsversion und gesperrten Browserspeicher behandeln.
- [x] Widerruf der weiteren Verarbeitung von einem Löschersuchen unterscheiden und den Umgang mit noch zuordenbaren Rohdaten festlegen.

**Abnahme:** Automatisierte Browserprüfungen belegen fehlende optionale Analyse vor Zustimmung, nach Ablehnung und nach Widerruf. Ablehnung bleibt nach Neuladen erhalten. Auch verspätete Ereignisse und weitere Tabs umgehen den Widerruf nicht. Die Website funktioniert bei ausgefallener Analyse-API.

## P05 Analytik zuverlässig implementieren

Betroffen: `analytics.js`, Analytikmodule, DTOs, Sitzungsdienst, Datenmodell und Migrationen.

- [x] Eine eigene Seitenansichts-ID je Tab und Aufruf verwenden. Ereignisse niemals pauschal dem neuesten Besuch einer Sitzung zuordnen.
- [x] Ereignis-IDs und passende Datenbank-Constraints gegen Doppelzählung einsetzen. Ereignisse gehören nachweislich zur berechtigten Sitzung und Seitenansicht.
- [x] Batches für erlaubte Ereignisse verwenden. Wiederholungen und verspätete Übertragungen begrenzen; `sendBeacon` nicht als garantierte Zustellung behandeln.
- [x] Ausschließlich erlaubte Seiten-/Abschnittsschlüssel, maximale Scrolltiefe und begrenzte aktive Dauer verarbeiten. Keine freien URLs, Queryparameter, Texteingaben oder vollständigen User-Agents speichern.
- [x] Betrachtungszeit bei unsichtbarem Tab pausieren; nach Rückkehr korrekt fortsetzen. Abschnittszeiten nach denselben Regeln behandeln. Unload ist kein alleiniger Speicherzeitpunkt.
- [x] Sitzungsablauf nach Inaktivität und maximale Gesamtdauer konsistent zwischen Browser und Server durchsetzen. Als Entwurfswerte gelten 30 Minuten Inaktivität und vier Stunden Höchstdauer; keine Wiedererkennung über Kalendertage.
- [x] Atomare Datenbankupdates und Unique-Constraints für konkurrierende Ereignisse verwenden. Fehler nicht als erfolgreiche Speicherung ausgeben.

**Abnahme:** Mehrere Tabs, erneute Zustellung, vertauschte Reihenfolge, Tabwechsel und mobile Lebenszyklen verfälschen Zuordnung und Dauer nicht. Es entstehen keine negativen oder beliebig großen Zeitwerte. Die DB enthält keine verbotenen Payloadfelder.

## P06 Kennzahlen Aggregation und Löschung korrigieren

Betroffen: `AggregationService.cs`, `DataRetentionBackgroundService.cs`, Statistikabfragen, Modelle und Migrationen.

- [x] Kennzahlen mit Namen, Einheit und Bezugsgröße dokumentieren: Seitenaufrufe, Sitzungen, aktive Zeit, maximale Scrolltiefe und Abschnittsnutzung. Sitzungen nicht als eindeutige Menschen ausweisen.
- [x] Scrolltiefe je Seitenansicht maximieren und anschließend über Seitenansichten mitteln. Für Sitzungskennzahlen zunächst pro Sitzung zusammenfassen.
- [x] Engagement-/Absprungkriterium für das einseitige Portfolio ausdrücklich definieren; Zähler und Nenner müssen dieselbe Einheit haben. Verlorene Zeitmessung nicht automatisch als bestätigten Absprung darstellen.
- [x] Tagesaggregate mit Summen und Anzahlen statt alleinigen Mittelwerten speichern, damit spätere Zeiträume korrekt gewichtet werden.
- [x] UTC speichern und die Tages-/Wochenzuordnung nach `Europe/Berlin` testen. Sitzungen über Tagesgrenzen eindeutig behandeln.
- [x] Aggregation wiederholbar, transaktional und nachholbar ausführen. Verspätete Ereignisse kontrolliert berücksichtigen; abgeschlossene Zeiträume nicht doppelt zählen.
- [x] Abgelaufene Analyseberechtigung von der Rohdaten-Löschfrist trennen. Daten erst nach abgesicherter Aggregation entsprechend ihrer Frist entfernen; ausbleibende Aggregation darf Aufbewahrung nicht unbegrenzt verlängern.
- [x] Als begründungsbedürftige Startwerte höchstens sieben Tage Rohdaten und zwölf Monate ausreichend vergröberte Aggregate konfigurieren. Kleine Gruppen, seltene Kombinationen und genaue Zeitstempel bei der Bewertung des Personenbezugs berücksichtigen.
- [x] Dashboardabfragen aus Aggregaten und dem noch nicht aggregierten Zeitfenster zusammensetzen, ohne Überschneidungen.
- [x] Bereinigung für Authdaten, Versandwarteschlange, Logs und Backups gesondert definieren. Nach einer Wiederherstellung Löschungen erneut anwenden.

**Abnahme:** Ein Besuch mit allen vier Scrollmarken ergibt 100 Prozent maximale Scrolltiefe. Quoten liegen bei korrekten Daten zwischen 0 und 100 Prozent. Neustart, ausgefallener Tagesjob und wiederholte Aggregation verlieren oder verdoppeln keine Daten. Historische Kennzahlen bleiben nach Rohdatenlöschung verfügbar.

## P07 Anmeldung und Statistikbereich erneuern

Betroffen: neue Authentifizierung und Adminendpunkte, `dashboard.html`, ausgelagerte Dashboard-Skripte und Datenbankmigrationen.

- [x] ASP.NET-Core-Authentifizierung mit sicherem Passwort-Hashing, geschütztem Sessioncookie, Ablauf, Logout und begrenzten Anmeldeversuchen verwenden. Keine selbst entworfene Kryptografie.
- [x] Einen einzelnen Administrator ohne öffentliche Registrierung vorsehen. Ersteinrichtung ohne Standardkennwort und ohne Ausgabe von Secrets in Logs dokumentieren.
- [x] MFA für öffentlich erreichbaren Adminzugang vorsehen. VPN-Zugriff als empfohlene zusätzliche Netzwerkgrenze dokumentieren.
- [x] Statistik-API und Dashboard-Zugriff gemeinsam schützen. Alte Query-Passwort-Endpunkte abschalten; anonymen Zugriff zuverlässig verweigern.
- [x] CSRF-Schutz für zustandsändernde Aktionen, `Secure`/`HttpOnly`/geeignetes `SameSite` und dauerhafte geschützte Data-Protection-Schlüssel konfigurieren. Keine Tokens im Local Storage.
- [x] Fehler zwischen `401`, `403` und Sitzung abgelaufen korrekt behandeln. Private Antworten mit `Cache-Control: no-store` ausliefern; keine Anmeldedaten im Client halten.
- [x] Dashboard verwendet dieselben Kennzahldefinitionen wie Wochenberichte und kennzeichnet zustimmungsbasierte Daten. Einzelbesucherlisten standardmäßig entfallen lassen.

**Abnahme:** Direkte API-Anfragen ohne Anmeldung scheitern, Loginversuche sind begrenzt, Logout entzieht den Zugriff und CSRF-Angriffe auf Zustandsänderungen scheitern. Browserprüfungen belegen geschützte Cookies, sichere Ausgabe und verständliches Verhalten bei Sitzungsablauf.

## P08 Kontakt Feedback und Wochenbericht überarbeiten

Betroffen: Kontakt-/Feedbackmodule, `EmailService.cs`, SMTP-Konfiguration, `contact-form.js`, neue Reportingjobs und Versandstatus.

- [x] Kontaktformular und bewusst abgegebenes Kurzfeedback als getrennte, begrenzte Vorgänge implementieren. Keine fingierte Absenderadresse für Feedback verwenden.
- [x] Festen Empfänger aus geschützter Konfiguration verwenden; Kontaktabsender als validierte `Reply-To`-Adresse setzen. Nachrichten nicht zusätzlich in allgemeinen Logs speichern.
- [x] Honeypot mit serverseitigen Limits und Missbrauchsschutz kombinieren. Automatische Bestätigungsmails zunächst deaktivieren, damit fremde Adressen nicht beliebig angeschrieben werden können.
- [ ] Google SMTP mit erzwungenem TLS weiterverwenden. Vorhandenen Authentifizierungsweg prüfen; OAuth 2.0 oder ein für das Konto zulässiges App-Passwort verwenden. Secrets außerhalb von Git und Image halten.
- [x] Versand mit begrenzter Wiederholung und definierter Löschfrist für temporär gespeicherte Nachrichten implementieren. Eingangsbestätigung im UI darf nicht fälschlich erfolgreiche Zustellung behaupten.
- [x] Optionalen Wochenbericht aus abgeschlossenen Aggregaten erzeugen. Entwurf: Montag 08:00 Uhr, Zeitzone `Europe/Berlin`, vorherige Kalenderwoche, Vergleich zur Vorwoche.
- [x] Bericht enthält Sitzungen mit Zustimmung, Seitenaufrufe dieser Gruppe, aktive Zeit, Scroll-/Abschnittsnutzung und gegebenenfalls separat ausgewiesene Gesamtaufrufe. Keine einzelnen Sitzungen, Referrer, IPs oder Kontaktinhalte versenden.
- [x] Versandstatus je Berichtszeitraum eindeutig speichern. Neustarts und Wiederholungen behandeln; bei unklarem SMTP-Ergebnis keine unbeschränkte Neuzustellung. SMTP bietet keine garantierte genau einmalige Zustellung.
- [x] Funktion über Konfiguration aktivierbar machen, mit festem Empfänger und begrenztem Nachholen ausgefallener Berichte. Keine ungeschützten Endpunkte zum Auslösen von E-Mails.

**Abnahme:** Tests verwenden ausschließlich einen lokalen Mailersatz. TLS-Fehler werden nicht umgangen; Empfänger kann nicht durch öffentliche Requests geändert werden. Sommerzeit, Jahreswechsel, Jobwiederholung und Versandfehler sind geprüft. Im gespeicherten Standard ist der Wochenbericht deaktiviert.

## P09 Docker Nginx und Homeserver absichern

Betroffen: `docker-compose.yml`, Dockerfiles, Proxyvorlage, `deploy.sh` und neue Betriebsdokumentation.

- [x] PostgreSQL in ein privates Docker-Netz verschieben und das Host-Portmapping entfernen. Nur das Backend erreicht die Datenbank; der Proxy erreicht nur den vorgesehenen HTTP-Eingang.
- [x] Backend-Host-Port entfernen oder für begründete lokale Diagnose ausdrücklich an Loopback binden. Keine notwendige Routbarkeit zwischen Proxy und Backend versehentlich unterbrechen.
- [x] Anwendungs- und Migrationsrechte trennen. Standardpasswörter entfernen und Secrets beim Start validieren. Secretdateien vor Buildkontext, Git und Deployment-Logs schützen.
- [x] Container mit begrenzten Rechten und Ressourcen betreiben. Schreibbare Pfade für temporäre Dateien und Data-Protection-Schlüssel bewusst festlegen.
- [ ] HTTPS, Weiterleitung, HSTS nach Prüfung der betroffenen Domains, CSP, `frame-ancestors`, `nosniff`, Referrer- und Permissions-Policy konfigurieren. Headervererbung in Nginx-Locations prüfen.
- [x] Exaktes Mapping von `/portfolio/api/` zum Backend, fehlende Dateien mit 404 und Schutz der Adminpfade dokumentieren. Breites SPA-Fallback nicht auf API-/Adminfehler anwenden.
- [x] Produktive Proxykonfiguration von `frontend/nginx.conf` unterscheiden: `deploy.sh` kopiert statische Dateien in den bestehenden Proxy-Webroot. Eine Änderung der unbenutzten Vorlage allein gilt nicht als produktive Absicherung.
- [ ] Zugriff-/Fehlerlogs datensparsam konfigurieren; keine Zugangsdaten, Analysekennungen oder Request-Bodies protokollieren. Zugriffsrechte, Rotation und Löschfristen festlegen.
- [x] Backup, Wiederherstellung, Readiness und Liveness dokumentieren und praktisch prüfen. Ein `200` ohne Datenbankprüfung ist keine Bereitschaftsprüfung.
- [ ] Optionalen Gesamtaufrufzähler gesondert vorbereiten: normale HTML-Auslieferungen serverseitig nach Tag und erlaubter Seite zählen, ohne zusätzliche Browseranfrage, Geräteprofil oder Besucherkennung. Erforderlichkeit, Rechtsgrundlage und Auswertungszweck vor Aktivierung klären; Bots und Mehrfachabrufe nicht als eindeutige Menschen ausgeben.

**Abnahme:** Compose-Konfiguration ist gültig; Container starten auf leerer Testumgebung. DB ist nicht über einen Host-Port erreichbar. Tatsächlicher Nginx liefert die geprüften Header. Adminzugriff und öffentliche API bleiben getrennt. Backup lässt sich wiederherstellen.

## P10 Frontend Datenschutztexte und Zugänglichkeit abschließen

Betroffen: `index.html`, `privacy.html`, `imprint.html`, `script.js`, `styles.css`, lokale Assets und README.

- [x] Font Awesome lokal bereitstellen oder durch benötigte lokale SVGs ersetzen. Browserseitige GitHub-API-Abfragen durch zwischengespeicherte Server-/Builddaten ersetzen. Keine neuen Besucheranfragen an externe Anbieter.
- [ ] Datenschutzerklärung und Consent-Texte an die tatsächlich implementierten Zwecke, Daten, Fristen, Rechte und Empfänger anpassen. Websitebetrieb, Sicherheitslogs, Analytik, Kontakt, Feedback und Google-Mailverarbeitung getrennt beschreiben.
- [ ] Art und Vertragsgrundlage des privaten Google-Kontos sowie mögliche Drittlandübermittlung klären. Die technische SMTP-Integration ersetzt diese Prüfung nicht.
- [x] Notwendige Informationen für Kontaktaufnahme unmittelbar erreichbar machen. Keine unnötige Pflicht-Einwilligung für die Bearbeitung einer Kontaktanfrage einbauen.
- [x] Speicherzugriffe für Theme und bisheriges GitHub-Caching prüfen. Optionale Speicherung entfernen oder ihrem Zweck entsprechend steuern und dokumentieren.
- [ ] Tastaturbedienung, Fokus, Consent-Bedienung, Formularfehler, Kontraste, Zoom und reduzierte Bewegung nach dem Qualitätsziel WCAG 2.2 AA prüfen. Vorhandene gute Funktionen erhalten.
- [x] Große Bilder mit passenden Größen und Formaten ausliefern; Abmessungen festlegen und nachgelagerte Bilder verzögert laden. Den sichtbaren Hauptinhalt nicht unnötig verzögern.
- [x] Cache-Regeln korrigieren: kurze Aktualisierung für HTML, versionierte URLs für langfristig gecachte Assets, keine Caches für private Daten.
- [x] Veraltete API-/Setup-Beispiele und Konformitätszusicherungen aus der README entfernen; neue Konfigurationsvorlage ohne Secrets ergänzen.

**Abnahme:** Netzwerkprüfung zeigt vor Zustimmung keine optionalen Analyseübertragungen oder automatisch geladenen externen Ressourcen. Texte stimmen mit Cookies, Payloads und Fristen überein. Formular und Datenschutzeinstellungen lassen sich mit Tastatur und bei Vergrößerung bedienen.

## P11 Migration und Gesamtabnahme vorbereiten

- [x] Zielkonfiguration und notwendige Änderungen des echten Nginx-/Docker-Setups in einem Runbook festhalten. Keine produktiven Geheimnisse eintragen.
- [x] Neue Migrationen auf leerer und auf einer repräsentativen bestehenden Testdatenbank prüfen. Datenbankupgrade getrennt vom Start mit eingeschränkten Anwendungsrechten ausführen.
- [ ] Vorhandene Analyticsdaten nach Herkunft, Rechtsgrundlage und Qualität behandeln. Fehlerhafte Altstatistiken nicht als zuverlässig berechnete neue Kennzahlen übernehmen; einen sichtbaren Umstellungszeitpunkt festhalten.
- [ ] Entfallende Tabellen und Rohdaten erst nach festgelegter Aufbewahrungs-/Migrationsentscheidung entfernen. Automatisches Löschen produktiver Volumes ist kein Migrationsschritt.
- [ ] Datenbanksicherung und getesteten Wiederherstellungsweg vor dem Rollout vorsehen. Zu jedem Anwendungsschritt passende Schema-Kompatibilität dokumentieren; ein altes Image allein ist nach inkompatiblen Migrationen kein Rollback.
- [ ] Backend-/Frontendwechsel gemeinsam versionieren, damit alte Tracker nicht gegen unverträgliche Endpunkte laufen. Assets zuverlässig aktualisieren.
- [x] Gesamtabnahme mit Kontaktformular, Feedback, allen Consent-Zuständen, mehreren Tabs, Adminanmeldung, Kennzahlen, Löschjob, Neustart und Mailersatz durchführen.
- [ ] Produktive Prüfungen getrennt protokollieren: TLS/Header, erreichbare Ports, echtes Proxy-Mapping, Adminzugang, Loginhalt, Backup und bewusst ausgelöste einzelne Testmail.
- [ ] Wochenbericht erst mit festgelegtem Empfänger und Versandzeitpunkt aktivieren. Gesundheits- und Fehlerüberwachung ohne personenbezogene Payloads beobachten.

**Abnahme:** Lokaler Code und Tests sind vollständig prüfbar, Migration und Rückfallweg sind nachvollziehbar, und noch ausstehende Serverarbeiten sind ausdrücklich ausgewiesen. Erst nach produktiver Prüfung gilt der Rollout als abgeschlossen.

## Offene Angaben und vorgeschlagene Voreinstellungen

Diese Punkte verhindern die lokale Codeumsetzung nicht. Sie müssen für den passenden produktiven Schritt feststehen.

| Punkt | Entwurfswert oder nächster Klärungsschritt |
| --- | --- |
| Tatsächlicher Nginx und Netzwerkrouting | Produktive Serverkonfiguration mit der Vorlage abgleichen; Proxyadressen nicht erfinden |
| Statistikzugang | Echte Anmeldung implementieren; VPN empfohlen, öffentlich nur mit MFA |
| Google-Anmeldung | Vorhandenen sicheren SMTP-Zugang übernehmen, Typ und Vertragsgrundlage prüfen; keine Secrets im Chat anfordern |
| Wochenbericht | Deaktiviert; Entwurf Montag 08:00 Uhr Europe/Berlin; Empfänger vor Aktivierung festlegen |
| Gesamtaufrufe ohne Analysezustimmung | Separater serverseitiger Zähler, standardmäßig deaktiviert bis zur begründeten Festlegung |
| Aufbewahrung | Entwurf sieben Tage Rohdaten und zwölf Monate vergröberte Aggregate; Logs, Mailwarteschlange und Backups gesondert begründen |
| Verkauf oder Buchungen | Derzeit persönliches Portfolio; bei geänderter Nutzung rechtliche Anforderungen erneut prüfen |

## Prüfungen und Ergebnisprotokoll

Die fachlichen Tests müssen insbesondere Zustimmung/Ablehnung/Widerruf, HTML-Injektion, fremde Sitzungskennungen, Doppelsendungen, mehrere Tabs, Hintergrundzeit, Zeitumstellung, verspätete Ereignisse und wiederholte Jobs abdecken. Datenbanktests laufen mit PostgreSQL statt einem In-Memory-Ersatz, damit Constraints und Transaktionen tatsächlich geprüft werden.

| Datum | Etappe | Änderung oder Prüfung | Ergebnis | Nächster Schritt |
| --- | --- | --- | --- | --- |
| 2026-12-10 | P00 | Quellcode, Datenmodell, Tracking und Deployment geprüft; Anforderungen und Homeserver-Vorgaben abgestimmt | Abgeschlossen | P01 |
| 2026-12-10 | P00 | Bisheriger Backend-Build und vier JavaScript-Syntaxprüfungen aus der Bestandsaufnahme | Build erfolgreich; MailKit-Sicherheitswarnung; Syntaxprüfungen erfolgreich | P01 und P02 |
| 2026-12-10 | P00 | Dauerhaften Plan angelegt und im Repository verlinkt | Planung abgeschlossen; Anwendungsänderungen noch offen | P01 mit SMTP-Testendpunkt, Dashboardausgabe und ungewollten Übertragungen beginnen |

| 2026-12-10 | P01 bis P07 | Neue API, Einwilligung, idempotente Seitenansichten, Aggregation, Löschung und Adminzugang umgesetzt | Lokal geprüft; fünf Backendtests und sieben Browsertests erfolgreich | Produktiven Umstieg vorbereiten |
| 2026-12-10 | P08 bis P10 | Geschützte Mailwarteschlange, Wochenbericht, Docker/Nginx, lokale Projektkarten und responsive Bilder umgesetzt | Mailersatz, Container, Rollen und Nginx lokal geprüft; echter Mailzugang und Fachprüfung offen | Runbook und Google-Konto abgleichen |
| 2026-12-10 | P11 | Migration und PostgreSQL-Wiederherstellung in separaten Testdatenbanken geprüft | Keine produktiven Daten verändert; Produktivabnahme offen | Homeserver nach Runbook einrichten |

## Übergabestand

78 Arbeitspunkte sind erledigt, 13 bleiben ausdrücklich offen. Alle offenen Punkte stehen in den jeweiligen Etappen und im Runbook. Die lokale Testumgebung wurde nach den Prüfungen entfernt; Quellcode, Lockdateien, Testfälle, erzeugte Bildvarianten und die gebauten Images bleiben verfügbar. Es wurde kein produktiver Rollout ausgeführt und keine echte Kontakt- oder Berichtsmail versendet. Der GitHub-Workflow ist vorbereitet, aber noch nicht auf GitHub gelaufen.

## Referenzen für die Umsetzung

- [Microsoft .NET Support Policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [MailKit Sicherheitsmeldung GHSA-9j88-vvj5-vhgr](https://github.com/advisories/GHSA-9j88-vvj5-vhgr)
- [DSK Orientierungshilfe Digitale Dienste](https://www.datenschutzkonferenz-online.de/media/oh/OH_Digitale_Dienste.pdf)
- [Google SMTP und OAuth](https://developers.google.com/workspace/gmail/imap/imap-smtp)
- [Google App-Passwörter](https://support.google.com/accounts/answer/185833?hl=de)
- [W3C WCAG 2.2](https://www.w3.org/TR/WCAG22/)
- [Bundesfachstelle Barrierefreiheit zum BFSG](https://www.bundesfachstelle-barrierefreiheit.de/DE/Barrierefreiheitsstaerkungsgesetz/FAQ/faq_node.html)
