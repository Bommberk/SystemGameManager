# SystemGameManager 1.0.0

**Veröffentlichungsdatum:** 8. Dezember 2026

Mit Version 1.0.0 wird das *System Game Manager* offiziell aus dem Beta-Stadium herausgenommen und in die produktive Nutzung überführt. Dieser Meilenstein markiert den Übergang von der Entwicklung zur stabilen Produktion. Die Anwendung wurde dabei um eine flexible Versionsbeschriftung für nicht-stabile Umgebungen erweitert und optisch für einen sauberen Lesefluss optimiert.

## Highlights

### Offizieller Produktionsstart

Das System ist nun voll einsatzbereit für die produktive Nutzung. Der interne Status wurde auf `production` angehoben, was die Stabilität und Reife der Anwendung unterstreicht.

Ab diesem Release werden nicht-stabile Umgebungen (z. B. Entwicklertest-Instanzen) mit einem entsprechenden Kennzeichen im Fenstertitel angezeigt, damit Anwender den Status der Konfiguration sofort erkennen.

### Verbesserte Benutzeroberfläche

Die optische Gestaltung der Abschnitte wurde verfeinert. Durch das Entfernen des zusätzlichen Einzugs unter die Überschriften stehen diese nun direkt am linken Rand. Dadurch entsteht eine straffere, besser lesbare Struktur, insbesondere in Listen oder detaillierten Konfigurationsübersichten.

## Neue Funktionen

### Intelligenter Fenstertitel

Der Titel des Hauptfensters adaptiert sich jetzt dynamisch an den Zustand der Installation:
*   **Standard (Stable):** Zeigt nur die Versionsnummer an.
*   **Entwicklungs-Builds:** Fügt automatisch ein "beta.N" hinzu, wobei N die aktuelle Beta-Version ist.
*   **Andere Umgebungen:** Fügt den aktuellen Systemstatus (z. B. "dev") nach dem Versionstool hinzu, sofern dieser von "stable" abweicht.

Diese Funktion hilft Anwendern sofort zu erkennen, ob sie mit einer stabilen Produktversion oder einem experimentellen Build arbeiten.

## Technische Änderungen

### Anpassung der Konfiguration

Das Internalkonfigurationsmodell wurde überarbeitet, um den Übergang in das Produktionsumfeld sauber abzubilden:
*   Das Feld `State` definiert nun explizit den aktuellen Betriebsmodus (`production`, `dev`, etc.).
*   Um eine präzise Versionierung von Beta-Kanälen zu ermöglichen, wurde ein neues Attribut `BetaVersion` hinzugefügt.

### Stil-Anpassungen im Frontend

Die CSS-Spezifitäten für die Überschriften in der Benutzeroberfläche wurden aktualisiert (Klassenname angepasst und Einzug entfernt), um das neu gestaltete Layout zu unterstützen.

## Fehlerbehebungen

*(Es liegen keine spezifischen Fehlerbehebungen mit direktem Anwenderbezug für dieses Release vor.)*

---

## Geschlossene Tickets in Version 1.0.0

- [#115](https://github.com/Bommberk/SystemGameManager/issues/115) bug fix headline