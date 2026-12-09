"""Build a local EXE containing a hash-bound delta from the reviewed build."""
import gzip
import hashlib
import io
import json
import os
from pathlib import Path
import struct
import subprocess

ROOT = Path(__file__).resolve().parents[1]
BLOCK = 16384


def sha(data):
    return hashlib.sha256(data).hexdigest()


def delta(old, new):
    operations = []
    for offset in range(0, len(new), BLOCK):
        block = new[offset:offset + BLOCK]
        copy = block == old[offset:offset + len(block)]
        if operations and operations[-1][0] == copy:
            kind, start, length = operations[-1]
            operations[-1] = kind, start, length + len(block)
        else:
            operations.append((copy, offset, len(block)))
    encoded = io.BytesIO()
    encoded.write(struct.pack('<i', len(operations)))
    check = bytearray()
    for copy, offset, length in operations:
        encoded.write(struct.pack('<Bii', int(copy), offset, length))
        if copy:
            check.extend(old[offset:offset+length])
        else:
            literal = new[offset:offset+length]
            encoded.write(literal)
            check.extend(literal)
    assert check == new
    return encoded.getvalue()


def main():
    build = ROOT / 'work/review-build-finishing'
    out = ROOT / 'work/installer'
    manifest = json.loads((ROOT/'reports/game-manifest.json').read_text(encoding='utf-8'))
    originals = {row['path']: row['sha256'] for row in manifest['files']}
    reviewed = json.loads((ROOT/'reports/finishing-stage.json').read_text(encoding='utf-8'))
    for path, expected in reviewed['files'].items():
        assert sha((build/path).read_bytes()) == expected
    out.mkdir(parents=True, exist_ok=True)
    records = []
    payloads = []
    for path, expected in originals.items():
        new = (build/path).read_bytes()
        patched = sha(new)
        if patched == expected:
            continue
        assert path == 'strings.dat' or path.startswith(('data/LOC/EN/', 'data/maps/EN/')), path
        old = (ROOT/'source/game'/path).read_bytes()
        assert sha(old) == expected
        records.append(dict(path=path, original=expected, localized=patched))
        payloads.append(delta(old, new))
    assert len(records) == 91, len(records)
    (out/'manifest.tsv').write_text(
        originals['HOMM3 2.0.exe']+'\n' +
        ''.join(f"{r['path']}\t{r['original']}\t{r['localized']}\n" for r in records), encoding='utf-8')
    with gzip.GzipFile(out/'payload.gz', 'wb', mtime=0) as f:
        for data in payloads:
            f.write(data)
    compiler = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    args = [str(compiler), '/nologo', '/target:winexe', '/optimize+',
            '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll',
            '/win32manifest:'+str(ROOT/'installer/admin.manifest'),
            '/resource:'+str(out/'manifest.tsv')+',PatchManifest',
            '/resource:'+str(out/'payload.gz')+',PatchPayload',
            '/out:'+str(out/'HOMM3-HD-UA-Setup.exe'), str(ROOT/'installer/Setup.cs')]
    subprocess.run(args, check=True)
    report = dict(files=records, build=build.relative_to(ROOT).as_posix(),
                  setup_sha256=sha((out/'HOMM3-HD-UA-Setup.exe').read_bytes()))
    (out/'build-report.json').write_text(json.dumps(report, indent=2)+'\n',encoding='utf-8')
    print(len(records), 'patched files', (out/'HOMM3-HD-UA-Setup.exe').stat().st_size, 'bytes')


if __name__ == '__main__':
    main()
