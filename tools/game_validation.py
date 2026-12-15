"""Prepare and run isolated, short Godot game menu validation.

Developer tool only: copies user-supplied game files, isolates user data and
records hashes. Never patches or launches the source installation.
"""
from pathlib import Path
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import time
import uuid

def sha256(path):
    with Path(path).open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()

def save(path, data):
    Path(path).write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')

def prepare(args):
    source = Path(args.game).resolve()
    output = Path(args.case).resolve()
    if output == source or source in output.parents:
        raise ValueError('The case directory must be outside the source game.')
    output.mkdir(parents=True, exist_ok=False)
    game = output / 'game'
    game.mkdir()
    originals = {}
    for entry in source.iterdir():
        if entry.is_symlink() or entry.is_dir():
            raise ValueError('This intake requires a flat game directory without links.')
        originals[entry.name] = sha256(entry)
        shutil.copy2(entry, game / entry.name)
        if sha256(game / entry.name) != originals[entry.name]:
            raise ValueError('Copy verification failed: ' + entry.name)
    packs = list(game.glob('*.pck'))
    if len(packs) != 1 or not packs[0].with_suffix('.exe').is_file():
        raise ValueError('Select a game with one PCK and its matching executable.')
    probe = game / 'gloc_qa_probe.gd'
    shutil.copy2(Path(__file__).with_name('game_probe.gd'), probe)
    case_id = 'GlocQA_' + uuid.uuid4().hex[:12]
    override = ('[application]\nconfig/name="' + case_id + '"\n'
                'config/use_custom_user_dir=true\n'
                'config/custom_user_dir_name="GodotLocalizationExtractor/QA/' + case_id + '"\n'
                '[autoload]\nGlocQaProbe="*' + probe.as_posix() + '"\n')
    if (game / 'override.cfg').exists():
        raise ValueError('The source already includes an override; inspect it before testing.')
    (game / 'override.cfg').write_text(override, encoding='utf-8')
    source_project = json.loads(Path(args.project).read_text('utf-8-sig'))
    translations = json.loads(Path(args.translations).read_text('utf-8-sig'))
    mapping = {item['original']: item['translation'] for item in translations}
    terms = []
    for term in source_project['terms']:
        if not term.get('obsolete') and term['original'] in mapping:
            item = dict(term)
            item['translation'] = mapping[item['original']]
            terms.append(item)
    missing = set(mapping) - {item['original'] for item in terms}
    if missing:
        raise ValueError('Test strings not found in extraction: ' + repr(missing))
    workspace = output / 'project'
    workspace.mkdir()
    source_project.update(source=str(packs[0]), workspace=str(workspace), gameExe=str(packs[0].with_suffix('.exe')),
                          output=str(output / 'builds'), terms=terms, font=str(Path(args.font).resolve()),
                          modId=case_id, sourceLocale='en', targetLocale='zh_CN', fontSize=0)
    save(workspace / 'project.gloc.json', source_project)
    save(output / 'build-request.json', [
        {'method': 'open', 'args': {'path': str(workspace / 'project.gloc.json')}},
        {'method': 'build', 'args': {}}])
    save(output / 'case.json', {'source': str(source), 'game': str(game), 'executable': str(packs[0].with_suffix('.exe')),
                              'caseId': case_id, 'sourceHashes': originals, 'translationCount': len(terms),
                              'expected': mapping, 'overrideSha256': sha256(game / 'override.cfg')})
    print(json.dumps({'case': str(output), 'translations': len(terms)}, ensure_ascii=False), flush=True)

def run(args):
    case = Path(args.case).resolve()
    data = json.loads((case / 'case.json').read_text('utf-8'))
    game = Path(data['game'])
    target = case / args.phase
    target.mkdir(exist_ok=False)
    display = ['--windowed', '--resolution', '1280x720'] if args.render else ['--headless']
    command = [data['executable'], *display, '--audio-driver', 'Dummy', '--max-fps', '30', '--log-file', str(target / 'engine.log')]
    started = time.monotonic()
    environment = os.environ.copy()
    if data.get('steamAppId'):
        environment['SteamAppId'] = data['steamAppId']
        environment['SteamGameId'] = data['steamAppId']
    if args.launcher:
        for key in list(environment):
            if key.lower() in ('steamappid', 'steamgameid'):
                del environment[key]
        command = [str(game / 'LocalizationLauncher.exe'), '--quiet', '--wait', '--', *command[1:]]
    result = subprocess.run(command, cwd=game, env=environment, capture_output=True, timeout=45)
    log = result.stdout.decode('utf-8', 'replace') + '\n' + result.stderr.decode('utf-8', 'replace')
    (target / 'process.log').write_text(log, encoding='utf-8')
    if (game / 'qa').is_dir():
        shutil.copytree(game / 'qa', target / 'snapshots')
        for item in (game / 'qa').iterdir():
            if item.is_file():
                item.unlink()
    reports = []
    for path in (target / 'snapshots').glob('*.json') if (target / 'snapshots').exists() else []:
        report = json.loads(path.read_text('utf-8'))
        if data['caseId'] not in report['user_data']:
            raise RuntimeError('User-data isolation was not applied: ' + report['user_data'])
        values = {row['text'] for row in report['rows']}
        translated = [source for source, value in data['expected'].items() if value in values]
        source_visible = [source for source in data['expected'] if source in values]
        reports.append({'phase': report['phase'], 'scene': report['scene'], 'locale': report['locale'],
                        'textFields': len(report['rows']), 'translated': translated, 'sourcePresent': source_visible,
                        'missingGlyphs': [row for row in report['rows'] if row.get('missing_glyphs') and row['text'] in data['expected'].values()]})
    summary = {'phase': args.phase, 'exitCode': result.returncode, 'elapsed': round(time.monotonic()-started, 2),
               'snapshots': reports, 'errors': [line for line in log.splitlines() if 'ERROR:' in line or 'failed to initialize' in line][:20]}
    save(target / 'summary.json', summary)
    print(json.dumps(summary, ensure_ascii=False, indent=2), flush=True)

parser = argparse.ArgumentParser()
sub = parser.add_subparsers(dest='operation', required=True)
prep = sub.add_parser('prepare')
for name in ['game', 'case', 'project', 'translations', 'font']:
    prep.add_argument('--'+name, required=True)
execution = sub.add_parser('run')
execution.add_argument('--case', required=True)
execution.add_argument('--phase', required=True)
execution.add_argument('--render', action='store_true')
execution.add_argument('--launcher', action='store_true')
arguments = parser.parse_args()
prepare(arguments) if arguments.operation == 'prepare' else run(arguments)
