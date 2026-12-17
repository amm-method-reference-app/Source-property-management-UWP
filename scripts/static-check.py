#!/usr/bin/env python3
"""Static cross-reference checks. Does NOT compile anything.

Checks: (1) every .csproj Compile/Page item exists on disk and every .cs/.xaml file is listed;
(2) XAML and csproj/manifest files are well-formed XML; (3) x:Class matches the code-behind class and namespace;
(4) every Click/KeyDown/SelectionChanged handler named in XAML exists in code-behind;
(5) every x:Name in XAML is used or at least declared once in code-behind (reported, not failed);
(6) every table.column named in repository SQL exists in Schema.cs, using the real schema run in sqlite3.
Limits: regex based; it cannot prove types, overloads or API signatures.
"""
import re, sqlite3, sys, xml.etree.ElementTree as ET
from pathlib import Path

root = Path(__file__).resolve().parent.parent
problems, notes = [], []

def read(p): return p.read_text(encoding="utf-8-sig")

# (2) well-formed XML
for p in list(root.rglob("*.xaml")) + list(root.rglob("*.csproj")) + list(root.rglob("*.appxmanifest")) + list(root.rglob("packages.config")):
    try: ET.fromstring(read(p))
    except ET.ParseError as e: problems.append(f"XML not well-formed: {p.relative_to(root)}: {e}")

# (1) csproj item lists vs disk
for proj in root.rglob("*.csproj"):
    text = read(proj); base = proj.parent
    listed = set()
    for m in re.finditer(r'<(?:Compile|Page|Content|ApplicationDefinition|AppxManifest) Include="([^"]+)"', text):
        rel = m.group(1).replace("\\", "/"); listed.add(rel)
        if not (base / rel).exists(): problems.append(f"{proj.name}: item missing on disk: {rel}")
    on_disk = {str(f.relative_to(base)).replace("\\", "/") for f in base.rglob("*.cs") if "/obj/" not in str(f) and "/bin/" not in str(f)}
    on_disk |= {str(f.relative_to(base)).replace("\\", "/") for f in base.rglob("*.xaml")}
    for f in sorted(on_disk - listed): problems.append(f"{proj.name}: file not in project: {f}")

# (3)(4)(5) XAML vs code-behind
for xaml in root.rglob("*.xaml"):
    cs = Path(str(xaml) + ".cs")
    xtext = read(xaml)
    if not cs.exists(): problems.append(f"no code-behind for {xaml.name}"); continue
    ctext = read(cs)
    m = re.search(r'x:Class="([^"]+)"', xtext)
    if m:
        ns, _, cls = m.group(1).rpartition(".")
        if f"namespace {ns}" not in ctext or not re.search(rf"partial class {cls}\b", ctext):
            problems.append(f"{xaml.name}: x:Class {m.group(1)} does not match code-behind")
    for h in set(re.findall(r'(?:Click|KeyDown|SelectionChanged)="(\w+)"', xtext)):
        if not re.search(rf"void {h}\(", ctext): problems.append(f"{xaml.name}: handler {h} not found in code-behind")
    for n in re.findall(r'x:Name="(\w+)"', xtext):
        if not re.search(rf"\b{n}\b", ctext): notes.append(f"{xaml.name}: x:Name {n} never used in code-behind")

# (6) SQL against schema
schema_src = read(root / "src/PropertyInsurance.Core/Data/Schema.cs")
stmts = re.findall(r'@?"((?:CREATE|PRAGMA)[^"]*)"', schema_src.replace('""', "'"))
db = sqlite3.connect(":memory:")
for s in stmts:
    try: db.execute(s)
    except sqlite3.Error as e: problems.append(f"schema statement failed: {e}: {s[:60]}")
tables = {r[0]: {c[1] for c in db.execute(f"PRAGMA table_info({r[0]})")} for r in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
for f in (root / "src/PropertyInsurance.Core").rglob("*.cs"):
    if f.name == "Schema.cs": continue
    for lit in re.findall(r'"((?:SELECT|INSERT|UPDATE|DELETE)[^"]*)"', read(f)):
        for t in re.findall(r"(?:FROM|INTO|UPDATE|JOIN)\s+(\w+)", lit, re.I):
            if t not in tables and not t.startswith("sqlite_"): problems.append(f"{f.name}: unknown table {t}")
        for t, cols in re.findall(r"INSERT INTO (\w+)\s*\(([^)]*)\)", lit, re.I):
            for c in [x.strip() for x in cols.split(",")]:
                if t in tables and c not in tables[t]: problems.append(f"{f.name}: unknown column {t}.{c}")
        for t, c in re.findall(r"\b(customer|property|policy|claim|payment|app_user|audit_log|batch_job_log)\.(\w+)", lit):
            if c not in tables[t]: problems.append(f"{f.name}: unknown column {t}.{c}")

print("tables in schema:", ", ".join(sorted(tables)))
for n in notes: print("note:", n)
for p in problems: print("PROBLEM:", p)
print(f"{len(problems)} problem(s), {len(notes)} note(s)")
sys.exit(1 if problems else 0)
