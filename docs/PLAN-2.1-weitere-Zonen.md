# No Big Truck Revisited 2.1 – weitere Lieferbeziehungen

Stand: 06.12.2026. Nur Konzept, noch kein Code. Grundlage: NBT 2.0.0 (`dev/2.0`), Spiel 1.21.2-f5
(Assembly-CSharp aus `GameBaseline\1.21.2-f5_2026-11-24\dll`, mit ilspycmd dekompiliert), AVO-Worktree
`CS-AdvancedVehicleOptions-1.11` (nur gelesen), Vehicle Selector (`VehicleSelector-master`, nur gelesen).

## 1. Was NBT 2.0 heute abdeckt

1. Gefiltert wird nur das Gut **Goods** (`Manager.GetRandomVehicleInfo`: `material == Goods`, sonst Spiel-Auswahl).
2. Ziele: nur Gewerbe (Low, High, Eco, Leisure, Tourist, Wall-to-wall). `TargetBuildingTypes.All` enthält nur diese.
3. Quellen: Zonen-Industrie (Service `Industrial`), Außenverbindung, „Lager“ (Service `PlayerIndustry` – das sind
   **alle** Industries-DLC-Gebäude, gepatcht ist aber nur `WarehouseAI.StartTransfer`).
4. Umleitungs-Prefix (`CargoTruckAI.StartTransfer`): ebenfalls nur Goods.

Nebenbefunde aus dem Spielcode (betreffen 2.0, ohne Auswirkung auf Spieler):

1. Der Transpiler auf `IndustrialExtractorAI.StartTransfer` greift nie: Extraktoren liefern nie Goods, nur Rohstoffe.
2. Der Transpiler auf `CargoTruckAI.ChangeVehicleType` ersetzt die Auswahl des **Güterzugs/-schiffs** (Level 4) am
   Bahnhof, nicht die eines Lkw. Quelle und Ziel sind dort Bahnhöfe, keine Regel passt – wirkungslos. Der Lkw selbst
   bleibt im Zug das Modell, das beim Start gewählt wurde.
3. `Manager.GetTransferVehicleService` hat vertauschte Parameternamen (`targetBuildingId` ist die Quelle). Die Werte
   kommen richtig an, nur die Namen sind irreführend – beim Umbau gleich bereinigen.

## 2. Was der Spielcode liefert (Auswahlregeln)

**Wer schickt Lkw los und wie wird das Fahrzeug gewählt?**

| Gebäude-KI | Gut | Fahrzeugwahl | NBT 2.0 |
|---|---|---|---|
| `IndustrialExtractorAI` (Zonen-Extraktor) | Logs, Grain, Oil, Ore | Klasse des Gebäudes, Stufe = Gebäudestufe | gepatcht, filtert nie |
| `IndustrialBuildingAI` spezialisiert | Lumber, Food, Petrol, Coal | Klasse des Gebäudes | gepatcht, filtert nie |
| `IndustrialBuildingAI` allgemein | Goods | IndustrialGeneric, Stufe 1–3 | **gefiltert** |
| `OutsideConnectionAI` | Ore/Oil/Grain/Logs (Stufe 2), Coal/Petrol/Food/Lumber (Stufe 1), Goods | feste Klasse je Gut | nur Goods |
| `WarehouseAI` | gelagertes Gut | `WarehouseAI.GetTransferVehicleService` | nur Goods |
| `ExtractingFacilityAI` (Industries-DLC) | Rohstoff des Gebiets | `GetTransferVehicleService`, Stufe 1 | **nicht gepatcht** |
| `ProcessingFacilityAI` inkl. `UniqueFactoryAI` | Zwischenprodukte, Luxusgüter | `GetTransferVehicleService`, Stufe 1 oder 2 | **nicht gepatcht** |
| `WarehouseStationAI` (Lager mit Gleisanschluss) | Gut des Elternlagers | `GetTransferVehicleService`, je Angebot mehrere Lkw | **nicht gepatcht** |
| `FishFarmAI`, `FishingHarborAI` | Fish | eigene Fahrzeugwahl des Spiels (`GetSelectedVehicle`), sonst Fishing-Klasse | nicht betroffen |
| `ServicePointAI` (Fußgängerzone) | Waren aus der Zone nach außen | feste Klasse je Gut | nicht betroffen |

