#!/usr/bin/env python3
"""손글씨 텍스처 다시 만들기 (UI-04, 2026-11-30 대본 v1.2 반영).

  기존 텍스처의 종이 바탕(결·접힌 선)은 그대로 두고, 어두운 글씨만 지운 뒤 새 문장을 쓴다.
  크기·경로가 같아 Unity 임포트 설정(.meta)은 바뀌지 않는다.
  글꼴(OFL, 저장소에 넣지 않음): Google Fonts의 Nanum Pen Script(쪽지)·Nanum Brush Script(할머니 메모)
    https://raw.githubusercontent.com/google/fonts/main/ofl/nanumpenscript/NanumPenScript-Regular.ttf
    https://raw.githubusercontent.com/google/fonts/main/ofl/nanumbrushscript/NanumBrushScript-Regular.ttf
  필요: pip install pillow numpy

사용 예 (프로젝트 루트에서, 글꼴 두 개를 받은 폴더를 지정):
  python3 tools/handwriting/make_handwriting.py note Assets/Art/Textures/Handwriting/Note_N01.png Note_N01.png --fonts ~/fonts
  python3 tools/handwriting/make_handwriting.py memo Assets/Art/Textures/Handwriting/Memo_Grandma_Prologue.png Memo.png --fonts ~/fonts
  문장은 아래 '문장' 부분에서 바꾼다 (대본 v1.2: BEAR_NOTE_001 「오늘도 데리러 갈게.」, PRO_NOTE_001 「물건이 망가져도, 기억까지 사라지는 건 아니란다.」)
"""
import argparse, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
def clean_paper(path):
    im=np.asarray(Image.open(path).convert('RGB')).astype(np.float32)
    lum=im.mean(axis=2)
    mask=(lum<170)
    m=Image.fromarray((mask*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(11))
    mask=np.asarray(m)>0
    w=(~mask).astype(np.float32)
    out=im.copy()
    # 정규화 합성곱 (가려진 글씨 자리는 주변 종이 평균으로)
    def blur(a,r):
        # 상자 흐림 (누적합, 가장자리 반사)
        k=2*r+1
        p=np.pad(a.astype(np.float64),r,mode='reflect')
        c=np.cumsum(np.cumsum(p,0),1); c=np.pad(c,((1,0),(1,0)))
        return ((c[k:,k:]-c[:-k,k:]-c[k:,:-k]+c[:-k,:-k])/(k*k)).astype(np.float32)
    fill=np.zeros_like(im); done=np.zeros(mask.shape,bool)
    for r in (14,40,120):
        wb=blur(w,r); ok=(wb>0.08)&~done
        for c in range(3): fill[...,c]=np.where(ok,blur(im[...,c]*w,r)/np.maximum(wb,1e-3),fill[...,c])
        done|=ok
    # 종이 결(잡티): 가려지지 않은 곳의 결을 옆에서 빌려 온다
    rng=np.random.default_rng(3)
    grain=im-np.stack([blur(im[...,c],14) for c in range(3)],axis=2)
    ys,xs=np.nonzero(mask)
    src_y=(ys+rng.integers(60,120,len(ys)))%im.shape[0]
    src_x=(xs+rng.integers(60,120,len(xs)))%im.shape[1]
    g=grain[src_y,src_x]; g[mask[src_y,src_x]]=0
    out[ys,xs]=fill[ys,xs]+g
    return Image.fromarray(np.clip(out,0,255).astype(np.uint8))
def ink(draw_img,lines,font,size,centers,color=(52,38,30)):
    # 잉크: 약간 번지고 흔들리게
    W,H=draw_img.size
    layer=Image.new('L',(W,H),0)
    d=ImageDraw.Draw(layer)
    f=ImageFont.truetype(font,size)
    rng=np.random.default_rng(7)
    for text,(cx,cy) in zip(lines,centers):
        x0=cx-d.textlength(text,font=f)/2
        x=x0
        for ch in text:
            dy=rng.normal(0,size*0.02); ang=rng.normal(0,2.5)
            cw=d.textlength(ch,font=f)
            g=Image.new('L',(int(cw+size),int(size*1.6)),0)
            ImageDraw.Draw(g).text((size*0.5,size*0.2),ch,font=f,fill=255)
            g=g.rotate(ang,resample=Image.BICUBIC)
            layer.paste(255,(int(x-size*0.5),int(cy-size*0.8+dy)),g)
            x+=cw
    layer=layer.filter(ImageFilter.GaussianBlur(0.8))
    a=np.asarray(layer,dtype=np.float32)/255*0.93
    base=np.asarray(draw_img,dtype=np.float32)
    col=np.array(color,dtype=np.float32)
    out=base*(1-a[...,None])+col*a[...,None]
    return Image.fromarray(np.clip(out,0,255).astype(np.uint8))
ap=argparse.ArgumentParser()
ap.add_argument('mode',choices=['note','memo']); ap.add_argument('src'); ap.add_argument('dst')
ap.add_argument('--fonts',required=True,help='Nanum 글꼴 두 개가 있는 폴더')
a=ap.parse_args()
mode,src,dst,FONTS=a.mode,a.src,a.dst,a.fonts
paper=clean_paper(src)
# 문장
if mode=='note':
    # 1152x896, 접힌 선 x=576·y=448. 왼쪽 쪽: "오늘도" / 오른쪽 쪽: "데리러" "갈게." (원본과 같은 배치: 오른쪽이 경첩으로 열림)
    img=ink(paper,['오늘도','데리러','갈게.'],f'{FONTS}/NanumPenScript-Regular.ttf',150,[(288,448),(864,370),(864,560)])
else:
    # 1536x768 할머니 메모: 대본 v1.2 PRO_NOTE_001 두 줄
    img=ink(paper,['물건이 망가져도,','기억까지 사라지는 건 아니란다.'],f'{FONTS}/NanumBrushScript-Regular.ttf',140,[(768,285),(768,485)])
img.save(dst)
print('saved',dst,img.size)
