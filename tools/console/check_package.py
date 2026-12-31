#!/usr/bin/env python3
"""check_package.py <package folder>: reads the finished package without a console. x64, device family, capabilities, size, the
IL2CPP code inside, and every package it depends on present and x64."""
import glob, os, re, sys, zipfile

folder = sys.argv[1]
def manifest(p):
    with zipfile.ZipFile(p) as z: return z.read('AppxManifest.xml').decode('utf-8-sig')
def one(rx, t): m = re.search(rx, t, re.S); return m.group(1) if m else None
bad = []
main = [f for f in glob.glob(folder + '/*.appx') + glob.glob(folder + '/*.msix')]
if len(main) != 1: sys.exit(f'{len(main)} packages in {folder}')
t = manifest(main[0]); ident = one(r'(<Identity\b[^>]*>)', t)
print('package     ', os.path.basename(main[0]), f'{os.path.getsize(main[0]) / 1048576:.1f} MB')
print('identity    ', ident)
if 'ProcessorArchitecture="x64"' not in ident: bad.append('not x64')
fam = re.findall(r'<TargetDeviceFamily\b[^>]*>', t); print('families    ', fam)
if not any('Windows.Universal' in f or 'Windows.Xbox' in f for f in fam): bad.append('no device family the console takes')
caps = re.findall(r'<(?:\w+:)?(?:Device)?Capability\b[^>]*>', t); print('capabilities', caps or 'none')
with zipfile.ZipFile(main[0]) as z:
    n = z.namelist()
    print('files       ', len(n), f'{sum(i.file_size for i in z.infolist()) / 1048576:.0f} MB installed')
    for want in ('GameAssembly.dll', 'UnityPlayer.dll', 'AppxSignature.p7x'):
        if want not in n: bad.append('missing ' + want)
    for i in sorted(z.infolist(), key=lambda i: -i.file_size)[:12]: print(f'    {i.file_size / 1048576:8.1f} MB {i.filename}')
have = {}
for d in glob.glob(folder + '/Dependencies/*'):
    m = one(r'(<Identity\b[^>]*>)', manifest(d)); name = one(r'Name="([^"]+)"', m)
    have[name] = m; print('brings      ', name, one(r'Version="([^"]+)"', m), one(r'ProcessorArchitecture="([^"]+)"', m))
    if 'ProcessorArchitecture="x64"' not in m: bad.append(name + ' is not x64')
def v(s): return tuple(int(x) for x in s.split('.'))
for d in re.findall(r'<PackageDependency\b[^>]*>', t):
    name, low = one(r'Name="([^"]+)"', d), one(r'MinVersion="([^"]+)"', d)
    ok = name in have and v(one(r'Version="([^"]+)"', have[name])) >= v(low)
    print('needs       ', name, low, 'here' if ok else 'MISSING')
    if not ok: bad.append('missing dependency ' + name)
print('PACKAGE OK' if not bad else 'PACKAGE BAD: ' + '; '.join(bad))
sys.exit(1 if bad else 0)
