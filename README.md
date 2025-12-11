# ArbeitszeitBericht
Das einfache Tool zur kurzen Dokumentation von Arbeitszeiten

Dieses Projekt ist eher ein Hobbyprojekt, als etwas Ernstes und wird daher nur Updates erhalten, wenn ich gerade Zeit und Lust habe

## Funktionen
### Übersicht
- Auswerten der Arbeitszeiten
- Anzeigen der Arbeitszeiten pro Tag / pro Projekt duch Doppelklick auf den Tag / das Projekt
- 
<img width="788" height="1140" alt="grafik" src="https://github.com/user-attachments/assets/2678e8f2-04ee-4408-b4c3-14a9c9f890e7" />

### Integrierter Text Editor
- Die Anwendung verfügt nun über einen eigenen Text-Editor mit einer Vorschau auf der rechten Seite.
- Die Mini-Übersichten, die durch Doppelklick aufgerufen werden können, funktionieren natürlich nur, wenn die Datei bereits gespeichert ist oder war.

<img width="1033" height="480" alt="Screenshot 2025-12-11 114825" src="https://github.com/user-attachments/assets/943992aa-4d54-4a12-a986-c1b14b9b688d" />

## Verwendung
Die Arbeitszeiten einfach im integrierten Text-Editor oder per Hand in Txt-Dateien schreiben und dabei auf folgendes Format achten:
Der Name der Datei muss dem Format yyyyMMdd_AZ entsprechen, also z.B. 20251106_AZ. Der integrierte Text-Editor schlägt beim Anlegen einer neuen Datei immer den aktuellen Tag im richtigen Format als Dateinamen vor.
```txt
[Startzeit des Projekts] [Projektname]
[Startzeit des nächsten Projekts] [Projektname]
...
[Pausenstart]
[Pausenende und Startzeit des nächsten Projekts]
...
[Feierabendzeit] Feierabend
```
Alle Zeiten sind im Format hh:mm anzugeben.
Dabei ist die Endzeit eines Projekts immer die Startzeit des nächsten Projekts. So spart man doppeltes eintippen von Uhrzeiten.
Es gibt aktuell zwei Platzhalter, deren Zeiten **nicht** zur Gesamtzeit gerechnet werden:
"Pause" und "Feierabend" (Siehe [Beispiele](#beispiele)).

Danach noch den Ordner auswählen, in dem die Arbeitszeit Text-Dateien liegen.

Nun kann im linken Dropdown Menü der Zeitraum ausgewählt werden:
<img width="168" height="161" alt="grafik" src="https://github.com/user-attachments/assets/a231b7ba-9e08-4137-94e7-04cbcaf2426e" />
Es wird immer der aktuelle Tag / die aktuelle Woche / der aktuelle Monat oder das aktuelle Jahr ausgewählt. Mit den darunterliegenden Pfeil-Buttons kann der Zeitraum zusätzlich angepasst werden, sodass z.B. die letzte Woche oder der vorletzte Monat o.Ä. ausgewertet werden kann.
<img width="169" height="128" alt="grafik" src="https://github.com/user-attachments/assets/1b5fef3d-5375-4a37-91b3-821d527fde76" /> <img width="165" height="129" alt="grafik" src="https://github.com/user-attachments/assets/99f5f156-58d1-408e-b5cc-cd7a72618d98" /> <img width="165" height="126" alt="grafik" src="https://github.com/user-attachments/assets/d4f37b56-e306-4d50-b74e-8d2e9da9c4cc" />

### Beispiele
01.01.1970
```txt
0800 Arbeitszeiten eintragen
0815 Beispielprojekt 1
0900 Daily
0930 Beispielprojekt 2
1230 Pause
1300 Beispielprojekt 1
1700 Feierabend
```
Hier zählt die Zeit von 12:30 bis 13:00 Uhr **nicht** als Arbeitszeit, wodurch die Gesamtzeit für den 01.01.1970 8:30 h beträgt.

02.01.1970
```txt
0800 Arbeitszeiten eintragen
0815 Beispielprojekt 3
0900 Daily
0930 Beispielprojekt 1
1230 Pause
1300 Beispielprojekt 2
1630 Feierabend
```
