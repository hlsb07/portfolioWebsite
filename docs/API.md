# API und Kennzahlen des Portfolio Backends

Der bestehende Proxy bildet `/portfolio/api/` auf `/api/` im Backend ab. `Site:PublicPath` steuert den Cookiepfad. Weitere Pfade müssen gemeinsam in Proxy, Konfiguration und Frontend geändert werden. HTTPS ist auch für lokale integrierte Browserprüfungen notwendig.

## Öffentliche Endpunkte

| Methode und Pfad im Backend | Zweck |
| --- | --- |
| GET /api/privacy/state | Versionierter Entscheidungsstatus ohne neue Analysesitzung |
| POST /api/privacy/consent | `{accepted: true/false}` speichert die Entscheidung und widerruft eine vorhandene Sitzung |
| POST /api/analytics/session | `{device: desktop/mobile/tablet/unknown}` erstellt eine kurzlebige Berechtigung erst nach Zustimmung |
| POST /api/analytics/views | `{id: UUID, page: portfolio}` legt eine Seitenansicht idempotent an |
| POST /api/analytics/batch | `{items: [{id, sequence, activeMs, maxScroll, sections: {hero: 1000}}]}` überträgt kumulative Messstände |
| POST /api/contact/submit | `{name, email, message, honeyPot}` nimmt eine Nachricht zur Zustellung an |
| POST /api/feedback | `{honeyPot}` nimmt bewusstes Kurzfeedback ohne Geräteinformationen an |

Alle schreibenden Anfragen erfordern einen exakt erlaubten `Origin` und `X-Portfolio-Request: 1`. Es wird kein Cross-Origin-Zugriff freigeschaltet. Sitzungsberechtigungen werden ausschließlich über HttpOnly-Secure-Cookies übertragen und serverseitig geprüft. Unbekannte JSON-Felder und nicht erlaubte Seiten-/Abschnittsschlüssel werden abgewiesen. Beacons verwenden `fetch` mit `keepalive` und denselben Prüfungen; ihre Zustellung ist nicht garantiert.

Eine Seitenansicht gehört genau einer Sitzung. Ihre ID zusammen mit der steigenden Sequenznummer bildet den idempotenten Ereignisschlüssel. Ältere oder wiederholte Messstände werden nicht erneut angewendet. Maximal zehn Messstände pro Anfrage, 16 KiB Anfragegröße, vier Stunden Dauer und 100 Seitenansichten je Sitzung begrenzen die Annahme. Clientmessungen sind keine manipulationssicheren Nachweise menschlicher Nutzung.

## Administration

GET `/api/admin/csrf` liefert ein Anti-CSRF-Token. POST `/api/admin/login` erwartet `{password, code}` und das Token im Header `X-CSRF-TOKEN`. POST `/api/admin/logout` verwendet ein nach der Anmeldung erneuertes Token und entwertet über den Sicherheitsstempel alle Anmeldetickets des Administrators. Jeder authentifizierte Aufruf prüft diesen Stempel serverseitig. Beide Schreibaufrufe benötigen zusätzlich die oben genannten Origin- und Requestprüfungen.

GET `/api/admin/check` dient der internen Nginx-Zugriffskontrolle. GET `/api/admin/stats?period=today|week|month` liefert ausschließlich aggregierte Werte nach Anmeldung. Alte `/analytics/stats?password=...`-, `/basic`-, `/visit`-, `/scroll`-, `/section`-, `/end`- und SMTP-Testendpunkte entfallen. Unangemeldete Statistikaufrufe liefern 401; die Nginx-Vorlage leitet das geschützte Dashboard auf die öffentliche Loginseite um.

## Kennzahldefinitionen

- Seitenansichten sind erfolgreich angelegte Ansichten nach Analysezustimmung. Sitzungen zählen nur Sitzungen mit mindestens einer solchen Ansicht; sie sind keine eindeutigen Menschen.
- Aktive Zeit misst die vom sichtbaren Tab gemeldete Zeit, keine nachgewiesene Aufmerksamkeit. Gemittelt wird die Summe über die Zahl der Ansichten, auch wenn eine Ansicht noch keine Zeit übertragen hat.
- Scrolltiefe ist das Maximum je Ansicht, anschließend über Ansichten gemittelt. Vier erreichte Zwischenmarken werden nicht als vier getrennte Ansichten gewertet.
- Engagement ist der Anteil der Ansichten mit mindestens zehn aktiven Sekunden oder mindestens 75 Prozent Scrolltiefe. Es gibt keine als gesichert ausgegebene Absprungrate aus fehlenden Zeitmeldungen.
- Abschnitte werden als aufsummierte sichtbare Zeit ausgewiesen; bei weniger als fünf Ansichten im Zeitraum entfällt diese Aufschlüsselung. Gerätekategorien mit weniger als fünf Sitzungen werden nicht einzeln ausgegeben. Diese Begrenzung ist keine automatische Anonymitätsgarantie.
- Speicherung erfolgt mit UTC-Zeitpunkten; Tag und Kalenderwoche richten sich nach Europe/Berlin. Sitzungen werden am Tageswechsel erneuert. Tagesaggregate enthalten Summen und Anzahlen, wodurch größere Zeiträume gewichtet berechnet werden.
- Gesamtaufrufe ohne Analysezustimmung werden derzeit nicht gezählt. Der Wochenbericht behauptet keine Vollerhebung des Websiteverkehrs.

## Betrieb und Datenfristen

`/health/live` prüft den laufenden Prozess; `/health/ready` prüft die Datenbankverbindung. Der Hintergrundjob aggregiert abgeschlossene Tage nachholbar, bereinigt Rohdaten und versendet wartende Nachrichten. Jobs verwenden PostgreSQL-Sperren; Neustarts führen nicht zur erneuten Addition bereits abgeschlossener Tage.

Rohdaten werden anhand der Sitzungserstellung nach sieben Tagen bereinigt. Tagesaggregate bleiben bis zwölf Monate. Kontaktinhalte werden vor DB-Speicherung mit ASP.NET Data Protection verschlüsselt, nach erfolgreicher SMTP-Übergabe geleert und nach 24 Stunden bereinigt. Wöchentliche Versandmarker bleiben 30 Tage zur Vermeidung normaler Wiederholungen bestehen. Ein während SMTP unklarer Versand wird als `uncertain` vermerkt und nicht automatisch erneut gesendet.

Kontakt und Feedback sind zusätzlich auf zusammen 100 Vorgänge je rollierenden 24 Stunden begrenzt, um das private Mailkonto zu schützen.

Es gibt bewusst keinen ungeschützten Endpunkt zum Versand von Tests oder Berichten. Eine erlaubte Netzwerkkonfiguration, gepflegte SMTP-Zugangsdaten und Google-Sendebeschränkungen bleiben Voraussetzungen für die echte Zustellung.
