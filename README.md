# widgetO · Jugendhaus-Events für Windows 11

Das Desktop-Widget bringt den Veranstaltungskalender des Jugendhauses Hochstätt auf die PCs im Medienraum. Jede Kachel zeigt das Eventfoto, den Titel, Datum und Uhrzeit sowie eine kurze Beschreibung. Über **Mehr erfahren** öffnet sich die Veranstaltung auf der Website.

**[Windows-Paket 0.1 herunterladen](https://github.com/Hubertoink/widgetO/releases/download/v0.1/Jugendhaus-Events-Windows-x64.zip)** · [Veranstaltungen auf der Website](https://hochstaett.majo.de/veranstaltungen/)

![Eventkarte für „Tschau Kakao“ mit Foto, Datum, Uhrzeit und Kurzbeschreibung](Ausgabe/Vorschau.png)

Bei mehreren laufenden oder kommenden Veranstaltungen erscheint alle 15 Sekunden der nächste Termin. Ein einzelner Termin bleibt stehen. Alle 30 Minuten lädt die App den öffentlichen Kalender neu. Abgesagte und abgelaufene Termine werden ausgeblendet. Bei fehlender Verbindung bleiben gespeicherte, noch gültige Termine sichtbar. Für Termine ohne Foto verwendet die Kachel das Jugendhaus-Logo.

## Vorhandene Installation aktualisieren

Die laufende Version schließen. Das neue ZIP vollständig in denselben Programmordner entpacken und die vorhandenen Programmdateien ersetzen. Dann **Jugendhaus-Events.exe** starten. Position, Offline-Kalender und vorhandener Autostarteintrag gehören zum Windows-Konto und bleiben beim Austausch erhalten.

## Auf einem Medienraum-PC einrichten

1. Das ZIP vollständig in einen dauerhaften Ordner entpacken. Alle enthaltenen Dateien zusammenlassen. Bei einem gemeinsam verwalteten Gerät kann die IT den Ordner für Standardkonten schreibgeschützt bereitstellen.
2. Im gewünschten Windows-Konto **Jugendhaus-Events.exe** öffnen. Beim ersten Start erscheint die Kachel unten rechts und aktiviert den Autostart für dieses Konto. Für weitere Windows-Konten die App dort ebenfalls einmal öffnen.
3. Zum Platzieren mit der rechten Maustaste auf die Kachel klicken und den Haken bei **Position fixieren** entfernen. Die Kachel an der eingeblendeten Titelleiste verschieben. Danach **Position fixieren** erneut anklicken. Die Position bleibt nach dem Neustart erhalten.
4. Für den Jugendhaus-Desktop per Rechtsklick auf das Kalendersymbol oder die Kachel **Setze Hintergrund** aktivieren. Das Widget setzt das mitgelieferte Bild auf allen Monitoren und stellt es bei jedem Widget-Start wieder her, falls der Hintergrund zwischenzeitlich geändert wurde. Der Haken gilt für das aktuelle Windows-Konto. Erneutes Anklicken beendet die Startprüfung und lässt das aktuell angezeigte Bild stehen.

**Mehr erfahren** öffnet die Veranstaltung im Standardbrowser. Per Rechtsklick auf die Kachel lassen sich die Daten sofort aktualisieren und der Autostart umschalten. **Beenden** steht ausschließlich im Rechtsklickmenü des goldenen Kalendersymbols neben der Windows-Uhr. Das Symbol kann unter dem Pfeil für ausgeblendete Symbole liegen. Ein Doppelklick auf das Symbol holt die Kachel nach vorne. Die Fixierung schützt vor versehentlichem Verschieben. Andere Programme können die Kachel überdecken. Mit **Windows-Taste + D** erscheint die Kachel auf dem Desktop. Beim Zurückwechseln können die geöffneten Fenster sie wieder überdecken.

## Voraussetzungen und Entfernen

Für Windows 11 x64 mit .NET Framework 4.8 oder höher. Die App läuft ohne Administratorrechte. Das Paket ist nicht codesigniert. Die Freigabe auf verwalteten Geräten richtet sich nach den Regeln der zuständigen IT.

Zum Entfernen im Menü des Tray-Symbols **Bei Anmeldung starten** ausschalten und **Beenden** wählen. Dann den entpackten Ordner löschen. Einstellungen und Offline-Kalender liegen unter `%LOCALAPPDATA%\JugendhausHochstaett\EventWidget` und können ebenfalls entfernt werden.

## Daten und Build

Der Kalender kommt aus `https://hochstaett.majo.de/okja-events.ics/`. Die öffentlichen Website-Endpunkte unter `/wp-json/okja-events/v1/` liefern Highlight, Team, Zielgruppe, Kurztext und Foto. Die Datenabfrage akzeptiert ausschließlich HTTPS auf diesem Host. Bilder müssen im Upload-Verzeichnis liegen. Die App weist Weiterleitungen zurück und begrenzt die Downloadgrößen. Die App zeichnet Text und Bilder direkt mit Windows Forms. Schon beim Start zeigt die Kachel einen Ladehinweis. Scheitert der Kalenderabruf, zeigt sie einen Offline-Hinweis oder eine Fehlermeldung mit einem Knopf für einen neuen Versuch. Im Rechtsklickmenü öffnet **Fehlerdetails anzeigen** die Meldung des letzten fehlgeschlagenen Abrufs. Schrift und Ersatzlogo sind im Programm enthalten.

Für den Build mit einem .NET SDK ab Version 8 im Projektordner `dotnet build src/EventWidget.csproj -c Release` ausführen. Die Windows-Dateien entstehen in `src/bin/Release/net48`.
