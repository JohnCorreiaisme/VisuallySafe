"""Builds Visually Safe and packs the friendly one-file installer:  python tools/build_setup.py
Output: dist/VisuallySafeSetup-<version>.exe  (+ a .sha256 file). Not signed: a code-signing certificate is what removes Windows' "unknown publisher" box.
"""
import hashlib, os, re, shutil, subprocess, sys, zipfile

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(root)

def run(*cmd):
    print('>', ' '.join(cmd))
    r = subprocess.run(cmd)
    if r.returncode != 0:
        sys.exit('failed: ' + ' '.join(cmd))

stage = sys.argv[1] if len(sys.argv) > 1 else 'all'      # 'app' = build the program only, 'installer' = pack what is in bin_new and build the installer (used by the signing workflow)
ver = re.search(r'<Version>([^<]+)</Version>', open('VisuallySafe.csproj', encoding='utf-8').read()).group(1)
if stage in ('all', 'app'):
    run('dotnet', 'build', '-c', 'Release', '-o', 'bin_new')
if stage == 'app':
    sys.exit(0)

payload = os.path.join('installer', 'payload.zip')
if os.path.exists(payload):
    os.remove(payload)
with zipfile.ZipFile(payload, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    z.write(os.path.join('bin_new', 'VisuallySafe.exe'), 'VisuallySafe.exe')
    cfg = os.path.join('bin_new', 'VisuallySafe.exe.config')
    if os.path.exists(cfg):
        z.write(cfg, 'VisuallySafe.exe.config')
    z.write(os.path.join('bin', 'visuallysafe.model'), 'visuallysafe.model')
    z.writestr('version.txt', ver)
print('payload', round(os.path.getsize(payload) / 1048576, 1), 'MB')

out = os.path.join('dist', 'setup')
shutil.rmtree(out, ignore_errors=True)
run('dotnet', 'build', os.path.join('installer', 'VisuallySafeSetup.csproj'), '-c', 'Release', '-o', out)
final = os.path.join('dist', 'VisuallySafeSetup-%s.exe' % ver)
shutil.copyfile(os.path.join(out, 'VisuallySafeSetup.exe'), final)
h = hashlib.sha256(open(final, 'rb').read()).hexdigest()
open(os.path.join('dist', 'VisuallySafeSetup-%s.sha256' % ver), 'w').write('%s  VisuallySafeSetup-%s.exe\n' % (h, ver))
print('done:', final, round(os.path.getsize(final) / 1048576, 1), 'MB')
