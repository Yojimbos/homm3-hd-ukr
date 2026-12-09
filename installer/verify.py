import json,shutil,subprocess,tempfile,os,sys
from pathlib import Path
out=Path(sys.argv[1] if len(sys.argv) > 1 else 'work/installer').resolve()
rows=json.loads((out/'build-report.json').read_text())['files']
compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
test=out/'Verify.exe'
subprocess.run([str(compiler),'/nologo','/main:Verify','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll',
  '/resource:'+str(out/'manifest.tsv')+',PatchManifest','/resource:'+str(out/'payload.gz')+',PatchPayload',
  '/out:'+str(test),str(Path('installer/Setup.cs').resolve()),str(Path('installer/Verify.cs').resolve())],check=True)
with tempfile.TemporaryDirectory(prefix='перевірка ',dir=out) as directory:
 root=Path(directory)
 lib=root/'Друга бібліотека'
 apps=lib/'steamapps'
 game=apps/'common'/'Гра Heroes'
 (root/'steamapps').mkdir()
 game.mkdir(parents=True)
 (root/'steamapps/libraryfolders.vdf').write_text('"path" "'+str(lib).replace('\\','\\\\')+'"',encoding='utf8')
 (apps/'appmanifest_297000.acf').write_text('"installdir" "Гра Heroes"',encoding='utf8')
 for name in ['HOMM3 2.0.exe',*(r['path'] for r in rows)]:
  target=game/name
  target.parent.mkdir(parents=True,exist_ok=True)
  shutil.copyfile(Path('source/game')/name,target)
 (game/'test-save.cgm').write_text('fixture save',encoding='utf8')
 subprocess.run([str(test),str(root),str(game),str(out/'manifest.tsv')],check=True)