`GetTransferVehicleService` ordnet so zu: Erz-Kette → IndustrialOre, Holz-Kette → IndustrialForestry,
Öl-Kette → IndustrialOil, Getreide/Mehl → IndustrialFarming, Tierprodukte → PlayerIndustryFarming,
Luxusgüter → PlayerIndustry, Goods → IndustrialGeneric, Fish → Fishing.

**Wer empfängt?**

1. Gewerbe: Goods **und Luxusgüter** (`CommercialBuildingAI` legt reihum auch ein Angebot für LuxuryProducts an).
2. Spezialisierte Zonen-Industrie: ihren Rohstoff (Logs, Grain, Oil, Ore).
3. Allgemeine Zonen-Industrie: Lumber/Food/Petrol/Coal und dazu ein Industries-Produkt (Planed Timber, Paper,
   Flours, Animal Products, Petroleum, Plastics, Metals, Glass).
4. Industries-DLC: Verarbeitung und Unique Factories ihre Eingänge, Lager ihr Lagergut.
5. Außenverbindungen nehmen Industries-Produkte nur als Export an; importiert werden sie nie.

**Wohngebiete (Vermutung bestätigt):** `ResidentialBuildingAI` kennt nur die Transfers Family/Single (Einzug, mit
Privatautos). Wohngebäude verlangen keinen Lkw-Zugang, es gibt keine Warenlieferung. Nichts zu tun.

**Büros:** High-Tech-Büros erzeugen Goods, übergeben sie aber ohne Fahrzeug direkt an den Abnehmer. Nichts zu tun.

**Fußgängerzonen (Plazas & Promenades):** Gewerbe in der Zone wird ohne Fahrzeug vom Service Point versorgt.
Lkw fahren nur zum Service Point bzw. von dort nach außen. Ein eigener Zieltyp „Service Point“ wäre möglich,
gehört aber nicht zu diesem Wunsch (siehe offene Fragen).

## 3. Was die Nutzer vermutlich meinen

1. **Industrie → Industrie**: echte Lücke. Rohstoffe und Zwischenprodukte werden heute nie gefiltert, weder in der
   Zonen-Industrie noch im Industries-DLC.
2. **Industrie → Gewerbe**: Goods sind abgedeckt, aber **Luxusgüter** (Unique Factories und Lager mit Luxusgütern
   an Gewerbe) nicht. Das ist sehr wahrscheinlich die gemeinte Lücke.
3. **Wohngebiete**: keine Lieferungen, kein Handlungsbedarf.

## 4. Vorschlag für 2.1

### 4.1 Quell- und Zieltypen

Quellen (bisher 3, neu 4):

1. Zonen-Industrie (wie bisher; Extraktoren und Verarbeitung).
2. Außenverbindung (wie bisher).
3. Lager (`WarehouseAI`, neu auch `WarehouseStationAI`) – Zuordnung künftig über die Gebäude-KI, nicht über den Service.
4. **Neu: Industriegebiet (Industries-DLC)**: Extraktion, Verarbeitung, Unique Factories.

Ziele (bisher 6, neu 7):

1. Die 6 Gewerbetypen wie bisher.
2. **Neu: Zonen-Industrie** (spezialisiert und allgemein) – der Schwerpunkt von 2.1.

**Industries-DLC-Gebäude (Verarbeitung, Unique Factories) sind als Ziel ausgeklammert** (Entscheidung 06.12.2026):
große Grundstücke, hoher Durchsatz, Gefahr für Lieferketten. Als **Quelle** bleibt „Industriegebiet“ drin, denn
sonst würden Luxusgüter an Gewerbe und Industries-Produkte an die allgemeine Zonen-Industrie nicht gefiltert.

