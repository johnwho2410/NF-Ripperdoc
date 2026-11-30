# Code-Signatur einrichten (SignPath Foundation)

Ziel: Release-Dateien werden auf GitHub aus dem öffentlichen Code gebaut und signiert. Signierte Dateien lösen
seltener Fehlalarme bei Virenscannern (z. B. beim Upload auf Nexus) und bei Windows SmartScreen aus – garantiert ist das nicht.

## Was schon vorbereitet ist

- **`.github/workflows/release.yml`** – baut GameDoctor auf GitHub, packt das ZIP und hängt es an das Release.
  Start von Hand: GitHub → *Actions* → *Release build* → *Run workflow*, Tag eingeben (z. B. `v0.3.8-beta`).
  Die Version im Projekt (`GameDoctor.App.csproj`) muss zum Tag passen, sonst bricht der Build ab.
- **Signier-Schritte** im selben Workflow. Sie laufen erst, wenn die SignPath-Werte unten eingetragen sind;
  bis dahin entsteht ein unsigniertes ZIP.
- **`CODE_SIGNING_POLICY.md`** – die Richtlinie, die SignPath von Open-Source-Projekten verlangt
  (Rollen, Datenschutz, was signiert wird).

## Deine Schritte

1. **Workflow einmal ohne Signatur ausprobieren** (nach dem Push): Release-Tag eingeben, prüfen, dass das ZIP startet.
2. **Bei SignPath Foundation bewerben:** https://signpath.org/apply.html
   - Repository: https://github.com/johnwho2410/NF-Ripperdoc
   - Lizenz: GPL-3.0; keine unfreien Bestandteile (alle Pakete MIT/Apache-2.0)
   - Zwei-Faktor-Anmeldung bei GitHub muss aktiv sein (bei SignPath ebenfalls).
   - Die Bedingungen ändern sich gelegentlich – vor der Bewerbung die aktuelle Seite lesen.
3. **Nach der Zusage** legt SignPath ein Projekt an. Dort einrichten:
   - Eine *Artifact Configuration*, die im hochgeladenen ZIP `GameDoctor.exe`, `GameDoctor.dll` und `GameDoctor.Core.dll` signiert, z. B.:
     ```xml
     <artifact-configuration xmlns="http://signpath.io/artifact-configuration/v1">
       <zip-file>
         <pe-file path="GameDoctor.exe"><authenticode-sign /></pe-file>
         <pe-file path="GameDoctor.dll"><authenticode-sign /></pe-file>
         <pe-file path="GameDoctor.Core.dll"><authenticode-sign /></pe-file>
       </zip-file>
     </artifact-configuration>
     ```
     (Genaue Schreibweise laut SignPath-Dokumentation prüfen; die Vorlage dient als Startpunkt.)
   - Eine *Signing Policy* „release-signing“ mit Freigabe von Hand.
   - Den GitHub-Connector („Trusted Build System: GitHub.com“), damit nur Builds aus GitHub Actions signiert werden.
4. **Werte auf GitHub eintragen:** Repository → *Settings* → *Secrets and variables* → *Actions*
   - Secret `SIGNPATH_API_TOKEN` – API-Token eines SignPath-Benutzers mit Einreich-Rechten
   - Variablen `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_SIGNING_POLICY_SLUG`,
     `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG`
5. **README ergänzen:** die Zeile „Free code signing provided by SignPath.io, certificate by SignPath Foundation“
   (steht schon in `CODE_SIGNING_POLICY.md`, der Hinweis dort wird dann entfernt).

Ab dann: Workflow starten → SignPath schickt eine Freigabe-Anfrage → du gibst frei → das signierte ZIP landet im Release.

## Hinweise

- Als Herausgeber steht in der signierten Datei „SignPath Foundation“, nicht dein Name.
- Lokal gebaute ZIPs bleiben unsigniert. Für Nexus immer das ZIP aus dem GitHub-Release verwenden.
- Der bisherige lokale Ablauf (bauen, `gh release create`) funktioniert weiter; beide Wege sollten aber nicht für
  dasselbe Release gemischt werden – der Workflow ersetzt ein vorhandenes ZIP gleichen Namens.
