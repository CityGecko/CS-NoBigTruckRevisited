# Changelog – No Big Truck Revisited

Continuation of No Big Truck by MacSergey (MIT). Game version 1.21.2-f5.
Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3846463309

**AI Disclaimer:** With release of No Big Truck Revisited 2.0.0, parts of this mod have been co-authored by Anthropic Claude. All commits are reviewed, confirmed and tested by myself on my own machine/in my local environment.

## 2.1.0 (2026-12-09)

**New delivery relations** (plan: `docs/PLAN-2.1-weitere-Zonen.md`)
- New target type Zoned industry (specialized and generic): raw materials and intermediate products
  (ore, oil, logs, grain, coal, petrol, lumber, food and the Industries DLC products) come from small trucks only.
  Off in existing rules; tick it per rule. Tip: combine it with "check target building's size".
- New source type Industry area: extraction, processing and unique factories of the Industries DLC.
  Rules that had all three source types get it automatically (once, without asking), so Luxury Products
  to shops are filtered as well. Warehouses of the Industries DLC stay in the source type Warehouse.
- Luxury Products (Industries DLC) to shops are filtered like goods.
- Not a target: warehouses and the buildings of the Industries DLC (large lots, high throughput).
  Fish (Sunset Harbor) and the service points of pedestrian areas are not affected.
- Warehouses with their own cargo station (WarehouseStationAI) are covered as well.
- Rule file `NoBigTruck.xml` now has `Version="2"`; files without a version are converted once.

**Redirects**
- Large trucks with goods or luxury products that look for a new target on their way are refused as in 2.0.
- Large trucks with raw materials or intermediate products still deliver by default (supply first);
  new option "Also refuse large trucks with raw materials on their way".
- Transfer Manager CE and Extended, option "Autofill Importing Cargo Vehicles": the trucks it adds to importing trains,
  ships and planes have no source building and bypassed the rules. They now count as coming from an outside connection:
  a large one is replaced by a small one while still on board, so no delivery is lost.
  New option in the section "Compatibility: Transfer Manager" (only shown if one of the two mods is enabled):
  "Hard mode" (off) sends them away instead, less cargo arrives.

**Fixed**
- Trucks marked as "Large Vehicle" no longer drive through each other or through other vehicles: the game sorted them
  in with ships and planes, where the collision check of road vehicles does not look. Switching the checkbox while
  such trucks are on the road is safe now as well.

**Hints**
- Options page: the commercial targets are named "Low commercial", "High commercial" and so on, next to "Zoned industry".
- Translations: the new texts are machine-translated into all 22 other languages; native speakers can improve them on Crowdin.
- Options page: hint that the raw material classes need trucks marked as "Large Vehicle" in Advanced Vehicle
  Options (1.11 or newer shows the option for these classes) and small trucks; `output_log.txt` names every vehicle class in which all trucks are large.
- Vehicle Selector: buildings without a selection ("any vehicle") follow the No Big Truck rules (in 2.0 No Big Truck did
  nothing there as soon as Vehicle Selector was enabled). With a selection, the small trucks in it are used where a rule
  applies; if only large trucks are selected for a building, they keep being used.
- Harmony patches: `23 applied, 0 failed` (21 without Advanced Vehicle Options, three more with Vehicle Selector).

## 2.0.0 (2026-11-26, Steam Workshop 3846463309)

**New base**
- ModsCommon (MacSergey; may not be published without his consent) replaced by AlgernonCommons (MIT, algernon),
  the same base Advanced Vehicle Options uses. The mod DLL shrank from 431 KB to about 100 KB.
- Existing rules are kept: same file `NoBigTruck.xml` with the 1.x format.
- Every Harmony patch is applied and logged on its own; summary line `Harmony patches: 13 applied, 0 failed`
  (11 without Advanced Vehicle Options). A second log line lists which mods patch the shared methods and in which order.

**Options page**
- One group of checkboxes per rule (3 source types, 6 target types), "check target building's size",
  maximum length/width (confirm with Enter), "Delete rule", "Add new rule".
- Every change is saved immediately; next to the rule: "Saved at 22:03:48 (5 s ago)", "Created, ...",
  "Was rule 2, ..." after a deletion, or a red "NOT saved" if the file could not be written.
  The status is cleared when the page is left.
- Language selection; 24 languages incl. English (translations of 1.x, missing texts machine-translated, maintained on Crowdin).

**Behaviour**
- New target type Wall-to-wall (district specialization of the Plazas & Promenades DLC; not tested in game).
- Fix: large trucks that look for a new target on their way (rest of a load after a partial delivery, arrival
  from a cargo train or ship, target gone) are no longer sent to buildings covered by a rule. This gap also
  existed in No Big Truck 1.3.
- Vehicle Selector: where it chooses the vehicles (industry, extractors, warehouses), it takes precedence.
  No Big Truck still filters deliveries from outside connections and blocks the redirection of large trucks.
  Vehicle Selector and Advanced Vehicle Options are also detected as local copies without workshop ID.
- Notice in game if Advanced Vehicle Options is not enabled (without it no vehicle can be marked as large).
- No "mod is out of date" window any more; compatibility with game updates is checked with GameScan.

## 1.3.2 (local only, not released)

- Game version 1.21.2-f5 (based on Will's fork for 1.20/1.21: `ChangeVehicleType` with 5 parameters,
  Vehicle Selector support, "Max building's width" fix, filter for vehicles from outside connections).
- Real .NET 3.5 System.Xml.Linq shipped again (a reference assembly crashed the settings page).
- New target type Wall-to-wall.
- Rerouting fix (see 2.0.0).
