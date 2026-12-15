"""Audit the exact release payload and its public documentation allowlist."""
import argparse, json, re, zipfile
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('archive')
p.add_argument('--deny-file', help='Optional local JSON list of strings excluded from publication')
a = p.parse_args()
docs = set(json.loads((Path(__file__).parent / 'public-documents.json').read_text(encoding='utf-8')))
denied = json.loads(Path(a.deny_file).read_text(encoding='utf-8-sig')) if a.deny_file else []
patterns = [r'[A-Z]:[/\\](?:Users|SteamLibrary|tool)[/\\]']
problems = []
with zipfile.ZipFile(a.archive) as z:
    names = z.namelist()
    if {n for n in names if n.startswith('docs/')} != docs:
        problems.append('Documentation allowlist mismatch')
    for name in names:
        if name.startswith(('local/', 'tests/', 'docs/plans/')) or 'verification-' in name:
            problems.append('Private artifact: ' + name)
        if name.startswith('licenses/') or not name.endswith(('.md', '.html', '.js', '.gd', '.css', '.json')):
            continue
        text = z.read(name).decode('utf-8-sig')
        if any(s.casefold() in text.casefold() for s in denied) or any(re.search(r, text) for r in patterns):
            problems.append('Private content: ' + name)
if problems:
    raise SystemExit('\n'.join(problems))
print(json.dumps({'publicDocuments': sorted(docs), 'payloadFiles': len(names), 'privateContentFound': False}))
