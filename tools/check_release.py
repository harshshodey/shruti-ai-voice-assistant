"""Scan tracked/new source and all reachable Git blobs without printing matches.

Standard-library checker; no network, provider access or external scanner claim.
Run before staging, before push, and against a release ZIP with --archive.
"""
import argparse
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[1]
PATTERNS = [
    re.compile(rb"(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{50,})"),
    re.compile(rb"sk-or-v1-[A-Za-z0-9]{30,}"),
    re.compile(rb"AIza[0-9A-Za-z_-]{35}"),
    re.compile(rb"AKIA[0-9A-Z]{16}"),
    re.compile(rb"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----"),
    re.compile(rb"[A-Za-z]:[\\/]Users[\\/][^\\/\s<>]+", re.I),
]
FORBIDDEN_SUFFIXES = {'.dll','.wav','.mp3','.pcm','.gguf','.log','.pdb','.partial','.secret','.secrets'}

def git(*args):
    return subprocess.check_output(['git', '-C', str(ROOT), *args], stderr=subprocess.DEVNULL)

def inspect(name, data, binary_ok=False):
    relative = PurePosixPath(name.replace('\\','/'))
    errors=[]
    if any(part in {'work','models','runtime','node_modules','.git'} for part in relative.parts): errors.append('private/generated directory')
    if relative.name.startswith('.env') and relative.name != '.env.example': errors.append('real environment file')
    if relative.suffix.lower() in FORBIDDEN_SUFFIXES or (relative.suffix.lower()=='.exe' and not binary_ok): errors.append('excluded generated/private artifact')
    for pattern in PATTERNS:
        if pattern.search(data): errors.append('credential/private-key or machine-path pattern');break
    if relative.name=='.env.example':
        for line in data.decode('utf-8-sig').splitlines():
            if line.strip() and not line.lstrip().startswith('#') and '=' in line and line.split('=',1)[1].strip(): errors.append('nonempty credential template');break
    return [f'{name}: {error}' for error in errors]

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--archive',type=Path);args=parser.parse_args();errors=[];count=0;history_count=0
    if args.archive:
        with zipfile.ZipFile(args.archive) as archive:
            for entry in archive.infolist():
                if entry.is_dir(): continue
                if '..' in PurePosixPath(entry.filename).parts or PurePosixPath(entry.filename).is_absolute(): errors.append('unsafe archive path');continue
                errors.extend(inspect(entry.filename,archive.read(entry),binary_ok=PurePosixPath(entry.filename).name=='Shruti.exe'));count+=1
    else:
        paths=set(git('ls-files','-z','--cached','--others','--exclude-standard').decode().split('\0'))-{''}
        for name in sorted(paths):
            target=ROOT/name
            if target.is_symlink(): errors.append(name+': source symlink is not allowed');continue
            if target.is_file(): errors.extend(inspect(name,target.read_bytes()));count+=1
        try:
            objects=git('rev-list','--objects','--all').decode().splitlines()
        except subprocess.CalledProcessError: objects=[]
        for item in objects:
            oid,_,name=item.partition(' ')
            if not name or git('cat-file','-t',oid).strip()!=b'blob': continue
            errors.extend(inspect('history/'+name,git('cat-file','blob',oid)));history_count+=1
    if errors:
        print('RELEASE SCAN FAILED (matching values are intentionally hidden):')
        print('\n'.join(sorted(set(errors))));return 1
    print(f'Release scan passed: {count} files, {history_count} reachable history blobs. Pattern scan only; manual review and local credential-value scan are separate.')
    return 0

if __name__=='__main__': sys.exit(main())
