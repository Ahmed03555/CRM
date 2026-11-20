#!/usr/bin/env python3
"""Package a published Windows build without mixing owner secrets with customer files."""
import argparse
import os
from pathlib import Path
import subprocess
import zipfile


def write_zip(destination, items):
    if destination.exists():
        raise FileExistsError(f'Refusing to overwrite {destination}')
    with zipfile.ZipFile(destination, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for path, name in items:
            archive.write(path, name)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--build-dir', required=True, type=Path)
    parser.add_argument('--owner-key-dir', required=True, type=Path)
    parser.add_argument('--out-dir', required=True, type=Path)
    parser.add_argument('--repo', required=True, type=Path)
    args = parser.parse_args()
    build, keys, out = args.build_dir.resolve(), args.owner_key_dir.resolve(), args.out_dir.resolve()
    out.mkdir(parents=True, exist_ok=True)
    secret = (keys / 'private.pem').read_bytes()
    customer = []
    for name in ('client', 'server'):
        for path in sorted((build / name).rglob('*')):
            if path.is_file():
                if secret in path.read_bytes() or path.suffix.lower() in ('.pem', '.sqlite', '.db'):
                    raise ValueError(f'Unexpected key/data in customer build: {path.name}')
                customer.append((path, path.relative_to(build).as_posix()))
    for name in ('README-AR.md', 'start-local-server.cmd', 'start-lan-server.cmd'):
        customer.append((build / name, name))
    if not customer:
        raise ValueError('Empty customer build')
    write_zip(out / 'MizanCRM-Portable-Windows-x64.zip', customer)
    owner = [(path, path.relative_to(build / 'owner').as_posix()) for path in sorted((build / 'owner').rglob('*')) if path.is_file()]
    owner += [(keys / name, 'owner-keys/' + name) for name in ('private.pem', 'public.pem')]
    owner.append((keys / 'OWNER-README-AR.md', 'OWNER-README-AR.md'))
    owner_zip = out / 'MizanCRM-OWNER-PRIVATE.zip'
    write_zip(owner_zip, owner)
    os.chmod(owner_zip, 0o600)
    source_zip = out / 'MizanCRM-Desktop-Source.zip'
    if source_zip.exists():
        raise FileExistsError(f'Refusing to overwrite {source_zip}')
    subprocess.run(['git', 'archive', '--format=zip', '-o', str(source_zip), 'HEAD', 'desktop', '.agents', 'design-system.md'], cwd=args.repo, check=True)
    with zipfile.ZipFile(source_zip) as archive:
        for item in archive.infolist():
            if not item.is_dir() and secret in archive.read(item):
                source_zip.unlink()
                raise ValueError('Private signing key found in source archive')
    print('Created customer portable ZIP, separate PRIVATE owner ZIP, and tracked desktop source ZIP. No private key in customer/source archives.')


if __name__ == '__main__':
    main()
