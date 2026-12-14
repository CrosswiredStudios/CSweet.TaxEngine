"""Compare the embedded simulator inputs with reviewed local sources. Use --write after review."""
import argparse
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("taxprep", type=Path)
parser.add_argument("csweet", type=Path)
parser.add_argument("--write", action="store_true")
args = parser.parse_args()
src = args.taxprep / "src/CSweet.Agent.Finance.TaxPrep"
out = Path(__file__).resolve().parents[1] / "src/CSweet.TaxEngine/Editions"
layouts = json.loads((out / "Layouts.json").read_text(encoding="utf-8"))
if not layouts or len({layout["Year"] for layout in layouts}) != len(layouts):
    raise SystemExit("Expected distinct supported review years")


def edition(layout):
    year = layout["Year"]
    text = (src / f"Rules/{year}.json").read_text(encoding="utf-8")
    rules = json.loads(text)
    forms = json.loads((args.csweet / f"scripts/return-forms/{year}.json").read_text(encoding="utf-8"))
    if (rules["Year"] != year or forms["Year"] != year or rules["Stage"] != "review" or
            rules["Schema"] != 1 or forms["Schema"] != 1 or layout["Flow"] not in {"settlement", "estimate"}):
        raise SystemExit(f"Unrecognized review edition {year}")
    fields = {form: list(keys) for form, keys in forms["Fields"].items()
              if not form.startswith("CA")}
    if layout["AdditionalDeduction"] not in fields["1040"]:
        raise SystemExit(f"Review deduction line in {year}")
    fields["1040"].append("status")
    fields["STATE"].extend(layout["StateFields"])
    tables = {"CaliforniaTable": rules["California"]["TableSha256"]}
    if layout["Flow"] == "settlement":
        tables.update(FederalTable=rules["FederalTableSha256"], EarnedCredit=rules["EarnedCredit"]["TableSha256"])
    result = {f"Rules{year}.json": text, f"Fields{year}.json": json.dumps(fields, indent=2) + "\n"}
    for name, expected in tables.items():
        csv = (src / f"{name}{year}.csv").read_text(encoding="utf-8")
        if hashlib.sha256(csv.encode()).hexdigest().upper() != expected:
            raise SystemExit(f"Check source table {name} for {year}")
        target = "California" if name == "CaliforniaTable" else name
        result[f"{target}{year}.csv"] = csv
    return result


snapshots = [(layout["Year"], edition(layout)) for layout in layouts]
for year, snapshot in snapshots:
    for name, data in snapshot.items():
        path = out / name
        if args.write:
            path.write_text(data, encoding="utf-8", newline="\n")
        if not path.exists() or path.read_text(encoding="utf-8") != data:
            raise SystemExit(f"Review {name} before updating the engine")
    print("Edition verified", year, hashlib.sha256(snapshot[f"Rules{year}.json"].encode()).hexdigest().upper())
