#!/usr/bin/env python3
"""patch_project.py <the Visual Studio project folder Unity wrote> <publisher>: adds CMConsole.h to App.cpp and sets the
manifest's publisher (it must be the name on the test certificate). Fails when a place it needs is not there, so a Unity
update cannot quietly drop the B button or the arguments."""
import glob, os, re, shutil, sys

out, publisher = os.path.abspath(sys.argv[1]), sys.argv[2]
apps = [f for f in glob.glob(out + '/*/App.cpp')]
if len(apps) != 1: sys.exit(f'App.cpp: {len(apps)} found under {out}')
app = apps[0]
text = open(app, encoding='utf-8-sig').read()
print('----- App.cpp as Unity wrote it\n' + text + '\n-----')
if 'CMConsole.h' not in text:
    shutil.copy(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'CMConsole.h'), os.path.dirname(app))
    includes = list(re.finditer(r'^#include .*$', text, re.M))
    text = text[:includes[-1].end()] + '\n#include "CMConsole.h"' + text[includes[-1].end():]
    text, n = re.subn(r'ref new (UnityPlayer::)?AppCallbacks\(\s*\)', r'ref new \1AppCallbacks(CMConsole::Arguments())', text)
    if n != 1: sys.exit(f'AppCallbacks constructor: {n} places')
    text, n = re.subn(r'(void App::SetWindow\([^)]*\)\s*\{)', r'\1\n\tCMConsole::Window();', text)
    if n != 1: sys.exit(f'App::SetWindow: {n} places')
    open(app, 'w', encoding='utf-8-sig').write(text)
for m in glob.glob(os.path.dirname(app) + '/Package.appxmanifest'):
    t = open(m, encoding='utf-8-sig').read()
    t, n = re.subn(r'(<Identity\b[^>]*\bPublisher=")[^"]*"', lambda k: k.group(1) + publisher + '"', t)
    if n != 1: sys.exit(f'manifest publisher: {n} places')
    open(m, 'w', encoding='utf-8').write(t)
    print('----- Package.appxmanifest\n' + t)
