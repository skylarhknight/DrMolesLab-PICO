#!/usr/bin/env python3
"""Merge PubChem periodic table facts (source S18) into periodic-table.json.

Usage: python3 -I tools/merge_pubchem_table.py [pubchem.csv]

Without a CSV path the table is fetched from PubChem. Only the element-panel fields are added or
replaced; identity, mass, category and layout fields already in the JSON are left untouched.
Missing numeric values are written as -1 (the loader treats negatives as unknown).
"""
import csv
import datetime
import io
import json
import pathlib
import sys
import urllib.request

SOURCE_URL = "https://pubchem.ncbi.nlm.nih.gov/rest/pug/periodictable/CSV"
TABLE = pathlib.Path(__file__).resolve().parent.parent / "Assets/DrMole/Content/Resources/DrMoleContent/periodic-table.json"


def number(text):
    try:
        return float(text)
    except ValueError:
        return -1


def year(text):
    # PubChem writes "Ancient" for elements known since antiquity.
    return int(text) if text.isdigit() else (0 if text == "Ancient" else -1)


def main():
    if len(sys.argv) > 1:
        text = pathlib.Path(sys.argv[1]).read_text(encoding="utf-8")
    else:
        with urllib.request.urlopen(SOURCE_URL) as response:
            text = response.read().decode("utf-8")
    rows = {int(r["AtomicNumber"]): r for r in csv.DictReader(io.StringIO(text))}

    data = json.loads(TABLE.read_text(encoding="utf-8"))
    for e in data["elements"]:
        r = rows[e["atomicNumber"]]
        if r["Symbol"] != e["symbol"]:
            sys.exit(f"Symbol mismatch for {e['atomicNumber']}: {r['Symbol']} vs {e['symbol']}")
        e["electronConfiguration"] = r["ElectronConfiguration"]
        e["electronegativity"] = number(r["Electronegativity"])
        e["meltingPointK"] = number(r["MeltingPoint"])
        e["boilingPointK"] = number(r["BoilingPoint"])
        e["density"] = number(r["Density"])
        e["oxidationStates"] = r["OxidationStates"]
        e["yearDiscovered"] = year(r["YearDiscovered"])

    data["verifiedBy"] = f"PubChem periodic table CSV (S18), fetched {datetime.date.today().isoformat()}"
    TABLE.write_text(json.dumps(data, indent=1, ensure_ascii=False), encoding="utf-8")
    print(f"Merged {len(data['elements'])} elements into {TABLE}")


if __name__ == "__main__":
    main()
