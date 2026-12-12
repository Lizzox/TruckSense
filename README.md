# TruckSense

Eine freie Windows-App für **Euro Truck Simulator 2 und Sony DualSense**, mit schwarzem Dashboard, adaptiven Triggern, LED-Lauflichtern und Stickdrift-Test.

**Version 0.5.0 Preview** · Windows 10/11 x64 · C# / WPF / .NET 8 · MIT für eigenen Code, CC BY 4.0 für Modell und abgeleitete Renderansicht.

## Herunterladen und starten

Das Windows-x64-ZIP aus den Releases vollständig entpacken und `TruckSense.exe` starten. Eine ältere TruckSense-Instanz vorher schließen. Das portable Paket enthält .NET; kein SDK, Browser oder WebView2 erforderlich. Es werden keine Administratorrechte oder Controller-Treiber benötigt.

1. DualSense per USB anschließen oder über Windows per Bluetooth koppeln.
2. Für Live-Daten das unten beschriebene SCS-Plugin installieren und einen ETS2-Spielstand laden.
3. Unter **Controller** Licht und Widerstand kurz testen. Unter **Einstellungen** Stärke, Helligkeit und Fahrprofil wählen.

Die App ist ein eigenständiges Community-Projekt und steht nicht mit Sony oder SCS Software in Verbindung.

## Enthaltene Funktionen

| Bereich | Verhalten |
| --- | --- |
| Dashboard | Speed, Beschleunigung, Kraftstoff, RPM, Gang, Retarder, Rollwinkel, Kühlwasser, Öl, Druckluft, Spannung, Kilometerstand und Route |
| Adaptive Trigger | L2-Brems- und R2-Gaswiderstand aus Telemetrie, mit drei Fahrprofilen |
| Licht | Gemeinsames RGB-Licht für Blinker, Bremse und Warnungen; alternativ RPM, Regenbogen oder statisch |
| Spieler-LEDs | Links: rechts nach links auffüllen. Rechts: links nach rechts. Warnblinker: Mitte nach außen |
| Vibration | Klassische Motor-/Beschleunigungsvibration, einstellbar |
| Controlleransicht | Fester Render des echten GLB-Modells; kein Drehen, Zoomen oder Live-3D-Rendering |
| Stickdrift | Ruhemessung beider Sticks, Mustererkennung, automatische Achsen-Totzonen und Vorschau |
| ETS2-Totzonen | Optionaler Profil-Fix mit Vorschau, vollständigem Backup und Rückgängig |
| Demo | Eindeutig gekennzeichnet; keine Telemetrie-Effekte am echten Controller |

Die beiden seitlichen RGB-Streifen können über die verwendete HID-Schnittstelle nur gemeinsam gesteuert werden. Die fünf weißen Spieler-LEDs sind einzeln schaltbar. Jeder ETS2-Blinkbeginn startet das entsprechende Lauflicht neu; die Aus-Phase bleibt dunkel. Ein vollständiger Sweep dauert ca. 320 ms. Sehr kurze Blinkphasen können ihn vorher beenden. Im Telemetrie-Lichtmodus haben Blinker Vorrang vor Bremslicht und Warnungen. Systemwarnungen leuchten dauerhaft, ohne unbeabsichtigtes Dauerblinken.

**Alle Effekte stoppen** schaltet die Hardwareeffekte aus. Bei Pause, fehlenden Spieldaten und regulärem Schließen werden die Trigger freigegeben und die Vibration gestoppt. Bei hartem Prozessabbruch kann keine letzte Rücksetzung garantiert werden; Controller neu verbinden.

## Ressourcenverbrauch

0.5 entfernt den WebView-/WebGL-Dauerbetrieb vollständig aus der App. Die feste Modellansicht wird einmal dekodiert und als eingefrorenes WPF-Bild wiederverwendet. Das originale GLB und das optionale Renderwerkzeug bleiben im Quellcode, werden aber nicht zur Laufzeit geladen.

- Tacho: nur bei Änderungen, maximal 30 Animationsschritte/s; keine fortlaufenden Frames im Stillstand.
- UI: maximal 10 Updates/s; versteckte Seiten und minimierte Fenster überspringen normale UI-Arbeit.
- Driftmessung: weiterhin ca. 30 frische Stichproben/s während des kurzen Tests.
- Hardwareeffekte: weiterhin ca. 30 Updates/s; gleiche HID-Ausgaben werden zusammengefasst. Minimieren schaltet die benötigte Controllersteuerung nicht ab.
- Telemetrie: unveränderte Frames werden wiederverwendet; fehlendes Plugin wird mit Retry-Abstand geprüft.

Lokale Vergleichsmessungen und ihre Grenzen stehen in [PERFORMANCE.md](PERFORMANCE.md). Ressourcenwerte hängen von Rechner, Spielzustand und aktiven Effekten ab.

## ETS2-Telemetrie

