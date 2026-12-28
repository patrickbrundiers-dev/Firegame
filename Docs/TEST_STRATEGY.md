# TEST STRATEGY

## Testebenen
- NUnit (`Tests/`): Domain-Regeln, Zustandsautomaten, Brand-/Wasserregeln, Auftragsvalidierung.
- Godot-Testszenen (`Game/Tests/`): Szenenintegration, Auswahl, Input, Navigation, Fahrzeugbewegung, Interaktionen.
- Build Smoke Test: Windows x64 Start, Hauptmenü, Laden/Starten einer Testmission, Speichern/Laden.

## Kritische Testfälle
1. Einzel- und Mehrfachauswahl.
2. Befehl an ungültiges Ziel.
3. Einheit erreicht Ziel.
4. Weg blockiert und KI meldet Blockade.
5. Auftrag abbrechen/neu zuweisen.
6. Personal ohne erforderliche Qualifikation.
7. Feuer breitet sich nach definierten Regeln aus.
8. Löschmittel reduziert Brandintensität korrekt.
9. Wasserquelle erschöpft.
10. Rettungsziel erreicht und Zustand aktualisiert.
11. Mission wird korrekt abgeschlossen.
12. Save/Load erhält relevante Zustände.
13. Alte/ungültige Savegame-Version wird sicher behandelt.

## Qualitätskriterien
- Keine unbehandelten Exceptions in Kernabläufen.
- Reproduzierbare Tests mit kontrolliertem Zufall.
- Keine Tests als bestanden melden, wenn sie nicht ausgeführt wurden.
- Performance-Budgets nach erster messbarer Baseline festlegen, nicht willkürlich erfinden.
