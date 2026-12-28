"""Vérifie que chaque texte du programme est traduit dans chaque langue, avec les mêmes emplacements {0}."""
import pathlib
import re
import sys

root = pathlib.Path(__file__).resolve().parent.parent
source = "\n".join(p.read_text(encoding="utf-8-sig") for p in root.glob("src/**/*.cs"))
texts = {m.replace('\\"', '"').replace("\\\\", "\\") for m in re.findall(r'\bT\("((?:[^"\\]|\\.)*)"', source)}

labels = (root / "src/Core/Labels.cs").read_text(encoding="utf-8-sig")
names, values = labels.split("Values =")
texts |= {m for m in re.findall(r'\{"[^"]+","([^"]*)"\}', names)}
for pairs in re.findall(r'\{"[^"]+","([^"]*)"\}', values.split("OnOff =")[0]):
    texts |= {p.split("=", 1)[1] for p in pairs.split(";") if re.search(r"[A-Za-z]{3}", p.split("=", 1)[1])}
situations = (root / "src/Core/Situations.cs").read_text(encoding="utf-8-sig")
texts |= set(re.findall(r'"([^"]+)"', re.search(r"Names = \{(.*?)\}", situations).group(1)))

errors = 0
for file in sorted((root / "langues").glob("*.txt")):
    blocks = [b.split("\n") for b in file.read_text(encoding="utf-8").rstrip("\n").split("\n\n")]
    known = {b[0]: b[1] for b in blocks if len(b) == 2}
    problems = [f"bloc mal formé : {b[0]}" for b in blocks if len(b) != 2]
    problems += [f"sans traduction : {t}" for t in sorted(texts - known.keys())]
    problems += [f"inutile : {t}" for t in sorted(known.keys() - texts)]
    for fr, other in known.items():
        if sorted(re.findall(r"\{\d\}", fr)) != sorted(re.findall(r"\{\d\}", other)):
            problems.append(f"emplacements différents : {fr}")
    for p in problems:
        print(f"{file.name} : {p}")
    errors += len(problems)
    print(f"{file.name} : {len(known)} textes")
print(f"{len(texts)} textes dans le programme, {errors} problème(s)")
sys.exit(1 if errors else 0)