**Lager sind als Ziel ausgeklammert** (Entscheidung 06.12.2026): Sie haben ohnehin große Grundstücke, und kleine
Lkw beim Einlagern könnten ganze Lieferketten zum Erliegen bringen. Als Quelle bleiben Lager drin.
Außenverbindung und Katastrophenschutz bleiben als Ziele ebenfalls weg (Export bzw. ohne Sinn).

### 4.2 Welche Güter

Kein Güter-Auswahlfeld je Regel. Gefiltert wird jedes Industrie-Gut (Goods, Luxusgüter, alle Rohstoffe und
Zwischenprodukte); welche davon betroffen sind, ergibt sich aus dem Zieltyp. Fisch und Post bleiben außen vor
(eigene Fahrzeugwahl des Spiels bzw. keine Lkw-Regel).

### 4.3 Regeldatei

1. Gleiches Format wie bisher, neue Bits: Quelle 8 = Industriegebiet; Ziel 32 = Zonen-Industrie (Bit gibt es schon).
   Bit 128 (Lager) bleibt ungenutzt und gehört nicht zu `All`; ein Ziel-Bit für das Industriegebiet gibt es nicht.
2. Neues Attribut `<Config Version="2">`. Eine Datei ohne Version wird beim Lesen auf die alten Bits begrenzt
   (Quelle & 7, Ziel & 543). So schaltet eine alte 1.x-Datei mit zufällig gesetzten Bits 32/128 nichts Neues frei.
3. Bestehende Regeln wirken unverändert weiter, die neuen Ziele sind aus. Neue Regel: wie bisher alle Gewerbetypen.
4. **Entschieden 06.12.2026:** Regeln mit allen 3 alten Quellen (Source = 7) bekommen beim ersten Lesen ohne
   Version die neue Quelle „Industriegebiet“ automatisch dazu (Source = 15), damit Luxusgüter an Gewerbe ohne Zutun
   gefiltert werden. Danach wird die Datei mit `Version="2"` gespeichert, die Umstellung passiert also nur einmal.
   Regeln mit nur einzelnen Quellen bleiben unverändert. Keine Rückfrage im Spiel, damit es kein Durcheinander
   gibt. Die neuen Ziele bleiben in alten Regeln aus: Was nicht angehakt ist, wird nicht eingeschaltet.
   Hinweis im Changelog und in der „What's new“-Meldung.

### 4.4 Optionsseite

1. Quellen: eine Zeile mit 4 Checkboxen.
2. Ziele: die 6 Gewerbe-Checkboxen wie bisher, darunter eine dritte Zeile mit „Zonen-Industrie“.
3. Größe prüfen und die Zahlenfelder wie bisher (gelten für alle Ziele).
4. **Pflicht-Hinweis** (Entscheidung 06.12.2026) unter den Regeln: Für Zonen-Industrie braucht es in AVO als groß
   markierte **und** kleine Lkw der Rohstoff-Klassen (ggf. über die Lkw-Zuordnung von AVO 1.11), sonst ändert sich
   nichts. Dazu im Log einmal je Fahrzeugklasse: „keine kleinen Lkw, große werden weiter benutzt“.
5. Empfehlung im Tooltip und in der Workshop-Beschreibung: Bei Zonen-Industrie „Größe prüfen“ nutzen (z. B. nur bis
   2×2 oder 3×3), damit große Industrielose weiter große Lkw bekommen. Das Thema wird auch bei NBT evo diskutiert.
6. Neue globale Option (siehe 4.6): „Große Lkw mit Rohstoffen unterwegs abweisen“.
7. Regelhöhe wächst um etwa 30 px. Etwa 5 neue Übersetzungstexte (Quelle, Ziel, Hinweis, Option + Tooltip),
   Crowdin, 24 Sprachen.

### 4.6 Umleitungen bei Rohstoffen (Entscheidung 06.12.2026)

Beim **Losschicken** wählt NBT immer einen kleinen Lkw, wenn eine Regel greift. Die Frage ist nur, was mit einem
großen Lkw passiert, der **unterwegs** ein neues Ziel sucht (Restladung, Ankunft per Güterzug, Ziel weggefallen).

