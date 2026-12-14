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
text = (src / "Rules/2026.json").read_text(encoding="utf-8")
rules = json.loads(text)
table = (src / "CaliforniaTable2026.csv").read_text(encoding="utf-8")
forms = json.loads((args.csweet / "scripts/return-forms/2026.json").read_text(encoding="utf-8"))
if (rules["Year"] != 2026 or forms["Year"] != 2026 or rules["Stage"] != "review" or
        rules["Schema"] != 1 or forms["Schema"] != 1 or
        rules["California"]["TableSha256"] != hashlib.sha256(table.encode()).hexdigest().upper()):
    raise SystemExit("Unrecognized review edition")
fields = {form: list(keys) for form, keys in forms["Fields"].items()}
fields["1040"].append("status")
for name, data in [("Rules2026.json", text), ("California2026.csv", table),
                   ("Fields2026.json", json.dumps(fields, indent=2) + "\n")]:
    path = out / name
    if args.write:
        out.mkdir(parents=True, exist_ok=True)
        path.write_text(data, encoding="utf-8", newline="\n")
    if path.read_text(encoding="utf-8") != data:
        raise SystemExit(f"Review {name} before updating the engine")
print("Edition verified", hashlib.sha256(text.encode()).hexdigest().upper())
