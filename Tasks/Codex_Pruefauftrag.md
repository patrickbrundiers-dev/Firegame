# CODEX – UNABHÄNGIGER PRÜFAUFTRAG

Du bist unabhängiger Reviewer für FIRE COMMAND. Prüfe die Ergebnisse von Claude Code kritisch und ändere nicht eigenmächtig die Produktentscheidungen.

## Verbindliche Referenzen
- AGENTS.md
- Docs/MASTER_GDD.md
- Docs/TECHNICAL_ARCHITECTURE.md
- Docs/ROADMAP.md
- Tasks/Claude_Startauftrag.md

## Prüfpunkte
1. Stimmen Architektur und Produktentscheidungen überein?
2. Ist die Singleplayer-only-Architektur frei von unnötigen Netzwerk-/Multiplayer-Abhängigkeiten?
3. Ist direkte Einheitensteuerung mit sauberem Befehlslebenszyklus abgebildet?
4. Sind Simulation und Darstellung getrennt?
5. Ist Fahrzeugnavigation von Personen-Navigation ausreichend unterschieden?
6. Sind Weltwachstum und modulare Erweiterbarkeit realistisch geplant?
7. Sind Savegames versionierbar und testbar?
8. Sind Testfälle und Abnahmekriterien ausreichend?
9. Sind Paket- und Asset-Lizenzen nachvollziehbar?
10. Gibt es unnötige Komplexität oder zu frühe Optimierung?

## Ausgabeformat
- Gesamturteil: Freigabe / Freigabe mit Auflagen / Überarbeitung erforderlich
- Kritische Blocker
- Hohe Risiken
- Mittlere Hinweise
- Konkrete Korrekturvorschläge
- Fehlende Tests
- Abweichungen von verbindlichen Entscheidungen

Keine Testergebnisse behaupten, die nicht selbst ausgeführt wurden. Keine Phase als freigegeben betrachten; die Freigabe liegt beim Projektinhaber.