1. Waren und Luxusgüter: wie in 2.0 – ein großer Lkw wird abgewiesen und fährt zurück.
2. Rohstoffe und Zwischenprodukte: Standard **nicht abweisen**; der große Lkw liefert trotzdem. Sinn: Eine Lieferung
   soll lieber ankommen als zurückfahren (Versorgung geht vor Optik).
3. Globale Checkbox auf der Optionsseite, Standard aus: „Große Lkw mit Rohstoffen und Zwischenprodukten unterwegs
   ebenfalls abweisen“. Gespeichert in den Mod-Einstellungen, nicht in der Regeldatei.

**Transfer Manager CE und Extended (Workshop 2804719780 und 3715612005, beide 3.1.41, gleicher Code, 07.12.2026):** „Autofill" lädt zusätzliche, zufällig
gewählte LKW auf importierende Züge, Schiffe und Flugzeuge. Ihr Ziel bekommen sie unterwegs, noch ohne Startgebäude;
deshalb griff bisher keine Regel. Jetzt zählt das Startgebäude des Zuges/Schiffes/Flugzeugs (Aussenverbindung), und der
NBT-Prefix läuft mit hoher Priorität vor dem des Transfer Managers.
Test 07.12.2026 mit Abweisen: kein großer Autofill-LKW kam durch, aber abgewiesene bewerben sich immer wieder und
verbrauchen Anfragen (Läden rund 14 %, Petrol rund 53 %). Entscheidung des Users: **tauschen statt abweisen** (der LKW
wird an Bord durch einen kleinen ersetzt; gibt es keinen, fährt der große). Abweisen nur mit der Option „Schwerer
Modus" (Standard aus, mit Warnung). Sie steht im Bereich „Kompatibilität: Transfer Manager", der nur erscheint, wenn
Transfer Manager CE oder Extended aktiv ist.

### 4.7 Vehicle Selector (geändert 07.12.2026: Verbesserung in 2.1 vorgezogen)

1. Hat der Spieler für ein Gebäude in Vehicle Selector Fahrzeuge ausgewählt, gilt diese Auswahl. Geändert 08.12.2026:
   Gilt eine Regel, nimmt NBT daraus die kleinen Lkw; stehen nur große in der Liste, bleibt es bei ihnen. Anlass:
   Elarpis Bericht, 507 von 537 großen Lkw an Läden kamen aus Listen mit 45/48 Lkw an 54 Gebäuden. Technik: Postfix auf
   `ChooseVehicle` in `StartTransferPatches` und `WarehouseStartTransferPatch` von Vehicle Selector, Liste über
   `VehicleControl.GetVehicles`. Fehlt etwas davon, hat die Auswahl wie bisher Vorrang.
2. Ohne Auswahl ruft Vehicle Selector die Zufallswahl des Spiels auf (`VehicleManager.GetRandomVehicleInfo`). Dort
   setzt NBT einen Prefix an (nur bei aktivem Vehicle Selector) und wendet seine Regeln an. Die Dispatch-Marker
   liefern Quelle, Ziel und Gut.
3. Außenverbindungen und Lager mit Gleisanschluss: NBT filtert wie ohne Vehicle Selector.
4. Umleitungen unterwegs: nach 4.6.

In 2.0 hielt sich NBT bei aktivem Vehicle Selector an Industrie und Lagern ganz heraus, auch ohne Auswahl.

### 4.5 Patches

1. Neu: Transpiler auf `ExtractingFacilityAI.StartTransfer`, `ProcessingFacilityAI.StartTransfer` (deckt Unique
   Factories mit ab, sie überschreiben die Methode nicht) und `WarehouseStationAI.StartTransfer`. Alle rufen
   `WarehouseAI.GetTransferVehicleService` mit gleicher Signatur und Argument-Reihenfolge auf; der vorhandene
   Lager-Transpiler passt.
2. Dazu je ein Dispatch-Marker (Prefix + Finalizer), damit der Umleitungs-Prefix neu erzeugte Lkw in Ruhe lässt.
3. `Manager.GetRandomVehicleInfo`: statt `Goods` eine feste Liste der Industrie-Güter. Umleitungs-Prefix: Waren und
   Luxusgüter immer, Rohstoffe/Zwischenprodukte nur mit der Option aus 4.6.
