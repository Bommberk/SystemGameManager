# SystemGameManager 1.0.0

**Veröffentlichungsdatum:** 8. Dezember 2026

Mit Version 1.0.0 erhält **System & Game Manager** einen grundlegenden Wandel und verlässt den Beta-Status. Die Anwendung konzentriert sich nun primär auf die Verwaltung von Spielen, Launchern und Audio-Einstellungen (speziell für Spotify) über ein lokales WebView2-Interface. Das Update führt das Plugin-Architekturmodell ein und entfernt den direkten Build des HotKeys-Plugins aus der Kernanwendung. Zudem wurden die Startinformationen und Benutzeroberfläche angepasst, um den stabilen Status zu reflektieren.

## Highlights

### Verlassen des Beta-Status

System & Game Manager ist offiziell eine stabile Version 1.0.0. Die Anwendung wird ohne das Zusatzpräfix "beta" gestartet. Der Fokus liegt nun auf der vollständigen Integration von Spotify für die automatische Lautstärkeregulierung sowie auf der Einführung eines plattformübergreifenden Plugin-Systems.

### Neues Plugin-System

Das Update führt ein modulares Plugin-System ein, das Erweiterungen und zusätzliche Funktionen ohne Codeänderungen im Kern ermöglicht.
*   **Ladeort:** Kompatible Plugins werden aus dem Ordner `%LOCALAPPDATA%\SystemGameManager\Plugins` geladen.
*   **Funktionsweise:** Plugins können eigene Benutzeroberflächen bereitstellen und auf Änderungen des aktiven Spiels reagieren.
*   **HotKeys Plugin:** Das separat installierbare HotKeys-Plugin übernimmt nun die Bereitstellung von Audio-Modi und Tastaturkürzeln (global oder spielbezogen). Es ist nicht mehr direkt im Hauptbuild enthalten.

### Verbesserte Audio-Kontrolle für Spotify

Die automatische Anpassung der Musiklautstärke wird nun exklusiv auf Spotify fokussiert, was eine präzisere Integration ermöglicht.
*   **Dynamisches Audio:** In den Einstellungen unter **Game Manager** können Schwellenwerte für leise und laute Musik sowie Geräuschpegel des Spiels konfiguriert werden. Das System passt die Lautstärke dynamisch an das Audiosignal des laufenden Spiels an.

## Neue Funktionen

### Plugin-Architektur

Anwender und Entwickler können nun Erweiterungen installieren, die neue Schnittstellen hinzufügen.
*   **Installation:** Plug-ins starten automatisch mit der App zusammen.
*   **Sicherheit:** Da Plugins über die Berechtigungen der Hauptanwendung verfügen, sollten nur vertrauenswürdige Quellen verwendet werden.
*   **Dokumentation:** Nähere Informationen zur Entwicklung und Installation finden Sie in der [Plugin-Dokumentation](modules/PluginManager/README.md).

### Dynamisches Audio-Verhalten

Anstatt nur statische Lautstärkeprofile anzuwenden, unterstützt das System nun die dynamische Anpassung der Spotify-Lautstärke basierend auf dem Geräuschpegel des aktiven Spiels. Dies sorgt für eine sanfte Übergabe von Musikgeräuschen in Gaming-Szenen und umgekehrt.

### Update-Prüfung beim Start

Installierte Builds prüfen nun automatisch bei der Anwendungseröffnung nach verfügbaren Updates, um sicherzustellen, dass immer die neueste stabile Version genutzt wird.

## Verbesserungen

### Benutzeroberfläche

Die visuelle Präsentation des Fensters wurde überarbeitet:
*   Das Wort "beta" wurde entfernt, da es mit dem vorherigen Build-Tag überschrieben wurde.
*   Bei Entwicklungsbauverläufen, die ohne den regulären Scan-Start laufen, wird der Titel entsprechend gekennzeichnet.
*   Die Navigation ist nun konsistenter für verschiedene Szenarien (z. B. Vordergrund-Prozess-Erkennung) optimiert.

### Konfiguration und Datenpersistenz

*   **Spielbibliothek:** Der Import von Spielen aus Registrierungsstandorten, Launchern und Steam-Bibliotheken bleibt erhalten.
*   **Datenbank:** Die Produktionsdatenbank wird weiterhin unter `%AppData%\SystemGameManager\systemgamemanager.db` gespeichert. Der Ordnerstruktur für das Schema wurde angepasst (`modules/Database/`).

### Benutzereinstellungen

Die Einstellungen für Hintergrundbetrieb, Systemstart und Themenauswahl (Dark, Light, Red, Pink, Yellow) wurden vereinfacht und sind leichter zugreifbar. Das Speichern des Benutzernamens bleibt optional verfügbar.

## Fehlerbehebungen

*   **Headline-Fix:** Eine Beschreibungseinheit im Projektrepository wurde korrigiert, um Konsistenz in der Projektbeschreibung sicherzustellen (Ticket #115).
*   **Startup-Logik:** Die Logik zur Erkennung des Vordergrundprozesses und der Anwendung von Lautstärkeprofilen wurde stabilisiert, um Fehler bei wechselnden Fenstern zu vermeiden.

## Bekannte Probleme

*   Die automatische Musiklautstärkeregulierung ist derzeit nur für Spotify implementiert. Unterstützung für andere Chat- oder Audio-Anwendungen (wie Discord oder TeamSpeak) wird in künftigen Versionen hinzugefügt werden.
*   Spiele, die aus der Bibliothek verborgen sind, können zur Zeit nicht über die Benutzeroberfläche wiederhergestellt werden.

## Geschlossene Tickets in Version 1.0.0

### Audio Management

- [#115](https://github.com/Bommberk/SystemGameManager/issues/115) Fix für die Headline im Projekt. [by @Bommberk]