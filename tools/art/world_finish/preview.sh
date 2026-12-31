#!/usr/bin/env bash
# Draws the painted ground with the shader's own code, without Unity:  preview.sh <work folder with field_painted.raw> <out.png> [x0 z0 x1 z1 pixels-per-u]
set -euo pipefail
R="$(cd "$(dirname "$0")/../../.." && pwd)"; T="$R/tools/art/world_finish"; W="$(cd "$1" && pwd)/"; OUT="$2"; shift 2; [ $# -ge 5 ] || set -- 46 18 90 62 88
B="$W/preview"; mkdir -p "$B/generated"; cp "$T/shim.h" "$T/preview.cpp" "$B/"
python3 -I - "$R" "$B/generated" "$W" <<'P'
import re,sys,numpy as np
from PIL import Image
root,out,work=sys.argv[1:4]; sh=root+'/Assets/_Game/Art/Shaders/'
def cpp(s): return re.sub(r'\b(?:float|half)([23])\(',r'mk\1(',re.sub(r'\binout (\w+) ',r'\1& ',s.replace('[branch] ','')))
s=open(sh+'CMWorldGround.shader').read(); a=s.index('float Hash21(float2 p)'); b=s.index('// Voronoi F1 with the distance'); open(out+'/functions.hlsl','w').write(cpp(s[a:b]))
open(out+'/paint.hlsl','w').write(cpp(open(sh+'CMWorldGroundPaint.hlsl').read().replace('#include "CMStoneCentres.hlsl"',open(sh+'CMStoneCentres.hlsl').read())))
open(out+'/corrupt.hlsl','w').write(cpp(open(sh+'CMCorrupt.hlsl').read()))
open(out+'/marks.hlsl','w').write(cpp(open(sh+'CMGroundMarks.hlsl').read()))
for n in('ground_grass','ground_stone','ground_dirt','ground_stone_id'):
    i=np.asarray(Image.open(root+'/Assets/_Game/Resources/World/Finish/'+n+'.png').convert('RGBA')).astype('f')/255
    if n=='ground_dirt': i[...,3]=1
    i.tofile(work+n+'.raw')
P
clang++ -std=c++17 -O2 -w -I "$B" "$B/preview.cpp" -o "$B/preview"
S=$("$B/preview" "$W" "$W/ground.raw" "$@" ${GRADE:--0.38 0.62 -0.15 0.42})
python3 -I - "$W/ground.raw" "$OUT" $S <<'P'
import sys,numpy as np
from PIL import Image
w,h=int(sys.argv[3]),int(sys.argv[4]); c=np.clip(np.fromfile(sys.argv[1],'f').reshape(h,w,3),0,1); print('mean linear light %.4f'%float((c@np.array([.2126,.7152,.0722])).mean()))
Image.fromarray((np.where(c<=.0031308,c*12.92,1.055*c**(1/2.4)-.055)*255+.5).astype(np.uint8)).save(sys.argv[2])
P