4. Quell-/Zieltyp über die Gebäude-KI bestimmen (`WarehouseAI`/`WarehouseStationAI` → Lager,
   `ExtractingFacilityAI`/`ProcessingFacilityAI` → Industriegebiet, `IndustrialBuildingAI`/`IndustrialExtractorAI`
   → Zonen-Industrie). Als Ziel zählt nur Zonen-Industrie.
5. Vehicle Selector: siehe 4.7.
6. GameScan: die 3 neuen Ziele in `05_patch_targets.txt`; erwartete Logzeile dann `23 applied` (21 ohne AVO),
   inklusive der vier Raster-Patches (Abschnitt 6, Punkt 1).

## 5. Was AVO liefern muss

Stand AVO 1.10/1.11: Das Häkchen „Large Vehicle“ erscheint bei **jedem** Fahrzeug der Klasse IndustrialGeneric,
das kein Anhänger ist (`isDelivery && !isTrailer`, seit 1.10; vorher nur mit Anhänger). Für 2.1 nötig:

1. Häkchen für alle Lkw der Industrie-Klassen: Cargo-Truck-KI, Klasse Industrial (Generic, Ore, Oil, Forestry,
   Farming) oder PlayerIndustry, kein Anhänger. Das entspricht `VehicleClassChange.IsIndustryClass` aus 1.11 und
   lässt sich wiederverwenden.
2. Maßgeblich ist die **aktuelle** Klasse (nach der 1.11-Zuordnung): Ein Lkw, der von Goods zu Erz verschoben wurde,
   behält sein Häkchen und zählt bei Erz.
3. Tooltip-Text für „Large Vehicle“ erweitern (nicht mehr nur Warenlieferung an Gewerbe), Crowdin.
4. Damit hängt 2.1 an einer AVO-Version mit diesem Häkchen (frühestens 1.11.x). Mit älterem AVO funktionieren
   Industrie-Ziele nur, wenn schon Lkw anderer Klassen markiert sind – also praktisch nicht. NBT sollte das im Log
   und auf der Optionsseite sagen.

## 6. Risiken

1. **`m_isLargeVehicle` ist ein Spielfeld mit Nebenwirkungen** (gilt schon heute, wird mit mehr Lkw wichtiger):
   Das Spiel legt markierte Fahrzeuge in das Raster für Schiffe/Flugzeuge (`m_vehicleGrid2`). Die
   Kollisionsprüfung der Autos (`CarAI`) sucht nur im normalen Raster: Andere Fahrzeuge „sehen“ einen markierten Lkw
   nicht und können durch ihn fahren. Wird das Häkchen umgeschaltet, während solche Lkw unterwegs sind, sucht das
   Spiel sie beim Entfernen im falschen Raster (mögliche Folge: „Invalid list detected“ im Log). Im Spiel prüfen.
   **Entscheidung 06.12.2026: Spielfeld bleibt** (kein eigenes Kennzeichen in AVO). Begründung des Users: seit
   NBT 1.x im Einsatz, bisher keine Probleme gemeldet. Neu erzeugte Lkw sind immer im richtigen Raster; betroffen
   ist beim Umschalten nur, was in dem Moment unterwegs ist. Beim Spieltest nebenbei darauf achten.
   **Nachtrag 07.12.2026:** Elarpi meldet ineinanderfahrende Lkw (mit Foto). Das Spielfeld bleibt, aber NBT ersetzt es
   an den vier Stellen, die das Raster wählen (`Vehicle.Spawn`/`Unspawn`, `VehicleAI.SimulationStep`,
   `VehicleManager.Data.AfterDeserialize`): markierte Strassenfahrzeuge bleiben im normalen Raster. Nur aktiv, wenn
   alle vier Patches greifen. Im Spiel getestet 07.12.2026: LKW halten Abstand, „Invalid list" 780 → 0.
