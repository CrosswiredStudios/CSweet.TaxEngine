"""Check or refresh the versioned source distribution used by standalone clones."""
import argparse
from pathlib import Path

PACKAGE = "CSweet.TaxEngine.Calculations"
SOURCE = Path(__file__).resolve().parents[1] / "src" / PACKAGE
FILES = (PACKAGE + ".csproj", "Itemization.cs", "BankInterest.cs", "PassiveLoss.cs", "PartnerLossLimit.cs", "MemberDeduction.cs")


def sync(repo, write):
    if not (repo / "src").is_dir() or not any((repo / "src" / name).is_dir()
            for name in ("CSweet.Agent.Finance.TaxPrep", "CSweet.UI")):
        raise SystemExit("Expected a Finance client or TaxPrep checkout")
    target = repo / "src" / PACKAGE
    if write:
        target.mkdir(exist_ok=True)
    for name in FILES:
        original = (SOURCE / name).read_text(encoding="utf-8")
        copy = target / name
        if write:
            copy.write_text(original, encoding="utf-8", newline="\n")
        if not copy.is_file() or copy.read_text(encoding="utf-8") != original:
            raise SystemExit(f"Calculation source mismatch: {copy}")
    print("Verified", target)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("consumers", type=Path, nargs="+")
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    for checkout in args.consumers:
        sync(checkout.resolve(), args.write)
