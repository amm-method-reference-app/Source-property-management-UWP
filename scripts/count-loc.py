#!/usr/bin/env python3
"""Counts C# source lines. Physical = all lines. Code = nonblank, not comment-only.
Block comments (/* */) and // comments are excluded; string literals containing // are not handled
perfectly (documented limitation). Run: python3 scripts/count-loc.py  (from the project root)."""
import os, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
def count(path):
    phys = code = 0
    in_block = False
    with open(path, encoding='utf-8') as f:
        for line in f:
            phys += 1
            s = line.strip()
            if in_block:
                if '*/' in s:
                    in_block = False
                    s = s.split('*/', 1)[1].strip()
                else:
                    continue
            if s.startswith('/*'):
                if '*/' not in s:
                    in_block = True
                continue
            if s and not s.startswith('//'):
                code += 1
    return phys, code
tot = {'app': [0, 0], 'tests': [0, 0], 'design': [0, 0]}
rows = []
for top in ('src', 'tests'):
    for d, _, files in os.walk(os.path.join(root, top)):
        for fn in files:
            p = os.path.join(d, fn)
            rel = os.path.relpath(p, root).replace('\\', '/')
            if fn.endswith('.cs'):
                bucket = 'tests' if top == 'tests' else 'app'
                ph, cd = count(p)
                tot[bucket][0] += ph; tot[bucket][1] += cd
                rows.append((cd, ph, rel))
for k, v in tot.items():
    print(f"{k:8s} physical={v[0]:6d}  code={v[1]:6d}")
print("largest files (code lines):")
for cd, ph, rel in sorted(rows, reverse=True)[:10]:
    print(f"  {cd:5d} code / {ph:5d} physical  {rel}")