2. Fehlen kleine Lkw einer Klasse, nimmt NBT wie bisher die großen. Bei Rohstoff-Klassen ist das ohne
   AVO-Zuordnung der Normalfall; Spieler halten das sonst für einen Fehler. Gegenmittel: Pflicht-Hinweis und
   Logzeile (4.4).
3. Kleine Lkw laden weniger: mehr Fahrten, mehr Verkehr in Industriegebieten. Gegenmittel: „Größe prüfen“ (4.4).
4. Umleitungen: Große Rohstoff-Lkw würden abgewiesen und beladen zurückfahren. Gegenmittel: Standard
   „nicht abweisen“ (4.6).
5. `WarehouseStationAI`: Ihre Lkw laufen heute ohne Dispatch-Marker durch den Umleitungs-Prefix. Je nach Klasse
   des Bahnhofsgebäudes (vermutlich Service PublicTransport → als „Außenverbindung“ gezählt) könnten große Goods-Lkw
   schon in 2.0 beim Start abgewiesen werden und leer zurückfahren. Im Spiel prüfen; 2.1 behebt es mit dem Marker.
6. Probe-Mod `NBT-TrailerTruckProbe` muss für Rohstoff-Lkw und Luxusgüter erweitert werden.

## 7. Offene Fragen an den User

1. ~~Eigenes NBT-Kennzeichen in AVO statt `m_isLargeVehicle`?~~ Entschieden 06.12.2026: **nein, Spielfeld behalten.**
2. ~~Alte Regeln mit allen 3 Quellen automatisch um „Industriegebiet“ erweitern?~~ Entschieden 06.12.2026:
   **ja, automatisch** (siehe 4.3).
3. ~~Lager als Ziel?~~ Entschieden 06.12.2026: **vorerst nicht** (große Grundstücke, Gefahr für Lieferketten).
4. ~~Fußgängerzonen-Service-Point als Ziel?~~ Entschieden 06.12.2026: **nicht in 2.1.**
5. ~~Fisch (Sunset Harbor)?~~ Entschieden 06.12.2026: **ausgeklammert** (das Spiel hat dort eine eigene Fahrzeugauswahl).

6. ~~Industriegebiet (Verarbeitung, Unique Factories) als Ziel?~~ Entschieden 06.12.2026: **nein**, Schwerpunkt ist
   die Zonen-Industrie. Als Quelle bleibt das Industriegebiet drin (4.1).
7. ~~Hinweis auf fehlende kleine Lkw?~~ Entschieden 06.12.2026: **Pflicht** (4.4).
8. ~~Abweisung bei Rohstoffen?~~ Entschieden 06.12.2026: **als Option, Standard nicht abweisen** (4.6).

Alle Fragen sind entschieden; der Plan ist bereit zur Umsetzung (Abschnitt 8).

## 8. Arbeitsschritte (nach Entscheidung)

1. AVO: Häkchen für alle Industrie-Lkw (weiter über `m_isLargeVehicle`), eigener Branch.
2. NBT: Rules (Bits, Version, Migration), Manager (Güterliste, Typ über Gebäude-KI, Logzeile fehlende kleine Lkw),
   Umleitungs-Option, Patcher (3 Transpiler, 3 Marker), Optionsseite mit Pflicht-Hinweis, Übersetzungen.
3. GameScan erweitern, bauen (0 Fehler, 0 Warnungen).
4. Probe-Mod erweitern; Spieltest: Zonen-Extraktor → Spezialindustrie, Spezialindustrie → allg. Industrie,
   Industries-Verarbeitung → allg. Zonen-Industrie, Unique Factory → Gewerbe (Luxusgüter), Lager → Gewerbe;
   unverändert große Lkw bei Lieferungen ins Lager und ins Industriegebiet; Umleitung eines großen Rohstoff-Lkw mit
   Option an/aus; alles mit und ohne Vehicle Selector.
5. Changelog mit AI-Disclaimer, Workshop-Text (Größe prüfen, Vehicle Selector), erst Testpaket für 1–2 Tester,
   dann Release 2.1.0.