TruckSense liest `Local\SCSTelemetry` des [RenCloud/scs-sdk-plugin](https://github.com/RenCloud/scs-sdk-plugin), **Plugin-Revision 12**. Andere Layouts werden ausdrücklich abgelehnt.

1. x64-Plugin aus den [offiziellen Releases](https://github.com/RenCloud/scs-sdk-plugin/releases) beziehen. Die DLL ist nicht im TruckSense-Paket enthalten.
2. `scs-telemetry.dll` nach `<SteamLibrary>\steamapps\common\Euro Truck Simulator 2\bin\win_x64\plugins\` kopieren.
3. ETS2 neu starten, SDK-Hinweis bestätigen und einen Spielstand laden.

**ETS2 LIVE** zeigt aktuelle Daten. Menüs zeigen **ETS2 PAUSIERT** mit letzten Werten; es wirken keine Fahr-Effekte. Der Decoder kontrolliert Plugin-Revision, Spielkennung und die Aktualität des Simulationstimestamps. Die Shared-Memory-Daten werden ausschließlich gelesen.

## Stickdrift und Fix

Unter **Stickdrift → Test starten** den Controller knapp 8 Sekunden unberührt ablegen: 1,5 s zum Loslassen, danach 6 s Messung. Trigger und Vibration pausieren währenddessen. Beide Sticks werden getrennt auf Ruheversatz, Rauschen und wiederholte Ausreißer geprüft. Aus den Messwerten entstehen passende Totzonen pro Achse. Die grüne Vorschau zeigt den gefilterten Wert. Starke Bewegung, zu wenige frische Daten und einzelne unklare Ausreißer sperren den automatischen Fix.

Die Vorschau verändert **keine Spiel-Eingaben**. TruckSense erzeugt keinen virtuellen Controller. Für den eigentlichen ETS2-Fix:

1. ETS2 beenden.
2. **ETS2-Fix übernehmen** wählen und die `controls.sii` des gewünschten Profils öffnen.
3. Die angezeigte Zuordnung prüfen: Standardachsen x/y = linker Stick, rx/ry = rechter Stick. Bei abweichendem Steam-Remapping nicht ungeprüft übernehmen.
4. Nach Übernehmen werden ausschließlich `c_steer_dz`, `c_lr_dz` und `c_ud_dz` geändert. Ein vollständiges Backup liegt neben der Datei.

**Rückgängig** stellt das Backup in derselben App-Sitzung wieder her, sofern Profil und Backup inzwischen unverändert sind. Nach Neustart ist das Backup weiterhin neben `controls.sii` vorhanden und kann manuell wiederhergestellt werden. Andere Geräte/Mischbelegungen und unbekannte Achsformeln werden abgelehnt. Die Umsetzung folgt den [SCS-Eingabeeinstellungen](https://eurotrucksimulator2.com/input_config.php).

Eine Totzone verdeckt Drift und kann Präzision im Zentrum kosten; sie repariert keinen Sensor. Die kurze Ruhemessung ist eine Mustererkennung, keine sichere Hardwarediagnose oder vollständige Reichweitenprüfung. Für andere Spiele/Steam zeigt sie zusätzlich eine radiale Empfehlung, schreibt dort aber keine Einstellungen.

## Selbst bauen

Windows x64, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) und Node.js für die Asset-Prüfung:

```powershell
dotnet run --project tests/TruckSense.Tests -c Release
node tests/verify-viewer.cjs
dotnet build src/TruckSense.App/TruckSense.App.csproj -c Release
dotnet publish src/TruckSense.App/TruckSense.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/windows
```

`./build.ps1` führt Prüfungen und Paketbau aus. Der optionale Hardwaretest erfordert einen angeschlossenen Controller und eine vorher geschlossene TruckSense-Instanz:

```powershell
dotnet run --project tests/TruckSense.Tests -c Release -- --hardware
```

Der Hardwaretest liest Eingaben und sendet neutrale Ausgabepakete ohne Widerstand oder Vibration. Die automatische Testsuite deckt Telemetrie, Cache/Aktualität, Effekte, Blinkphasen, Report-Encoder, Bluetooth-CRC, Driftanalyse und Dateisicherheit des Profil-Fixes ab. Sie ersetzt keine Hardwareprüfung des Fahrgefühls.

Die fest mitgelieferte Modellansicht lässt sich mit `tools/RenderModel` aus `src/TruckSense.App/Viewer` reproduzieren. **Nur dieses optionale Asset-Werkzeug** verwendet WebView2/Three.js. Beispiel nach `dotnet build tools/RenderModel/RenderModel.csproj`:

```powershell
dotnet run --project tools/RenderModel -- <absoluter-Viewer-Ordner> <absolute-Ausgabe.png> <absoluter-Arbeitsprofilordner>
```

## Datenschutz und Grenzen

Kein Konto, Cloud-Dienst, eingehender Netzwerkport oder Analyse-Tracking. Einstellungen liegen unter `%LOCALAPPDATA%\TruckSense\settings.json`. Modell und Symbole sind lokal eingebettet. Nachweislinks öffnen sich nur durch Benutzerklick im Standardbrowser.

Standard-DualSense-USB-Eingaben und HID-Ausgaben wurden auf Windows geprüft. **Bluetooth und DualSense Edge benötigen weitere Hardwaretests.** Die Edge-Geräte-ID wird erkannt, zusätzliche Edge-Tasten sind noch nicht zugeordnet. Audio-Haptik, Lautsprecher und Mikrofon-Audio sind nicht implementiert. Die Spielbelegung bleibt in ETS2/Steam; die App erzeugt keinen virtuellen Xbox-Controller.

Bei überschriebenen Effekten nur eine Ausgabesoftware verwenden: DSX, DS4Windows, andere ETS2-Triggerprogramme und Steam Input können konkurrierende HID-Ausgaben senden. Für Akkuwerte meldet der Controller grobe 10-%-Intervalle.

## Mitwirken und Lizenz

Fehlerberichte bitte mit Windows-Version, USB/Bluetooth, Modell und reproduzierbaren Schritten. Keine Controller-Seriennummern oder privaten Spielprofile veröffentlichen.

[LICENSE](LICENSE) · [Drittanbieter und Modellnachweis](THIRD-PARTY-NOTICES.md) · [Änderungen](CHANGELOG.md) · [Prüfprotokoll](VALIDATION.md)
