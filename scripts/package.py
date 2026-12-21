"""Create a source-only ZIP and verify that every archived file matches the project."""

from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


project = Path(__file__).resolve().parents[1]
archive = project.parent / 'LibraryManagement.zip'
source_directories = {
    '.config', 'Controllers', 'Data', 'Migrations', 'Models',
    'Properties', 'Views', 'docs', 'scripts', 'wwwroot',
}
source_files = {
    '.gitignore', 'README.md', 'LibraryManagement.csproj',
    'LibraryManagement.sln', 'Program.cs', 'appsettings.json', 'start.ps1', 'make-admin.ps1', 'make-staff.ps1',
}

files = []
for path in sorted(project.rglob('*')):
    if not path.is_file():
        continue
    relative = path.relative_to(project)
    if '__pycache__' in relative.parts or path.suffix == '.pyc':
        continue
    if relative.as_posix().startswith('wwwroot/images/books/'):
        continue
    if relative.as_posix() == 'docs/library-contract.md':
        continue
    if relative.parts[0] in source_directories or relative.as_posix() in source_files:
        files.append(path)

with ZipFile(archive, 'w', ZIP_DEFLATED) as output:
    for path in files:
        output.write(path, Path(project.name) / path.relative_to(project))

with ZipFile(archive) as output:
    assert output.testzip() is None, 'Archive integrity check failed.'
    for path in files:
        entry = (Path(project.name) / path.relative_to(project)).as_posix()
        assert output.read(entry) == path.read_bytes(), f'Archived content differs: {entry}'
    assert len(output.namelist()) == len(files)

print(f'Created and verified {archive.name}: {len(files)} source files, {archive.stat().st_size:,} bytes.')
