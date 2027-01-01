"""Make a clean repository tree for independent builds. No account or network access."""
import hashlib
from pathlib import Path
import shutil
import sys
from xml.etree import ElementTree

here = Path(__file__).resolve().parent
root = here.parent
if len(sys.argv) != 2 or not __debug__:
    raise SystemExit('python export_source.py <new-repository-directory>')
dest = Path(sys.argv[1]).absolute()
if dest.exists() or dest.resolve() != dest or root not in dest.parents:
    raise SystemExit('Choose an unused, unlinked directory in the project workspace.')
dest.mkdir(parents=True, exist_ok=False)

def ship(src, name=None):
    path = root / src
    out = dest / (name or src)
    assert path.resolve() == path and path.is_file() and root in path.parents
    assert out.resolve() == out and not out.exists() and dest in out.parents
    assert path.stat().st_size < 50 * 1024 * 1024
    out.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, out)
    assert hashlib.sha256(out.read_bytes()).digest() == hashlib.sha256(path.read_bytes()).digest()

# Both plugins, the offline baker and their build inputs. Generated models
# are reproduced locally from source. Optional edited models travel with it.
ship('Greenhouse-Baker/Baker.csproj')
ship('Greenhouse-Baker/PlantBadge.ps1')
for f in sorted((root/'Greenhouse-Baker').glob('*.cs')):
    ship(f.relative_to(root))
for f in sorted((root/'Greenhouse-Baker/Overrides').glob('*/*.glb')):
    ship(f.relative_to(root))
for name in ('Greenhouse/Greenhouse.csproj', 'Greenhouse-Server/Harvest.csproj'):
    ship(name)
    tree = ElementTree.parse(root/name)
    folder = (root / name).parent
    omit = {tag.get('Remove') for tag in tree.iter('Compile')}
    for src in sorted(folder.glob('*.cs')):
        if src.name not in omit:
            ship(src.relative_to(root))
    for item in tree.iter('EmbeddedResource'):
        ship((folder / item.get('Include').replace('\\','/')).relative_to(root))
ship('Greenhouse/JRS-LICENSE.txt')
for part in ('forge.json','package.py','export_source.py','SOURCE.md','README.md','README-en.md',
             'LICENSE.md','NOTICES.md','Tools/Manage.ps1','Tools/Check-Saves.ps1','G02-loot.json','Harvest-market.json'):
    ship('Greenhouse-Release/' + part)
for part in ('LICENSE.md','NOTICES.md','SOURCE.md'):
    ship('Greenhouse-Release/' + part, 'README.md' if part == 'SOURCE.md' else part)
maps = here / 'Surfaces'
if not maps.is_dir():
    maps = root / 'LabControl/Greenhouse/Surfaces'
sources = sorted(maps.glob('*.rgba'))
assert len(sources) == 75
for src in sources:
    ship(src.relative_to(root), 'Greenhouse-Release/Surfaces/' + src.name)

(dest / '.gitignore').write_text('**/bin/\n**/obj/\n**/__pycache__/\n.vs/\n.idea/\nGreenhouse-Release/build/\nGreenhouse-Release/dist/\nLabControl/\n*.user\n', encoding='ascii', newline='\n')
(dest / '.gitattributes').write_text('# Preserve release hashes across Windows and Linux checkouts.\n* -text\n*.rgba binary\n*.ghl binary\n*.ghp binary\n*.glb binary\n*.png binary\n*.ghm binary\n', encoding='ascii', newline='\n')
paths = [p for p in dest.rglob('*') if p.is_file()]
for path in paths:
    if path.suffix not in ('.ghp','.ghl','.ghm','.rgba','.glb','.png'):
        content=path.read_text(encoding='utf-8-sig')
        assert str(root) not in content and str(Path.home()) not in content, path
print('Exported',len(paths),'source and resource files to',dest)
