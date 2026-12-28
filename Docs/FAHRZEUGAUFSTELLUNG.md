# Aufstellung der Fahrzeuge am Einsatzort

Das Spiel weist jedem Fahrzeug beim Alarmieren einen Halteplatz zu (`Logic/Application/Dispatch/ScenePlan.cs`). Der Spieler kann jedes Fahrzeug danach umstellen oder unterwegs anhalten. Die Automatik fährt es dann nicht zurück. „Zum Einsatzort fahren“ bringt es auf den vorgesehenen Platz, „Nah heranfahren“ näher an das Gebäude.

## Regeln im Spiel

| Einsatz | Fahrzeug | Platz |
|---|---|---|
| Brand | erstes Löschfahrzeug | fährt vorbei und hält 20 m hinter dem Gebäude, bei Fahrzeugbränden 14 m |
| Brand | zweites Löschfahrzeug | 20 m vor dem Gebäude, weitere abwechselnd dahinter |
| Brand | Drehleiter | auf der Straße auf Höhe des Eingangs, dieser Platz bleibt für sie frei |
| Brand | Rüst- und Gerätewagen | hinter dem ersten Löschfahrzeug |
| Brand | Rettungsdienst | vor dem zweiten Löschfahrzeug, die Abfahrt bleibt frei |
| Brand | Einsatzleitwagen | 31 m vor dem zweiten Löschfahrzeug in Anfahrtsrichtung, wer später kommt, fährt an ihm vorbei |
| Unfall | Einsatzleitwagen | 26 m vor dem Löschfahrzeug |
| Unfall | Löschfahrzeug | 10 m vor der Unfallstelle als Schutz gegen den Verkehr |
| Unfall | Rüstwagen | 10 m hinter der Unfallstelle |
| Unfall | Rettungsdienst | dahinter mit freier Abfahrt |
| Notfall | Rettungsdienst | direkt am Eingang, alle anderen halten Abstand |
| Alle außer Notfall | Polizei | 48 m weiter außen, beim zweiten Wagen auf der anderen Seite |

Einmündungen bleiben frei. Endet die Straße oder ist ein Platz vergeben, rückt das Fahrzeug weiter. Liegt das Gebäude abseits der Straße, gilt der nächste Punkt auf der Straße.

## Quellen

- [Landesfeuerwehrschule Baden-Württemberg, Einsatztaktik Brandeinsatz](https://www.lfs-bw.de/fileadmin/LFS-BW/themen/lernunterlagen/f3/dokumente/F3_Einsatztaktik_Brandeinsatz.pdf): rund 20 m am Objekt vorbei oder 20 m davor, gemessen ab Gebäudekante, außerhalb des Trümmerschattens, Fläche für die Drehleiter frei.
- [AGBF, Flächen für die Feuerwehr](https://www.hr6.tum.de/fileadmin/w00bjm/feuerwehr/VB/Flaechen_fuer_die_Feuerwehr_AGBF.pdf): Aufstellfläche der Drehleiter 3 bis 9 m vor der Wand.
- [Fachinformation Verkehrsunfall Pkw](https://bastheim.feuerwehren.bayern/media/filer_public/40/38/4038986a-563c-4b18-84bf-f43a7757f54a/fachinfo_verkehrsunfall_pkw.pdf): Arbeitsbereich mit 5 m Radius, Fahrzeuge außerhalb, freie Zu- und Abfahrt für den Rettungsdienst.
- [Feuerwehr Nördlingen, Planübung Verkehrsunfall](https://noerdlingen.feuerwehren.bayern/media/filer_public/a8/5d/a85d39ac-d0cf-4c14-a1f3-3520a2eaa8cd/al_thl_planubung_verkehrsunfall_standarteinsatz_04042022_1.pdf): Platz des Rüstwagens, Absicherung durch die Polizei.
- [Hessische Landesfeuerwehrschule, Verkehrsabsicherung](https://hlfs.hessen.de/sites/hlfs.hessen.de/files/2023-11/wf-ausbildung-lf7_lernu_verkehrsabsicherung_01.00.00.pdf.pdf): Warnung 100 m innerorts, 200 m außerorts.
- [Brandwacht, Raumordnungen](https://prod.brandwacht.bayern.de/mam/archiv/beitraege_pdf/bw_1_2019_s30-33_raumordnungen_feuerwehr_rettungswesen.pdf): Halteplatz der Rettungsmittel, abfahrbereit und nah an der Patientenablage.

## Vereinfacht

- Der größere Abstand am Unfall (rund 30 m in den Schulungsbildern) ist auf 10 m verkürzt, damit die Wege im Spiel kurz bleiben.
- Die Drehleiter hält auf der Straße. Ob der Wandabstand passt, prüft das Spiel beim Anlegen der Leiter.
- Hinter dem letzten Fahrzeug auf der Straße stehen fünf Leitkegel schräg vom Rand zur Mitte (`WarningCones`). Wer schon an der Einsatzstelle vorbeigefahren ist, zählt nicht als letztes Fahrzeug. Sie stehen von selbst da und verschwinden beim Abrücken, niemand trägt sie. Die Abstände sind kürzer als in der Wirklichkeit. Warndreiecke fehlen.
